using System.Diagnostics;
using System.IO;
using NAudio.Wave;

namespace AccessibleMediaController.Windows.Services;

/// <summary>
/// Extracts only the audio track from HLS broadcasts which also carry video.
/// The process is optional: ordinary radio keeps using the in-process decoders.
/// </summary>
internal sealed class FfmpegRadioWaveProvider : IWaveProvider, IDisposable
{
    private const int OutputSampleRate = 48_000;
    private const int OutputChannels = 2;
    private readonly Process _process;
    private readonly Stream _audio;
    private readonly CancellationTokenRegistration _cancellation;
    private int _disposed;
    private readonly HlsAudioFeed? _feed;

    private FfmpegRadioWaveProvider(Process process, CancellationToken cancellationToken, bool liveHls)
    {
        _process = process;
        _audio = process.StandardOutput.BaseStream;
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(OutputSampleRate, OutputChannels);
        _process.BeginErrorReadLine();
        if (liveHls) _feed = new HlsAudioFeed(_audio, WaveFormat.AverageBytesPerSecond);
        _cancellation = cancellationToken.Register(
            static state => ((FfmpegRadioWaveProvider)state!).Dispose(),
            this);
    }

    public WaveFormat WaveFormat { get; }

    public static Task<FfmpegRadioWaveProvider?> TryOpenAsync(
        string source,
        CancellationToken cancellationToken,
        bool forceLiveHls = false)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var executable = FindExecutable();
        if (executable is null) return Task.FromResult<FfmpegRadioWaveProvider?>(null);

        var start = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        ExternalToolProcess.ApplySafeEnvironment(start, executable);
        foreach (var argument in new[]
        {
            "-nostdin", "-hide_banner", "-loglevel", "error",
            "-rw_timeout", "15000000",
        })
        {
            start.ArgumentList.Add(argument);
        }
        var liveHls = forceLiveHls || RadioStreamResolver.IsHlsSource(source);
        if (liveHls)
        {
            // Leave a complete segment for the next playlist refresh. Pace PCM
            // after read-ahead so that recording never receives a segment burst.
            start.ArgumentList.Add("-live_start_index");
            start.ArgumentList.Add("-2");
        }
        foreach (var argument in new[]
        {
            "-i", source,
            "-map", "0:a:0", "-vn",
            "-f", "f32le", "-acodec", "pcm_f32le",
            "-ar", OutputSampleRate.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "-ac", OutputChannels.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "pipe:1"
        })
        {
            start.ArgumentList.Add(argument);
        }

        Process? process = null;
        try
        {
            process = Process.Start(start);
            if (process is null) return Task.FromResult<FfmpegRadioWaveProvider?>(null);
            return Task.FromResult<FfmpegRadioWaveProvider?>(
                new FfmpegRadioWaveProvider(process, cancellationToken, liveHls));
        }
        catch (Exception exception) when (exception is InvalidOperationException
            or System.ComponentModel.Win32Exception
            or IOException)
        {
            process?.Dispose();
            return Task.FromResult<FfmpegRadioWaveProvider?>(null);
        }
    }

    public int Read(byte[] buffer, int offset, int count)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        return _feed?.Read(buffer, offset, count) ?? _audio.Read(buffer, offset, count);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _feed?.Stop();
        try
        {
            if (!_process.HasExited) _process.Kill(true);
        }
        catch (Exception) { }
        try { _audio.Dispose(); } catch (Exception) { }
        try { _process.Dispose(); } catch (Exception) { }
        _cancellation.Dispose();
    }

    internal static string? FindExecutable() => EnumerateExecutableCandidates().FirstOrDefault();

    internal static IEnumerable<string> EnumerateExecutableCandidates()
    {
        var fileName = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static bool TryAddExisting(string? candidate, ISet<string> known, out string path)
        {
            path = string.Empty;
            if (string.IsNullOrWhiteSpace(candidate) || !File.Exists(candidate)) return false;
            try
            {
                path = Path.GetFullPath(candidate);
                return known.Add(path);
            }
            catch (Exception exception) when (exception is ArgumentException
                or NotSupportedException
                or PathTooLongException)
            {
                return false;
            }
        }

        var managed = FfmpegComponentManager.FindInstalledExecutable();
        if (TryAddExisting(managed, known, out var managedPath)) yield return managedPath;

        var bundled = Path.Combine(AppContext.BaseDirectory, fileName);
        if (TryAddExisting(bundled, known, out var bundledPath)) yield return bundledPath;

        var configured = Environment.GetEnvironmentVariable("FFMPEG_PATH");
        if (TryAddExisting(configured, known, out var configuredPath)) yield return configuredPath;

        foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
                     .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string? candidate = null;
            try
            {
                candidate = Path.Combine(directory, fileName);
            }
            catch (Exception exception) when (exception is ArgumentException
                or NotSupportedException
                or PathTooLongException)
            {
                // Ignore malformed PATH entries and continue with the others.
            }
            if (TryAddExisting(candidate, known, out var candidatePath)) yield return candidatePath;
        }
    }
}

