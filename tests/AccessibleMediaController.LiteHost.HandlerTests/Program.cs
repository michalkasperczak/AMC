using System.Text.Json;
using AccessibleMediaController.Core.Configuration;
using AccessibleMediaController.Core.Podcasts;
using AccessibleMediaController.LiteHost;
using AccessibleMediaController.LiteHost.Protocol;
using Microsoft.Data.Sqlite;

namespace AccessibleMediaController.LiteHost.HandlerTests;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Contains("--direct-media-isolation", StringComparer.Ordinal))
        {
            DirectMediaIsolationTests.Run();
            return 0;
        }
        if (args.Contains("--tidal-playback-isolation", StringComparer.Ordinal))
        {
            try
            {
                TidalPlaybackIsolationTests.Run();
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
                return 1;
            }
        }
        var root = Path.Combine(Path.GetTempPath(), "amc-lite-handler-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(root);
            Assert.Equal(4, DispatchRequested(root, "{}"),
                "brak cadenceSeconds musi przejść przez rzeczywisty dispatcher do legacy pełnego limitu");
            Assert.Equal(1, DispatchRequested(root, "{\"cadenceSeconds\":60}"),
                "jawny takt ma użyć adaptacyjnego limitu, nie legacy pełnego limitu");
            Assert.Equal(1, DispatchRequested(root, "{\"cadenceSeconds\":0}"),
                "jawne zero musi być nadal walidowane jako takt co najmniej jednej sekundy, nie jak brak pola");
            using (var commonProfile = new LiteEngineHandlers(
                1, (LiteQueueStore?)null))
            using (var disabledMonitor = new LiteEngineHandlers(
                1, (LiteQueueStore?)null, enableRecordingMonitor: false))
            {
                var commonCommands = commonProfile.Build();
                var disabledCommands = disabledMonitor.Build();
                if (!commonCommands.ContainsKey("radio.recordingMonitor")
                    || !commonCommands.ContainsKey("radio.recordingRename")
                    || disabledCommands.ContainsKey("radio.recordingMonitor")
                    || disabledCommands.ContainsKey("radio.recordingRename"))
                    throw new InvalidOperationException(
                        "Wspólne polecenia odsłuchu i zmiany nazwy nagrania mają być domyślnie dostępne w obu profilach.");
            }
            StaleMonitorStopCannotCloseReopenedListener();
            MonitorRequestsAreSerializedAcrossOutputSideEffects();
            CompletedScheduleDoesNotKeepUpdateProtection();
            Console.WriteLine("LiteHost automatic refresh dispatcher: OK");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }
    }

    private static void StaleMonitorStopCannotCloseReopenedListener()
    {
        // Two dialog instances may finish their asynchronous requests out of order.
        // A late Stop from the first must not detach the second listener for the
        // same recording. Exercise the real Monitor command, without user audio.
        using var coordinator = new LiteRadioRecordingCoordinator();
        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic;
        var idField = typeof(LiteRadioRecordingCoordinator).GetField("_monitorId", flags)!;
        idField.SetValue(coordinator, "recording-one");
        using var stale = JsonDocument.Parse(
            "{\"recordingId\":\"recording-one\",\"action\":\"stop\",\"monitorToken\":\"first-dialog\"}");
        coordinator.Monitor(stale.RootElement);
        if ((string?)idField.GetValue(coordinator) != "recording-one")
            throw new InvalidOperationException(
                "Spóźnione zamknięcie pierwszego odsłuchu wyłączyło ponownie otwarty odsłuch.");
        var tokenField = typeof(LiteRadioRecordingCoordinator).GetField(
            "_monitorToken", flags)!;
        tokenField.SetValue(coordinator, "second-dialog");
        coordinator.Monitor(stale.RootElement);
        if ((string?)idField.GetValue(coordinator) != "recording-one"
            || (string?)tokenField.GetValue(coordinator) != "second-dialog")
            throw new InvalidOperationException(
                "Spóźnione zamknięcie pierwszego odsłuchu wyłączyło ponownie otwarty odsłuch.");

        using var current = JsonDocument.Parse(
            "{\"recordingId\":\"recording-one\",\"action\":\"stop\",\"monitorToken\":\"second-dialog\"}");
        coordinator.Monitor(current.RootElement);
        if (idField.GetValue(coordinator) is not null
            || tokenField.GetValue(coordinator) is not null)
            throw new InvalidOperationException(
                "Zamknięcie bieżącego odsłuchu nie zwolniło jego sesji.");
    }

    private static void CompletedScheduleDoesNotKeepUpdateProtection()
    {
        using var coordinator = new LiteRadioRecordingCoordinator();
        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic;
        var protectedUntil = typeof(LiteRadioRecordingCoordinator).GetField(
            "_updateProtectedUntilUtcTicks", flags)!;
        protectedUntil.SetValue(coordinator, DateTime.UtcNow.AddHours(2).Ticks);
        using var status = JsonDocument.Parse(JsonSerializer.Serialize(coordinator.ScheduleStatus()));
        var root = status.RootElement;
        if (root.GetProperty("activeIds").GetArrayLength() != 0
            || root.GetProperty("updateProtectedUntilUtcTicks").GetInt64() != 0)
            throw new InvalidOperationException(
                "Zakończone nagranie nie może blokować aktualizacji do planowanego końca.");
    }

    private static void MonitorRequestsAreSerializedAcrossOutputSideEffects()
    {
        // Monitor holds this gate over the whole command, including output
        // start/stop. A second request must not overtake a slow first request.
        using var coordinator = new LiteRadioRecordingCoordinator();
        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.NonPublic;
        var gate = typeof(LiteRadioRecordingCoordinator).GetField(
            "_monitorGate", flags)!.GetValue(coordinator)!;
        using var request = JsonDocument.Parse(
            "{\"recordingId\":\"recording-one\",\"action\":\"stop\",\"monitorToken\":\"first-dialog\"}");
        using var entered = new ManualResetEventSlim();
        Monitor.Enter(gate);
        Task? pending = null;
        try
        {
            pending = Task.Run(() =>
            {
                entered.Set();
                coordinator.Monitor(request.RootElement);
            });
            if (!entered.Wait(TimeSpan.FromSeconds(5)))
                throw new InvalidOperationException("Nie rozpoczęto równoległego polecenia odsłuchu.");
            if (pending.Wait(TimeSpan.FromMilliseconds(100)))
                throw new InvalidOperationException(
                    "Polecenie odsłuchu ominęło blokadę chroniącą wyjście audio.");
        }
        finally
        {
            Monitor.Exit(gate);
        }
        if (pending is null || !pending.Wait(TimeSpan.FromSeconds(5)))
            throw new InvalidOperationException("Polecenie odsłuchu nie zakończyło się po zwolnieniu blokady.");
    }

    private static int DispatchRequested(string root, string argsJson)
    {
        var database = Path.Combine(root, Guid.NewGuid().ToString("N"), "podcasts.db");
        using var store = LitePodcastProgressStore.Open(database, () => false);
        store.ConfigureGlobalSettings(null, 60, 60, automaticRefreshBatchSize: 4);
        for (var number = 1; number <= 5; number++)
        {
            var id = $"source-{number}";
            store.AddSource(new PodcastFeedDocument(
                id, $"Źródło {number}", "Autor", string.Empty,
                new Uri($"https://example.invalid/{id}.xml"), null, []),
                null, PodcastSourceKind.Rss);
            SetDue(database, id);
        }

        using var coordinator = new LitePodcastRefreshCoordinator(
            store,
            null,
            (target, _) => Task.FromResult(new PodcastFeedDocument(
                target.SubscriptionId, target.Title, "Autor", string.Empty,
                new Uri(target.FeedUrl), null, [])));
        using var handlers = new LiteEngineHandlers(0, coordinator);
        using var args = JsonDocument.Parse(argsJson);
        var request = new LiteRequest
        {
            Id = "automatic-refresh",
            Op = LitePodcastRefreshCoordinator.AutomaticOperation,
            Args = args.RootElement.Clone()
        };
        var result = handlers.Build()[LitePodcastRefreshCoordinator.AutomaticOperation](
            request, new LiteEventSink(_ => { }));
        using var response = JsonDocument.Parse(JsonSerializer.Serialize(result));
        return response.RootElement.GetProperty("requested").GetInt32();
    }

    private static void SetDue(string database, string subscriptionId)
    {
        using var connection = new SqliteConnection($"Data Source={database};Pooling=False");
        connection.Open();
        using var read = connection.CreateCommand();
        read.CommandText = "SELECT payload_json FROM podcast_subscriptions WHERE id = $id;";
        read.Parameters.AddWithValue("$id", subscriptionId);
        var subscription = JsonSerializer.Deserialize<PodcastSubscriptionSettings>(
            Convert.ToString(read.ExecuteScalar())!)!;
        subscription.LastRefreshUtcTicks = 0;
        using var update = connection.CreateCommand();
        update.CommandText = """
            UPDATE podcast_subscriptions
            SET last_refresh_utc_ticks = 0, payload_json = $payload
            WHERE id = $id;
            """;
        update.Parameters.AddWithValue("$id", subscriptionId);
        update.Parameters.AddWithValue("$payload", JsonSerializer.Serialize(subscription));
        update.ExecuteNonQuery();
    }

    private static class Assert
    {
        public static void Equal(int expected, int actual, string message)
        {
            if (expected != actual)
                throw new InvalidOperationException($"{message}; oczekiwano {expected}, otrzymano {actual}.");
        }
    }
}
