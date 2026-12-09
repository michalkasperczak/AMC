using System.Text.Json;
using AccessibleMediaController.Core.Configuration;
using AccessibleMediaController.Core.LocalMedia;
using AccessibleMediaController.Core.Presentation;
using AccessibleMediaController.Core.Sessions;
using AccessibleMediaController.LiteHost.Protocol;
using AccessibleMediaController.Windows.Services;

namespace AccessibleMediaController.LiteHost;

/// <summary>One decoder and transport for a direct podcast or archive session.</summary>
internal sealed class LiteDirectMediaPlayback : IDisposable
{
    private readonly object _gate = new();
    private readonly WindowsMediaOutput _output = new();
    private readonly string _sessionId;
    private readonly Action<MediaItem, TimeSpan>? _onCompleted;
    private readonly Func<MediaItem, string?>? _onStarted;
    private Action<string, object>? _publish;
    private MediaItem? _item;
    private TimeSpan _duration;
    private int _volume = 35;
    private double _rate = 1d;
    private bool _muted;
    private bool _playing;
    private bool _paused;
    private bool _completed;
    private string? _deviceId;

    internal LiteDirectMediaPlayback(string sessionId, Action<MediaItem, TimeSpan>? onCompleted = null,
        Func<MediaItem, string?>? onStarted = null)
    {
        _sessionId = sessionId;
        _onCompleted = onCompleted;
        _onStarted = onStarted;
        _output.PlaybackStarted += (_, e) =>
        {
            lock (_gate)
            {
                if (!ReferenceEquals(_item, e.Item)) return;
                _playing = true;
                _paused = false;
            }
            var historyError = _onStarted?.Invoke(e.Item);
            Publish("playback.started", new { engine = "files", sessionId = _sessionId,
                id = e.Item.Id, title = e.Item.Title,
                tempoFallbackReason = _output.TempoFallbackReason, historyError });
        };
        _output.PlaybackFailed += (_, e) =>
        {
            lock (_gate)
            {
                if (e.Item is not null && !ReferenceEquals(_item, e.Item)) return;
                _playing = false;
                _paused = false;
            }
            Publish("playback.failed", new { engine = "files", sessionId = _sessionId,
                id = e.Item?.Id, title = e.Item?.Title, message = e.Message });
        };
        _output.PlaybackEnded += (_, e) =>
        {
            TimeSpan duration;
            lock (_gate)
            {
                if (!ReferenceEquals(_item, e.Item)) return;
                _playing = false;
                _paused = false;
                _completed = true;
                duration = _duration > TimeSpan.Zero ? _duration : e.Item.Duration;
            }
            _onCompleted?.Invoke(e.Item, duration);
            Publish("playback.ended", new { engine = "files", sessionId = _sessionId,
                id = e.Item.Id, title = e.Item.Title, queueContinues = false });
        };
        _output.DurationAvailable += (_, e) =>
        {
            bool readRemoteBitrate;
            lock (_gate)
            {
                if (!ReferenceEquals(_item, e.Item)) return;
                readRemoteBitrate = _duration <= TimeSpan.Zero
                    && e.Duration > TimeSpan.Zero && e.Item.BitrateKbps is null
                    && !LiteQuickInformation.IsLocalSource(e.Item.Source);
                _duration = e.Duration;
                if (e.SampleRateHz > 0) e.Item.SampleRateHz = e.SampleRateHz;
                if (e.Duration > TimeSpan.Zero && File.Exists(e.Item.Source))
                {
                    try
                    {
                        e.Item.BitrateKbps = LocalAudioFileDiscovery.EstimateBitrateKbps(
                            new FileInfo(e.Item.Source).Length, e.Duration);
                        e.Item.IsBitrateEstimated = e.Item.BitrateKbps.HasValue;
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            if (readRemoteBitrate) _ = ReadRemoteBitrateAsync(e.Item, e.Duration);
            Publish("playback.duration", new { engine = "files", sessionId = _sessionId,
                id = e.Item.Id, seconds = e.Duration.TotalSeconds,
                sampleRateHz = e.SampleRateHz });
        };
    }

    private void Publish(string name, object data) => _publish?.Invoke(name, data);
    internal void SetPublisher(Action<string, object> publisher) => _publish = publisher;
    internal void ConfigureOutputDevice(string? deviceId)
    {
        lock (_gate) _deviceId = deviceId;
        _output.ConfigureOutputDevice(deviceId);
    }

    internal object Play(MediaItem item, TimeSpan position, int volume, double rate,
        PlaybackAudioSettings audio)
    {
        bool muted;
        lock (_gate)
        {
            _item = item;
            _duration = item.Duration;
            _volume = volume;
            _rate = rate;
            _playing = false;
            _paused = false;
            _completed = false;
            muted = _muted;
        }
        _output.ConfigureAudioProcessing(audio);
        _output.Play(item, position, muted ? 0 : volume, rate);
        return new { ok = true, engine = "files", sessionId = _sessionId,
            id = item.Id, title = item.Title };
    }

    internal int CurrentVolume
    {
        get { lock (_gate) return _volume; }
    }

    internal (MediaItem? Item, TimeSpan Position, TimeSpan Duration, bool Completed) Snapshot()
    {
        lock (_gate)
            return (_item, _output.Position,
                _duration > TimeSpan.Zero ? _duration : _item?.Duration ?? TimeSpan.Zero,
                _completed);
    }

    internal bool IsActiveItem(string itemId)
    {
        lock (_gate)
            return _item?.Id == itemId
                && (_output.LoadedItemId is not null || _output.IsPreparing);
    }

    internal bool IsActiveSource(string path)
    {
        lock (_gate)
        {
            if (_item?.Source is not { Length: > 0 } source
                || (_output.LoadedItemId is null && !_output.IsPreparing)) return false;
            try
            {
                return string.Equals(Path.GetFullPath(source), Path.GetFullPath(path),
                    StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
            { return false; }
        }
    }

    internal void WaitForRelease(TimeSpan timeout) =>
        _output.WaitForPendingPipelineDisposalAsync(timeout).GetAwaiter().GetResult();

    internal void UpdateEditedItem(string itemId, string path, long length,
        TimeSpan duration, int sampleRateHz)
    {
        lock (_gate)
        {
            if (_item?.Id != itemId || _item.Source is not { Length: > 0 } source
                || !IsSameSource(source, path)) return;
            _item.Duration = duration;
            if (sampleRateHz > 0) _item.SampleRateHz = sampleRateHz;
            _item.BitrateKbps = LocalAudioFileDiscovery.EstimateBitrateKbps(length, duration);
            _item.IsBitrateEstimated = _item.BitrateKbps.HasValue;
            _duration = duration;
            _paused = false;
        }
    }

    private static bool IsSameSource(string left, string right)
    {
        try { return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right),
            StringComparison.OrdinalIgnoreCase); }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        { return false; }
    }

    internal void ApplyOptions(string itemId, PlaybackAudioSettings audio, double rate)
    {
        lock (_gate)
            if (_item?.Id != itemId) return;
        _output.ConfigureAudioProcessing(audio);
        _output.SetPlaybackRate(rate);
        lock (_gate) _rate = rate;
    }

    private async Task ReadRemoteBitrateAsync(MediaItem item, TimeSpan duration)
    {
        var bitrate = await LiteRemoteMediaBitrate.TryReadAsync(
            item.Source, duration, TimeSpan.FromSeconds(6)).ConfigureAwait(false);
        if (bitrate is > 0) ApplyBitrate(item, bitrate.Value);
    }

    internal bool ApplyBitrate(MediaItem item, int bitrate)
    {
        lock (_gate)
        {
            if (!ReferenceEquals(_item, item)) return false;
            if (item.BitrateKbps is null)
            {
                item.BitrateKbps = bitrate;
                item.IsBitrateEstimated = true;
            }
            return true;
        }
    }

    internal (MediaItem Item, TimeSpan Position, TimeSpan Duration) Timeline()
    {
        var snapshot = Snapshot();
        if (snapshot.Item is null) throw new LiteRequestException("Najpierw otwórz materiał w odtwarzaczu.");
        return (snapshot.Item, snapshot.Position, snapshot.Duration);
    }

    internal void SeekTo(string expectedItemId, TimeSpan position)
    {
        lock (_gate)
            if (_item?.Id != expectedItemId)
                throw new LiteRequestException("W trakcie nawigacji zmienił się odtwarzany materiał. Powtórz skrót.");
        _output.Seek(position);
    }

    internal object PauseResume()
    {
        MediaItem item;
        int volume;
        double rate;
        bool muted;
        bool resume;
        lock (_gate)
        {
            item = _item ?? throw new LiteRequestException("Najpierw otwórz materiał w odtwarzaczu.");
            volume = _volume;
            rate = _rate;
            muted = _muted;
            resume = _paused;
            _paused = !resume;
            _playing = resume;
        }
        if (resume) _output.Play(item, _output.Position, muted ? 0 : volume, rate);
        else _output.Pause();
        return new { paused = !resume, engine = "files", sessionId = _sessionId, queue = false };
    }

    internal object Stop()
    {
        _output.Stop();
        lock (_gate) { _playing = false; _paused = false; }
        return new { ok = true, engine = "files", sessionId = _sessionId,
            queue = false, playing = false };
    }

    internal object Seek(JsonElement args)
    {
        lock (_gate)
            if (_item is null) throw new LiteRequestException("Najpierw otwórz materiał w odtwarzaczu.");
        var delta = LiteArgs.ReadDouble(args, "deltaSeconds", double.NaN, -86_400d, 86_400d);
        var absolute = LiteArgs.ReadDouble(args, "positionSeconds", double.NaN, 0d, 86_400d);
        var position = double.IsNaN(absolute)
            ? _output.Position + TimeSpan.FromSeconds(double.IsNaN(delta) ? 0d : delta)
            : TimeSpan.FromSeconds(absolute);
        if (position < TimeSpan.Zero) position = TimeSpan.Zero;
        _output.Seek(position);
        return new { engine = "files", sessionId = _sessionId,
            positionSeconds = position.TotalSeconds };
    }

    internal object SetVolume(JsonElement args)
    {
        int volume; bool muted;
        lock (_gate)
        {
            volume = LiteArgs.ReadInt(args, "volume", _volume, 0, 100);
            _volume = volume;
            muted = _muted;
        }
        _output.SetVolume(muted ? 0 : volume);
        return new { volume, engine = "files", sessionId = _sessionId, queue = false };
    }

    internal object ToggleMute()
    {
        int volume; bool muted;
        lock (_gate) { _muted = !_muted; muted = _muted; volume = _volume; }
        _output.SetVolume(muted ? 0 : volume);
        return new { engine = "files", sessionId = _sessionId, muted, volume };
    }

    internal object SetRate(JsonElement args)
    {
        double rate;
        lock (_gate) { rate = LiteArgs.ReadDouble(args, "rate", _rate, 0.5d, 2.0d); _rate = rate; }
        _output.SetPlaybackRate(rate);
        return new { rate, engine = "files", sessionId = _sessionId, queue = false };
    }

    internal object Status()
    {
        MediaItem? item; TimeSpan duration; int volume; double rate;
        bool muted; bool playing; bool paused;
        lock (_gate)
        {
            item = _item; duration = _duration; volume = _volume; rate = _rate;
            muted = _muted; playing = _playing; paused = _paused;
        }
        var text = item is null ? "Nic nie jest odtwarzane" :
            LitePlaybackStatusText.FormatAudio(item);
        return new
        {
            engine = "files", sessionId = _sessionId, playing, paused,
            preparing = item is not null && _output.IsPreparing, muted,
            id = item?.Id, title = item?.Title, source = item?.Source,
            positionSeconds = item is null ? 0d : _output.Position.TotalSeconds,
            durationSeconds = item is null ? 0d : (duration > TimeSpan.Zero ? duration : item.Duration).TotalSeconds,
            volume, rate, bufferedSeconds = 0d, behindLiveSeconds = 0d,
            loadedId = item is null ? null : _output.LoadedItemId,
            currentBroadcastText = (string?)null, currentPlaybackText = text,
            bitrateKbps = item?.BitrateKbps, sampleRateHz = item?.SampleRateHz,
            streamTitle = (string?)null
        };
    }

    internal object SelectOutput(string? deviceId, bool restart)
    {
        ConfigureOutputDevice(deviceId);
        MediaItem? item; int volume; double rate; bool muted; bool paused;
        lock (_gate)
        {
            item = _item; volume = _volume; rate = _rate;
            muted = _muted; paused = _paused;
        }
        var active = item is not null && (_output.LoadedItemId is not null || _output.IsPreparing);
        var rebuilt = false;
        if (active && restart && item is not null)
        {
            var position = _output.Position;
            _output.Stop();
            if (!paused) _output.Play(item, position, muted ? 0 : volume, rate);
            rebuilt = true;
        }
        var available = AudioOutputDeviceCatalog.IsAvailable(deviceId);
        return new { sessionId = _sessionId, deviceId, available, active, rebuilt,
            usingDefault = string.IsNullOrWhiteSpace(deviceId) || !available };
    }

    internal void FollowDefaultOutput(string newDefaultId)
    {
        string? deviceId;
        lock (_gate) deviceId = _deviceId;
        var endpoint = _output.DefaultOutputEndpointInUse;
        if (!DefaultAudioOutputWatcher.ShouldFollow(deviceId, endpoint,
                AudioOutputDeviceCatalog.IsEndpointActive(endpoint), newDefaultId)) return;
        _ = Task.Run(() =>
        {
            try { _output.MoveOutputToConfiguredDevice(); }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            { DiagnosticLog.Error("audio-device", "Nie przeniesiono wyjścia materiału.", exception); }
        });
    }

    public void Dispose() => _output.Dispose();
}
