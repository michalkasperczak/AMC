using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Net.Http;
using System.Security.Authentication;
using System.Runtime.InteropServices;
using AccessibleMediaController.Core.Configuration;
using AccessibleMediaController.Core.LocalMedia;
using AccessibleMediaController.Core.Playback;
using AccessibleMediaController.Core.Sessions;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;
using SoundTouch.Net.NAudioSupport;

namespace AccessibleMediaController.Windows.Services;

public sealed class RadioNowPlayingChangedEventArgs(MediaItem item, string? streamTitle) : EventArgs
{
    public MediaItem Item { get; } = item;
    public string? StreamTitle { get; } = streamTitle;
}

public sealed class AudioOutputFallbackEventArgs(MediaItem item, bool paused) : EventArgs
{
    public MediaItem Item { get; } = item;
    public bool Paused { get; } = paused;
}

internal enum RadioAudioSampleOrigin { Playback, Capture }
internal sealed record RadioAudioSampleAnchor(Guid BufferId, Guid SegmentId, long StartByte, long EndByte, RadioAudioSampleOrigin Origin);
internal sealed record RadioAudioSnapshot(byte[] Audio, WaveFormat Format, TimeSpan Duration, RadioAudioSampleAnchor? Anchor = null);
internal sealed record RadioAudioClipBounds(long FirstByte, long LastByte, long SampleStartByte, long SampleEndByte, int BytesPerSecond, int BlockAlign);

