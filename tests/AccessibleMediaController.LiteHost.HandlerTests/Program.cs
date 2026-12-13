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
        if (args.FirstOrDefault() == "--hls-buffer")
        {
            HlsBufferTests.Run(args);
            return 0;
        }
        if (args.Contains("--spotify-output-fallback", StringComparer.Ordinal))
        {
            try
            {
                SpotifyOutputFallbackTests.Run().GetAwaiter().GetResult();
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
                return 1;
            }
        }
        if (args.Contains("--audio-clip-save-copy", StringComparer.Ordinal))
        {
            try
            {
                AudioClipSaveCopyTests.Run().GetAwaiter().GetResult();
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine(exception);
                return 1;
            }
        }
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
            CompletedPodcastLeavesOnlyItsOwnQueueEntries(root);
            StaleMonitorStopCannotCloseReopenedListener();
            MonitorRequestsAreSerializedAcrossOutputSideEffects();
            CompletedScheduleDoesNotKeepUpdateProtection();
            RadioStreamRefreshTests.Run(root);
            RadioStreamAudioRecoveryTests.RunAsync(root).GetAwaiter().GetResult();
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

    private static void CompletedPodcastLeavesOnlyItsOwnQueueEntries(string root)
    {
        var folder = Path.Combine(root, "completed-queue");
        Directory.CreateDirectory(folder);
        var podcasts = Path.Combine(folder, "podcasts.db");
        var library = Path.Combine(folder, "library.db");
        var state = Path.Combine(folder, "state.json");
        using (var connection = new SqliteConnection($"Data Source={podcasts};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE metadata(key TEXT PRIMARY KEY, value TEXT NOT NULL);
                CREATE TABLE podcast_episodes(
                    id TEXT PRIMARY KEY, is_in_queue INTEGER NOT NULL,
                    is_play_next INTEGER NOT NULL, payload_json TEXT NOT NULL);
                INSERT INTO podcast_episodes VALUES
                    ('finished', 1, 1, '{"IsInQueue":true,"IsPlayNext":true}'),
                    ('waiting', 1, 0, '{"IsInQueue":true,"IsPlayNext":false}');
                """;
            command.ExecuteNonQuery();
        }
        using (var connection = new SqliteConnection($"Data Source={library};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE queue_order(session_id TEXT, ordinal INTEGER, item_id TEXT);
                CREATE TABLE queue_regular_order(session_id TEXT, ordinal INTEGER, item_id TEXT);
                CREATE TABLE queue_play_next_order(session_id TEXT, ordinal INTEGER, item_id TEXT);
                INSERT INTO queue_order VALUES('podcasts',0,'finished'),('podcasts',1,'waiting');
                INSERT INTO queue_regular_order VALUES('podcasts',0,'finished'),('podcasts',1,'waiting');
                INSERT INTO queue_play_next_order VALUES('podcasts',0,'finished');
                """;
            command.ExecuteNonQuery();
        }
        var store = new LiteProfileMutationStore(library, podcasts, state, () => false);
        var first = JsonSerializer.SerializeToElement(
            store.RemoveCompletedPodcastFromQueue("finished"));
        var second = JsonSerializer.SerializeToElement(
            store.RemoveCompletedPodcastFromQueue("finished"));
        Assert.Equal(1, first.GetProperty("changed").GetInt32(),
            "pierwszy naturalny koniec usuwa wpis");
        Assert.Equal(0, second.GetProperty("changed").GetInt32(),
            "powtórzone zdarzenie nie zmienia kolejki");
        using (var connection = new SqliteConnection($"Data Source={podcasts};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT is_in_queue, is_play_next, payload_json FROM podcast_episodes WHERE id='finished';";
            using var reader = command.ExecuteReader();
            if (!reader.Read() || reader.GetInt64(0) != 0 || reader.GetInt64(1) != 0
                || JsonDocument.Parse(reader.GetString(2)).RootElement.GetProperty("IsInQueue").GetBoolean())
                throw new InvalidOperationException("ukończony odcinek pozostał w kolejce lub payloadzie");
        }
        using (var connection = new SqliteConnection($"Data Source={library};Pooling=False"))
        {
            connection.Open();
            foreach (var table in new[] { "queue_order", "queue_regular_order", "queue_play_next_order" })
            {
                using var command = connection.CreateCommand();
                command.CommandText = $"SELECT COUNT(*) FROM {table} WHERE item_id='finished';";
                Assert.Equal(0, Convert.ToInt32(command.ExecuteScalar()),
                    $"ukończony odcinek nadal jest w {table}");
            }
            using var waiting = connection.CreateCommand();
            waiting.CommandText = "SELECT COUNT(*) FROM queue_order WHERE item_id='waiting';";
            Assert.Equal(1, Convert.ToInt32(waiting.ExecuteScalar()),
                "inny odcinek musi pozostać w kolejce");
        }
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

    internal static class Assert
    {
        public static void Equal<T>(T expected, T actual, string message)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
                throw new InvalidOperationException($"{message}; oczekiwano {expected}, otrzymano {actual}.");
        }
    }
}
