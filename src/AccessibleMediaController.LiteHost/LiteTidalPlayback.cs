using System.Text.Json;
using AccessibleMediaController.Core.Configuration;
using AccessibleMediaController.Core.LocalMedia;
using AccessibleMediaController.Core.Sessions;
using AccessibleMediaController.Core.Presentation;
using AccessibleMediaController.LiteHost.Protocol;
using AccessibleMediaController.Windows.Services;

namespace AccessibleMediaController.LiteHost;

/// <summary>Independent native TIDAL decoder and transport.</summary>
internal sealed class LiteTidalPlayback : IDisposable
{
    private readonly object _gate = new();
    private readonly WindowsMediaOutput _output = new();
    private Action<string, object>? _publish;
    private MediaItem? _item;
    private Uri? _proxyUri;
    private TimeSpan _duration;
    private string? _quality;
    private bool _pcmConfirmed;
    private int _volume = 35;
    private double _rate = 1d;
    private bool _muted;
    private bool _playing;
    private bool _paused;
    private string? _deviceId;

    internal LiteTidalPlayback()
    {
        _output.PlaybackStarted += (_, e) =>
        {
            lock (_gate)
            {
                if (!ReferenceEquals(_item, e.Item)) return;
                _playing = true;
                _paused = false;
            }
            Publish("playback.started", new { engine = "files", sessionId = "tidal",
                id = e.Item.Id, title = e.Item.Title });
        };
        _output.PlaybackFailed += (_, e) =>
        {
            lock (_gate)
            {
                if (e.Item is not null && !ReferenceEquals(_item, e.Item)) return;
                _playing = false;
                _paused = false;
                _item = null;
                _proxyUri = null;
            }
            Publish("playback.failed", new { engine = "files", sessionId = "tidal",
                id = e.Item?.Id, title = e.Item?.Title,
                message = "Nie udało się odtworzyć utworu TIDAL." });
        };
        _output.PlaybackEnded += (_, e) =>
        {
            lock (_gate)
            {
                if (!ReferenceEquals(_item, e.Item)) return;
                _playing = false;
                _paused = false;
                _item = null;
                _proxyUri = null;
            }
            Publish("playback.ended", new { engine = "files", sessionId = "tidal",
                id = e.Item.Id, title = e.Item.Title, queueContinues = false });
        };
        _output.DurationAvailable += (_, e) =>
        {
            lock (_gate)
            {
                if (!ReferenceEquals(_item, e.Item)) return;
                _duration = e.Duration;
                _pcmConfirmed = true;
                if (e.SampleRateHz > 0) e.Item.SampleRateHz = e.SampleRateHz;
            }
        };
    }

    private void Publish(string name, object data) => _publish?.Invoke(name, data);
    internal void SetPublisher(Action<string, object> publisher) => _publish = publisher;
    internal void ConfigureAudioProcessing(PlaybackAudioSettings settings) =>
        _output.ConfigureAudioProcessing(settings);
    internal void ConfigureOutputDevice(string? deviceId)
    {
        lock (_gate) _deviceId = deviceId;
        _output.ConfigureOutputDevice(deviceId);
    }

    internal object Play(LiteTidalNativePlayRequest request)
    {
        var item = new MediaItem
        {
            Id = request.MediaItemId,
            Title = request.Title,
            Kind = MediaItemKind.Track,
            Source = request.StableSource,
            Duration = request.Duration,
            BitrateKbps = request.BitrateKbps,
            SampleRateHz = request.SampleRateHz,
            IsBitrateEstimated = request.BitrateKbps.HasValue
        };
        int volume;
        bool muted;
        lock (_gate)
        {
            _item = item;
            _proxyUri = request.ProxyUri;
            _duration = request.Duration;
            _quality = request.SourceQualityLabel;
            _pcmConfirmed = false;
            _playing = false;
            _paused = false;
            _rate = 1d;
            volume = _volume;
            muted = _muted;
        }
        try
        {
            _output.PlayTransientFlac(item, request.ProxyUri, request.Duration,
                request.Position, muted ? 0 : volume, 1d);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            lock (_gate)
            {
                if (ReferenceEquals(_item, item))
                {
                    _item = null;
                    _proxyUri = null;
                    _playing = false;
                }
            }
            throw new LiteRequestException("Nie udało się uruchomić utworu TIDAL.");
        }
        return new { ok = true, engine = "files", sessionId = "tidal",
            id = item.Id, title = item.Title, preparing = true };
    }

