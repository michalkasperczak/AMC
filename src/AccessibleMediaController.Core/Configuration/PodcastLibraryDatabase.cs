using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AccessibleMediaController.Core.Podcasts;
using AccessibleMediaController.Core.YouTube;
using Microsoft.Data.Sqlite;

namespace AccessibleMediaController.Core.Configuration;

/// <summary>
/// Durable storage for podcast subscriptions and the retained episode archive.
/// Large collections live outside state.json. Rows are updated only when their
/// deterministic content fingerprint changes, so playback-position saves do not
/// rewrite tens of thousands of unchanged episodes.
/// </summary>
internal sealed class PodcastLibraryDatabase(string databasePath)
{
    private const int DatabaseSchemaVersion = 4;
    private readonly object _gate = new();
    private static readonly JsonSerializerOptions PayloadJsonOptions = new();
    private DateTime _lastIntegrityCheckUtc;
    private FavoriteUndo? _favoriteUndo;

    private sealed record FavoriteUndo(
        string Token,
        IReadOnlyList<FavoriteUndoItem> Subscriptions,
        IReadOnlyList<FavoriteUndoItem> Episodes);
    private sealed record FavoriteUndoItem(string Id, bool PreviousFavorite, string ExpectedHash);

    public string Path { get; } = databasePath;