internal sealed record RadioAudioMetadata(
    int? BitrateKbps,
    int? SampleRateHz,
    string? Codec,
    bool IsBitrateEstimated = false,
    double? SegmentDurationSeconds = null,
    string? SegmentUri = null);

internal static class RadioAudioMetadataRules
{
    // Internet radio streams above 10 Mb/s are not credible here. This guard
    // also repairs values written by alpha.125-alpha.127, where the BASS
    // sample-rate attribute could be mistaken for bitrate.
    internal const int MaximumCredibleBitrateKbps = 10_000;

    internal static int? NormalizeBitrateKbps(int? bitrateKbps) =>
        bitrateKbps is > 0 and <= MaximumCredibleBitrateKbps
            ? bitrateKbps
            : null;
}


/// <summary>Single producer and consumer. Only the producer can block on HLS I/O.</summary>
internal sealed class HlsAudioFeed
{
    private readonly System.Collections.Concurrent.BlockingCollection<ArraySegment<byte>> _ready = new(125);
    private readonly int _rate;
    private readonly Stopwatch _clock = new();
    private ArraySegment<byte> _current;
    private long _sent;
    private volatile bool _stopped;
    private Exception? _failure;

    internal HlsAudioFeed(Stream stream, int bytesPerSecond)
    {
        _rate = bytesPerSecond;
        var worker = new Thread(() => Fill(stream)) { IsBackground = true, Name = "AMC HLS" };
        worker.Start();
    }

    private void Fill(Stream stream)
    {
        try
        {
            // 125 blocks of 40 ms hold five seconds (1.92 MB at 48 kHz stereo).
            while (!_stopped)
            {
                var block = new byte[_rate / 25];
                var n = stream.ReadAtLeast(block, block.Length, throwOnEndOfStream: false);
                if (n == 0) break;
                while (!_stopped && !_ready.TryAdd(new ArraySegment<byte>(block, 0, n), 50)) { }
            }
        }
        catch (Exception ex) { _failure = ex; }
        finally { _ready.CompleteAdding(); }
    }

    // The owner also closes the underlying pipe to unblock an outstanding read.
    internal void Stop() => _stopped = true;

    internal int Read(byte[] target, int offset, int count)
    {
        if (count == 0) return 0;
        while (!_stopped && _current.Count == 0 && !_ready.TryTake(out _current, 50))
        {
            if (!_ready.IsCompleted) continue;
            if (_failure != null) throw new IOException("Przerwano odbiór dźwięku HLS.", _failure);
            return 0;
        }
        if (_stopped) return 0;
        if (!_clock.IsRunning) _clock.Start();
        // Keep 120 ms ahead of playback. A long pause cannot create a catch-up
        // burst in a recording. Normal scheduler jitter does not accumulate.
        var wait = (double)_sent / _rate - _clock.Elapsed.TotalSeconds - 0.12;
        if (wait > 0) Thread.Sleep(TimeSpan.FromSeconds(wait));
        else if (wait < -0.25)
        {
            _sent = 0;
            _clock.Restart();
        }
        if (_stopped) return 0;
        var n = Math.Min(count, _current.Count);
        _current.AsSpan(0, n).CopyTo(target.AsSpan(offset, n));
        _current = _current.Slice(n);
        _sent += n;
        return n;
    }
}