    internal bool ApplyBitrate(string trackId, int bitrateKbps)
    {
        lock (_gate)
        {
            if (_item?.Id != "tidal:" + trackId) return false;
            _item.BitrateKbps = bitrateKbps;
            _item.IsBitrateEstimated = true;
            return true;
        }
    }

    internal (MediaItem Item, TimeSpan Position, TimeSpan Duration) Timeline()
    {
        MediaItem item;
        TimeSpan duration;
        lock (_gate)
        {
            item = _item ?? throw new LiteRequestException(
                "Najpierw uruchom utwór TIDAL.");
            duration = _duration;
        }
        return (item, _output.Position, duration);
    }

    internal void SeekTo(string expectedItemId, TimeSpan position)
    {
        lock (_gate)
            if (_item?.Id != expectedItemId)
                throw new LiteRequestException(
                    "W trakcie nawigacji zmienił się odtwarzany materiał. Powtórz skrót.");
        try { _output.Seek(position); }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        { throw new LiteRequestException("Nie udało się przewinąć utworu TIDAL."); }
    }

    internal object PauseResume()
    {
        MediaItem item;
        Uri proxy;
        TimeSpan duration;
        int volume;
        double rate;
        bool muted;
        bool resume;
        lock (_gate)
        {
            item = _item ?? throw new LiteRequestException("Najpierw uruchom utwór TIDAL.");
            proxy = _proxyUri ?? throw new LiteRequestException("Najpierw uruchom utwór TIDAL.");
            duration = _duration;
            volume = _volume;
            rate = _rate;
            muted = _muted;
            resume = _paused;
            _paused = !resume;
            _playing = resume;
        }
        if (resume)
        {
            try
            {
                _output.PlayTransientFlac(item, proxy, duration, _output.Position,
                    muted ? 0 : volume, rate);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                lock (_gate) { _paused = true; _playing = false; }
                throw new LiteRequestException("Nie udało się wznowić utworu TIDAL.");
            }
        }
        else _output.Pause();
        return new { paused = !resume, engine = "files", sessionId = "tidal", queue = false };
    }

    internal object Stop()
    {
        _output.Stop();
        lock (_gate)
        {
            _item = null;
            _proxyUri = null;
            _playing = false;
            _paused = false;
        }
        return new { ok = true, engine = "files", sessionId = "tidal",
            queue = false, playing = false };
    }

    internal object Seek(JsonElement args)
    {
        lock (_gate)
            if (_item is null) throw new LiteRequestException("Najpierw uruchom utwór TIDAL.");
        var delta = LiteArgs.ReadDouble(args, "deltaSeconds", double.NaN, -86_400d, 86_400d);
        var absolute = LiteArgs.ReadDouble(args, "positionSeconds", double.NaN, 0d, 86_400d);
        var position = double.IsNaN(absolute)
            ? _output.Position + TimeSpan.FromSeconds(double.IsNaN(delta) ? 0d : delta)
            : TimeSpan.FromSeconds(absolute);
        if (position < TimeSpan.Zero) position = TimeSpan.Zero;
        try { _output.Seek(position); }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        { throw new LiteRequestException("Nie udało się przewinąć utworu TIDAL."); }
        return new { engine = "files", sessionId = "tidal",
            positionSeconds = position.TotalSeconds };
    }

