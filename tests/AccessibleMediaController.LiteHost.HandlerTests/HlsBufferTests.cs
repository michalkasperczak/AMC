using System.Diagnostics;
using AccessibleMediaController.Core.Configuration;
using AccessibleMediaController.Core.Sessions;
using AccessibleMediaController.Windows.Services;

namespace AccessibleMediaController.LiteHost.HandlerTests;

internal static class HlsBufferTests
{
    internal static void Run(string[] args)
    {
        const int rate = 384000;
        var bytes = new byte[rate * 2 + 88];
        new Random(9).NextBytes(bytes);
        var feed = new HlsAudioFeed(new MemoryStream(bytes), rate);
        var output = new byte[bytes.Length + 8192];
        var total = 0;
        var clock = Stopwatch.StartNew();
        int n;
        while ((n = feed.Read(output, total, 8192)) > 0) total += n;
        if (total != bytes.Length || !bytes.AsSpan().SequenceEqual(output.AsSpan(0, total))
            || clock.Elapsed.TotalSeconds < 1.8) throw new Exception("PCM or pacing");
        feed.Stop();
        var full = new HlsAudioFeed(new MemoryStream(new byte[rate * 7]), rate);
        Thread.Sleep(100);
        full.Stop();
        if (full.Read(output, 0, 100) != 0) throw new Exception("stop");
        Console.WriteLine("OK PCM, pacing, EOF, stop");
        if (args.Length < 2) return;
        if (args.Length != 3) throw new ArgumentException("Expected URL and duration or record.");
        if (args[2] == "record")
        {
            if (!new Uri(args[1]).IsLoopback) throw new Exception("local test only");
            using var started = new ManualResetEventSlim();
            using var radio = new RadioMediaOutput(1, audible: false);
            string? error = null;
            radio.PlaybackStarted += (_, _) => started.Set();
            radio.PlaybackFailed += (_, e) => { error = e.Message; started.Set(); };
            radio.Play(new MediaItem { Id = "synthetic-hls", Title = "Test HLS",
                Source = args[1], Kind = MediaItemKind.Station }, TimeSpan.Zero, 0, 1d);
            if (!started.Wait(TimeSpan.FromSeconds(29)) || error != null)
                throw new Exception(error ?? "Timeout");
            var directory = Path.Combine(Path.GetTempPath(), "amc-hls-" + Guid.NewGuid().ToString("N"));
            var path = radio.StartRecording(directory, RadioRecordingFormat.Wav);
            Thread.Sleep(1000);
            radio.Seek(TimeSpan.Zero);
            radio.JumpToLive();
            Thread.Sleep(1000);
            path = radio.StopRecording() ?? path;
            using var wav = new NAudio.Wave.WaveFileReader(path);
            Console.WriteLine($"WAV {wav.TotalTime.TotalSeconds:F3} s");
            if (Math.Abs(wav.TotalTime.TotalSeconds - 2) > 0.25) throw new Exception("Recording duration");
            return;
        }
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        using var live = FfmpegRadioWaveProvider.TryOpenAsync(args[1], cts.Token, true)
            .GetAwaiter().GetResult() ?? throw new Exception("FFmpeg");
        clock.Restart();
        var first = -1d;
        double last = 0, worst = 0, deficit = 0;
        total = 0;
        while (total < rate * int.Parse(args[2]))
        {
            n = live.Read(output, 0, rate / 4);
            var now = clock.Elapsed.TotalSeconds;
            if (n <= 0) throw new Exception("EOF");
            if (first < 0) first = last = now;
            worst = Math.Max(worst, now - last);
            deficit = Math.Max(deficit, now - first - (double)total / rate);
            total += n;
            last = now;
        }
        Console.WriteLine($"start {first:F3}, max gap {worst:F3}, deficit {deficit:F3}, audio {(double)total / rate:F3}, elapsed {last-first:F3}");
        if (deficit > 0.1 || (double)total / rate - (last - first) > 0.20) throw new Exception("HLS timing");
    }
}