    public bool IsInitialized()
    {
        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT value FROM metadata WHERE key = 'podcasts_initialized';";
            return string.Equals(command.ExecuteScalar() as string, "1", StringComparison.Ordinal);
        }
    }

    public void Initialize(PodcastSettings settings)
    {
        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            SaveCore(connection, settings);

            var storedSubscriptions = ReadCount(connection, "podcast_subscriptions");
            var storedEpisodes = ReadCount(connection, "podcast_episodes");
            if (storedSubscriptions != settings.Subscriptions.Count
                || storedEpisodes != settings.Episodes.Count)
            {
                throw new InvalidDataException(
                    "Migracja Podcastów do SQLite nie zachowała wszystkich danych. "
                    + $"Kanały: {storedSubscriptions} z {settings.Subscriptions.Count}; "
                    + $"odcinki: {storedEpisodes} z {settings.Episodes.Count}.");
            }
        }
    }

    public void Save(PodcastSettings settings)
    {
        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            SaveCore(connection, settings);
        }
    }

    public void LoadInto(PodcastSettings settings)
    {
        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            // Pełny quick_check na dużej bibliotece kosztuje około pół sekundy.
            // W serii automatycznych odświeżeń LoadInto wykonywano go ponownie
            // dla każdego źródła. Zachowujemy kontrolę przy pierwszym odczycie
            // i okresowo, bez mnożenia pełnych skanów w jednej serii.
            var now = DateTime.UtcNow;
            if (now - _lastIntegrityCheckUtc >= TimeSpan.FromMinutes(10))
            {
                ValidateIntegrity(connection);
                _lastIntegrityCheckUtc = now;
            }

            using (var command = connection.CreateCommand())
            {
                command.CommandText = """
                    SELECT downloads_folder, current_item_id, volume, playback_rate,
                           rss_refresh_interval_minutes, youtube_refresh_interval_minutes,
                           automatic_refresh_batch_size, inbox_selection_customized
                    FROM podcast_state WHERE singleton = 1;
                    """;
                using var reader = command.ExecuteReader();
                if (reader.Read())
                {
                    settings.DownloadsFolder = NullableString(reader, 0);
                    settings.CurrentItemId = NullableString(reader, 1);
                    settings.Volume = reader.GetInt32(2);
                    settings.PlaybackRate = reader.GetDouble(3);
                    settings.RssRefreshIntervalMinutes = reader.GetInt32(4);
                    settings.YouTubeRefreshIntervalMinutes = reader.GetInt32(5);
                    settings.AutomaticRefreshBatchSize = reader.GetInt32(6);
                    settings.InboxSelectionCustomized = reader.GetInt32(7) != 0;
                }
            }

            settings.Subscriptions = [];
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT payload_json FROM podcast_subscriptions ORDER BY ordinal;";
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var item = JsonSerializer.Deserialize<PodcastSubscriptionSettings>(
                        reader.GetString(0),
                        PayloadJsonOptions);
                    if (item is not null) settings.Subscriptions.Add(item);
                }
            }

            settings.Episodes = [];
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT payload_json FROM podcast_episodes ORDER BY ordinal;";
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var item = JsonSerializer.Deserialize<PodcastEpisodeSettings>(
                        reader.GetString(0),
                        PayloadJsonOptions);
                    if (item is not null) settings.Episodes.Add(item);
                }
            }
        }
    }

    private static void SaveCore(SqliteConnection connection, PodcastSettings settings)
    {
        using var transaction = connection.BeginTransaction();
        Execute(
            connection,
            transaction,
            """
            INSERT INTO podcast_state(
                singleton, downloads_folder, current_item_id, volume, playback_rate,
                rss_refresh_interval_minutes, youtube_refresh_interval_minutes,
                automatic_refresh_batch_size, inbox_selection_customized)
            VALUES(1, $downloads, $current, $volume, $rate, $rssInterval, $youTubeInterval, $batch, $inboxCustomized)
            ON CONFLICT(singleton) DO UPDATE SET
                downloads_folder = excluded.downloads_folder,
                current_item_id = excluded.current_item_id,
                volume = excluded.volume,
                playback_rate = excluded.playback_rate,
                rss_refresh_interval_minutes = excluded.rss_refresh_interval_minutes,
                youtube_refresh_interval_minutes = excluded.youtube_refresh_interval_minutes,
                automatic_refresh_batch_size = excluded.automatic_refresh_batch_size,
                inbox_selection_customized = excluded.inbox_selection_customized;
            """,
            ("$downloads", settings.DownloadsFolder),
            ("$current", settings.CurrentItemId),
            ("$volume", settings.Volume),
            ("$rate", settings.PlaybackRate),
            ("$rssInterval", settings.RssRefreshIntervalMinutes),
            ("$youTubeInterval", settings.YouTubeRefreshIntervalMinutes),
            ("$batch", settings.AutomaticRefreshBatchSize),
            ("$inboxCustomized", settings.InboxSelectionCustomized));

        var subscriptionHashes = ReadHashes(connection, transaction, "podcast_subscriptions");
        for (var ordinal = 0; ordinal < settings.Subscriptions.Count; ordinal++)
        {
            var item = settings.Subscriptions[ordinal];
            var hash = Fingerprint(item);
            if (!subscriptionHashes.Remove(item.Id, out var stored)
                || !string.Equals(stored.Hash, hash, StringComparison.Ordinal)
                || stored.Ordinal != ordinal)
            {
                Execute(
                    connection,
                    transaction,
                    """
                    INSERT INTO podcast_subscriptions(
                        id, ordinal, title, feed_url, is_in_library,
                        last_refresh_utc_ticks, content_hash, payload_json)
                    VALUES($id, $ordinal, $title, $feed, $library, $refresh, $hash, $payload)
                    ON CONFLICT(id) DO UPDATE SET
                        ordinal = excluded.ordinal,
                        title = excluded.title,
                        feed_url = excluded.feed_url,
                        is_in_library = excluded.is_in_library,
                        last_refresh_utc_ticks = excluded.last_refresh_utc_ticks,
                        content_hash = excluded.content_hash,
                        payload_json = excluded.payload_json;
                    """,
                    ("$id", item.Id),
                    ("$ordinal", ordinal),
                    ("$title", item.Title),
                    ("$feed", item.FeedUrl),
                    ("$library", item.IsInLibrary),
                    ("$refresh", item.LastRefreshUtcTicks),
                    ("$hash", hash),
                    ("$payload", JsonSerializer.Serialize(item, PayloadJsonOptions)));
            }
        }
        var removedEpisodeIds = new HashSet<string>(StringComparer.Ordinal);
        using (var readRemoved = connection.CreateCommand())
        {
            readRemoved.Transaction = transaction;
            readRemoved.CommandText = "SELECT id FROM podcast_removed_episodes;";
            using var reader = readRemoved.ExecuteReader();
            while (reader.Read()) removedEpisodeIds.Add(reader.GetString(0));
        }
        // Ponowne, jawne dodanie pojedynczego medium internetowego ma je
        // przywrócić. Zwykłe odświeżenie RSS/YouTube nie usuwa natomiast
        // trwałej decyzji użytkownika o skasowaniu odcinka.
        foreach (var item in settings.Episodes.Where(item =>
                     string.Equals(
                         item.SubscriptionId,
                         PublicInternetMediaCollections.SavedId,
                         StringComparison.Ordinal)
                     && removedEpisodeIds.Contains(item.Id)))
        {
            Execute(
                connection,
                transaction,
                "DELETE FROM podcast_removed_episodes WHERE id = $id;",
                ("$id", item.Id));
            removedEpisodeIds.Remove(item.Id);
        }
        var savedEpisodes = settings.Episodes
            .Where(item => !removedEpisodeIds.Contains(item.Id))
            .ToArray();
        var episodeHashes = ReadHashes(connection, transaction, "podcast_episodes");
        for (var ordinal = 0; ordinal < savedEpisodes.Length; ordinal++)
        {
            var item = savedEpisodes[ordinal];
            var hash = Fingerprint(item);
            if (!episodeHashes.Remove(item.Id, out var stored)
                || !string.Equals(stored.Hash, hash, StringComparison.Ordinal)
                || stored.Ordinal != ordinal)
            {
                Execute(
                    connection,
                    transaction,
                    """
                    INSERT INTO podcast_episodes(
                        id, ordinal, subscription_id, title, published_utc_ticks,
                        is_new, is_started, is_played, is_favorite, is_in_queue,
                        is_play_next, download_path, content_hash, payload_json)
                    VALUES(
                        $id, $ordinal, $subscription, $title, $published,
                        $new, $started, $played, $favorite, $queue,
                        $playNext, $download, $hash, $payload)
                    ON CONFLICT(id) DO UPDATE SET
                        ordinal = excluded.ordinal,
                        subscription_id = excluded.subscription_id,
                        title = excluded.title,
                        published_utc_ticks = excluded.published_utc_ticks,
                        is_new = excluded.is_new,
                        is_started = excluded.is_started,
                        is_played = excluded.is_played,
                        is_favorite = excluded.is_favorite,
                        is_in_queue = excluded.is_in_queue,
                        is_play_next = excluded.is_play_next,
                        download_path = excluded.download_path,
                        content_hash = excluded.content_hash,
                        payload_json = excluded.payload_json;
                    """,
                    ("$id", item.Id),
                    ("$ordinal", ordinal),
                    ("$subscription", item.SubscriptionId),
                    ("$title", item.Title),
                    ("$published", item.PublishedUtcTicks),
                    ("$new", item.IsNew),
                    ("$started", item.IsStarted),
                    ("$played", item.IsPlayed),
                    ("$favorite", item.IsFavorite),
                    ("$queue", item.IsInQueue),
                    ("$playNext", item.IsPlayNext),
                    ("$download", item.DownloadPath),
                    ("$hash", hash),
                    ("$payload", JsonSerializer.Serialize(item, PayloadJsonOptions)));
            }
        }
        DeleteMissing(connection, transaction, "podcast_episodes", episodeHashes.Keys);
        DeleteMissing(connection, transaction, "podcast_subscriptions", subscriptionHashes.Keys);
        Execute(
            connection,
            transaction,
            """
            DELETE FROM podcast_refresh_attempts
            WHERE subscription_id NOT IN (SELECT id FROM podcast_subscriptions);
            """);

        Execute(
            connection,
            transaction,
            """
            INSERT INTO metadata(key, value) VALUES('podcasts_initialized', '1')
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """);
        Execute(
            connection,
            transaction,
            """
            INSERT INTO metadata(key, value) VALUES('last_saved_utc', $value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """,
            ("$value", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)));
        transaction.Commit();
    }

    public PodcastPlaybackCheckpointResult SavePlaybackCheckpoint(
        string episodeId,
        TimeSpan position,
        TimeSpan duration,
        bool completed)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(episodeId);
        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            using var transaction = connection.BeginTransaction();

            PodcastEpisodeSettings episode;
            using (var read = connection.CreateCommand())
            {
                read.Transaction = transaction;
                read.CommandText = "SELECT payload_json FROM podcast_episodes WHERE id = $id;";
                read.Parameters.AddWithValue("$id", episodeId);
                var payload = read.ExecuteScalar() as string;
                if (string.IsNullOrWhiteSpace(payload))
                {
                    throw new KeyNotFoundException(
                        "Odcinka nie ma już w bibliotece Podcastów i YouTube.");
                }
                episode = JsonSerializer.Deserialize<PodcastEpisodeSettings>(
                    payload,
                    PayloadJsonOptions)
                    ?? throw new InvalidDataException(
                        "Nie można odczytać zapisanego stanu odcinka.");
            }

            var previousPosition = episode.ResumePositionTicks;
            var previousDuration = episode.DurationTicks;
            var previousNew = episode.IsNew;
            var previousStarted = episode.IsStarted;
            var previousPlayed = episode.IsPlayed;

            var normalizedDuration = duration > TimeSpan.Zero
                ? Math.Max(0, duration.Ticks)
                : episode.DurationTicks;
            episode.DurationTicks = normalizedDuration;
            if (completed)
            {
                // Ten sam skutek co DemoMediaSession.ContinueAfterPlaybackEnded:
                // odtworzony odcinek przy kolejnym jawnym uruchomieniu zaczyna
                // sie od poczatku, a jego stan na liscie brzmi "odtworzony".
                episode.ResumePositionTicks = 0;
                PodcastEpisodeProgress.MarkPlayed(episode);
            }
            else
            {
                var ticks = Math.Max(0, position.Ticks);
                if (normalizedDuration > 0) ticks = Math.Min(ticks, normalizedDuration);
                episode.ResumePositionTicks = ticks;
                PodcastEpisodeProgress.UpdateFromPosition(
                    episode,
                    TimeSpan.FromTicks(ticks));
            }

            var changed = previousPosition != episode.ResumePositionTicks
                || previousDuration != episode.DurationTicks
                || previousNew != episode.IsNew
                || previousStarted != episode.IsStarted
                || previousPlayed != episode.IsPlayed;
            if (changed)
            {
                Execute(
                    connection,
                    transaction,
                    """
                    UPDATE podcast_episodes SET
                        is_new = $new,
                        is_started = $started,
                        is_played = $played,
                        content_hash = $hash,
                        payload_json = $payload
                    WHERE id = $id;
                    """,
                    ("$new", episode.IsNew),
                    ("$started", episode.IsStarted),
                    ("$played", episode.IsPlayed),
                    ("$hash", Fingerprint(episode)),
                    ("$payload", JsonSerializer.Serialize(episode, PayloadJsonOptions)),
                    ("$id", episode.Id));
            }

            Execute(
                connection,
                transaction,
                "UPDATE podcast_state SET current_item_id = $id WHERE singleton = 1;",
                ("$id", episode.Id));
            if (changed)
            {
                Execute(
                    connection,
                    transaction,
                    """
                    INSERT INTO metadata(key, value) VALUES('last_saved_utc', $value)
                    ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                    """,
                    ("$value", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)));
            }
            transaction.Commit();
            return new PodcastPlaybackCheckpointResult(
                changed,
                completed,
                TimeSpan.FromTicks(episode.ResumePositionTicks),
                TimeSpan.FromTicks(episode.DurationTicks),
                PodcastEpisodeProgress.GetLabel(episode));
        }
    }

    public IReadOnlyList<PodcastRefreshTarget> GetRefreshTargets(string? subscriptionId)
    {
        lock (_gate)
        {
            var settings = new PodcastSettings();
            LoadInto(settings);
            if (!string.IsNullOrWhiteSpace(subscriptionId))
            {
                var selected = settings.Subscriptions.FirstOrDefault(subscription =>
                    subscription.IsInLibrary
                    && string.Equals(subscription.Id, subscriptionId, StringComparison.Ordinal));
                if (selected is null)
                    throw new KeyNotFoundException("Tego podcastu nie ma już w Bibliotece.");
                if (!IsRefreshable(selected.SourceKind))
                {
                    throw new InvalidOperationException(
                        "Publiczne medium internetowe jest sprawdzane ponownie przy każdym odtwarzaniu.");
                }
                return [ToRefreshTarget(selected)];
            }

            return settings.Subscriptions
                .Where(subscription => subscription.IsInLibrary && IsRefreshable(subscription.SourceKind))
                .Select(ToRefreshTarget)
                .ToArray();
        }
    }

    /// <summary>Read only one saved channel and its video IDs for the cheap Atom probe.</summary>
    public PodcastYouTubeFeedSnapshot? GetYouTubeFeedSnapshot(string subscriptionId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subscriptionId);
        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            using var source = connection.CreateCommand();
            source.CommandText = "SELECT payload_json FROM podcast_subscriptions WHERE id = $id AND is_in_library = 1;";
            source.Parameters.AddWithValue("$id", subscriptionId);
            var payload = source.ExecuteScalar() as string;
            if (payload is null) return null;
            var subscription = JsonSerializer.Deserialize<PodcastSubscriptionSettings>(payload, PayloadJsonOptions);
            if (subscription is null
                || subscription.SourceKind != PodcastSourceKind.YouTubeChannel
                || subscription.LastRefreshUtcTicks <= 0) return null;

            var known = new HashSet<string>(StringComparer.Ordinal);
            using var episodes = connection.CreateCommand();
            episodes.CommandText = "SELECT payload_json FROM podcast_episodes WHERE subscription_id = $id;";
            episodes.Parameters.AddWithValue("$id", subscriptionId);
            using var reader = episodes.ExecuteReader();
            while (reader.Read())
            {
                var episode = JsonSerializer.Deserialize<PodcastEpisodeSettings>(
                    reader.GetString(0), PayloadJsonOptions);
                if (!string.IsNullOrWhiteSpace(episode?.SourceIdentifier))
                    known.Add(episode.SourceIdentifier);
            }
            return known.Count == 0
                ? null
                : new PodcastYouTubeFeedSnapshot(subscription.LastRefreshUtcTicks, known);
        }
    }

    public PodcastGlobalSettingsSnapshot GetGlobalSettings()
    {
        lock (_gate)
        {
            var settings = new PodcastSettings();
            LoadInto(settings);
            return ToGlobalSettings(settings);
        }
    }

    public PodcastGlobalSettingsSnapshot ConfigureGlobalSettings(
        string? downloadsFolder,
        int rssRefreshIntervalMinutes,
        int youTubeRefreshIntervalMinutes,
        int automaticRefreshBatchSize)
    {
        if (rssRefreshIntervalMinutes is < 0 or > 10_080)
            throw new ArgumentOutOfRangeException(
                nameof(rssRefreshIntervalMinutes),
                "Odstęp sprawdzania podcastów musi mieścić się między 0 a 10080 minut.");
        if (youTubeRefreshIntervalMinutes is < 0 or > 10_080)
            throw new ArgumentOutOfRangeException(
                nameof(youTubeRefreshIntervalMinutes),
                "Odstęp sprawdzania YouTube musi mieścić się między 0 a 10080 minut.");
        if (automaticRefreshBatchSize is < 1 or > 50)
            throw new ArgumentOutOfRangeException(
                nameof(automaticRefreshBatchSize),
                "Liczba źródeł w jednym przebiegu musi mieścić się między 1 a 50.");

        var normalizedFolder = string.IsNullOrWhiteSpace(downloadsFolder)
            ? null
            : System.IO.Path.GetFullPath(downloadsFolder.Trim());
        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            using var transaction = connection.BeginTransaction();
            Execute(
                connection,
                transaction,
                """
                UPDATE podcast_state
                SET downloads_folder = $downloads,
                    rss_refresh_interval_minutes = $rssInterval,
                    youtube_refresh_interval_minutes = $youTubeInterval,
                    automatic_refresh_batch_size = $batch
                WHERE singleton = 1;
                """,
                ("$downloads", normalizedFolder),
                ("$rssInterval", rssRefreshIntervalMinutes),
                ("$youTubeInterval", youTubeRefreshIntervalMinutes),
                ("$batch", automaticRefreshBatchSize));
            transaction.Commit();
        }
        return new PodcastGlobalSettingsSnapshot(
            normalizedFolder,
            rssRefreshIntervalMinutes,
            youTubeRefreshIntervalMinutes,
            automaticRefreshBatchSize);
    }

    public IReadOnlyList<PodcastRefreshTarget> GetDueRefreshTargets(DateTime utcNow) =>
        GetDueRefreshPlan(utcNow, TimeSpan.Zero).Targets;

    public PodcastAutomaticRefreshPlan GetDueRefreshPlan(
        DateTime utcNow,
        TimeSpan schedulingCadence)
    {
        var now = utcNow.Kind == DateTimeKind.Utc
            ? utcNow
            : utcNow.ToUniversalTime();
        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            int batchSize;
            using (var state = connection.CreateCommand())
            {
                state.CommandText = "SELECT automatic_refresh_batch_size FROM podcast_state WHERE singleton = 1;";
                batchSize = Convert.ToInt32(state.ExecuteScalar(), CultureInfo.InvariantCulture);
            }
            var subscriptions = new List<PodcastSubscriptionSettings>();
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT payload_json FROM podcast_subscriptions WHERE is_in_library = 1 ORDER BY ordinal;";
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var item = JsonSerializer.Deserialize<PodcastSubscriptionSettings>(
                        reader.GetString(0), PayloadJsonOptions);
                    if (item is not null) subscriptions.Add(item);
                }
            }
            var refreshAttempts = ReadRefreshAttempts(connection);
            var refreshable = subscriptions
                .Where(subscription =>
                    subscription.IsInLibrary
                    && IsRefreshable(subscription.SourceKind)
                    && subscription.SourceKind != PodcastSourceKind.FacebookPage
                    && subscription.RefreshIntervalMinutes > 0)
                .Select(subscription => new
                {
                    Subscription = subscription,
                    LastActivityUtcTicks = Math.Max(
                        subscription.LastRefreshUtcTicks,
                        refreshAttempts.GetValueOrDefault(subscription.Id))
                })
                .ToArray();
            var due = refreshable
                .Where(item =>
                    item.LastActivityUtcTicks <= 0
                    || item.LastActivityUtcTicks > now.Ticks
                    || now.Ticks - item.LastActivityUtcTicks
                        >= TimeSpan.FromMinutes(
                            item.Subscription.RefreshIntervalMinutes).Ticks)
                .OrderBy(item => item.LastActivityUtcTicks)
                .ToArray();
            var targetCount = Math.Max(1, batchSize);
            if (schedulingCadence > TimeSpan.Zero && refreshable.Length > 0)
            {
                var desired = refreshable.Sum(item =>
                    (decimal)schedulingCadence.TotalMinutes / item.Subscription.RefreshIntervalMinutes);
                targetCount = Math.Clamp((int)Math.Ceiling(desired), 1, targetCount);
            }
            targetCount = Math.Min(targetCount, due.Length);
            // Pierwsze nadrobienie ma przejść przez każde nigdy nieodświeżone
            // źródło, zamiast ponownie wybierać szybki kanał, gdy na końcu
            // zaległości została tylko mała reszta wolniejszych kanałów.
            var selection = due.Any(item => item.LastActivityUtcTicks <= 0)
                ? due.Where(item => item.LastActivityUtcTicks <= 0).Take(targetCount)
                : due.Take(targetCount);
            var targets = selection
                .Select(item => ToRefreshTarget(item.Subscription))
                .ToArray();
            return new PodcastAutomaticRefreshPlan(
                targets,
                due.Length,
                targets.Length);
        }
    }

    public bool TryMarkRefreshAttempt(
        string subscriptionId,
        DateTime utcNow,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(subscriptionId))
            throw new ArgumentException("Nie wskazano źródła do odświeżenia.", nameof(subscriptionId));
        if (cancellationToken.IsCancellationRequested) return false;
        var now = utcNow.Kind == DateTimeKind.Utc
            ? utcNow
            : utcNow.ToUniversalTime();
        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            // Admission jest zamkniętą transakcją jednego znacznika. Sprawdzamy
            // token dopiero po realnym oczekiwaniu na SQLite i jeszcze raz
            // przed commitem; nie cofamy ani nie nadpisujemy prób innego procesu.
            if (cancellationToken.IsCancellationRequested) return false;
            using var transaction = connection.BeginTransaction();
            using (var probe = connection.CreateCommand())
            {
                probe.Transaction = transaction;
                probe.CommandText = "SELECT 1 FROM podcast_subscriptions WHERE id = $id;";
                probe.Parameters.AddWithValue("$id", subscriptionId);
                if (probe.ExecuteScalar() is null)
                    throw new KeyNotFoundException("Nie znaleziono wybranego źródła.");
            }
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO podcast_refresh_attempts(subscription_id, last_attempt_utc_ticks)
                VALUES($id, $ticks)
                ON CONFLICT(subscription_id) DO UPDATE SET
                    last_attempt_utc_ticks = excluded.last_attempt_utc_ticks;
                """;
            command.Parameters.AddWithValue("$id", subscriptionId);
            command.Parameters.AddWithValue("$ticks", now.Ticks);
            command.ExecuteNonQuery();
            if (cancellationToken.IsCancellationRequested) return false;
            transaction.Commit();
            return true;
        }
    }

    public void MarkRefreshAttempt(string subscriptionId, DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(subscriptionId))
            throw new ArgumentException("Nie wskazano źródła do odświeżenia.", nameof(subscriptionId));
        var now = utcNow.Kind == DateTimeKind.Utc
            ? utcNow
            : utcNow.ToUniversalTime();
        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            using (var probe = connection.CreateCommand())
            {
                probe.CommandText = "SELECT 1 FROM podcast_subscriptions WHERE id = $id;";
                probe.Parameters.AddWithValue("$id", subscriptionId);
                if (probe.ExecuteScalar() is null)
                    throw new KeyNotFoundException("Nie znaleziono wybranego źródła.");
            }
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO podcast_refresh_attempts(subscription_id, last_attempt_utc_ticks)
                VALUES($id, $ticks)
                ON CONFLICT(subscription_id) DO UPDATE SET
                    last_attempt_utc_ticks = excluded.last_attempt_utc_ticks;
                """;
            command.Parameters.AddWithValue("$id", subscriptionId);
            command.Parameters.AddWithValue("$ticks", now.Ticks);
            command.ExecuteNonQuery();
        }
    }

    private static PodcastGlobalSettingsSnapshot ToGlobalSettings(
        PodcastSettings settings) => new(
            settings.DownloadsFolder,
            settings.RssRefreshIntervalMinutes,
            settings.YouTubeRefreshIntervalMinutes,
            settings.AutomaticRefreshBatchSize);

    public int GetInboxCount()
    {
        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT COUNT(*)
                FROM podcast_episodes AS episode
                JOIN podcast_subscriptions AS subscription
                    ON subscription.id = episode.subscription_id
                WHERE episode.is_new = 1
                  AND episode.is_played = 0
                  AND subscription.is_in_library = 1
                  AND (
                      (SELECT inbox_selection_customized FROM podcast_state
                       WHERE singleton = 1) = 0
                      OR episode.subscription_id IN (
                          SELECT id FROM podcast_subscriptions
                          WHERE is_in_library = 1
                            AND COALESCE(CAST(json_extract(payload_json,
                                '$.RefreshIntervalMinutes') AS INTEGER), 60) > 0
                      )
                  );
                """;
            return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        }
    }

    /// <summary>Jedna transakcja zmienia wyłącznie odstępy wybranych źródeł.</summary>
    public int SetInboxSources(
        IReadOnlyCollection<string> selectedIds,
        IReadOnlyCollection<string> presentedIds)
    {
        ArgumentNullException.ThrowIfNull(selectedIds);
        ArgumentNullException.ThrowIfNull(presentedIds);
        var selected = selectedIds.ToHashSet(StringComparer.Ordinal);
        var presented = presentedIds.ToHashSet(StringComparer.Ordinal);
        if (!selected.IsSubsetOf(presented))
            throw new ArgumentException("Wybrane źródło nie było na otwartej liście.");
        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            var sources = new List<PodcastSubscriptionSettings>();
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT payload_json FROM podcast_subscriptions WHERE is_in_library = 1;";
                using var reader = command.ExecuteReader();
                while (reader.Read())
                {
                    var source = JsonSerializer.Deserialize<PodcastSubscriptionSettings>(
                        reader.GetString(0), PayloadJsonOptions);
                    if (source is not null && IsRefreshable(source.SourceKind))
                        sources.Add(source);
                }
            }
            if (presented.Except(sources.Select(source => source.Id), StringComparer.Ordinal).Any())
                throw new KeyNotFoundException("Niektórych wybranych źródeł nie ma już w Bibliotece. Otwórz wybór ponownie.");

            int rssInterval;
            int youTubeInterval;
            using (var state = connection.CreateCommand())
            {
                state.CommandText = "SELECT rss_refresh_interval_minutes, youtube_refresh_interval_minutes FROM podcast_state WHERE singleton = 1;";
                using var reader = state.ExecuteReader();
                if (!reader.Read()) throw new InvalidOperationException("Brak ustawień podcastów.");
                rssInterval = reader.GetInt32(0);
                youTubeInterval = reader.GetInt32(1);
            }
            static int SupportedInterval(int value) => value is
                15 or 30 or 60 or 180 or 360 or 720 or 1440 ? value : 60;
            using var transaction = connection.BeginTransaction();
            Execute(connection, transaction,
                "UPDATE podcast_state SET inbox_selection_customized = 1 WHERE singleton = 1;");
            foreach (var source in sources.Where(source => presented.Contains(source.Id)))
            {
                var interval = selected.Contains(source.Id)
                    ? source.RefreshIntervalMinutes > 0
                        ? source.RefreshIntervalMinutes
                        : source.PreviousInboxRefreshIntervalMinutes > 0
                            ? source.PreviousInboxRefreshIntervalMinutes
                            : source.SourceKind is PodcastSourceKind.Rss or PodcastSourceKind.SoundCloudPodcast
                                ? SupportedInterval(rssInterval)
                                : SupportedInterval(youTubeInterval)
                    : 0;
                if (source.RefreshIntervalMinutes == interval) continue;
                if (interval == 0 && source.RefreshIntervalMinutes > 0)
                    source.PreviousInboxRefreshIntervalMinutes = source.RefreshIntervalMinutes;
                source.RefreshIntervalMinutes = interval;
                Execute(connection, transaction,
                    "UPDATE podcast_subscriptions SET payload_json = $payload, content_hash = $hash WHERE id = $id;",
                    ("$payload", JsonSerializer.Serialize(source, PayloadJsonOptions)),
                    ("$hash", Fingerprint(source)),
                    ("$id", source.Id));
            }
            transaction.Commit();
            return selected.Count;
        }
    }

    public PodcastFavoriteToggleResult ToggleFavorites(
        IReadOnlyCollection<string> subscriptionIds,
        IReadOnlyCollection<string> episodeIds)
    {
        ArgumentNullException.ThrowIfNull(subscriptionIds);
        ArgumentNullException.ThrowIfNull(episodeIds);
        var requestedSubscriptions = subscriptionIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var requestedEpisodes = episodeIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (requestedSubscriptions.Length + requestedEpisodes.Length == 0)
            throw new ArgumentException("Nie wybrano podcastu ani odcinka.");

        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            using var transaction = connection.BeginTransaction();
            var subscriptions = new List<PodcastSubscriptionSettings>();
            foreach (var id in requestedSubscriptions)
            {
                using var read = connection.CreateCommand();
                read.Transaction = transaction;
                read.CommandText = "SELECT payload_json FROM podcast_subscriptions WHERE id = $id AND is_in_library = 1;";
                read.Parameters.AddWithValue("$id", id);
                var payload = read.ExecuteScalar() as string;
                var item = string.IsNullOrWhiteSpace(payload)
                    ? null
                    : JsonSerializer.Deserialize<PodcastSubscriptionSettings>(
                        payload,
                        PayloadJsonOptions);
                if (item is null)
                    throw new KeyNotFoundException(
                        "Niektórych wybranych podcastów nie ma już w Bibliotece.");
                subscriptions.Add(item);
            }

            var episodes = new List<PodcastEpisodeSettings>();
            foreach (var id in requestedEpisodes)
            {
                using var read = connection.CreateCommand();
                read.Transaction = transaction;
                read.CommandText = "SELECT payload_json FROM podcast_episodes WHERE id = $id;";
                read.Parameters.AddWithValue("$id", id);
                var payload = read.ExecuteScalar() as string;
                var item = string.IsNullOrWhiteSpace(payload)
                    ? null
                    : JsonSerializer.Deserialize<PodcastEpisodeSettings>(
                        payload,
                        PayloadJsonOptions);
                if (item is null)
                    throw new KeyNotFoundException(
                        "Niektórych wybranych odcinków nie ma już w Bibliotece.");
                episodes.Add(item);
            }

            var favorite = !subscriptions.All(item => item.IsFavorite)
                || !episodes.All(item => item.IsFavorite);
            var beforeSubscriptions = subscriptions.ToDictionary(
                item => item.Id, item => item.IsFavorite, StringComparer.Ordinal);
            var beforeEpisodes = episodes.ToDictionary(
                item => item.Id, item => item.IsFavorite, StringComparer.Ordinal);
            var changed = 0;
            foreach (var item in subscriptions)
            {
                if (item.IsFavorite == favorite) continue;
                item.IsFavorite = favorite;
                Execute(
                    connection,
                    transaction,
                    """
                    UPDATE podcast_subscriptions
                    SET content_hash = $hash, payload_json = $payload
                    WHERE id = $id;
                    """,
                    ("$hash", Fingerprint(item)),
                    ("$payload", JsonSerializer.Serialize(item, PayloadJsonOptions)),
                    ("$id", item.Id));
                changed++;
            }
            foreach (var item in episodes)
            {
                if (item.IsFavorite == favorite) continue;
                item.IsFavorite = favorite;
                Execute(
                    connection,
                    transaction,
                    """
                    UPDATE podcast_episodes
                    SET is_favorite = $favorite,
                        content_hash = $hash,
                        payload_json = $payload
                    WHERE id = $id;
                    """,
                    ("$favorite", favorite),
                    ("$hash", Fingerprint(item)),
                    ("$payload", JsonSerializer.Serialize(item, PayloadJsonOptions)),
                    ("$id", item.Id));
                changed++;
            }
            if (changed > 0)
            {
                Execute(
                    connection,
                    transaction,
                    """
                    INSERT INTO metadata(key, value) VALUES('last_saved_utc', $value)
                    ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                    """,
                    ("$value", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)));
            }
            transaction.Commit();
            var token = changed > 0 ? Guid.NewGuid().ToString("N") : null;
            _favoriteUndo = token is null ? null : new FavoriteUndo(
                token,
                subscriptions.Select(item => new FavoriteUndoItem(
                    item.Id, beforeSubscriptions[item.Id], Fingerprint(item))).ToArray(),
                episodes.Select(item => new FavoriteUndoItem(
                    item.Id, beforeEpisodes[item.Id], Fingerprint(item))).ToArray());
            return new PodcastFavoriteToggleResult(
                favorite,
                subscriptions.Count + episodes.Count,
                changed,
                token);
        }
    }

    public int UndoFavoriteToggle(string token)
    {
        lock (_gate)
        {
            var snapshot = _favoriteUndo;
            if (snapshot is null || !string.Equals(snapshot.Token, token, StringComparison.Ordinal))
                throw new InvalidOperationException("Nie ma zmiany Ulubionych do cofnięcia.");
            // One attempt only. An external edit to any selected row prevents a stale restore.
            _favoriteUndo = null;
            using var connection = OpenConnection();
            EnsureSchema(connection);
            using var transaction = connection.BeginTransaction();
            var subscriptions = new List<(PodcastSubscriptionSettings Item, bool Previous)>();
            foreach (var entry in snapshot.Subscriptions)
            {
                using var read = connection.CreateCommand();
                read.Transaction = transaction;
                read.CommandText = "SELECT payload_json FROM podcast_subscriptions WHERE id = $id;";
                read.Parameters.AddWithValue("$id", entry.Id);
                var payload = read.ExecuteScalar() as string;
                var item = string.IsNullOrWhiteSpace(payload)
                    ? null : JsonSerializer.Deserialize<PodcastSubscriptionSettings>(
                        payload, PayloadJsonOptions);
                if (item is null || Fingerprint(item) != entry.ExpectedHash)
                    throw new InvalidOperationException(
                        "Ulubione zmieniły się później. Nie można bezpiecznie cofnąć.");
                subscriptions.Add((item, entry.PreviousFavorite));
            }
            var episodes = new List<(PodcastEpisodeSettings Item, bool Previous)>();
            foreach (var entry in snapshot.Episodes)
            {
                using var read = connection.CreateCommand();
                read.Transaction = transaction;
                read.CommandText = "SELECT payload_json FROM podcast_episodes WHERE id = $id;";
                read.Parameters.AddWithValue("$id", entry.Id);
                var payload = read.ExecuteScalar() as string;
                var item = string.IsNullOrWhiteSpace(payload)
                    ? null : JsonSerializer.Deserialize<PodcastEpisodeSettings>(
                        payload, PayloadJsonOptions);
                if (item is null || Fingerprint(item) != entry.ExpectedHash)
                    throw new InvalidOperationException(
                        "Ulubione zmieniły się później. Nie można bezpiecznie cofnąć.");
                episodes.Add((item, entry.PreviousFavorite));
            }
            var changed = 0;
            foreach (var (item, previous) in subscriptions)
            {
                if (item.IsFavorite == previous) continue;
                item.IsFavorite = previous;
                Execute(connection, transaction,
                    "UPDATE podcast_subscriptions SET content_hash = $hash, payload_json = $payload WHERE id = $id;",
                    ("$hash", Fingerprint(item)),
                    ("$payload", JsonSerializer.Serialize(item, PayloadJsonOptions)),
                    ("$id", item.Id));
                changed++;
            }
            foreach (var (item, previous) in episodes)
            {
                if (item.IsFavorite == previous) continue;
                item.IsFavorite = previous;
                Execute(connection, transaction,
                    "UPDATE podcast_episodes SET is_favorite = $favorite, content_hash = $hash, payload_json = $payload WHERE id = $id;",
                    ("$favorite", previous),
                    ("$hash", Fingerprint(item)),
                    ("$payload", JsonSerializer.Serialize(item, PayloadJsonOptions)),
                    ("$id", item.Id));
                changed++;
            }
            if (changed > 0)
                Execute(connection, transaction,
                    "INSERT INTO metadata(key, value) VALUES('last_saved_utc', $value) ON CONFLICT(key) DO UPDATE SET value = excluded.value;",
                    ("$value", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)));
            transaction.Commit();
            // The order tables live in library.db and were not modified by either
            // favorite toggle. Restoring membership reuses the original order rows.
            return changed;
        }
    }

    public PodcastPlaybackOptionsSnapshot GetPlaybackOptions(
        PodcastPlaybackOptionsTarget target,
        string itemId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        lock (_gate)
        {
            var settings = new PodcastSettings();
            LoadInto(settings);
            return BuildPlaybackOptions(settings, target, itemId);
        }
    }

    public PodcastPlaybackOptionsSnapshot SetPlaybackOptions(
        PodcastPlaybackOptionsTarget target,
        string itemId,
        PodcastPlaybackOptionsChange change)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(itemId);
        ArgumentNullException.ThrowIfNull(change);
        ValidatePlaybackOptions(target, change);

        lock (_gate)
        {
            var settings = new PodcastSettings();
            LoadInto(settings);
            switch (target)
            {
                case PodcastPlaybackOptionsTarget.Podcast:
                {
                    var subscription = settings.Subscriptions.FirstOrDefault(candidate =>
                        candidate.IsInLibrary
                        && string.Equals(candidate.Id, itemId, StringComparison.Ordinal))
                        ?? throw new KeyNotFoundException(
                            "Tego podcastu nie ma już w Bibliotece.");
                    subscription.ResumePositionMode = change.ResumePositionMode;
                    subscription.PlaybackRateOverride = change.PlaybackRateOverride;
                    subscription.LoudnessNormalizationOverride =
                        change.LoudnessNormalizationOverride;
                    subscription.SmoothTrackTransitionsOverride =
                        change.SmoothTrackTransitionsOverride;
                    subscription.InterTrackSilenceMillisecondsOverride =
                        change.InterTrackSilenceMillisecondsOverride;
                    subscription.TempoAlgorithmOverride = change.TempoAlgorithmOverride;
                    subscription.RefreshIntervalMinutes = change.RefreshIntervalMinutes!.Value;
                    subscription.DownloadsFolder = NormalizeOptionalFolder(change.DownloadsFolder);
                    break;
                }
                case PodcastPlaybackOptionsTarget.Episode:
                {
                    var episode = settings.Episodes.FirstOrDefault(candidate =>
                        string.Equals(candidate.Id, itemId, StringComparison.Ordinal))
                        ?? throw new KeyNotFoundException(
                            "Tego odcinka nie ma już w Bibliotece.");
                    episode.ResumePositionMode = change.ResumePositionMode;
                    episode.PlaybackRateOverride = change.PlaybackRateOverride;
                    episode.LoudnessNormalizationOverride =
                        change.LoudnessNormalizationOverride;
                    episode.SmoothTrackTransitionsOverride =
                        change.SmoothTrackTransitionsOverride;
                    episode.InterTrackSilenceMillisecondsOverride =
                        change.InterTrackSilenceMillisecondsOverride;
                    episode.TempoAlgorithmOverride = change.TempoAlgorithmOverride;
                    break;
                }
                default:
                    throw new ArgumentOutOfRangeException(nameof(target));
            }
            Save(settings);
            return BuildPlaybackOptions(settings, target, itemId);
        }
    }

    private static PodcastPlaybackOptionsSnapshot BuildPlaybackOptions(
        PodcastSettings settings,
        PodcastPlaybackOptionsTarget target,
        string itemId)
    {
        PodcastEpisodeSettings? episode = null;
        PodcastSubscriptionSettings? subscription;
        if (target == PodcastPlaybackOptionsTarget.Podcast)
        {
            subscription = settings.Subscriptions.FirstOrDefault(candidate =>
                candidate.IsInLibrary
                && string.Equals(candidate.Id, itemId, StringComparison.Ordinal));
        }
        else if (target == PodcastPlaybackOptionsTarget.Episode)
        {
            episode = settings.Episodes.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, itemId, StringComparison.Ordinal));
            subscription = episode is null
                ? null
                : settings.Subscriptions.FirstOrDefault(candidate =>
                    string.Equals(candidate.Id, episode.SubscriptionId, StringComparison.Ordinal));
        }
        else
        {
            throw new ArgumentOutOfRangeException(nameof(target));
        }

        if (subscription is null || target == PodcastPlaybackOptionsTarget.Episode && episode is null)
        {
            throw new KeyNotFoundException(target == PodcastPlaybackOptionsTarget.Podcast
                ? "Tego podcastu nie ma już w Bibliotece."
                : "Tego odcinka nie ma już w Bibliotece.");
        }

        var itemResume = episode?.ResumePositionMode ?? subscription.ResumePositionMode;
        var itemRate = episode is null
            ? subscription.PlaybackRateOverride
            : episode.PlaybackRateOverride;
        var itemLoudness = episode is null
            ? subscription.LoudnessNormalizationOverride
            : episode.LoudnessNormalizationOverride;
        var itemTransitions = episode is null
            ? subscription.SmoothTrackTransitionsOverride
            : episode.SmoothTrackTransitionsOverride;
        var itemSilence = episode is null
            ? subscription.InterTrackSilenceMillisecondsOverride
            : episode.InterTrackSilenceMillisecondsOverride;
        var itemTempo = episode is null
            ? subscription.TempoAlgorithmOverride
            : episode.TempoAlgorithmOverride;

        var resolvedResume = episode?.ResumePositionMode ?? ResumePositionMode.Inherit;
        if (resolvedResume == ResumePositionMode.Inherit)
            resolvedResume = subscription.ResumePositionMode;

        return new PodcastPlaybackOptionsSnapshot(
            target,
            itemId,
            episode?.Title ?? subscription.Title,
            itemResume,
            itemRate,
            itemLoudness,
            itemTransitions,
            itemSilence,
            itemTempo,
            target == PodcastPlaybackOptionsTarget.Podcast
                ? subscription.RefreshIntervalMinutes
                : null,
            target == PodcastPlaybackOptionsTarget.Podcast
                ? subscription.DownloadsFolder
                : null,
            PodcastPlaybackSettingsResolver.ShouldRememberPosition(
                episode, subscription),
            resolvedResume,
            episode?.PlaybackRateOverride ?? subscription.PlaybackRateOverride,
            episode?.LoudnessNormalizationOverride
                ?? subscription.LoudnessNormalizationOverride,
            episode?.SmoothTrackTransitionsOverride
                ?? subscription.SmoothTrackTransitionsOverride,
            episode?.InterTrackSilenceMillisecondsOverride
                ?? subscription.InterTrackSilenceMillisecondsOverride,
            episode?.TempoAlgorithmOverride ?? subscription.TempoAlgorithmOverride,
            TimeSpan.FromTicks(Math.Max(0, episode?.ResumePositionTicks ?? 0)));
    }

    private static void ValidatePlaybackOptions(
        PodcastPlaybackOptionsTarget target,
        PodcastPlaybackOptionsChange change)
    {
        if (!Enum.IsDefined(change.ResumePositionMode))
            throw new ArgumentException("Nieznany sposób wznawiania odtwarzania.");
        if (change.PlaybackRateOverride is double rate
            && !new[] { 0.50d, 0.75d, 1.00d, 1.25d, 1.50d, 1.75d, 2.00d }
                .Any(candidate => Math.Abs(candidate - rate) < 0.001d))
        {
            throw new ArgumentException("Nieobsługiwana prędkość odtwarzania.");
        }
        if (change.InterTrackSilenceMillisecondsOverride is int silence
            && !PlaybackAudioSettingsRules.IsSupportedSilence(silence))
        {
            throw new ArgumentException("Nieobsługiwana długość ciszy po odcinku.");
        }
        if (change.TempoAlgorithmOverride is PlaybackTempoAlgorithm algorithm
            && !Enum.IsDefined(algorithm))
        {
            throw new ArgumentException("Nieznany sposób przeliczania tempa.");
        }
        if (target == PodcastPlaybackOptionsTarget.Podcast)
        {
            int[] allowedIntervals = [0, 15, 30, 60, 180, 360, 720, 1440];
            if (change.RefreshIntervalMinutes is not int interval
                || !allowedIntervals.Contains(interval))
            {
                throw new ArgumentException("Nieobsługiwany odstęp odświeżania podcastu.");
            }
        }
        else if (change.RefreshIntervalMinutes is not null
                 || change.DownloadsFolder is not null)
        {
            throw new ArgumentException(
                "Odstęp odświeżania i folder pobrań dotyczą całego podcastu, nie odcinka.");
        }
    }

    private static string? NormalizeOptionalFolder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return null;
        var trimmed = folder.Trim();
        if (!System.IO.Path.IsPathFullyQualified(trimmed) || trimmed.Any(char.IsControl))
            throw new ArgumentException("Folder pobierania musi być pełną ścieżką.");
        return System.IO.Path.GetFullPath(trimmed);
    }

    public IReadOnlyList<PodcastOpmlEntry> GetOpmlEntries()
    {
        lock (_gate)
        {
            var settings = new PodcastSettings();
            LoadInto(settings);
            var result = new List<PodcastOpmlEntry>();
            foreach (var subscription in settings.Subscriptions.Where(item =>
                         item.IsInLibrary
                         && item.SourceKind is PodcastSourceKind.Rss
                             or PodcastSourceKind.SoundCloudPodcast))
            {
                if (!TryPublicHttpUri(subscription.FeedUrl, out var feed)) continue;
                var homepage = TryPublicHttpUri(subscription.HomepageUrl, out var page)
                    ? page
                    : null;
                result.Add(new PodcastOpmlEntry(subscription.Title, feed, homepage));
            }
            return result;
        }
    }

    public IReadOnlyList<YouTubeCollectionExportEntry> GetYouTubeCollectionsForExport()
    {
        lock (_gate)
        {
            var settings = new PodcastSettings();
            LoadInto(settings);
            var result = new List<YouTubeCollectionExportEntry>();
            foreach (var subscription in settings.Subscriptions.Where(item =>
                         item.IsInLibrary
                         && item.SourceKind is PodcastSourceKind.YouTubeChannel
                             or PodcastSourceKind.YouTubePlaylist))
            {
                if (!YouTubeSubscriptionsExporter.TryParseSubscriptionId(
                        subscription.Id,
                        out var sourceIdentifier,
                        out var isChannel))
                {
                    continue;
                }
                result.Add(new YouTubeCollectionExportEntry(
                    subscription.Title,
                    sourceIdentifier,
                    isChannel,
                    subscription.HomepageUrl));
            }
            return result;
        }
    }

    public IReadOnlyList<PodcastDownloadTarget> GetDownloadTargets(
        IReadOnlyCollection<string> episodeIds)
    {
        ArgumentNullException.ThrowIfNull(episodeIds);
        var requestedIds = episodeIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (requestedIds.Length == 0) return [];

        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            using var globalFolder = connection.CreateCommand();
            globalFolder.CommandText =
                "SELECT downloads_folder FROM podcast_state WHERE singleton = 1;";
            var downloadsFolder = globalFolder.ExecuteScalar() as string;

            // Reuse an indexed lookup for requested IDs instead of materializing
            // the entire archive before downloading one item.
            using var lookup = connection.CreateCommand();
            lookup.CommandText = """
                SELECT episode.payload_json, subscription.payload_json
                FROM podcast_episodes AS episode
                LEFT JOIN podcast_subscriptions AS subscription
                    ON subscription.id = episode.subscription_id
                WHERE episode.id = $id;
                """;
            var idParameter = lookup.Parameters.Add("$id", SqliteType.Text);
            var result = new List<PodcastDownloadTarget>(requestedIds.Length);
            foreach (var episodeId in requestedIds)
            {
                idParameter.Value = episodeId;
                using var reader = lookup.ExecuteReader();
                if (!reader.Read()) continue;
                var episode = JsonSerializer.Deserialize<PodcastEpisodeSettings>(
                    reader.GetString(0), PayloadJsonOptions);
                if (episode is null) continue;
                var subscription = reader.IsDBNull(1)
                    ? null
                    : JsonSerializer.Deserialize<PodcastSubscriptionSettings>(
                        reader.GetString(1), PayloadJsonOptions);
                result.Add(new PodcastDownloadTarget(
                    episode.Id,
                    episode.Title,
                    episode.MediaUrl,
                    episode.MediaType,
                    episode.DownloadPath,
                    PodcastPlaybackSettingsResolver.ConfiguredDownloadFolder(
                        downloadsFolder,
                        subscription),
                    subscription?.Title));
            }
            return result;
        }
    }

    public PodcastChapterTarget? GetChapterTarget(string episodeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(episodeId);
        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            using var command = connection.CreateCommand();
            command.CommandText =
                "SELECT payload_json FROM podcast_episodes WHERE id = $id;";
            command.Parameters.AddWithValue("$id", episodeId);
            var payload = command.ExecuteScalar() as string;
            if (string.IsNullOrWhiteSpace(payload)) return null;
            var episode = JsonSerializer.Deserialize<PodcastEpisodeSettings>(
                payload,
                PayloadJsonOptions)
                ?? throw new InvalidDataException(
                    "Nie można odczytać zapisanego stanu odcinka.");
            return new PodcastChapterTarget(
                episode.Id,
                episode.Title,
                episode.Description,
                episode.ProviderChaptersUrl,
                episode.ProviderChaptersLoadedUrl,
                episode.PageUrl);
        }
    }

    public bool MarkProviderChaptersLoaded(
        string episodeId,
        string providerChaptersUrl)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(episodeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(providerChaptersUrl);
        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            using var transaction = connection.BeginTransaction();
            PodcastEpisodeSettings episode;
            using (var read = connection.CreateCommand())
            {
                read.Transaction = transaction;
                read.CommandText =
                    "SELECT payload_json FROM podcast_episodes WHERE id = $id;";
                read.Parameters.AddWithValue("$id", episodeId);
                var payload = read.ExecuteScalar() as string;
                if (string.IsNullOrWhiteSpace(payload)) return false;
                episode = JsonSerializer.Deserialize<PodcastEpisodeSettings>(
                    payload,
                    PayloadJsonOptions)
                    ?? throw new InvalidDataException(
                        "Nie można odczytać zapisanego stanu odcinka.");
            }

            // Wynik pobrania wolno przypisać wyłącznie do dokładnie tego URL,
            // który nadal jest aktualny w rekordzie odcinka. Odświeżenie RSS
            // może w międzyczasie podać nowszy plik rozdziałów.
            if (!string.Equals(
                    episode.ProviderChaptersUrl,
                    providerChaptersUrl,
                    StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            if (string.Equals(
                    episode.ProviderChaptersLoadedUrl,
                    providerChaptersUrl,
                    StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            episode.ProviderChaptersLoadedUrl = episode.ProviderChaptersUrl;
            Execute(
                connection,
                transaction,
                """
                UPDATE podcast_episodes SET
                    content_hash = $hash,
                    payload_json = $payload
                WHERE id = $id;
                """,
                ("$hash", Fingerprint(episode)),
                ("$payload", JsonSerializer.Serialize(episode, PayloadJsonOptions)),
                ("$id", episode.Id));
            Execute(
                connection,
                transaction,
                """
                INSERT INTO metadata(key, value) VALUES('last_saved_utc', $value)
                ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                """,
                ("$value", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)));
            transaction.Commit();
            return true;
        }
    }

    public int RewriteDownloadPath(string oldPath, string newPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(oldPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(newPath);
        var original = System.IO.Path.GetFullPath(oldPath);
        var replacement = System.IO.Path.GetFullPath(newPath);
        if (!File.Exists(replacement))
            throw new FileNotFoundException("Pobrany plik odcinka nie istnieje.", replacement);

        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            using var transaction = connection.BeginTransaction();
            var episodes = new List<PodcastEpisodeSettings>();
            using (var read = connection.CreateCommand())
            {
                read.Transaction = transaction;
                read.CommandText = "SELECT payload_json FROM podcast_episodes WHERE download_path = $path COLLATE NOCASE;";
                read.Parameters.AddWithValue("$path", original);
                using var reader = read.ExecuteReader();
                while (reader.Read())
                {
                    var episode = JsonSerializer.Deserialize<PodcastEpisodeSettings>(
                        reader.GetString(0), PayloadJsonOptions);
                    if (episode is not null) episodes.Add(episode);
                }
            }
            foreach (var episode in episodes)
            {
                episode.DownloadPath = replacement;
                Execute(connection, transaction,
                    "UPDATE podcast_episodes SET download_path = $path, content_hash = $hash, payload_json = $payload WHERE id = $id;",
                    ("$path", replacement),
                    ("$hash", Fingerprint(episode)),
                    ("$payload", JsonSerializer.Serialize(episode, PayloadJsonOptions)),
                    ("$id", episode.Id));
            }
            transaction.Commit();
            return episodes.Count;
        }
    }

    public PodcastDownloadPathResult SaveDownloadPath(
        string episodeId,
        string downloadPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(episodeId);
        ArgumentException.ThrowIfNullOrWhiteSpace(downloadPath);
        var fullPath = System.IO.Path.GetFullPath(downloadPath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("Pobrany plik odcinka nie istnieje.", fullPath);

        lock (_gate)
        {
            using var connection = OpenConnection();
            EnsureSchema(connection);
            using var transaction = connection.BeginTransaction();

            PodcastEpisodeSettings episode;
            using (var read = connection.CreateCommand())
            {
                read.Transaction = transaction;
                read.CommandText = "SELECT payload_json FROM podcast_episodes WHERE id = $id;";
                read.Parameters.AddWithValue("$id", episodeId);
                var payload = read.ExecuteScalar() as string;
                if (string.IsNullOrWhiteSpace(payload))
                    throw new KeyNotFoundException(
                        "Odcinka nie ma już w bibliotece Podcastów i YouTube.");
                episode = JsonSerializer.Deserialize<PodcastEpisodeSettings>(
                    payload,
                    PayloadJsonOptions)
                    ?? throw new InvalidDataException(
                        "Nie można odczytać zapisanego stanu odcinka.");
            }

            var changed = !string.Equals(
                episode.DownloadPath,
                fullPath,
                StringComparison.OrdinalIgnoreCase);
            if (changed)
            {
                episode.DownloadPath = fullPath;
                Execute(
                    connection,
                    transaction,
                    """
                    UPDATE podcast_episodes SET
                        download_path = $download,
                        content_hash = $hash,
                        payload_json = $payload
                    WHERE id = $id;
                    """,
                    ("$download", fullPath),
                    ("$hash", Fingerprint(episode)),
                    ("$payload", JsonSerializer.Serialize(episode, PayloadJsonOptions)),
                    ("$id", episode.Id));
                Execute(
                    connection,
                    transaction,
                    """
                    INSERT INTO metadata(key, value) VALUES('last_saved_utc', $value)
                    ON CONFLICT(key) DO UPDATE SET value = excluded.value;
                    """,
                    ("$value", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)));
            }
            transaction.Commit();
            return new PodcastDownloadPathResult(episode.Id, fullPath, changed);
        }
    }

    public PodcastSourceAddResult AddSource(
        PodcastFeedDocument feed,
        string? titleOverride,
        PodcastSourceKind sourceKind,
        DateTime addedUtc,
        BookmarkSettings? bookmarks = null,
        bool preserveExistingTitle = false,
        bool preserveExistingMetadata = false)
    {
        ArgumentNullException.ThrowIfNull(feed);
        if (sourceKind is not (PodcastSourceKind.Rss
            or PodcastSourceKind.SoundCloudPodcast
            or PodcastSourceKind.YouTubeChannel
            or PodcastSourceKind.YouTubePlaylist
            or PodcastSourceKind.FacebookPage))
        {
            throw new ArgumentOutOfRangeException(
                nameof(sourceKind),
                "Ten rodzaj źródła nie jest kanałem podcastu ani kolekcją YouTube.");
        }

        lock (_gate)
        {
            var settings = new PodcastSettings();
            LoadInto(settings);
            var update = PodcastLibraryUpdater.Apply(
                settings,
                feed,
                titleOverride,
                addedUtc,
                bookmarks,
                sourceKind,
                preserveExistingTitle,
                preserveExistingMetadata,
                addToLibrary: true);
            if (update.AddedSubscription)
            {
                update.Subscription.RefreshIntervalMinutes = settings.InboxSelectionCustomized
                    ? 0 : sourceKind switch
                {
                    PodcastSourceKind.Rss or PodcastSourceKind.SoundCloudPodcast =>
                        settings.RssRefreshIntervalMinutes,
                    PodcastSourceKind.YouTubeChannel or PodcastSourceKind.YouTubePlaylist =>
                        settings.YouTubeRefreshIntervalMinutes,
                    PodcastSourceKind.FacebookPage => 0,
                    _ => 0
                };
            }
            Save(settings);
            return new PodcastSourceAddResult(
                update.Subscription.Id,
                update.Subscription.Title,
                update.Subscription.SourceKind,
                update.AddedSubscription,
                update.RestoredSubscription,
                update.AddedEpisodes,
                update.UpdatedEpisodes,
                feed.Episodes.Count);
        }
    }

    public PodcastInternetMediaAddResult AddInternetMedia(
        PodcastInternetMediaSource media,
        string? titleOverride)
    {
        ArgumentNullException.ThrowIfNull(media);
        if (!Uri.TryCreate(media.PageUrl.Trim(), UriKind.Absolute, out var page)
            || page.Scheme is not ("http" or "https")
            || !string.IsNullOrEmpty(page.UserInfo))
        {
            throw new ArgumentException(
                "Adres medium musi używać protokołu HTTP albo HTTPS bez danych logowania.",
                nameof(media));
        }

        lock (_gate)
        {
            var settings = new PodcastSettings();
            LoadInto(settings);
            var collection = settings.Subscriptions.FirstOrDefault(subscription =>
                string.Equals(
                    subscription.Id,
                    PublicInternetMediaCollections.SavedId,
                    StringComparison.Ordinal));
            if (collection is null)
            {
                collection = new PodcastSubscriptionSettings
                {
                    Id = PublicInternetMediaCollections.SavedId,
                    Title = PublicInternetMediaCollections.SavedTitle,
                    Description = "Publiczne materiały internetowe zapisane w Bibliotece.",
                    FeedUrl = "https://amc.invalid/public-internet-media",
                    SourceKind = PodcastSourceKind.PublicInternetMedia,
                    RefreshIntervalMinutes = 0,
                    IsInLibrary = true
                };
                settings.Subscriptions.Add(collection);
            }
            collection.SourceKind = PodcastSourceKind.PublicInternetMedia;
            collection.IsInLibrary = true;

            // Identyfikator musi być bitowo zgodny z pełnym AMC: ono haszuje
            // przycięty adres podany resolverowi, nie ponownie serializowany Uri.
            var stableAddress = media.PageUrl.Trim();
            var episodeId = "internet-media:"
                + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(stableAddress)))
                    .ToLowerInvariant();
            var episode = settings.Episodes.FirstOrDefault(candidate =>
                    string.Equals(candidate.Id, episodeId, StringComparison.Ordinal))
                ?? settings.Episodes.FirstOrDefault(candidate =>
                    string.Equals(
                        candidate.MediaUrl,
                        stableAddress,
                        StringComparison.OrdinalIgnoreCase));
            var added = episode is null;
            if (episode is null)
            {
                episode = new PodcastEpisodeSettings
                {
                    Id = episodeId,
                    IsNew = false
                };
                settings.Episodes.Add(episode);
            }
            episode.SubscriptionId = collection.Id;
            episode.SourceIdentifier = stableAddress;
            episode.Title = string.IsNullOrWhiteSpace(titleOverride)
                ? media.Title.Trim()
                : titleOverride.Trim();
            var providerLabel = page.IdnHost.Equals("facebook.com", StringComparison.OrdinalIgnoreCase)
                || page.IdnHost.EndsWith(".facebook.com", StringComparison.OrdinalIgnoreCase)
                || page.IdnHost.Equals("fb.watch", StringComparison.OrdinalIgnoreCase)
                    ? "Facebooka"
                    : page.IdnHost.Equals("instagram.com", StringComparison.OrdinalIgnoreCase)
                        || page.IdnHost.EndsWith(".instagram.com", StringComparison.OrdinalIgnoreCase)
                        ? "Instagrama"
                        : "YouTube";
            if (episode.Title.Length == 0)
                episode.Title = media.IsLive
                    ? (providerLabel == "YouTube" ? "YouTube na żywo" : $"Transmisja {providerLabel}")
                    : $"Materiał {providerLabel}";
            episode.Author = media.Channel.Trim();
            episode.Description = media.IsLive
                ? $"Publiczna transmisja {providerLabel}. Adres audio jest sprawdzany ponownie przy każdym odtwarzaniu."
                : $"Publiczny materiał {providerLabel}. Adres audio jest sprawdzany ponownie przy każdym odtwarzaniu.";
            episode.MediaUrl = stableAddress;
            episode.PageUrl = stableAddress;
            episode.MediaType = providerLabel switch
            {
                "Facebooka" => "video/facebook",
                "Instagrama" => "video/instagram",
                _ => "video/youtube"
            };
            episode.DurationTicks = Math.Max(0, media.Duration.Ticks);
            Save(settings);
            return new PodcastInternetMediaAddResult(
                collection.Id,
                episode.Id,
                episode.Title,
                added);
        }
    }

    public YouTubeSubscriptionSyncApplyResult ApplyYouTubeSubscriptions(
        IEnumerable<YouTubeSubscription> remoteSubscriptions,
        bool restoreSuppressed)
    {
        ArgumentNullException.ThrowIfNull(remoteSubscriptions);
        var remote = remoteSubscriptions.ToArray();
        lock (_gate)
        {
            var settings = new PodcastSettings();
            LoadInto(settings);
            var result = YouTubeSubscriptionSyncApplier.Apply(
                remote,
                settings,
                restoreSuppressed);
            // Ponowne jawne sprawdzenie odnawia datę danych konta także wtedy,
            // gdy lista członkostwa nie wymagała dodania ani przywrócenia.
            if (result.Changed > 0 || remote.Length > 0) Save(settings);
            return result;
        }
    }

    public YouTubeSubscriptionSyncPlan PreviewYouTubeSubscriptions(
        IEnumerable<YouTubeSubscription> remoteSubscriptions,
        bool restoreSuppressed)
    {
        ArgumentNullException.ThrowIfNull(remoteSubscriptions);
        lock (_gate)
        {
            var settings = new PodcastSettings();
            LoadInto(settings);
            return YouTubeSubscriptionSyncPlanner.Create(
                remoteSubscriptions,
                settings,
                restoreSuppressed);
        }
    }

    public YouTubePlaylistSyncApplyResult ApplyYouTubePlaylists(
        IEnumerable<YouTubeAccountPlaylist> remotePlaylists,
        bool restoreSuppressed)
    {
        ArgumentNullException.ThrowIfNull(remotePlaylists);
        lock (_gate)
        {
            var settings = new PodcastSettings();
            LoadInto(settings);
            var result = YouTubePlaylistSyncApplier.Apply(
                remotePlaylists,
                settings,
                restoreSuppressed);
            if (result.Changed > 0) Save(settings);
            return result;
        }
    }

    public YouTubePlaylistSyncPlan PreviewYouTubePlaylists(
        IEnumerable<YouTubeAccountPlaylist> remotePlaylists,
        bool restoreSuppressed)
    {
        ArgumentNullException.ThrowIfNull(remotePlaylists);
        lock (_gate)
        {
            var settings = new PodcastSettings();
            LoadInto(settings);
            return YouTubePlaylistSyncPlanner.Create(
                remotePlaylists,
                settings,
                restoreSuppressed);
        }
    }

    public YouTubeAccountDataDeletionResult DeleteYouTubeAccountData(
        DateTime utcNow,
        TimeSpan? maximumAge)
    {
        if (maximumAge is { } age && age <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(maximumAge));
        var now = utcNow.Kind == DateTimeKind.Utc ? utcNow : utcNow.ToUniversalTime();
        var cutoffTicks = maximumAge is { } limit
            ? now.Subtract(limit).Ticks
            : long.MaxValue;
        lock (_gate)
        {
            var settings = new PodcastSettings();
            LoadInto(settings);
            var removedSubscriptions = settings.Subscriptions
                .Where(item => item.IsYouTubeAccountData
                    && (maximumAge is null
                        || item.YouTubeAccountDataRefreshedUtcTicks <= 0
                        || item.YouTubeAccountDataRefreshedUtcTicks <= cutoffTicks))
                .ToArray();
            if (removedSubscriptions.Length == 0)
                return new YouTubeAccountDataDeletionResult(0, 0);

            var removedIds = removedSubscriptions
                .Select(item => item.Id)
                .ToHashSet(StringComparer.Ordinal);
            var removedEpisodeIds = settings.Episodes
                .Where(item => removedIds.Contains(item.SubscriptionId))
                .Select(item => item.Id)
                .ToHashSet(StringComparer.Ordinal);
            settings.Subscriptions.RemoveAll(item => removedIds.Contains(item.Id));
            settings.Episodes.RemoveAll(item => removedIds.Contains(item.SubscriptionId));
            if (settings.CurrentItemId is { } current
                && (removedIds.Contains(current) || removedEpisodeIds.Contains(current)))
                settings.CurrentItemId = null;
            Save(settings);
            DeleteRemovedEpisodeMarkers(removedIds);
            return new YouTubeAccountDataDeletionResult(
                removedSubscriptions.Length,
                removedEpisodeIds.Count);
        }
    }

    private void DeleteRemovedEpisodeMarkers(IReadOnlyCollection<string> subscriptionIds)
    {
        using var connection = OpenConnection();
        EnsureSchema(connection);
        using var transaction = connection.BeginTransaction();
        foreach (var subscriptionId in subscriptionIds)
        {
            Execute(
                connection,
                transaction,
                """
                DELETE FROM podcast_removed_episodes
                WHERE substr(id, 1, length($prefix)) = $prefix;
                """,
                ("$prefix", subscriptionId + ":"));
        }
        transaction.Commit();
    }

    public PodcastRefreshResult ApplyRefresh(
        string subscriptionId,
        PodcastFeedDocument feed,
        DateTime refreshUtc,
        BookmarkSettings? bookmarks = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subscriptionId);
        ArgumentNullException.ThrowIfNull(feed);
        return ApplyRefreshBatch(
            [new PodcastRefreshRequest(subscriptionId, feed)],
            refreshUtc,
            bookmarks)[0];
    }

    public IReadOnlyList<PodcastRefreshResult> ApplyRefreshBatch(
        IReadOnlyList<PodcastRefreshRequest> requests,
        DateTime refreshUtc,
        BookmarkSettings? bookmarks = null)
    {
        ArgumentNullException.ThrowIfNull(requests);
        if (requests.Count == 0) return [];
        lock (_gate)
        {
            // Wynik każdego kanału musi trafić do własnej transakcji. LiteHost
            // przechodzi do następnego pobrania dopiero po jej commicie, więc
            // zamknięcie procesu nie cofa poprzednich kanałów. Ważne: ta pętla
            // celowo nie materializuje całej biblioteki przed każdym zapisem.
            var results = new List<PodcastRefreshResult>(requests.Count);
            foreach (var request in requests)
            {
                results.Add(ApplyTargetedRefresh(request, refreshUtc, bookmarks));
            }

            // Kontrakt batcha zwraca końcową liczbę skrzynki dla wszystkich
            // wyników, mimo że każdy cel jest utrwalany niezależnie.
            var inboxCount = GetInboxCount();
            return results.Select(result => result with { InboxCount = inboxCount }).ToArray();
        }
    }

    private PodcastRefreshResult ApplyTargetedRefresh(
        PodcastRefreshRequest request,
        DateTime refreshUtc,
        BookmarkSettings? bookmarks)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.SubscriptionId);
        ArgumentNullException.ThrowIfNull(request.Feed);
        using var connection = OpenConnection();
        EnsureSchema(connection);
        using var transaction = connection.BeginTransaction();

        var selected = ReadRefreshSubscription(connection, transaction, request.SubscriptionId,
            out var subscriptionOrdinal, out var storedSubscriptionHash);
        if (!selected.IsInLibrary)
            throw new KeyNotFoundException("Tego podcastu nie ma już w Bibliotece.");
        if (!IsRefreshable(selected.SourceKind))
        {
            throw new InvalidOperationException(
                "Publiczne medium internetowe jest sprawdzane ponownie przy każdym odtwarzaniu.");
        }

        var settings = new PodcastSettings
        {
            Subscriptions = [selected],
            Episodes = []
        };
        var storedEpisodes = new Dictionary<string, StoredFingerprint>(StringComparer.Ordinal);
        using (var command = connection.CreateCommand())
        {
            command.Transaction = transaction;
            command.CommandText = """
                SELECT id, ordinal, content_hash, payload_json
                FROM podcast_episodes
                WHERE subscription_id = $subscription
                ORDER BY ordinal;
                """;
            command.Parameters.AddWithValue("$subscription", selected.Id);
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var episode = JsonSerializer.Deserialize<PodcastEpisodeSettings>(
                    reader.GetString(3), PayloadJsonOptions)
                    ?? throw new InvalidDataException("Nie można odczytać zapisanego stanu odcinka.");
                settings.Episodes.Add(episode);
                storedEpisodes.Add(
                    reader.GetString(0),
                    new StoredFingerprint(reader.GetInt32(1), reader.GetString(2)));
            }
        }

        var update = PodcastLibraryUpdater.Apply(
            settings,
            request.Feed,
            selected.HasCustomTitle ? selected.Title : null,
            refreshUtc,
            bookmarks,
            selected.SourceKind,
            addToLibrary: false);

        var subscriptionHash = Fingerprint(update.Subscription);
        if (!string.Equals(subscriptionHash, storedSubscriptionHash, StringComparison.Ordinal))
        {
            Execute(
                connection,
                transaction,
                """
                UPDATE podcast_subscriptions SET
                    title = $title,
                    feed_url = $feed,
                    is_in_library = $library,
                    last_refresh_utc_ticks = $refresh,
                    content_hash = $hash,
                    payload_json = $payload
                WHERE id = $id AND ordinal = $ordinal;
                """,
                ("$title", update.Subscription.Title),
                ("$feed", update.Subscription.FeedUrl),
                ("$library", update.Subscription.IsInLibrary),
                ("$refresh", update.Subscription.LastRefreshUtcTicks),
                ("$hash", subscriptionHash),
                ("$payload", JsonSerializer.Serialize(update.Subscription, PayloadJsonOptions)),
                ("$id", update.Subscription.Id),
                ("$ordinal", subscriptionOrdinal));
        }

        var nextEpisodeOrdinal = ReadNextEpisodeOrdinal(connection, transaction);
        foreach (var episode in settings.Episodes)
        {
            // Usunięcie materiału jest trwałą decyzją użytkownika. Zwykły
            // refresh nie może przywrócić tombstone'a nawet wtedy, gdy feed
            // zawiera go ponownie.
            if (IsRemovedEpisode(connection, transaction, episode.Id)) continue;

            var episodeHash = Fingerprint(episode);
            if (storedEpisodes.TryGetValue(episode.Id, out var stored))
            {
                if (string.Equals(stored.Hash, episodeHash, StringComparison.Ordinal)) continue;
                WriteTargetedEpisode(connection, transaction, episode, stored.Ordinal, episodeHash);
                continue;
            }

            // ID odcinka jest kluczem globalnym. Nie wolno nadpisać rekordu
            // innego kanału tylko dlatego, że zewnętrzny feed zwrócił kolizję.
            if (ReadEpisodeSubscriptionId(connection, transaction, episode.Id) is not null)
            {
                throw new InvalidDataException(
                    "Feed zawiera identyfikator odcinka należący do innego źródła.");
            }
            WriteTargetedEpisode(connection, transaction, episode, nextEpisodeOrdinal++, episodeHash);
        }

        Execute(
            connection,
            transaction,
            """
            INSERT INTO metadata(key, value) VALUES('last_saved_utc', $value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """,
            ("$value", DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture)));
        transaction.Commit();
        return new PodcastRefreshResult(
            update.Subscription.Title,
            update.AddedEpisodes,
            update.UpdatedEpisodes,
            update.RetainedEpisodesAbsentFromFeed,
            0);
    }

    private static PodcastSubscriptionSettings ReadRefreshSubscription(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string subscriptionId,
        out int ordinal,
        out string hash)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT ordinal, content_hash, payload_json
            FROM podcast_subscriptions
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$id", subscriptionId);
        using var reader = command.ExecuteReader();
        if (!reader.Read()) throw new KeyNotFoundException("Tego podcastu nie ma już w Bibliotece.");
        ordinal = reader.GetInt32(0);
        hash = reader.GetString(1);
        return JsonSerializer.Deserialize<PodcastSubscriptionSettings>(
                   reader.GetString(2), PayloadJsonOptions)
               ?? throw new InvalidDataException("Nie można odczytać zapisanego stanu podcastu.");
    }

    private static int ReadNextEpisodeOrdinal(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COALESCE(MAX(ordinal), -1) + 1 FROM podcast_episodes;";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static bool IsRemovedEpisode(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string episodeId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT 1 FROM podcast_removed_episodes WHERE id = $id;";
        command.Parameters.AddWithValue("$id", episodeId);
        return command.ExecuteScalar() is not null;
    }

    private static string? ReadEpisodeSubscriptionId(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string episodeId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT subscription_id FROM podcast_episodes WHERE id = $id;";
        command.Parameters.AddWithValue("$id", episodeId);
        return command.ExecuteScalar() as string;
    }

    private static void WriteTargetedEpisode(
        SqliteConnection connection,
        SqliteTransaction transaction,
        PodcastEpisodeSettings episode,
        int ordinal,
        string hash)
    {
        Execute(
            connection,
            transaction,
            """
            INSERT INTO podcast_episodes(
                id, ordinal, subscription_id, title, published_utc_ticks,
                is_new, is_started, is_played, is_favorite, is_in_queue,
                is_play_next, download_path, content_hash, payload_json)
            VALUES(
                $id, $ordinal, $subscription, $title, $published,
                $new, $started, $played, $favorite, $queue,
                $playNext, $download, $hash, $payload)
            ON CONFLICT(id) DO UPDATE SET
                ordinal = excluded.ordinal,
                subscription_id = excluded.subscription_id,
                title = excluded.title,
                published_utc_ticks = excluded.published_utc_ticks,
                is_new = excluded.is_new,
                is_started = excluded.is_started,
                is_played = excluded.is_played,
                is_favorite = excluded.is_favorite,
                is_in_queue = excluded.is_in_queue,
                is_play_next = excluded.is_play_next,
                download_path = excluded.download_path,
                content_hash = excluded.content_hash,
                payload_json = excluded.payload_json;
            """,
            ("$id", episode.Id),
            ("$ordinal", ordinal),
            ("$subscription", episode.SubscriptionId),
            ("$title", episode.Title),
            ("$published", episode.PublishedUtcTicks),
            ("$new", episode.IsNew),
            ("$started", episode.IsStarted),
            ("$played", episode.IsPlayed),
            ("$favorite", episode.IsFavorite),
            ("$queue", episode.IsInQueue),
            ("$playNext", episode.IsPlayNext),
            ("$download", episode.DownloadPath),
            ("$hash", hash),
            ("$payload", JsonSerializer.Serialize(episode, PayloadJsonOptions)));
    }

    private static bool IsRefreshable(PodcastSourceKind sourceKind) => sourceKind is
        PodcastSourceKind.Rss
        or PodcastSourceKind.SoundCloudPodcast
        or PodcastSourceKind.YouTubeChannel
        or PodcastSourceKind.YouTubePlaylist
        or PodcastSourceKind.FacebookPage;

    private static bool TryPublicHttpUri(string? value, out Uri uri)
    {
        if (Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var parsed)
            && parsed.Scheme is "http" or "https"
            && string.IsNullOrEmpty(parsed.UserInfo))
        {
            uri = parsed;
            return true;
        }
        uri = null!;
        return false;
    }

    private static PodcastRefreshTarget ToRefreshTarget(PodcastSubscriptionSettings subscription) =>
        new(
            subscription.Id,
            subscription.Title,
            subscription.FeedUrl,
            subscription.SourceKind);

    private static Dictionary<string, StoredFingerprint> ReadHashes(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table)
    {
        var result = new Dictionary<string, StoredFingerprint>(StringComparer.Ordinal);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT id, ordinal, content_hash FROM {table};";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result[reader.GetString(0)] = new StoredFingerprint(reader.GetInt32(1), reader.GetString(2));
        }
        return result;
    }

    private static void DeleteMissing(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string table,
        IEnumerable<string> ids)
    {
        foreach (var id in ids)
        {
            Execute(connection, transaction, $"DELETE FROM {table} WHERE id = $id;", ("$id", id));
        }
    }

    private static string Fingerprint(PodcastSubscriptionSettings item)
    {
        var hash = new StableFingerprint();
        hash.Add(item.Id);
        hash.Add(item.Title);
        hash.Add(item.HasCustomTitle);
        hash.Add(item.Author);
        hash.Add(item.Description);
        hash.Add(item.FeedUrl);
        hash.Add(item.HomepageUrl);
        hash.Add(item.LastRefreshUtcTicks);
        hash.Add(item.RefreshIntervalMinutes);
        hash.Add(item.PreviousInboxRefreshIntervalMinutes);
        hash.Add(item.DownloadsFolder);
        hash.Add((int)item.ResumePositionMode);
        hash.Add(item.PlaybackRateOverride);
        hash.Add(item.LoudnessNormalizationOverride);
        hash.Add(item.SmoothTrackTransitionsOverride);
        hash.Add(item.InterTrackSilenceMillisecondsOverride);
        hash.Add((int?)item.TempoAlgorithmOverride);
        hash.Add(item.IsFavorite);
        hash.Add(item.IsInLibrary);
        hash.Add(item.IsYouTubeAccountData);
        hash.Add(item.YouTubeAccountDataRefreshedUtcTicks);
        return hash.ToString();
    }

    private static string Fingerprint(PodcastEpisodeSettings item)
    {
        var hash = new StableFingerprint();
        hash.Add(item.Id);
        hash.Add(item.SubscriptionId);
        hash.Add(item.SourceIdentifier);
        hash.Add(item.Title);
        hash.Add(item.Author);
        hash.Add(item.Description);
        hash.Add(item.MediaUrl);
        hash.Add(item.PageUrl);
        hash.Add(item.MediaType);
        hash.Add(item.MediaLength);
        hash.Add(item.ProviderChaptersUrl);
        hash.Add(item.ProviderChaptersLoadedUrl);
        hash.Add(item.EmbeddedChaptersSignature);
        hash.Add(item.HasFeedChapters);
        hash.Add(item.PublishedUtcTicks);
        hash.Add(item.FeedOrdinal);
        hash.Add(item.DurationTicks);
        hash.Add(item.ResumePositionTicks);
        hash.Add((int)item.ResumePositionMode);
        hash.Add(item.PlaybackRateOverride);
        hash.Add(item.LoudnessNormalizationOverride);
        hash.Add(item.SmoothTrackTransitionsOverride);
        hash.Add(item.InterTrackSilenceMillisecondsOverride);
        hash.Add((int?)item.TempoAlgorithmOverride);
        hash.Add(item.DownloadPath);
        hash.Add(item.IsNew);
        hash.Add(item.IsStarted);
        hash.Add(item.IsPlayed);
        hash.Add(item.IsFavorite);
        hash.Add(item.IsInQueue);
        hash.Add(item.IsPlayNext);
        hash.Add(item.ClipStartTicks);
        hash.Add(item.ClipEndTicks);
        return hash.ToString();
    }

    private SqliteConnection OpenConnection()
    {
        var directory = System.IO.Path.GetDirectoryName(Path);
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared,
            Pooling = false
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA journal_mode=WAL; PRAGMA synchronous=NORMAL; PRAGMA busy_timeout=5000;";
        command.ExecuteNonQuery();
        return connection;
    }

    private static void EnsureSchema(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS metadata (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS podcast_state (
                singleton INTEGER PRIMARY KEY CHECK(singleton = 1),
                downloads_folder TEXT NULL,
                current_item_id TEXT NULL,
                volume INTEGER NOT NULL,
                playback_rate REAL NOT NULL
            );
            INSERT OR IGNORE INTO podcast_state(
                singleton, downloads_folder, current_item_id, volume, playback_rate)
            VALUES(1, NULL, NULL, 35, 1.0);
            CREATE TABLE IF NOT EXISTS podcast_subscriptions (
                id TEXT PRIMARY KEY,
                ordinal INTEGER NOT NULL,
                title TEXT NOT NULL,
                feed_url TEXT NOT NULL,
                is_in_library INTEGER NOT NULL,
                last_refresh_utc_ticks INTEGER NOT NULL,
                content_hash TEXT NOT NULL,
                payload_json TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_podcast_subscriptions_library_title
                ON podcast_subscriptions(is_in_library, title COLLATE NOCASE);
            CREATE INDEX IF NOT EXISTS ix_podcast_subscriptions_feed
                ON podcast_subscriptions(feed_url);
            CREATE TABLE IF NOT EXISTS podcast_refresh_attempts (
                subscription_id TEXT PRIMARY KEY,
                last_attempt_utc_ticks INTEGER NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_podcast_refresh_attempts_time
                ON podcast_refresh_attempts(last_attempt_utc_ticks);
            CREATE TABLE IF NOT EXISTS podcast_episodes (
                id TEXT PRIMARY KEY,
                ordinal INTEGER NOT NULL,
                subscription_id TEXT NOT NULL,
                title TEXT NOT NULL,
                published_utc_ticks INTEGER NOT NULL,
                is_new INTEGER NOT NULL,
                is_started INTEGER NOT NULL,
                is_played INTEGER NOT NULL,
                is_favorite INTEGER NOT NULL,
                is_in_queue INTEGER NOT NULL,
                is_play_next INTEGER NOT NULL,
                download_path TEXT NULL,
                content_hash TEXT NOT NULL,
                payload_json TEXT NOT NULL,
                FOREIGN KEY(subscription_id) REFERENCES podcast_subscriptions(id) ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS ix_podcast_episodes_subscription_date
                ON podcast_episodes(subscription_id, published_utc_ticks DESC);
            CREATE INDEX IF NOT EXISTS ix_podcast_episodes_inbox
                ON podcast_episodes(is_new, is_played, published_utc_ticks DESC);
            CREATE INDEX IF NOT EXISTS ix_podcast_episodes_progress
                ON podcast_episodes(is_started, is_played, published_utc_ticks DESC);
            CREATE INDEX IF NOT EXISTS ix_podcast_episodes_membership
                ON podcast_episodes(is_favorite, is_in_queue, is_play_next);
            CREATE INDEX IF NOT EXISTS ix_podcast_episodes_download
                ON podcast_episodes(download_path) WHERE download_path IS NOT NULL;
            CREATE TABLE IF NOT EXISTS podcast_removed_episodes (
                id TEXT PRIMARY KEY,
                removed_utc_ticks INTEGER NOT NULL
            );
            PRAGMA user_version = 4;
            """;
        command.ExecuteNonQuery();

        // Baza Michala powstala przed tymi ustawieniami, wiec CREATE TABLE ich nie
        // doda - trzeba dolozyc kolumny osobno. ALTER TABLE ADD COLUMN na istniejacej
        // kolumnie rzuca blad, dlatego najpierw pytamy o uklad tabeli.
        EnsurePodcastStateColumn(connection, "rss_refresh_interval_minutes", "INTEGER NOT NULL DEFAULT 60");
        EnsurePodcastStateColumn(connection, "youtube_refresh_interval_minutes", "INTEGER NOT NULL DEFAULT 60");
        EnsurePodcastStateColumn(connection, "automatic_refresh_batch_size", "INTEGER NOT NULL DEFAULT 4");
        EnsurePodcastStateColumn(connection, "inbox_selection_customized", "INTEGER NOT NULL DEFAULT 0");

        using var metadata = connection.CreateCommand();
        metadata.CommandText = """
            INSERT INTO metadata(key, value) VALUES('database_schema_version', $version)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
            """;
        metadata.Parameters.AddWithValue("$version", DatabaseSchemaVersion.ToString(CultureInfo.InvariantCulture));
        metadata.ExecuteNonQuery();
    }

    private static void EnsurePodcastStateColumn(
        SqliteConnection connection,
        string columnName,
        string definition)
    {
        using (var probe = connection.CreateCommand())
        {
            probe.CommandText = "SELECT 1 FROM pragma_table_info('podcast_state') WHERE name = $name;";
            probe.Parameters.AddWithValue("$name", columnName);
            if (probe.ExecuteScalar() is not null) return;
        }

        using var alter = connection.CreateCommand();
        alter.CommandText = $"ALTER TABLE podcast_state ADD COLUMN {columnName} {definition};";
        alter.ExecuteNonQuery();
    }

    private static int ReadCount(SqliteConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM {table};";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static Dictionary<string, long> ReadRefreshAttempts(SqliteConnection connection)
    {
        var attempts = new Dictionary<string, long>(StringComparer.Ordinal);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT subscription_id, last_attempt_utc_ticks
            FROM podcast_refresh_attempts;
            """;
        using var reader = command.ExecuteReader();
        while (reader.Read()) attempts[reader.GetString(0)] = reader.GetInt64(1);
        return attempts;
    }

    private static void ValidateIntegrity(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA quick_check(1);";
        var result = Convert.ToString(command.ExecuteScalar(), CultureInfo.InvariantCulture);
        if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException(
                $"Kontrola integralności bazy Podcastów nie powiodła się: {result ?? "brak wyniku"}.");
        }
    }

    private static string? NullableString(SqliteDataReader reader, int ordinal) =>
        reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);

    private static void Execute(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sql,
        params (string Name, object? Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var parameter in parameters)
        {
            var value = parameter.Value switch
            {
                null => DBNull.Value,
                bool boolean => boolean ? 1 : 0,
                _ => parameter.Value
            };
            command.Parameters.AddWithValue(parameter.Name, value);
        }
        command.ExecuteNonQuery();
    }

    private readonly record struct StoredFingerprint(int Ordinal, string Hash);

    private struct StableFingerprint
    {
        private ulong _value;

        public void Add(string? value)
        {
            EnsureStarted();
            if (value is null)
            {
                AddByte(0xff);
                return;
            }
            foreach (var character in value)
            {
                AddByte((byte)character);
                AddByte((byte)(character >> 8));
            }
            AddByte(0);
        }

        public void Add(bool value) => Add(value ? 1L : 0L);
        public void Add(bool? value) => Add(value.HasValue ? value.Value ? 1L : 0L : long.MinValue);
        public void Add(int value) => Add((long)value);
        public void Add(int? value) => Add(value.HasValue ? value.Value : long.MinValue);
        public void Add(long value)
        {
            EnsureStarted();
            for (var shift = 0; shift < 64; shift += 8) AddByte((byte)(value >> shift));
        }
        public void Add(long? value) => Add(value ?? long.MinValue);
        public void Add(double? value) => Add(value.HasValue
            ? BitConverter.DoubleToInt64Bits(value.Value)
            : long.MinValue);

        public override readonly string ToString() => _value.ToString("x16", CultureInfo.InvariantCulture);

        private void EnsureStarted()
        {
            if (_value == 0) _value = 14695981039346656037UL;
        }

        private void AddByte(byte value)
        {
            _value ^= value;
            _value *= 1099511628211UL;
        }
    }
}