    internal object SetVolume(JsonElement args)
    {
        int volume;
        bool muted;
        lock (_gate)
        {
            volume = LiteArgs.ReadInt(args, "volume", _volume, 0, 100);
            _volume = volume;
            muted = _muted;
        }
        _output.SetVolume(muted ? 0 : volume);
        return new { volume, engine = "files", sessionId = "tidal", queue = false };
    }

    internal object ToggleMute()
    {
        int volume;
        bool muted;
        lock (_gate)
        {
            _muted = !_muted;
            muted = _muted;
            volume = _volume;
        }
        _output.SetVolume(muted ? 0 : volume);
        return new { engine = "files", sessionId = "tidal", muted, volume };
    }

    internal object SetRate(JsonElement args)
    {
        double rate;
        lock (_gate)
        {
            rate = LiteArgs.ReadDouble(args, "rate", _rate, 0.5d, 2.0d);
            _rate = rate;
        }
        _output.SetPlaybackRate(rate);
        return new { rate, engine = "files", sessionId = "tidal", queue = false };
    }

    internal object Status()
    {
        MediaItem? item;
        TimeSpan duration;
        string? quality;
        int volume;
        double rate;
        bool muted;
        bool playing;
        bool paused;
        bool pcmConfirmed;
        lock (_gate)
        {
            item = _item;
            duration = _duration;
            quality = _quality;
            volume = _volume;
            rate = _rate;
            muted = _muted;
            playing = _playing;
            paused = _paused;
            pcmConfirmed = _pcmConfirmed;
        }
        var text = item is null ? "Nic nie jest odtwarzane"
            : quality is not null
                ? LiteTidalNativePlayRequest.FormatPlaybackText(
                    item.Title, quality, item.BitrateKbps,
                    pcmConfirmed ? item.SampleRateHz : null)
                : LitePlaybackStatusText.Format(
                    item.Title, AudioParametersFormatter.FormatCompact(item));
        return new
        {
            engine = "files", sessionId = "tidal", playing, paused,
            preparing = item is not null && _output.IsPreparing, muted,
            id = item?.Id, title = item?.Title, source = (string?)null,
            positionSeconds = item is null ? 0d : _output.Position.TotalSeconds,
            durationSeconds = item is null ? 0d : duration.TotalSeconds,
            volume, rate, bufferedSeconds = 0d, behindLiveSeconds = 0d,
            loadedId = item is null ? null : _output.LoadedItemId,
            currentBroadcastText = (string?)null, currentPlaybackText = text,
            bitrateKbps = item?.BitrateKbps, streamTitle = (string?)null
        };
    }

    internal object SelectOutput(string? deviceId, bool restart)
    {
        ConfigureOutputDevice(deviceId);
        MediaItem? item;
        Uri? proxy;
        TimeSpan duration;
        int volume;
        double rate;
        bool muted;
        bool paused;
        lock (_gate)
        {
            item = _item;
            proxy = _proxyUri;
            duration = _duration;
            volume = _volume;
            rate = _rate;
            muted = _muted;
            paused = _paused;
        }
        var active = item is not null
            && (_output.LoadedItemId is not null || _output.IsPreparing);
        var rebuilt = false;
        if (active && restart && item is not null && proxy is not null)
        {
            var position = _output.Position;
            _output.Stop();
            if (!paused)
            {
                try { _output.PlayTransientFlac(item, proxy, duration, position,
                    muted ? 0 : volume, rate); }
                catch (Exception exception) when (exception is not OutOfMemoryException)
                { throw new LiteRequestException("Nie udało się zmienić wyjścia dźwięku TIDAL."); }
            }
            rebuilt = true;
        }
        var available = AudioOutputDeviceCatalog.IsAvailable(deviceId);
        return new { sessionId = "tidal", deviceId, available, active, rebuilt,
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
            { DiagnosticLog.Error("audio-device", "Nie przeniesiono wyjścia TIDAL.", exception); }
        });
    }

    public void Dispose() => _output.Dispose();
}