/// <summary>
/// Live radio output with an in-memory decoded-audio ring. The decoder works
/// away from the WPF dispatcher, so a slow or broken station cannot freeze the
/// accessible interface. The same ring provides pause and time-shift without
/// creating unbounded temporary files.
/// </summary>
public sealed class RadioMediaOutput(
    int timeshiftMinutes, bool audible = true, string? timeshiftFolder = null,
    bool recordingMonitorBuffer = false)
    : IMediaOutput, IPlaybackRateStateOutput, IDisposable
{
    // Gorna granica bufora transmisji. ZGLOSZENIE Michala 15.09.2026: "10 min
    // to za malo". Dawny limit 256 MB pamieci pozwalal na ~24 minuty i to on,
    // nie ustawienie, obcinal czas. Teraz duzy bufor idzie na dysk, wiec
    // granica moze byc znacznie wyzsza: 8 GB to ~13 godzin dzwieku stereo.
    private const long MaximumTimeshiftBytes = 8L * 1024 * 1024 * 1024;
    private const int MaximumReconnectAttempts = 2;
    private static readonly TimeSpan PreparationTimeout = TimeSpan.FromSeconds(25);
    private static readonly TimeSpan YouTubePreparationTimeout = TimeSpan.FromSeconds(90);
    internal static readonly TimeSpan StreamRecoveryTimeout = TimeSpan.FromSeconds(15);

    internal Func<MediaItem, CancellationToken, Task<string?>>? FindReplacementStream { get; init; }
    internal Action<MediaItem, string>? ReplacementStreamVerified { get; init; }

    internal static TimeSpan ConnectionTimeout(string? source, bool allowRefresh) =>
        YouTubeSourceResolver.IsYouTubeUrl(source) ? YouTubePreparationTimeout
        : allowRefresh ? PreparationTimeout + StreamRecoveryTimeout + TimeSpan.FromSeconds(5)
        : PreparationTimeout;
    private static readonly TimeSpan ReconnectDelay = TimeSpan.FromMilliseconds(750);
    private static readonly TimeSpan StableReceptionInterval = TimeSpan.FromSeconds(20);
    private readonly SynchronizationContext? _synchronizationContext = SynchronizationContext.Current;
    private readonly object _gate = new();
    // Do 12 godzin bufora (byla godzina). Powyzej 24 minut bufor lezy na dysku.
    private readonly int _timeshiftMinutes = Math.Clamp(timeshiftMinutes, 1, 720);
    private readonly string? _timeshiftFolder = string.IsNullOrWhiteSpace(timeshiftFolder)
        ? null : timeshiftFolder;
    private RadioPipeline? _pipeline;
    private CancellationTokenSource? _preparationCancellation;
    private MediaItem? _requestedItem;
    private int _volume = 35;
    // Predkosc odsluchu bufora transmisji (1.0 = normalna).
    private double _playbackRate = 1d;
    private PlaybackTempoAlgorithm _tempoAlgorithm = PlaybackTempoAlgorithm.SoundTouch;
    private string? _outputDeviceId;
    private long _requestVersion;
    private bool _preparing;
    private bool _pauseRequested;
    private bool _pauseAfterOutputDeviceFallback;
    private bool _disposed;

    public event EventHandler<MediaOutputFailedEventArgs>? PlaybackFailed;
    public event EventHandler<MediaPlaybackPreparingEventArgs>? PlaybackPreparing;
    public event EventHandler<MediaPlaybackStartedEventArgs>? PlaybackStarted;
    public event EventHandler<RadioNowPlayingChangedEventArgs>? NowPlayingChanged;
    public event EventHandler<AudioOutputFallbackEventArgs>? OutputDeviceFallback;
    public event EventHandler? RecordingFailed;
    public event EventHandler? NormalTempoResumed;

    public string? LoadedItemId
    {
        get
        {
            lock (_gate) return _pipeline?.Item.Id;
        }
    }

    /// <summary>
    /// Biezaca nazwa audycji albo utworu przekazana przez strumien ICY/HLS.
    /// Zwracamy wyłącznie tekst uzytkowy; identyfikatory dekodera i techniczny
    /// stan potoku pozostaja wewnatrz silnika.
    /// </summary>
    public string? CurrentStreamTitle
    {
        get
        {
            RadioPipeline? pipeline;
            lock (_gate) pipeline = _pipeline;
            return pipeline?.StreamTitle;
        }
    }

    public TimeSpan Position
    {
        get
        {
            lock (_gate) return _pipeline?.Buffer.PlaybackPosition ?? TimeSpan.Zero;
        }
    }

    // Predkosc dziala na buforze transmisji (TimeShift), nie na dzwieku na zywo.
    public string? TempoFallbackReason
    {
        get { lock (_gate) return _pipeline?.TempoStage?.FallbackReason; }
    }

    public bool SupportsPlaybackRate
    {
        get { lock (_gate) return _pipeline?.TempoStage is not null; }
    }

    public void ConfigureOutputDevice(string? deviceId)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _outputDeviceId = string.IsNullOrWhiteSpace(deviceId)
                ? null
                : deviceId.Trim();
        }
    }

    /// <summary>
    /// Controls whether recovery from a disconnected selected endpoint starts
    /// the default output immediately or leaves the stream deliberately paused.
    /// The decoder, time-shift buffer and recording continue in both modes.
    /// </summary>
    public void ConfigureOutputFallbackBehavior(bool pauseAfterFallback)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _pauseAfterOutputDeviceFallback = pauseAfterFallback;
        }
    }

    /// <summary>
    /// Rebuilds only WASAPI output for the current station. The decoder,
    /// time-shift buffer and an active recording remain untouched.
    /// </summary>
    public bool RestartPlaybackOutput()
    {
        RadioPipeline? pipeline;
        string? outputDeviceId;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            pipeline = _pipeline;
            outputDeviceId = _outputDeviceId;
        }
        return pipeline is not null
            && ReplacePlaybackOutput(pipeline, outputDeviceId, announceFallback: true);
    }

    public bool IsPreparing
    {
        get
        {
            lock (_gate) return _preparing;
        }
    }

    /// <summary>
    /// Urządzenie domyślne, na którym gra otwarte wyjście radia, albo null,
    /// gdy wyjścia nie ma, ma wskazane urządzenie lub nie dało się go ustalić.
    /// </summary>
    public string? DefaultOutputEndpointInUse
    {
        get
        {
            RadioPipeline? pipeline;
            lock (_gate) pipeline = _pipeline;
            return pipeline?.DefaultOutputEndpointInUse;
        }
    }

    public bool IsRecording
    {
        get
        {
            lock (_gate) return _pipeline?.Buffer.IsRecording == true;
        }
    }

    public bool CanPauseRecording
    {
        get
        {
            lock (_gate) return _pipeline?.Buffer.CanPauseRecording == true;
        }
    }

    public bool IsRecordingPaused
    {
        get
        {
            lock (_gate) return _pipeline?.Buffer.IsRecordingPaused == true;
        }
    }

    public TimeSpan RecordingDuration
    {
        get
        {
            lock (_gate) return _pipeline?.Buffer.RecordingDuration ?? TimeSpan.Zero;
        }
    }

    public TimeSpan BufferedDuration
    {
        get
        {
            lock (_gate) return _pipeline?.Buffer.BufferedDuration ?? TimeSpan.Zero;
        }
    }

    /// <summary>Earliest position still available in this capture buffer.</summary>
    public TimeSpan EarliestBufferedPosition
    {
        get
        {
            lock (_gate) return _pipeline?.Buffer.EarliestBufferedPosition ?? TimeSpan.Zero;
        }
    }

    /// <summary>End of received audio; unlike playback position it keeps advancing.</summary>
    public TimeSpan CapturedPosition
    {
        get
        {
            lock (_gate) return _pipeline?.Buffer.CapturedPosition ?? TimeSpan.Zero;
        }
    }

    public bool IsRecordingMonitorPaused
    {
        get
        {
            lock (_gate) return _pauseRequested;
        }
    }

    /// <summary>Attach an audio output to an already recording private pipeline.</summary>
    public bool StartRecordingMonitor(int volume, bool startAtLive = true)
    {
        if (!recordingMonitorBuffer) return false;
        RadioPipeline? pipeline;
        string? deviceId;
        lock (_gate)
        {
            if (_disposed || _pipeline?.Buffer.IsRecording != true) return false;
            pipeline = _pipeline;
            // The private recording listener uses the laptop's default output,
            // independent of the station's Cast/Mirror destination.
            deviceId = null;
            _volume = Math.Clamp(volume, 0, 100);
            pipeline.Volume.Volume = _volume / 100f;
            _pauseRequested = false;
        }
        // Start according to the listener preference. The buffer boundary
        // may have moved as older samples are overwritten.
        if (startAtLive) JumpToLive();
        else Seek(pipeline.Buffer.EarliestBufferedPosition);
        if (pipeline.Output is not null)
        {
            ResumeRecordingMonitor();
            return true;
        }
        return ReplacePlaybackOutput(pipeline, deviceId, announceFallback: true);
    }

    public void PauseRecordingMonitor()
    {
        if (recordingMonitorBuffer) Pause();
    }

    public void ResumeRecordingMonitor()
    {
        if (!recordingMonitorBuffer) return;
        RadioPipeline? pipeline;
        lock (_gate)
        {
            if (_disposed || _pipeline?.Buffer.IsRecording != true) return;
            _pauseRequested = false;
            pipeline = _pipeline;
        }
        AudioOutputPauseGuard.Play(pipeline.Output, () =>
        {
            lock (_gate) return _disposed || !ReferenceEquals(_pipeline, pipeline) || _pauseRequested;
        });
    }

    /// <summary>Detach only the listener. Capture and the encoder keep running.</summary>
    public void StopRecordingMonitor()
    {
        if (!recordingMonitorBuffer) return;
        RadioPipeline? pipeline;
        lock (_gate)
        {
            _pauseRequested = true;
            pipeline = _pipeline;
        }
        var lease = pipeline?.TakeOutput();
        if (lease is null) return;
        try { lease.Output.Stop(); } catch (ObjectDisposedException) { }
        lease.Dispose();
    }

    public TimeSpan BehindLive
    {
        get
        {
            lock (_gate) return _pipeline?.Buffer.BehindLive ?? TimeSpan.Zero;
        }
    }

    internal bool TryGetRecentPlaybackAudio(TimeSpan duration, out RadioAudioSnapshot? snapshot)
    {
        lock (_gate)
        {
            if (_pipeline is null)
            {
                snapshot = null;
                return false;
            }
            return _pipeline.Buffer.TryGetRecentPlaybackAudio(duration, out snapshot);
        }
    }

    internal bool TryGetRecentCapturedAudio(TimeSpan duration, out RadioAudioSnapshot? snapshot)
    {
        lock (_gate)
        {
            if (_pipeline is null)
            {
                snapshot = null;
                return false;
            }
            return _pipeline.Buffer.TryGetRecentCapturedAudio(duration, out snapshot);
        }
    }

    internal bool TryGetClipBounds(RadioAudioSampleAnchor anchor, out RadioAudioClipBounds? bounds)
    {
        RadioTimeshiftWaveProvider? buffer;
        lock (_gate) buffer = _pipeline?.Buffer;
        bounds = null;
        return buffer is not null && buffer.TryGetClipBounds(anchor, out bounds);
    }

    internal string SaveClip(RadioAudioSampleAnchor anchor, long firstByte, long lastByte, string path,
        RadioRecordingFormat format = RadioRecordingFormat.Wav)
    {
        RadioTimeshiftWaveProvider buffer;
        lock (_gate) buffer = _pipeline?.Buffer
            ?? throw new InvalidOperationException("Tor tej stacji nie jest już dostępny.");
        return buffer.SaveClip(anchor, firstByte, lastByte, path, format);
    }

    internal static async Task<RadioAudioMetadata?> TryReadStreamMetadataAsync(
        string source,
        TimeSpan timeout)
    {
        if (!IsHttpStream(source)) return null;
        var httpMetadata = await RadioStreamMetadataProbe.TryReadAsync(source, timeout)
            .ConfigureAwait(false);
        if (RadioStreamResolver.IsHlsSource(source)
            || httpMetadata?.BitrateKbps is not null && httpMetadata.SampleRateHz is not null)
        {
            return httpMetadata;
        }
        using var cancellation = new CancellationTokenSource(timeout);
        BassRadioWaveProvider? reader = null;
        try
        {
            reader = await BassRadioWaveProvider.OpenAsync(source, cancellation.Token)
                .ConfigureAwait(false);
            var probe = new byte[16 * 1024];
            _ = reader.Read(probe, 0, probe.Length);
            var detectedBitrate = reader.BitrateKbps ?? httpMetadata?.BitrateKbps;
            return new RadioAudioMetadata(
                detectedBitrate,
                reader.WaveFormat.SampleRate,
                httpMetadata?.Codec,
                httpMetadata?.IsBitrateEstimated == true && reader.BitrateKbps is null);
        }
        catch (Exception exception) when (exception is IOException
            or InvalidDataException
            or NotSupportedException
            or TimeoutException
            or ArgumentException
            or OperationCanceledException)
        {
            return httpMetadata;
        }
        finally
        {
            reader?.Dispose();
        }
    }

    public void Play(MediaItem item, TimeSpan position, int volume, double playbackRate)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!IsHttpStream(item.Source))
        {
            RaisePlaybackFailed(item, "Stacja nie zawiera prawidłowego adresu HTTP lub HTTPS.");
            return;
        }

        RadioPipeline? reusable;
        lock (_gate)
        {
            _requestedItem = item;
            _volume = Math.Clamp(volume, 0, 100);
            _pauseRequested = false;
            reusable = _pipeline is not null
                && string.Equals(_pipeline.Item.Source, item.Source, StringComparison.OrdinalIgnoreCase)
                ? _pipeline
                : null;
        }
        if (reusable is not null)
        {
            reusable.Volume.Volume = _volume / 100f;
            // A removed USB endpoint leaves the old WasapiOut stopped. Merely
            // calling Play on that object is a no-op, which used to make the
            // SAME station silent until another station rebuilt the pipeline.
            // Recreate only the output; keep reception, time-shift and recording.
            var outputRebuilt = false;
            if (reusable.Output?.PlaybackState == PlaybackState.Stopped)
            {
                string? outputDeviceId;
                lock (_gate)
                {
                    outputDeviceId = _outputDeviceId;
                }
                outputRebuilt = ReplacePlaybackOutput(
                    reusable,
                    outputDeviceId,
                    announceFallback: true);
            }
            if (!outputRebuilt)
            {
                AudioOutputPauseGuard.Play(
                    reusable.Output,
                    () =>
                    {
                        lock (_gate)
                        {
                            return _disposed
                                || !ReferenceEquals(_pipeline, reusable)
                                || _pauseRequested;
                        }
                    });
            }
            PublishPipelineStreamTitle(reusable, reusable.StreamTitle);
            RaiseOnCapturedContext(() => PlaybackStarted?.Invoke(
                this,
                new MediaPlaybackStartedEventArgs(item)));
            return;
        }

        RadioPipeline? previous;
        CancellationTokenSource? previousPreparation;
        CancellationTokenSource preparationCancellation;
        long requestVersion;
        lock (_gate)
        {
            previous = DetachPipelineLocked();
            previousPreparation = _preparationCancellation;
            preparationCancellation = new CancellationTokenSource();
            _preparationCancellation = preparationCancellation;
            _preparing = true;
            requestVersion = ++_requestVersion;
        }
        CancelPreparation(previousPreparation);
        if (previous is not null) QueueDisposal(previous);
        RaiseOnCapturedContext(() => NowPlayingChanged?.Invoke(
            this,
            new RadioNowPlayingChangedEventArgs(item, null)));
        DiagnosticLog.Info("radio", $"Łączenie ze stacją: {item.Title}.");
        PlaybackPreparing?.Invoke(this, new MediaPlaybackPreparingEventArgs(item, false));
        _ = Task.Run(() => PrepareAndStartAsync(item, requestVersion, preparationCancellation));
        _ = WatchPreparationTimeoutAsync(
            item,
            requestVersion,
            preparationCancellation,
            ConnectionTimeout(item.Source, FindReplacementStream is not null));
    }

    private async Task PrepareAndStartAsync(
        MediaItem item,
        long requestVersion,
        CancellationTokenSource preparationCancellation)
    {
        RadioPipeline? pipeline = null;
        OpenedRadioReader? openedReader = null;
        AudioOutputDeviceLease? preparedOutputLease = null;
        var previousSource = item.Source!;
        try
        {
            var cancellationToken = preparationCancellation.Token;
            var (initialReader, initialAudio, initialRead, replacement) =
                await OpenInitialStreamAsync(item, cancellationToken).ConfigureAwait(false);
            openedReader = initialReader;
            cancellationToken.ThrowIfCancellationRequested();
            if (replacement is not null) item.Source = replacement;
            var reader = openedReader.Reader;
            var buffer = new RadioTimeshiftWaveProvider(
                reader.WaveFormat,
                _timeshiftMinutes,
                MaximumTimeshiftBytes,
                RaiseRecordingFailed,
                _timeshiftFolder,
                recordingMonitorBuffer);
            buffer.HlsPlayback = audible && openedReader.Reader is FfmpegRadioWaveProvider;
            ApplyDetectedAudioMetadata(item, openedReader);
            buffer.Write(initialAudio, 0, initialRead);
            // Regulacja predkosci dziala TYLKO na buforze transmisji - na zywo
            // przyspieszyc sie nie da, bo dzwieku jeszcze nie ma. SoundTouch
            // zmienia tempo bez zmiany wysokosci glosu (Tempo, nie Rate).
            // ZGLOSZENIE Michala 15.09.2026: "podczas przewijania w czasie
            // sluchania dobrze, jakby dzialala regulacja predkosci w TimeShift".
            //
            // BLAD Z v375 (zgloszenie Michala 15.09.2026: "wiekszosc stacji sie
            // nie otwarza"): SoundTouch przyjmuje WYLACZNIE dzwiek 32-bit IEEE
            // float i przy innym formacie rzuca ArgumentException JUZ W
            // KONSTRUKTORZE ("Input wave provider must be IEEE float").
            // Czesc dekoderow (starsze radio ICY, MediaFoundation) podaje PCM
            // 16-bit, wiec stacja padala przy samym otwieraniu. Regulacja tempa
            // jest dodatkiem - brak wsparcia formatu NIE MOZE blokowac sluchania.
            //
            // POPRAWKA 396: tempo liczy sie ZA buforem, w osobnym etapie
            // TimeshiftTempoStage. Tam PCM 16-bit jest przeliczany na float
            // (dekoder, bufor i nagrywanie zostaja nietkniete), a przy braku
            // zapasu etap sam wraca do 1,0x, zeby nie "przyspieszac ciszy".
            var timeshiftStream = new TimeshiftWaveStream(buffer);
            PlaybackTempoAlgorithm tempoAlgorithm;
            lock (_gate) tempoAlgorithm = _tempoAlgorithm;
            var tempoStage = TimeshiftTempoStage.TryCreate(
                timeshiftStream,
                () => buffer.BehindLive,
                tempoAlgorithm);
            if (tempoStage is not null)
            {
                tempoStage.NormalTempoResumed += TempoStage_NormalTempoResumed;
                double initialRate;
                lock (_gate) initialRate = _playbackRate;
                if (Math.Abs(initialRate - 1d) > 0.001d) tempoStage.SetTempo(initialRate);
            }
            else
            {
                DiagnosticLog.Info(
                    "radio",
                    $"Format {reader.WaveFormat.Encoding} {reader.WaveFormat.BitsPerSample}-bit "
                    + "nie obsługuje regulacji prędkości; stacja gra bez tej regulacji.");
            }
            var volume = new VolumeSampleProvider(
                tempoStage is not null
                    ? tempoStage.ToSampleProvider()
                    : timeshiftStream.ToSampleProvider())
            {
                Volume = Math.Clamp(_volume, 0, 100) / 100f
            };
            if (audible)
            {
                string? outputDeviceId;
                lock (_gate) outputDeviceId = _outputDeviceId;
                preparedOutputLease = AudioOutputDeviceCatalog.CreateInitializedOutput(
                    outputDeviceId,
                    180,
                    output => output.Init(volume));
            }
            var cancellation = new CancellationTokenSource();
            var decoderName = openedReader.DecoderName;
            pipeline = new RadioPipeline(
                item,
                reader,
                openedReader.Lifetime,
                openedReader.Source
                    ?? new ResolvedRadioSource(item.Source!, RadioStreamResolver.IsHlsSource(item.Source!), false),
                buffer,
                tempoStage,
                volume,
                preparedOutputLease,
                cancellation,
                reader as IRadioStreamTitleSource,
                Pipeline_StreamTitleChanged);
            pipeline.AttachOutputStoppedHandler((_, args) =>
                OutputDevicePlaybackStopped(pipeline, args));
            pipeline.StartStreamTitleTracking();
            openedReader = null;
            preparedOutputLease = null;

            lock (_gate)
            {
                if (_disposed
                    || requestVersion != _requestVersion
                    || preparationCancellation.IsCancellationRequested)
                {
                    QueueDisposal(pipeline);
                    return;
                }
                _pipeline = pipeline;
                _preparing = false;
                if (ReferenceEquals(_preparationCancellation, preparationCancellation))
                {
                    _preparationCancellation = null;
                }
            }
            AudioOutputPauseGuard.Play(
                pipeline.Output,
                () =>
                {
                    lock (_gate)
                    {
                        return _disposed
                            || !ReferenceEquals(_pipeline, pipeline)
                            || _pauseRequested;
                    }
                });
            if (replacement is not null) ReplacementStreamVerified?.Invoke(item, previousSource);
            pipeline.CaptureTask = Task.Run(() => CaptureLoopAsync(pipeline), cancellation.Token);
            DiagnosticLog.Info(
                "radio",
                $"Rozpoczęto odbiór: {item.Title}; format {reader.WaveFormat}; dekoder {decoderName}.");
            RaiseOnCapturedContext(() => PlaybackStarted?.Invoke(
                this,
                new MediaPlaybackStartedEventArgs(item)));
            PublishPipelineStreamTitle(pipeline, pipeline.StreamTitle);
        }
        catch (OperationCanceledException)
        {
            preparedOutputLease?.Dispose();
            if (pipeline is not null) QueueDisposal(pipeline);
            lock (_gate)
            {
                if (!_disposed && requestVersion == _requestVersion)
                {
                    _preparing = false;
                }
                if (ReferenceEquals(_preparationCancellation, preparationCancellation))
                {
                    _preparationCancellation = null;
                }
            }
            DiagnosticLog.Info("radio", $"Anulowano nieaktualne łączenie ze stacją: {item.Title}.");
        }
        catch (Exception exception) when (exception is IOException
            or HttpRequestException
            or TaskCanceledException
            or InvalidOperationException
            or InvalidDataException
            or NotSupportedException
            or ArgumentException
            or AuthenticationException
            or COMException
            or InvalidComObjectException)
        {
            preparedOutputLease?.Dispose();
            if (pipeline is not null) QueueDisposal(pipeline);
            var current = false;
            lock (_gate)
            {
                if (!_disposed && requestVersion == _requestVersion)
                {
                    _preparing = false;
                    current = true;
                }
                if (ReferenceEquals(_preparationCancellation, preparationCancellation))
                {
                    _preparationCancellation = null;
                }
            }
            DiagnosticLog.Warning(
                "radio",
                $"Nie udało się otworzyć stacji {item.Title}; "
                + $"błąd {exception.GetType().Name}: {exception.Message}"
                + (exception.InnerException is { } wewnetrzny
                    ? $"; przyczyna {wewnetrzny.GetType().Name}: {wewnetrzny.Message}"
                    : string.Empty)
                + $"; adres {item.Source}.");
            if (current) RaisePlaybackFailed(item, InitialPlaybackFailureMessage(item, exception));
        }
        finally
        {
            try { openedReader?.Lifetime.Dispose(); } catch (Exception) { }
            preparationCancellation.Dispose();
        }
    }

    private async Task<(OpenedRadioReader Reader, byte[] Audio, int Read, string? Replacement)>
        OpenInitialStreamAsync(MediaItem item, CancellationToken cancellationToken)
    {
        var source = item.Source!;
        var find = FindReplacementStream;
        if (find is null || YouTubeSourceResolver.IsYouTubeUrl(source))
        {
            var (reader, audio, read) = await OpenStationAsync(item, cancellationToken).ConfigureAwait(false);
            return (reader, audio, read, null);
        }

        using var originalLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        originalLimit.CancelAfter(PreparationTimeout);
        try
        {
            var (reader, audio, read) = await OpenStationAsync(item, originalLimit.Token).ConfigureAwait(false);
            return (reader, audio, read, null);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested
            && (IsRecoverableRadioException(error) || error is OperationCanceledException))
        {
            using var refreshLimit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            refreshLimit.CancelAfter(StreamRecoveryTimeout);
            try
            {
                var replacement = await find(item, refreshLimit.Token).ConfigureAwait(false);
                if (replacement is not null)
                {
                    var (reader, audio, read) = await OpenAndReadAsync(replacement, refreshLimit.Token, audible)
                        .ConfigureAwait(false);
                    return (reader, audio, read, replacement);
                }
            }
            catch (Exception refreshError) when (!cancellationToken.IsCancellationRequested
                && (IsRecoverableRadioException(refreshError) || refreshError is OperationCanceledException))
            {
                DiagnosticLog.Warning("radio", $"Nowy adres stacji nie zadziałał: {refreshError.GetType().Name}.");
            }
            cancellationToken.ThrowIfCancellationRequested();
            if (error is TimeoutException or OperationCanceledException)
                throw new IOException("Stacja nie odpowiedziała w bezpiecznym czasie.", error);
            throw;
        }
    }

    internal static async Task<bool> CanReadStreamAsync(string address, CancellationToken cancellationToken)
    {
        try
        {
            var (reader, _, _) = await OpenAndReadAsync(address, cancellationToken).ConfigureAwait(false);
            reader.Lifetime.Dispose();
            return true;
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested && IsRecoverableRadioException(error))
        {
            return false;
        }
    }

    private async Task<(OpenedRadioReader Reader, byte[] Audio, int Read)> OpenStationAsync(
        MediaItem item, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(item.RadioBackupSource))
            return await OpenAndReadAsync(item.Source!, token, audible, exact: item.RadioBackupSource is not null).ConfigureAwait(false);

        // Only a verified first audio block counts. A fallback is temporary,
        // never a permanent refresh of a user's station or scheduled address.
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token);
        if (!YouTubeSourceResolver.IsYouTubeUrl(item.Source))
            limit.CancelAfter(TimeSpan.FromSeconds(10));
        try
        {
            return await OpenAndReadAsync(item.Source!, limit.Token, audible, exact: true)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (!token.IsCancellationRequested &&
            (IsRecoverableRadioException(ex) || ex is OperationCanceledException))
        {
            var result = await OpenAndReadAsync(item.RadioBackupSource, token, audible, exact: true)
                .ConfigureAwait(false);
            DiagnosticLog.Info("radio", "Odebrano dźwięk z zapasowego adresu stacji.");
            return result;
        }
    }

    private static int InitialSize(OpenedRadioReader reader, bool forPlayback) =>
        forPlayback && reader.Reader is FfmpegRadioWaveProvider
            ? reader.Reader.WaveFormat.AverageBytesPerSecond * 18 / 25
            : Math.Max(16 * 1024, reader.Reader.WaveFormat.AverageBytesPerSecond / 10);

    private static async Task<(OpenedRadioReader Reader, byte[] Audio, int Read)> OpenAndReadAsync(
        string source, CancellationToken cancellationToken, bool forPlayback = false, bool exact = false)
    {
        var reader = await OpenFirstWorkingReaderAsync(source, cancellationToken, exact).ConfigureAwait(false);
        try
        {
            var audio = new byte[InitialSize(reader, forPlayback)];
            var read = ReadInitialAudio(reader, audio, cancellationToken);
            if (read <= 0)
                throw new EndOfStreamException("Serwer nie przesłał dźwięku po otwarciu strumienia.");
            return (reader, audio, read);
        }
        catch
        {
            try { reader.Lifetime.Dispose(); } catch (Exception) { }
            throw;
        }
    }

    private static async Task<OpenedRadioReader> OpenReaderAsync(
        string source,
        bool isHls,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (isHls)
        {
            var ffmpeg = await FfmpegRadioWaveProvider.TryOpenAsync(
                    source,
                    cancellationToken,
                    forceLiveHls: true)
                .ConfigureAwait(false);
            if (ffmpeg is not null)
            {
                return new OpenedRadioReader(ffmpeg, ffmpeg, "FFmpeg HLS", null, "AAC");
            }
        }
        if (!isHls)
        {
            // Tytuły utworów: Media Foundation z adresu nigdy ich nie podaje,
            // a BASS otwiera AAC dziesiątki sekund. Własne połączenie ICY
            // z dekoderami Windows gra MP3 i AAC równie szybko i z tytułami;
            // gdy serwer go nie przyjmie, zostaje dotychczasowa kolejność.
            var icy = await IcyFrameRadioWaveProvider.TryOpenAsync(source, cancellationToken)
                .ConfigureAwait(false);
            if (icy is not null) return new OpenedRadioReader(icy, icy, $"ICY {icy.Codec}", null, icy.Codec);
        }
        var preferBass = ShouldPreferBass(source, isHls);
        if (preferBass)
        {
            var bass = await TryOpenBassReaderAsync(source, cancellationToken).ConfigureAwait(false);
            if (bass is not null) return bass;
        }
        try
        {
            var mediaFoundation = new MediaFoundationReader(source);
            if (cancellationToken.IsCancellationRequested)
            {
                mediaFoundation.Dispose();
                cancellationToken.ThrowIfCancellationRequested();
            }
            return new OpenedRadioReader(mediaFoundation, mediaFoundation, "systemowy", null, null);
        }
        catch (Exception exception) when (exception is IOException
            or InvalidOperationException
            or NotSupportedException
            or ArgumentException
            or COMException
            or InvalidComObjectException)
        {
            DiagnosticLog.Info(
                "radio",
                $"Dekoder systemowy odrzucił strumień; rozpoznawanie starszego radia ICY "
                + $"({exception.GetType().Name}: {exception.Message}).");

            if (isHls)
            {
                throw new NotSupportedException(
                    "Strumień HLS wymaga zgodnego wariantu albo dodatkowego komponentu dekodera.",
                    exception);
            }

            if (!preferBass)
            {
                var bass = await TryOpenBassReaderAsync(source, cancellationToken).ConfigureAwait(false);
                if (bass is not null) return bass;
            }

            var legacyAudio = await LegacyIcyAudioStream.OpenAsync(source, cancellationToken)
                .ConfigureAwait(false);
            if (legacyAudio.IsOgg)
            {
                var vorbis = new LiveVorbisWaveProvider(legacyAudio);
                return new OpenedRadioReader(
                    vorbis,
                    vorbis,
                    "zgodności ICY OGG/Vorbis",
                    vorbis.BitrateKbps,
                    "Vorbis");
            }
            if (legacyAudio.IsAac)
            {
                legacyAudio.Dispose();
                throw new NotSupportedException(
                    "Starszy strumień ICY AAC wymaga zgodnego wariantu albo dodatkowego komponentu dekodera.");
            }

            legacyAudio.Dispose();
            var legacyMp3 = await LegacyIcyMp3StreamReader.OpenAsync(source, cancellationToken)
                .ConfigureAwait(false);
            return new OpenedRadioReader(
                legacyMp3,
                legacyMp3,
                "zgodności ICY MP3",
                legacyMp3.BitrateKbps,
                "MP3");
        }
    }

    private static async Task<OpenedRadioReader?> TryOpenBassReaderAsync(
        string source,
        CancellationToken cancellationToken)
    {
        if (!BassRadioWaveProvider.IsAvailable || RadioStreamResolver.IsHlsSource(source)) return null;
        try
        {
            var bass = await BassRadioWaveProvider.OpenAsync(source, cancellationToken)
                .ConfigureAwait(false);
            return new OpenedRadioReader(bass, bass, "BASS", bass.BitrateKbps, null);
        }
        catch (Exception exception) when (exception is IOException
            or InvalidDataException
            or NotSupportedException
            or ArgumentException)
        {
            DiagnosticLog.Info(
                "radio",
                $"Dekoder BASS odrzucił strumień; próba pozostałych dekoderów "
                + $"({exception.GetType().Name}: {exception.Message}).");
            return null;
        }
    }

    internal static bool ShouldPreferBass(string source, bool forceHls = false)
    {
        if (!Uri.TryCreate(source, UriKind.Absolute, out var uri)
            || forceHls
            || RadioStreamResolver.IsHlsSource(source))
        {
            return false;
        }

        return uri.AbsolutePath.Contains("/;", StringComparison.Ordinal)
            || uri.Host.Equals("stream3.polskieradio.pl", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("mp3.polskieradio.pl", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("stream.radioemaus.pl", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("emkielce.pl", StringComparison.OrdinalIgnoreCase)
            || uri.Host.Equals("194.181.177.253", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<OpenedRadioReader> OpenFirstWorkingReaderAsync(
        string source,
        CancellationToken cancellationToken, bool exact = false, string? backup = null)
    {
        Exception? lastFailure = null;
        IReadOnlyList<string> candidates = exact ? [source]
            : backup is not null ? (backup.Length > 0 ? [source, backup] : [source])
            : RadioStreamResolver.GetPlaybackCandidates(source);
        for (var index = 0; index < candidates.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var resolved = await RadioStreamResolver.ResolveSourceAsync(candidates[index], cancellationToken)
                    .ConfigureAwait(false);
                var reader = await OpenReaderAsync(resolved.Url, resolved.IsHls, cancellationToken)
                    .ConfigureAwait(false);
                reader = reader with { Source = resolved };
                if (index > 0 || !string.Equals(candidates[index], source, StringComparison.OrdinalIgnoreCase))
                {
                    DiagnosticLog.Info("radio", "Użyto zgodnego wariantu strumienia stacji.");
                }
                return reader;
            }
            catch (Exception exception) when (exception is IOException
                or HttpRequestException
                or TaskCanceledException
                or InvalidOperationException
                or InvalidDataException
                or NotSupportedException
                or TimeoutException
                or ArgumentException
                or AuthenticationException
                or COMException
                or InvalidComObjectException)
            {
                lastFailure = exception;
                if (index + 1 < candidates.Count)
                {
                    DiagnosticLog.Info(
                        "radio",
                        $"Wariant strumienia nie zadziałał; próba następnego "
                        + $"({exception.GetType().Name}: {exception.Message}).");
                }
            }
        }

        throw lastFailure ?? new InvalidDataException("Nie znaleziono obsługiwanego wariantu strumienia.");
    }

    private async Task CaptureLoopAsync(RadioPipeline pipeline)
    {
        var bytes = new byte[Math.Max(
            16 * 1024,
            pipeline.Buffer.WaveFormat.AverageBytesPerSecond / 4)];
        var reconnectAttempts = 0;
        long lastReported = 0;
        var lastCheck = Stopwatch.GetTimestamp();
        var stableSince = Stopwatch.GetTimestamp();
        Exception? finalFailure = null;
        while (!pipeline.Cancellation.IsCancellationRequested)
        {
            try
            {
                var read = pipeline.Read(bytes, 0, bytes.Length);
                if (read <= 0)
                {
                    throw new EndOfStreamException("Serwer zakończył strumień.");
                }
                pipeline.Buffer.Write(bytes, 0, read);
                if (pipeline.Buffer.HlsPlayback && Stopwatch.GetElapsedTime(lastCheck).TotalSeconds >= 30)
                {
                    var total = pipeline.Buffer.MissingBytes;
                    if (total != lastReported)
                    {
                        var ms = (total - lastReported) * 1000d / pipeline.Buffer.WaveFormat.AverageBytesPerSecond;
                        DiagnosticLog.Info("radio", $"HLS: uzupełniono {ms:F1} ms ciszy od ostatniej kontroli.");
                        lastReported = total;
                    }
                    lastCheck = Stopwatch.GetTimestamp();
                }
                if (Stopwatch.GetElapsedTime(stableSince) >= StableReceptionInterval)
                {
                    reconnectAttempts = 0;
                }
            }
            catch (Exception exception) when (pipeline.Cancellation.IsCancellationRequested
                && IsRecoverableRadioException(exception))
            {
                return;
            }
            catch (Exception exception) when (IsRecoverableRadioException(exception))
            {
                reconnectAttempts++;
                if (reconnectAttempts > MaximumReconnectAttempts)
                {
                    finalFailure = exception;
                    break;
                }

                DiagnosticLog.Warning(
                    "radio",
                    $"Odbiór stacji został przerwany: {pipeline.Item.Title}; "
                    + $"automatyczna próba ponownego połączenia {reconnectAttempts} z {MaximumReconnectAttempts}; "
                    + $"błąd {exception.GetType().Name}: {exception.Message}.");
                try
                {
                    await Task.Delay(ReconnectDelay, pipeline.Cancellation.Token).ConfigureAwait(false);
                    OpenedRadioReader? openedReader = null;
                    try
                    {
                        openedReader = await OpenFirstWorkingReaderAsync(
                                pipeline.Item.Source!,
                                pipeline.Cancellation.Token, backup: pipeline.Item.RadioBackupSource)
                            .ConfigureAwait(false);
                        if (!AreCompatibleRadioFormats(
                                pipeline.Buffer.WaveFormat,
                                openedReader.Reader.WaveFormat))
                        {
                            throw new InvalidDataException(
                                "Format stacji zmienił się podczas ponownego połączenia.");
                        }

                        var initialAudio = new byte[InitialSize(openedReader, audible)];
                        var initialRead = ReadInitialAudio(
                            openedReader,
                            initialAudio,
                            pipeline.Cancellation.Token);
                        if (initialRead <= 0)
                        {
                            throw new EndOfStreamException(
                                "Serwer nie przesłał dźwięku po ponownym połączeniu.");
                        }
                        ApplyDetectedAudioMetadata(pipeline.Item, openedReader);
                        if (!pipeline.TryReplaceReader(
                                openedReader.Reader,
                                openedReader.Lifetime,
                                openedReader.Source
                                    ?? new ResolvedRadioSource(
                                        pipeline.Item.Source!,
                                        RadioStreamResolver.IsHlsSource(pipeline.Item.Source!),
                                        false),
                                openedReader.Reader as IRadioStreamTitleSource,
                                out var previousLifetime))
                        {
                            return;
                        }
                        var decoderName = openedReader.DecoderName;
                        openedReader = null;
                        try { previousLifetime?.Dispose(); } catch (Exception) { }
                        pipeline.Buffer.MarkDiscontinuity();
                        pipeline.Buffer.Write(initialAudio, 0, initialRead);
                        PublishPipelineStreamTitle(pipeline, pipeline.StreamTitle);
                        stableSince = Stopwatch.GetTimestamp();
                        DiagnosticLog.Info(
                            "radio",
                            $"Przywrócono odbiór: {pipeline.Item.Title}; dekoder {decoderName}.");
                    }
                    finally
                    {
                        openedReader?.Lifetime.Dispose();
                    }
                }
                catch (OperationCanceledException) when (pipeline.Cancellation.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception reconnectException) when (IsRecoverableRadioException(reconnectException))
                {
                    finalFailure = reconnectException;
                }
            }
        }

        if (pipeline.Cancellation.IsCancellationRequested) return;
        DiagnosticLog.Warning(
            "radio",
            $"Nie udało się przywrócić odbioru: {pipeline.Item.Title}; "
            + $"błąd {finalFailure?.GetType().Name ?? "nieznany"}"
            + (finalFailure is null ? "." : $": {finalFailure.Message}."));
        var detached = false;
        lock (_gate)
        {
            if (!_disposed && ReferenceEquals(_pipeline, pipeline))
            {
                _pipeline = null;
                detached = true;
            }
        }
        if (detached)
        {
            QueueDisposal(pipeline);
            RaisePlaybackFailed(
                pipeline.Item,
                "Połączenie ze stacją zostało przerwane i nie udało się go automatycznie przywrócić.");
        }
        await Task.CompletedTask.ConfigureAwait(false);
    }

    internal static bool AreCompatibleRadioFormats(WaveFormat expected, WaveFormat candidate) =>
        expected.SampleRate == candidate.SampleRate
        && expected.Channels == candidate.Channels
        && expected.BitsPerSample == candidate.BitsPerSample
        && expected.Encoding == candidate.Encoding
        && expected.BlockAlign == candidate.BlockAlign;

    private static int ReadInitialAudio(
        OpenedRadioReader openedReader,
        byte[] buffer,
        CancellationToken cancellationToken)
    {
        using var cancellationRegistration = cancellationToken.Register(
            static state =>
            {
                try { ((IDisposable)state!).Dispose(); }
                catch (Exception) { }
            },
            openedReader.Lifetime);
        try
        {
            var read = 0;
            do
            {
                var chunk = openedReader.Reader.Read(buffer, read, buffer.Length - read);
                cancellationToken.ThrowIfCancellationRequested();
                if (chunk <= 0) break;
                read += chunk;
            } while (openedReader.Reader is FfmpegRadioWaveProvider
                && buffer.Length > openedReader.Reader.WaveFormat.AverageBytesPerSecond / 4
                && read < buffer.Length);
            return read;
        }
        catch (Exception exception) when (cancellationToken.IsCancellationRequested
            && exception is ObjectDisposedException
                or IOException
                or InvalidOperationException
                or COMException
                or InvalidComObjectException)
        {
            throw new OperationCanceledException(
                "Anulowano przygotowywanie nieaktualnej stacji.",
                exception,
                cancellationToken);
        }
    }

    private static bool IsRecoverableRadioException(Exception exception) =>
        exception is ObjectDisposedException
            or IOException
            or EndOfStreamException
            or HttpRequestException
            or TaskCanceledException
            or InvalidDataException
            or InvalidOperationException
            or NotSupportedException
            or TimeoutException
            or AuthenticationException
            or COMException
            or InvalidComObjectException;

    private static string InitialPlaybackFailureMessage(MediaItem item, Exception exception)
    {
        if (!YouTubeSourceResolver.IsYouTubeUrl(item.Source))
        {
            return "Nie udało się odtworzyć tej stacji. Sprawdź adres strumienia lub spróbuj ponownie później.";
        }
        if (exception is TimeoutException)
        {
            return "YouTube nie odpowiedział w bezpiecznym czasie. Spróbuj ponownie później.";
        }
        if (exception is NotSupportedException)
        {
            return "Odtwarzanie transmisji YouTube wymaga składnika yt-dlp. Wybierz Pomoc, Sprawdź składniki: FFmpeg i yt-dlp.";
        }
        if (exception is InvalidDataException
            && (exception.Message.StartsWith("YouTube ", StringComparison.Ordinal)
                || exception.Message.StartsWith("Ten adres YouTube ", StringComparison.Ordinal)))
        {
            return exception.Message;
        }
        return "Nie udało się odtworzyć tej transmisji YouTube. Sprawdź, czy transmisja trwa i jest publiczna.";
    }

    private static void ApplyDetectedAudioMetadata(MediaItem item, OpenedRadioReader reader)
    {
        var detectedBitrate = reader.Reader is BassRadioWaveProvider bass
            ? bass.BitrateKbps ?? reader.BitrateKbps
            : reader.BitrateKbps;
        detectedBitrate = RadioAudioMetadataRules.NormalizeBitrateKbps(
            detectedBitrate ?? reader.Source?.BitrateKbps);
        if (item.BitrateKbps is null && detectedBitrate is not null)
        {
            item.BitrateKbps = detectedBitrate;
            item.IsBitrateEstimated = false;
        }
        if (reader.Reader.WaveFormat.SampleRate > 0)
        {
            item.SampleRateHz = reader.Reader.WaveFormat.SampleRate;
        }
        var detectedCodec = reader.Codec ?? reader.Source?.Codec;
        if (string.IsNullOrWhiteSpace(item.Codec) && !string.IsNullOrWhiteSpace(detectedCodec))
        {
            item.Codec = detectedCodec;
        }
    }

    private async Task WatchPreparationTimeoutAsync(
        MediaItem item,
        long requestVersion,
        CancellationTokenSource preparationCancellation,
        TimeSpan timeout)
    {
        await Task.Delay(timeout).ConfigureAwait(false);
        var timedOut = false;
        lock (_gate)
        {
            if (!_disposed && _preparing && requestVersion == _requestVersion)
            {
                ++_requestVersion;
                _preparing = false;
                if (ReferenceEquals(_preparationCancellation, preparationCancellation))
                {
                    _preparationCancellation = null;
                }
                timedOut = true;
            }
        }
        if (!timedOut) return;
        CancelPreparation(preparationCancellation);
        DiagnosticLog.Warning("radio", $"Przekroczono czas łączenia: {item.Title}.");
        RaisePlaybackFailed(item, "Stacja nie odpowiedziała w bezpiecznym czasie.");
    }

    public void Pause()
    {
        WasapiOut? output;
        lock (_gate)
        {
            _pauseRequested = true;
            output = _pipeline?.Output;
        }
        try
        {
            output?.Pause();
        }
        catch (ObjectDisposedException)
        {
            // A concurrent station or output-device change already detached it.
        }
    }

    public void Stop()
    {
        RadioPipeline? pipeline;
        MediaItem? stoppedItem;
        CancellationTokenSource? preparationCancellation;
        lock (_gate)
        {
            ++_requestVersion;
            _preparing = false;
            _pauseRequested = true;
            preparationCancellation = _preparationCancellation;
            _preparationCancellation = null;
            pipeline = DetachPipelineLocked();
            stoppedItem = pipeline?.Item ?? _requestedItem;
            _requestedItem = null;
        }
        CancelPreparation(preparationCancellation);
        if (pipeline is not null) QueueDisposal(pipeline);
        if (stoppedItem is not null)
        {
            RaiseOnCapturedContext(() => NowPlayingChanged?.Invoke(
                this,
                new RadioNowPlayingChangedEventArgs(stoppedItem, null)));
        }
    }

    public bool TryGetBufferedSeekPosition(int percentage, out TimeSpan position)
    {
        lock (_gate)
        {
            position = TimeSpan.Zero;
            return !_disposed && !_preparing && _pipeline is not null
                && _pipeline.Buffer.TryGetBufferedSeekPosition(percentage, out position);
        }
    }

    public void Seek(TimeSpan position)
    {
        RadioPipeline? pipeline;
        lock (_gate)
        {
            pipeline = _pipeline;
            if (pipeline?.TempoStage is null)
            {
                pipeline?.Buffer.Seek(position);
                return;
            }
        }
        pipeline.TempoStage.Reposition(() => pipeline.Buffer.Seek(position), returnToLive: false);
    }

    public void JumpToLive()
    {
        RadioPipeline? pipeline;
        lock (_gate)
        {
            _playbackRate = 1d;
            pipeline = _pipeline;
            if (pipeline?.TempoStage is null)
            {
                pipeline?.Buffer.JumpToLive();
                return;
            }
        }
        pipeline.TempoStage.Reposition(pipeline.Buffer.JumpToLive, returnToLive: true);
    }

    public int Volume
    {
        get { lock (_gate) return _volume; }
    }

    public void SetVolume(int volume)
    {
        lock (_gate)
        {
            _volume = Math.Clamp(volume, 0, 100);
            if (_pipeline is not null) _pipeline.Volume.Volume = _volume / 100f;
        }
    }

    /// <summary>
    /// Ustawia algorytm tempa uzywany w buforze transmisji. Zmiana dotyczy
    /// nastepnego uruchomienia stacji - nie przebudowujemy grajacego toru.
    /// </summary>
    public void ConfigureTempoAlgorithm(PlaybackTempoAlgorithm algorithm)
    {
        lock (_gate) _tempoAlgorithm = algorithm;
    }

    public void SetPlaybackRate(double playbackRate)
    {
        // ZGLOSZENIE Michala 15.09.2026: regulacja predkosci ma dzialac w
        // buforze transmisji (TimeShift). Na zywo przyspieszyc sie nie da - tam
        // dzwieku jeszcze nie ma - ale gdy sluchasz z opoznieniem, szybsze
        // tempo pozwala dogonic transmisje na zywo.
        //
        // SoundTouch zmienia TEMPO, nie wysokosc glosu, wiec mowa nie brzmi jak
        // myszka Miki.
        var resolved = Math.Clamp(playbackRate, 0.50d, 2.00d);
        RadioPipeline? pipeline;
        lock (_gate)
        {
            _playbackRate = resolved;
            pipeline = _pipeline;
        }
        if (pipeline is null) return;
        // Etap obsluguje float32 i PCM16. Inne formaty zachowuja zwykly tor
        // odtwarzania bez zmiany tempa.
        if (pipeline.TempoStage is null)
        {
            DiagnosticLog.Info(
                "radio-playback",
                "Format dźwięku tej stacji nie obsługuje regulacji prędkości.");
            return;
        }
        try
        {
            pipeline.TempoStage.SetTempo(resolved);
            var actual = pipeline.TempoStage.EffectiveTempo;
            lock (_gate)
            {
                if (ReferenceEquals(_pipeline, pipeline)) _playbackRate = actual;
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException
            or ObjectDisposedException)
        {
            DiagnosticLog.Error(
                "radio-playback",
                "Nie udało się zmienić prędkości odtwarzania bufora transmisji.",
                exception);
        }
    }

    /// <summary>
    /// Tempo FAKTYCZNIE stosowane do dzwieku, a nie samo zyczenie uzytkownika.
    /// Zwraca 1,0 gdy nic nie gra, gdy format nie ma regulacji tempa oraz gdy
    /// etap sam wrocil do normy po dogonieniu czola transmisji - dzieki temu
    /// sesja moze powiedziec prawde zamiast powtarzac zapamietana wartosc.
    /// </summary>
    public double PlaybackRate
    {
        get
        {
            RadioPipeline? pipeline;
            lock (_gate) pipeline = _pipeline;
            if (pipeline?.TempoStage is null) return 1d;
            try { return pipeline.TempoStage.EffectiveTempo; }
            catch (ObjectDisposedException) { return 1d; }
        }
    }

    public string StartRecording(
        string folder,
        RadioRecordingFormat format = RadioRecordingFormat.Mp3,
        int bitRateKbps = RadioMp3Recorder.DesiredBitRate / 1000,
        string? preferredBaseName = null)
    {
        lock (_gate)
        {
            if (_pipeline is null) throw new InvalidOperationException("Najpierw uruchom stację.");
            if (_pipeline.Buffer.IsRecording) throw new InvalidOperationException("Nagrywanie już trwa.");
            Directory.CreateDirectory(folder);
            var safeName = string.Concat(_pipeline.Item.Title.Select(character =>
                Path.GetInvalidFileNameChars().Contains(character) ? '_' : character)).Trim();
            if (safeName.Length == 0) safeName = "Radio";
            DeleteStalePartialRecordings(folder);
            var recordingSource = _pipeline.ResolvedSource.Url;
            if (format == RadioRecordingFormat.Original)
            {
                // Use the direct source that is already feeding this pipeline.
                // For YouTube this is a temporary signed URL held only in
                // memory; the stable page address remains in the Library.
            }
            var originalTarget = format == RadioRecordingFormat.Original
                ? RadioOriginalStreamRecorder.Describe(
                    recordingSource,
                    _pipeline.Item.Codec)
                : null;
            var extension = originalTarget?.Extension
                ?? RadioMp3Recorder.RecordingExtension(format);
            var baseName = string.IsNullOrWhiteSpace(preferredBaseName)
                ? $"{safeName} - {DateTime.Now:yyyy-MM-dd HH-mm-ss}"
                : RadioRecordingFileNameTemplate.SanitizeBaseName(preferredBaseName);
            var path = UniqueRecordingPath(
                folder,
                baseName,
                extension);
            _pipeline.Buffer.StartRecording(
                path,
                format,
                bitRateKbps,
                recordingSource,
                originalTarget);
            DiagnosticLog.Info("radio-recording", $"Rozpoczęto nagrywanie: {path}.");
            return path;
        }
    }

    public string? StopRecording()
    {
        lock (_gate)
        {
            var path = _pipeline?.Buffer.StopRecording();
            if (path is not null) DiagnosticLog.Info("radio-recording", $"Zakończono nagrywanie: {path}.");
            return path;
        }
    }

    public void RenameRecording(string path)
    {
        lock (_gate)
        {
            if (_pipeline?.Buffer.IsRecording != true)
                throw new InvalidOperationException("Nagranie już się zakończyło.");
            _pipeline.Buffer.RenameRecording(path);
        }
    }

    public void PauseRecording()
    {
        lock (_gate)
        {
            if (_pipeline?.Buffer.IsRecording != true)
                throw new InvalidOperationException("Nagrywanie jeszcze się nie rozpoczęło.");
            _pipeline.Buffer.PauseRecording();
        }
    }

    public void ResumeRecording()
    {
        lock (_gate)
        {
            if (_pipeline?.Buffer.IsRecording != true)
                throw new InvalidOperationException("Nagrywanie jeszcze się nie rozpoczęło.");
            _pipeline.Buffer.ResumeRecording();
        }
    }

    private RadioPipeline? DetachPipelineLocked()
    {
        var pipeline = _pipeline;
        _pipeline = null;
        return pipeline;
    }

    private static bool IsHttpStream(string? source)
    {
        if (MediaSourceAccessPolicy.Classify(source).Kind
            != MediaSourceAccessKind.NetworkStream)
        {
            return false;
        }

        return Uri.TryCreate(source, UriKind.Absolute, out var uri)
            && uri.Scheme is "http" or "https";
    }

    private static string UniqueRecordingPath(string folder, string baseName, string extension)
    {
        var path = Path.Combine(folder, baseName + extension);
        for (var suffix = 2; File.Exists(path) || File.Exists(path + ".amc-partial"); suffix++)
        {
            path = Path.Combine(folder, $"{baseName} ({suffix}){extension}");
        }
        return path;
    }

    private static void DeleteStalePartialRecordings(string folder)
    {
        try
        {
            foreach (var path in Directory.EnumerateFiles(folder, "*.amc-partial"))
            {
                if (File.GetLastWriteTimeUtc(path) < DateTime.UtcNow.AddDays(-1)) File.Delete(path);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            DiagnosticLog.Warning(
                "radio-recording",
                $"Nie można uprzątnąć starego pliku tymczasowego; "
                + $"błąd {exception.GetType().Name}: {exception.Message}.");
        }
    }

    private static void QueueDisposal(RadioPipeline pipeline) =>
        _ = Task.Run(() => pipeline.Dispose());

    private static void CancelPreparation(CancellationTokenSource? cancellation)
    {
        if (cancellation is null) return;
        try { cancellation.Cancel(); }
        catch (ObjectDisposedException) { }
    }

    private void RaisePlaybackFailed(MediaItem item, string message) =>
        RaiseOnCapturedContext(() =>
        {
            lock (_gate)
            {
                if (_disposed
                    || !string.Equals(_requestedItem?.Id, item.Id, StringComparison.Ordinal))
                {
                    return;
                }
            }
            NowPlayingChanged?.Invoke(this, new RadioNowPlayingChangedEventArgs(item, null));
            PlaybackFailed?.Invoke(this, new MediaOutputFailedEventArgs(item, message));
        });

    private void Pipeline_StreamTitleChanged(RadioPipeline pipeline, string? streamTitle) =>
        PublishPipelineStreamTitle(pipeline, streamTitle);

    private void PublishPipelineStreamTitle(RadioPipeline pipeline, string? streamTitle)
    {
        RaiseOnCapturedContext(() =>
        {
            lock (_gate)
            {
                if (_disposed || !ReferenceEquals(_pipeline, pipeline)) return;
            }
            NowPlayingChanged?.Invoke(
                this,
                new RadioNowPlayingChangedEventArgs(pipeline.Item, streamTitle));
        });
    }

    private void OutputDevicePlaybackStopped(RadioPipeline pipeline, StoppedEventArgs args)
    {
        if (args.Exception is null
            || !AudioOutputDeviceCatalog.IsDevicePlaybackFailure(args.Exception))
        {
            return;
        }
        lock (_gate)
        {
            if (_disposed || !ReferenceEquals(_pipeline, pipeline)) return;
        }

        DiagnosticLog.Warning(
            "audio-device",
            $"Wyjście radia zostało odłączone; przełączanie na domyślne. "
            + $"Błąd {args.Exception.GetType().Name}: {args.Exception.Message}");
        _ = Task.Run(() =>
        {
            ReplacePlaybackOutput(
                pipeline,
                outputDeviceId: null,
                announceFallback: true,
                failedDevice: true);
        });
    }

    private bool ReplacePlaybackOutput(
        RadioPipeline pipeline,
        string? outputDeviceId,
        bool announceFallback,
        bool failedDevice = false)
    {
        if (!pipeline.TryBeginOutputRecovery()) return false;
        AudioOutputDeviceLease? replacement = null;
        try
        {
            lock (_gate)
            {
                if (_disposed || !ReferenceEquals(_pipeline, pipeline)) return false;
            }

            replacement = AudioOutputDeviceCatalog.CreateInitializedOutput(
                outputDeviceId,
                180,
                output => output.Init(pipeline.Volume));
            if (!pipeline.TryReplaceOutput(replacement, out var previous)) return false;
            replacement = null;
            previous?.Dispose();

            bool remainPaused;
            lock (_gate)
            {
                if (_disposed || !ReferenceEquals(_pipeline, pipeline)) return false;
                remainPaused = _pauseRequested
                    || (failedDevice && _pauseAfterOutputDeviceFallback);
                if (remainPaused) _pauseRequested = true;
            }
            if (!remainPaused)
            {
                AudioOutputPauseGuard.Play(
                    pipeline.Output,
                    () =>
                    {
                        lock (_gate)
                        {
                            return _disposed
                                || !ReferenceEquals(_pipeline, pipeline)
                                || _pauseRequested;
                        }
                    });
            }

            var usedFallback = pipeline.OutputUsesDefaultDevice
                && (failedDevice || !string.IsNullOrWhiteSpace(outputDeviceId));
            if (announceFallback && usedFallback)
            {
                RaiseOnCapturedContext(() => OutputDeviceFallback?.Invoke(
                    this,
                    new AudioOutputFallbackEventArgs(pipeline.Item, remainPaused)));
            }
            return true;
        }
        catch (Exception exception) when (AudioOutputDeviceCatalog.IsDevicePlaybackFailure(exception))
        {
            DiagnosticLog.Error(
                "audio-device",
                $"Nie udało się odbudować wyjścia radia: {pipeline.Item.Title}.",
                exception);
            if (failedDevice)
            {
                RaisePlaybackFailed(
                    pipeline.Item,
                    "Urządzenie audio zostało odłączone i nie udało się uruchomić wyjścia domyślnego.");
            }
            return false;
        }
        finally
        {
            replacement?.Dispose();
            pipeline.EndOutputRecovery();
        }
    }

    private void RaiseRecordingFailed(Exception exception)
    {
        DiagnosticLog.Error(
            "radio-recording",
            "Nagrywanie radia zostało przerwane, ale odtwarzanie jest kontynuowane.",
            exception);
        RaiseOnCapturedContext(() => RecordingFailed?.Invoke(this, EventArgs.Empty));
    }

    private void TempoStage_NormalTempoResumed(object? sender, EventArgs e)
    {
        if (sender is not TimeshiftTempoStage stage) return;
        RaiseOnCapturedContext(() =>
        {
            lock (_gate)
            {
                if (_disposed || !ReferenceEquals(_pipeline?.TempoStage, stage)
                    || Math.Abs(stage.EffectiveTempo - 1d) > 0.001d) return;
                _playbackRate = 1d;
            }
            NormalTempoResumed?.Invoke(this, EventArgs.Empty);
        });
    }

    private void RaiseOnCapturedContext(Action action)
    {
        if (_synchronizationContext is null || SynchronizationContext.Current == _synchronizationContext)
        {
            action();
            return;
        }
        _synchronizationContext.Post(_ => action(), null);
    }

    public void Dispose()
    {
        RadioPipeline? pipeline;
        CancellationTokenSource? preparationCancellation;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            ++_requestVersion;
            _preparing = false;
            _pauseRequested = true;
            preparationCancellation = _preparationCancellation;
            _preparationCancellation = null;
            pipeline = DetachPipelineLocked();
        }
        CancelPreparation(preparationCancellation);
        pipeline?.Dispose();
    }

    private sealed class RadioPipeline(
        MediaItem item,
        IWaveProvider reader,
        IDisposable readerLifetime,
        ResolvedRadioSource resolvedSource,
        RadioTimeshiftWaveProvider buffer,
        TimeshiftTempoStage? tempoStage,
        VolumeSampleProvider volume,
        AudioOutputDeviceLease? outputLease,
        CancellationTokenSource cancellation,
        IRadioStreamTitleSource? streamTitleSource,
        Action<RadioPipeline, string?> streamTitleChanged) : IDisposable
    {
        private readonly object _readerGate = new();
        private readonly object _outputGate = new();
        private IWaveProvider _reader = reader;
        private IDisposable? _readerLifetime = readerLifetime;
        private ResolvedRadioSource _resolvedSource = resolvedSource;
        private IRadioStreamTitleSource? _streamTitleSource = streamTitleSource;
        private readonly Action<RadioPipeline, string?> _streamTitleChanged = streamTitleChanged;
        private AudioOutputDeviceLease? _outputLease = outputLease;
        private EventHandler<StoppedEventArgs>? _outputStoppedHandler;
        private int _outputRecovery;
        private int _disposed;
        public string? StreamTitle
        {
            get
            {
                lock (_readerGate) return _streamTitleSource?.StreamTitle;
            }
        }
        public MediaItem Item { get; } = item;
        public ResolvedRadioSource ResolvedSource
        {
            get
            {
                lock (_readerGate) return _resolvedSource;
            }
        }
        public RadioTimeshiftWaveProvider Buffer { get; } = buffer;
        public TimeshiftTempoStage? TempoStage { get; } = tempoStage;
        public VolumeSampleProvider Volume { get; } = volume;
        public WasapiOut? Output
        {
            get
            {
                lock (_outputGate) return _outputLease?.Output;
            }
        }
        public bool OutputUsesDefaultDevice
        {
            get
            {
                lock (_outputGate) return _outputLease?.UsesDefaultDevice ?? true;
            }
        }
        public string? DefaultOutputEndpointInUse
        {
            get
            {
                lock (_outputGate)
                {
                    return _outputLease is { UsesDefaultDevice: true } lease ? lease.EndpointId : null;
                }
            }
        }
        public CancellationTokenSource Cancellation { get; } = cancellation;
        public Task? CaptureTask { get; set; }

        public void AttachOutputStoppedHandler(EventHandler<StoppedEventArgs> handler)
        {
            ArgumentNullException.ThrowIfNull(handler);
            lock (_outputGate)
            {
                if (Volatile.Read(ref _disposed) != 0) return;
                if (_outputStoppedHandler is not null && _outputLease is not null)
                {
                    _outputLease.Output.PlaybackStopped -= _outputStoppedHandler;
                }
                _outputStoppedHandler = handler;
                if (_outputLease is not null)
                {
                    _outputLease.Output.PlaybackStopped += handler;
                }
            }
        }

        public bool TryBeginOutputRecovery() =>
            Volatile.Read(ref _disposed) == 0
            && Interlocked.CompareExchange(ref _outputRecovery, 1, 0) == 0;

        public void EndOutputRecovery() => Interlocked.Exchange(ref _outputRecovery, 0);

        public bool TryReplaceOutput(
            AudioOutputDeviceLease replacement,
            out AudioOutputDeviceLease? previous)
        {
            ArgumentNullException.ThrowIfNull(replacement);
            lock (_outputGate)
            {
                if (Volatile.Read(ref _disposed) != 0)
                {
                    previous = null;
                    return false;
                }
                previous = _outputLease;
                if (previous is not null && _outputStoppedHandler is not null)
                {
                    previous.Output.PlaybackStopped -= _outputStoppedHandler;
                }
                _outputLease = replacement;
                if (_outputStoppedHandler is not null)
                {
                    replacement.Output.PlaybackStopped += _outputStoppedHandler;
                }
                return true;
            }
        }

        public AudioOutputDeviceLease? TakeOutput()
        {
            lock (_outputGate)
            {
                var previous = _outputLease;
                if (previous is not null && _outputStoppedHandler is not null)
                    previous.Output.PlaybackStopped -= _outputStoppedHandler;
                _outputLease = null;
                return previous;
            }
        }

        public void StartStreamTitleTracking()
        {
            if (_streamTitleSource is not null)
            {
                _streamTitleSource.StreamTitleChanged += StreamTitleSource_StreamTitleChanged;
            }
        }

        public int Read(byte[] target, int offset, int count)
        {
            var current = Volatile.Read(ref _reader);
            return current.Read(target, offset, count);
        }

        public bool TryReplaceReader(
            IWaveProvider replacement,
            IDisposable replacementLifetime,
            ResolvedRadioSource replacementSource,
            IRadioStreamTitleSource? replacementStreamTitleSource,
            out IDisposable? previousLifetime)
        {
            lock (_readerGate)
            {
                if (Volatile.Read(ref _disposed) != 0)
                {
                    previousLifetime = null;
                    return false;
                }
                previousLifetime = _readerLifetime;
                if (_streamTitleSource is not null)
                {
                    _streamTitleSource.StreamTitleChanged -= StreamTitleSource_StreamTitleChanged;
                }
                Volatile.Write(ref _reader, replacement);
                _readerLifetime = replacementLifetime;
                _resolvedSource = replacementSource;
                _streamTitleSource = replacementStreamTitleSource;
                if (_streamTitleSource is not null)
                {
                    _streamTitleSource.StreamTitleChanged += StreamTitleSource_StreamTitleChanged;
                }
                return true;
            }
        }

        private void StreamTitleSource_StreamTitleChanged(
            object? sender,
            RadioStreamTitleChangedEventArgs e) =>
            _streamTitleChanged(this, e.StreamTitle);

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            Cancellation.Cancel();
            IDisposable? currentLifetime;
            AudioOutputDeviceLease? currentOutput;
            lock (_readerGate)
            {
                if (_streamTitleSource is not null)
                {
                    _streamTitleSource.StreamTitleChanged -= StreamTitleSource_StreamTitleChanged;
                    _streamTitleSource = null;
                }
                currentLifetime = _readerLifetime;
                _readerLifetime = null;
            }
            lock (_outputGate)
            {
                currentOutput = _outputLease;
                if (currentOutput is not null && _outputStoppedHandler is not null)
                {
                    currentOutput.Output.PlaybackStopped -= _outputStoppedHandler;
                }
                _outputStoppedHandler = null;
                _outputLease = null;
            }
            try { Buffer.StopRecording(); }
            catch (Exception exception)
            {
                DiagnosticLog.Error(
                    "radio-recording",
                    "Nie udało się zakończyć nagrania podczas zamykania stacji.",
                    exception);
            }
            try { currentOutput?.Output.Stop(); } catch (Exception) { }
            // Zwolnienie bufora transmisji USUWA plik na dysku (gdy bufor jest
            // duzy i lezy w pliku). Bez tego pliki odkladalyby sie przy kazdej
            // zmianie stacji - dokladnie to, o co pytal Michal 15.09.2026.
            try { TempoStage?.Dispose(); } catch (Exception) { }
            try { Buffer.Dispose(); } catch (Exception) { }
            try { currentLifetime?.Dispose(); } catch (Exception) { }
            try { currentOutput?.Dispose(); } catch (Exception) { }
            Cancellation.Dispose();
        }
    }

    private sealed record OpenedRadioReader(
        IWaveProvider Reader,
        IDisposable Lifetime,
        string DecoderName,
        int? BitrateKbps,
        string? Codec,
        ResolvedRadioSource? Source = null);

    /// <summary>
    /// Pierscieniowy magazyn bufora transmisji. ZGLOSZENIE Michala 15.09.2026:
    /// "TimeShift, znaczne zwiekszenie czasu, 10 min to za malo".
    ///
    /// PRZYCZYNA, dla ktorej czas nie dal sie zwiekszyc: bufor byl zwyklou
    /// tablica w PAMIECI, obcinana twardym limitem 256 MB. Godzina dzwieku
    /// stereo 44,1 kHz to ~600 MB, wiec limit pamieci pozwalal na najwyzej
    /// ~24 minuty niezaleznie od ustawienia.
    ///
    /// Dlatego duze bufory ida teraz na DYSK, przez plik odwzorowany w pamieci
    /// (MemoryMappedFile). System sam trzyma w RAM tylko uzywany fragment, wiec
    /// kilkugodzinny bufor nie zjada pamieci. Male bufory zostaja w tablicy -
    /// nie ma po co tworzyc pliku dla kilku minut.
    /// </summary>
    private sealed class TimeshiftRingStorage : IDisposable
    {
        // Do tego rozmiaru trzymamy bufor w pamieci - plik nie oplaca sie.
        private const long InMemoryLimitBytes = 64L * 1024 * 1024;

        private readonly byte[]? _memory;
        private readonly MemoryMappedFile? _file;
        private readonly MemoryMappedViewAccessor? _view;
        private readonly string? _filePath;

        public TimeshiftRingStorage(long capacity, string? folder)
        {
            Length = capacity;
            if (capacity <= InMemoryLimitBytes)
            {
                _memory = new byte[capacity];
                OnDisk = false;
                return;
            }

            try
            {
                // Plik ginie razem z uchwytem (DeleteOnClose), wiec nawet po
                // zabiciu programu nie zostaje po nim smiec przy nastepnym
                // starcie systemu.
                _filePath = Path.Combine(
                    folder ?? Path.GetTempPath(),
                    "AMC-timeshift-" + Guid.NewGuid().ToString("N") + ".buf");
                var stream = new FileStream(
                    _filePath,
                    FileMode.CreateNew,
                    FileAccess.ReadWrite,
                    FileShare.None,
                    4096,
                    FileOptions.DeleteOnClose);
                _file = MemoryMappedFile.CreateFromFile(
                    stream,
                    mapName: null,
                    capacity,
                    MemoryMappedFileAccess.ReadWrite,
                    HandleInheritability.None,
                    leaveOpen: false);
                _view = _file.CreateViewAccessor(0, capacity, MemoryMappedFileAccess.ReadWrite);
                OnDisk = true;
            }
            catch (Exception exception) when (exception is IOException
                or UnauthorizedAccessException
                or NotSupportedException
                or ArgumentException)
            {
                // Brak miejsca albo brak praw do wybranego folderu nie moze
                // przerwac sluchania radia. Nie wracamy po cichu na dysk C:
                // schodzimy do 64 MB bufora w pamieci i zapisujemy ostrzezenie.
                DiagnosticLog.Warning(
                    "radio-timeshift",
                    "Nie udało się utworzyć bufora na dysku; użyto krótszego bufora w pamięci. "
                    + exception.Message);
                try { _view?.Dispose(); } catch (Exception) { }
                try { _file?.Dispose(); } catch (Exception) { }
                _view = null;
                _file = null;
                _filePath = null;
                Length = Math.Min(capacity, InMemoryLimitBytes);
                _memory = new byte[Length];
                OnDisk = false;
            }
        }

        public long Length { get; }

        public bool OnDisk { get; }

        public void Write(byte[] source, int sourceOffset, long ringOffset, int count)
        {
            if (_memory is not null)
            {
                Buffer.BlockCopy(source, sourceOffset, _memory, (int)ringOffset, count);
                return;
            }
            _view!.WriteArray(ringOffset, source, sourceOffset, count);
        }

        public void Read(long ringOffset, byte[] destination, int destinationOffset, int count)
        {
            if (_memory is not null)
            {
                Buffer.BlockCopy(_memory, (int)ringOffset, destination, destinationOffset, count);
                return;
            }
            _view!.ReadArray(ringOffset, destination, destinationOffset, count);
        }

        public void Dispose()
        {
            try { _view?.Flush(); } catch (Exception) { }
            try { _view?.Dispose(); } catch (Exception) { }
            try { _file?.Dispose(); } catch (Exception) { }
            if (_filePath is not null)
            {
                // DeleteOnClose zwykle wystarcza; to tylko zabezpieczenie.
                try { if (File.Exists(_filePath)) File.Delete(_filePath); } catch (Exception) { }
            }
        }
    }

    /// <summary>
    /// Przejsciowka, ktora podaje bufor transmisji jako WaveStream. SoundTouch
    /// (uzywany do regulacji predkosci) wymaga WaveStream, a bufor jest
    /// IWaveProvider. Strumien jest nieskonczony - dlatego dlugosc jest podana
    /// jako bardzo duza, a przewijanie samym SoundTouchem jest niedozwolone;
    /// po buforze przewija sie metoda Seek bufora.
    /// </summary>
    private sealed class TimeshiftWaveStream(RadioTimeshiftWaveProvider buffer) : WaveStream
    {
        public override WaveFormat WaveFormat => buffer.WaveFormat;

        public override long Length => long.MaxValue;

        public override long Position { get; set; }

        public override int Read(byte[] destination, int offset, int count)
        {
            var read = buffer.Read(destination, offset, count);
            Position += read;
            return read;
        }
    }

    private sealed class RadioTimeshiftWaveProvider : IWaveProvider, IDisposable
    {
        private readonly object _gate = new();
        private readonly TimeshiftRingStorage _ring;
        private readonly int _blockAlign;
        private readonly Action<Exception> _recordingFailed;
        private readonly bool _recordedOnly;
        private readonly Guid _bufferId = Guid.NewGuid();
        private readonly List<(long StartByte, Guid Id)> _segments = new() { (0, Guid.NewGuid()) };
        private long _totalWritten;
        private long _readPosition;
        private IRadioRecorder? _recording;
        private string? _recordingPath;
        private bool _disposed;

        public RadioTimeshiftWaveProvider(
            WaveFormat waveFormat,
            int minutes,
            long maximumBytes,
            Action<Exception> recordingFailed,
            string? timeshiftFolder,
            bool recordedOnly)
        {
            WaveFormat = waveFormat;
            _recordingFailed = recordingFailed;
            _recordedOnly = recordedOnly;
            _blockAlign = Math.Max(1, waveFormat.BlockAlign);
            var requested = (long)waveFormat.AverageBytesPerSecond * Math.Max(1, minutes) * 60;
            var capacity = Math.Min(maximumBytes, Math.Max(waveFormat.AverageBytesPerSecond * 5L, requested));
            capacity -= capacity % _blockAlign;
            _ring = new TimeshiftRingStorage(
                Math.Max(_blockAlign, capacity), timeshiftFolder);
        }

        public RadioTimeshiftWaveProvider(
            WaveFormat waveFormat,
            int minutes,
            long maximumBytes,
            Action<Exception> recordingFailed,
            string? timeshiftFolder)
            : this(waveFormat, minutes, maximumBytes, recordingFailed,
                timeshiftFolder, recordedOnly: false)
        {
        }

        public RadioTimeshiftWaveProvider(
            WaveFormat waveFormat,
            int minutes,
            long maximumBytes,
            Action<Exception> recordingFailed)
            : this(waveFormat, minutes, maximumBytes, recordingFailed,
                timeshiftFolder: null, recordedOnly: false)
        {
        }

        /// <summary>Czy bufor lezy na dysku (duzy) czy w pamieci (maly).</summary>
        public bool BufferOnDisk => _ring.OnDisk;
        internal bool HlsPlayback { get; set; }
        private long _missingBytes;
        internal long MissingBytes => Interlocked.Read(ref _missingBytes);

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
                _ring.Dispose();
            }
        }

        public void MarkDiscontinuity()
        {
            lock (_gate)
            {
                var segment = (_totalWritten, Guid.NewGuid());
                if (_segments[^1].StartByte == _totalWritten) _segments[^1] = segment;
                else _segments.Add(segment);
            }
        }

        public WaveFormat WaveFormat { get; }

        public bool IsRecording
        {
            get
            {
                lock (_gate) return _recording is not null;
            }
        }

        public bool CanPauseRecording
        {
            get
            {
                lock (_gate) return _recording?.CanPause == true;
            }
        }

        public bool IsRecordingPaused
        {
            get
            {
                lock (_gate) return _recording?.IsPaused == true;
            }
        }

        public TimeSpan RecordingDuration
        {
            get
            {
                lock (_gate) return _recording?.RecordedDuration ?? TimeSpan.Zero;
            }
        }

        public TimeSpan PlaybackPosition
        {
            get
            {
                lock (_gate) return BytesToTime(_readPosition);
            }
        }

        public TimeSpan BufferedDuration
        {
            get
            {
                lock (_gate) return BytesToTime(Math.Min(_totalWritten, _ring.Length));
            }
        }

        public TimeSpan CapturedPosition
        {
            get { lock (_gate) return BytesToTime(_totalWritten); }
        }

        public TimeSpan EarliestBufferedPosition
        {
            get { lock (_gate) return BytesToTime(Math.Max(0, _totalWritten - _ring.Length)); }
        }

        public TimeSpan BehindLive
        {
            get
            {
                lock (_gate) return BytesToTime(Math.Max(0, _totalWritten - _readPosition));
            }
        }

        public void Write(byte[] buffer, int offset, int count)
        {
            count -= count % _blockAlign;
            if (count <= 0) return;
            if (count > _ring.Length)
            {
                offset += (int)(count - _ring.Length);
                count = (int)_ring.Length;
                count -= count % _blockAlign;
            }

            IRadioRecorder? failedRecording = null;
            Exception? recordingException = null;
            lock (_gate)
            {
                try
                {
                    _recording?.Write(buffer, offset, count);
                }
                catch (Exception exception) when (exception is IOException
                    or InvalidOperationException
                    or ObjectDisposedException)
                {
                    failedRecording = _recording;
                    recordingException = exception;
                    _recording = null;
                    _recordingPath = null;
                }
                // A private recording monitor follows the saved timeline.
                // Audio heard before StartRecording or while the encoder is paused
                // must never appear in its time shift.
                if (!_recordedOnly || _recording is { IsPaused: false })
                {
                    var writeIndex = _totalWritten % _ring.Length;
                    var first = (int)Math.Min(count, _ring.Length - writeIndex);
                    _ring.Write(buffer, offset, writeIndex, first);
                    if (first < count)
                        _ring.Write(buffer, offset + first, 0, count - first);
                    _totalWritten += count;
                    var oldest = Math.Max(0, _totalWritten - _ring.Length);
                    if (_readPosition < oldest) _readPosition = oldest;
                    while (_segments.Count > 1 && _segments[1].StartByte <= oldest)
                        _segments.RemoveAt(0);
                }
            }
            if (failedRecording is not null && recordingException is not null)
            {
                failedRecording.Abort();
                _recordingFailed(recordingException);
            }
        }

        public int Read(byte[] buffer, int offset, int count)
        {
            count -= count % _blockAlign;
            if (count <= 0) return 0;
            lock (_gate)
            {
                var available = (int)Math.Min(count, Math.Max(0, _totalWritten - _readPosition));
                available -= available % _blockAlign;
                if (available > 0)
                {
                    var readIndex = _readPosition % _ring.Length;
                    var first = (int)Math.Min(available, _ring.Length - readIndex);
                    _ring.Read(readIndex, buffer, offset, first);
                    if (first < available)
                    {
                        _ring.Read(0, buffer, offset + first, available - first);
                    }
                    _readPosition += available;
                }
                if (available < count)
                {
                    if (HlsPlayback) Interlocked.Add(ref _missingBytes, count - available);
                    Array.Clear(buffer, offset + available, count - available);
                }
                return count;
            }
        }

        public bool TryGetBufferedSeekPosition(int percentage, out TimeSpan position)
        {
            lock (_gate)
            {
                position = TimeSpan.Zero;
                var available = Math.Min(_totalWritten, _ring.Length);
                if (percentage < 0 || percentage > 100 || available <= 0) return false;
                var oldest = _totalWritten - available;
                var target = oldest + (long)Math.Round(available * (percentage / 100d));
                position = BytesToTime(Align(target));
                return true;
            }
        }

        public void Seek(TimeSpan position)
        {
            lock (_gate)
            {
                var target = TimeToBytes(position);
                var oldest = Math.Max(0, _totalWritten - _ring.Length);
                _readPosition = Align(Math.Clamp(target, oldest, _totalWritten));
            }
        }

        public void JumpToLive()
        {
            lock (_gate)
            {
                var safety = HlsPlayback
                    ? WaveFormat.AverageBytesPerSecond * 18L / 25
                    : WaveFormat.AverageBytesPerSecond / 4L;
                var oldest = Math.Max(0, _totalWritten - _ring.Length);
                _readPosition = Align(Math.Max(oldest, _totalWritten - safety));
            }
        }

        public bool TryGetRecentPlaybackAudio(
            TimeSpan duration,
            out RadioAudioSnapshot? snapshot)
        {
            lock (_gate)
            {
                var end = Math.Min(_readPosition, _totalWritten);
                return TryGetRecentAudioCore(duration, end, RadioAudioSampleOrigin.Playback, out snapshot);
            }
        }

        public bool TryGetRecentCapturedAudio(
            TimeSpan duration,
            out RadioAudioSnapshot? snapshot)
        {
            lock (_gate)
            {
                return TryGetRecentAudioCore(duration, _totalWritten, RadioAudioSampleOrigin.Capture, out snapshot);
            }
        }

        public bool TryGetClipBounds(RadioAudioSampleAnchor anchor, out RadioAudioClipBounds? bounds)
        {
            lock (_gate)
            {
                bounds = null;
                if (_disposed || anchor.BufferId != _bufferId || anchor.StartByte >= anchor.EndByte)
                    return false;
                for (var index = 0; index < _segments.Count; index++)
                {
                    if (_segments[index].Id != anchor.SegmentId) continue;
                    var first = Math.Max(_segments[index].StartByte,
                        Math.Max(0, _totalWritten - _ring.Length));
                    var last = index + 1 < _segments.Count
                        ? _segments[index + 1].StartByte : _totalWritten;
                    if (anchor.StartByte < first || anchor.EndByte > last)
                        return false;
                    bounds = new RadioAudioClipBounds(first, last,
                        anchor.StartByte, anchor.EndByte,
                        WaveFormat.AverageBytesPerSecond, _blockAlign);
                    return true;
                }
                return false;
            }
        }

        public string SaveClip(RadioAudioSampleAnchor anchor, long firstByte, long lastByte, string path,
            RadioRecordingFormat format = RadioRecordingFormat.Wav)
        {
            if (firstByte >= lastByte || firstByte % _blockAlign != 0
                || lastByte % _blockAlign != 0)
                throw new InvalidOperationException("Nieprawidłowy zakres fragmentu.");
            if (!TryGetClipBounds(anchor, out var initial) || initial is null
                || firstByte < initial.FirstByte || lastByte > initial.LastByte)
                throw new InvalidOperationException("Fragment zniknął z bufora albo zmienił się tor stacji.");
            if (format == RadioRecordingFormat.Mp3)
            {
                using var recorder = RadioMp3Recorder.Start(path, WaveFormat,
                    RadioRecordingFormat.Mp3, RadioMp3Recorder.DesiredBitRate / 1000,
                    uniqueOnConflict: false);
                try
                {
                    CopyClipChunks(anchor, firstByte, lastByte,
                        (chunk, count) => recorder.Write(chunk, 0, count));
                    return recorder.Stop();
                }
                catch
                {
                    recorder.Abort();
                    throw;
                }
            }
            if (format != RadioRecordingFormat.Wav)
                throw new NotSupportedException("Wybrany format fragmentu nie jest obsługiwany.");
            var temporaryPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var writer = new WaveFileWriter(temporaryPath, WaveFormat))
                    CopyClipChunks(anchor, firstByte, lastByte,
                        (chunk, count) => writer.Write(chunk, 0, count));
                File.Move(temporaryPath, path, false);
                return path;
            }
            finally
            {
                if (File.Exists(temporaryPath)) File.Delete(temporaryPath);
            }
        }

        private void CopyClipChunks(RadioAudioSampleAnchor anchor, long firstByte, long lastByte,
            Action<byte[], int> write)
        {
            var chunk = new byte[Math.Max(_blockAlign, 65536 / _blockAlign * _blockAlign)];
            for (var cursor = firstByte; cursor < lastByte;)
            {
                var count = (int)Math.Min(chunk.Length, lastByte - cursor);
                lock (_gate)
                {
                    if (!TryGetClipBounds(anchor, out var current) || current is null
                        || cursor < current.FirstByte || lastByte > current.LastByte)
                        throw new InvalidOperationException("Bufor nadpisał fragment podczas zapisu. Spróbuj wybrać krótszy zakres.");
                    var position = cursor % _ring.Length;
                    var first = (int)Math.Min(count, _ring.Length - position);
                    _ring.Read(position, chunk, 0, first);
                    if (first < count)
                        _ring.Read(0, chunk, first, count - first);
                }
                write(chunk, count);
                cursor += count;
            }
        }

        private bool TryGetRecentAudioCore(
            TimeSpan duration,
            long end,
            RadioAudioSampleOrigin origin,
            out RadioAudioSnapshot? snapshot)
        {
            var requestedBytes = Align((long)Math.Ceiling(
                Math.Max(0, duration.TotalSeconds) * WaveFormat.AverageBytesPerSecond));
            var oldest = Math.Max(0, _totalWritten - _ring.Length);
            var sampleEnd = Math.Min(end, _totalWritten);
            var available = Align(Math.Max(0, sampleEnd - oldest));
            var segment = _segments[0];
            foreach (var candidate in _segments)
            {
                if (candidate.StartByte >= sampleEnd) break;
                segment = candidate;
            }
            var length = Align(Math.Min(requestedBytes,
                Math.Min(available, Math.Max(0, sampleEnd - segment.StartByte))));
            if (length < Align(WaveFormat.AverageBytesPerSecond * 3L))
            {
                snapshot = null;
                return false;
            }

            var audio = new byte[checked((int)length)];
            var start = sampleEnd - length;
            var readIndex = start % _ring.Length;
            var first = (int)Math.Min(audio.Length, _ring.Length - readIndex);
            _ring.Read(readIndex, audio, 0, first);
            if (first < audio.Length)
                _ring.Read(0, audio, first, audio.Length - first);
            snapshot = new RadioAudioSnapshot(audio, WaveFormat, BytesToTime(length),
                new RadioAudioSampleAnchor(_bufferId, segment.Id, start, sampleEnd, origin));
            return true;
        }

        public void StartRecording(
            string path,
            RadioRecordingFormat format,
            int bitRateKbps,
            string? source,
            OriginalRadioRecordingTarget? originalTarget)
        {
            lock (_gate)
            {
                if (_recording is not null) throw new InvalidOperationException("Nagrywanie już trwa.");
                _recordingPath = path;
                _recording = format == RadioRecordingFormat.Original
                    ? RadioOriginalStreamRecorder.Start(
                        path,
                        source ?? throw new InvalidOperationException("Stacja nie ma adresu strumienia."),
                        originalTarget ?? throw new InvalidOperationException("Nie rozpoznano kontenera oryginalnego strumienia."))
                    : RadioMp3Recorder.Start(path, WaveFormat, format, bitRateKbps);
            }
        }

        public string? StopRecording()
        {
            IRadioRecorder? recording;
            lock (_gate)
            {
                if (_recording is null) return null;
                recording = _recording;
                _recording = null;
                _recordingPath = null;
            }
            return recording.Stop();
        }

        public void RenameRecording(string path)
        {
            lock (_gate)
            {
                switch (_recording)
                {
                    case RadioMp3Recorder encoded:
                        encoded.RenameFinalPath(path);
                        break;
                    case RadioOriginalStreamRecorder original:
                        original.RenameFinalPath(path);
                        break;
                    default:
                        throw new InvalidOperationException("Nagranie już się zakończyło.");
                }
                _recordingPath = path;
            }
        }

        public void PauseRecording()
        {
            lock (_gate)
            {
                if (_recording is null)
                    throw new InvalidOperationException("Nagrywanie jeszcze się nie rozpoczęło.");
                _recording.Pause();
            }
        }

        public void ResumeRecording()
        {
            lock (_gate)
            {
                if (_recording is null)
                    throw new InvalidOperationException("Nagrywanie jeszcze się nie rozpoczęło.");
                _recording.Resume();
            }
        }

        private TimeSpan BytesToTime(long bytes) => WaveFormat.AverageBytesPerSecond <= 0
            ? TimeSpan.Zero
            : TimeSpan.FromSeconds((double)bytes / WaveFormat.AverageBytesPerSecond);

        private long TimeToBytes(TimeSpan time) => Align((long)Math.Max(
            0,
            time.TotalSeconds * WaveFormat.AverageBytesPerSecond));

        private long Align(long value) => value - value % _blockAlign;
    }
}
