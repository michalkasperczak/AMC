using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using AccessibleMediaController.Core.Configuration;
using AccessibleMediaController.Core.Sessions;
using AccessibleMediaController.Windows.Services;

namespace AccessibleMediaController.LiteHost.HandlerTests;

internal static class RadioStreamAudioRecoveryTests
{
    internal static async Task RunAsync(string root)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(25));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var baseAddress = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}";
        var unavailable = baseAddress + "/missing.wav";
        var replacement = baseAddress + "/station.wav";
        var wav = CreateWav();
        var server = ServeAsync(listener, wav, limit.Token);
        var temporary = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var request = new MediaItem { Id = "test-station", Title = "Test station", Kind = MediaItemKind.Station, Source = unavailable };
        var control = new RadioRecordingControl();
        using var stopRecording = CancellationTokenSource.CreateLinkedTokenSource(limit.Token);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var folder = Path.Combine(root, "radio-refresh-recording");
        try
        {
            using (var player = new RadioMediaOutput(1, audible: false))
            {
                var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                var station = new MediaItem { Id = "dual", Title = "Two addresses",
                    Kind = MediaItemKind.Station, Source = unavailable, RadioBackupSource = replacement };
                player.PlaybackStarted += (_, _) => ready.TrySetResult();
                player.PlaybackFailed += (_, e) => ready.TrySetException(new IOException(e.Message));
                player.Play(station, TimeSpan.Zero, 0, 1d);
                await ready.Task.WaitAsync(limit.Token).ConfigureAwait(false);
                if (station.Source != unavailable || player.LoadedItemId != station.Id)
                    throw new InvalidOperationException("Fallback must retain the saved main URL and station identity.");
                Console.WriteLine("Radio backup playback after HTTP 404: OK");
            }
            var recording = ManualRadioRecorder.RecordAsync(request, folder, folder, folder,
                RadioRecordingFormat.Wav, 192, control, _ => started.TrySetResult(), stopRecording.Token,
                findReplacement: (item, _) => Task.FromResult(item.Source == unavailable ? replacement : null),
                replacementVerified: (item, previous) =>
                {
                    if (previous == unavailable) temporary.TrySetResult(item.Source!);
                });
            if (await temporary.Task.WaitAsync(limit.Token).ConfigureAwait(false) != replacement)
                throw new InvalidOperationException("The replacement must be confirmed by decoded audio.");
            if (request.Source != unavailable)
                throw new InvalidOperationException("A temporary address must not change the original recording request.");

            // Give the recorder time to attach to the same pipeline and write frames.
            await started.Task.WaitAsync(limit.Token).ConfigureAwait(false);
            await Task.Delay(TimeSpan.FromMilliseconds(500), limit.Token).ConfigureAwait(false);
            control.RequestStop();
            stopRecording.Cancel();
            var outcome = await recording.WaitAsync(limit.Token).ConfigureAwait(false);
            if (outcome.Path is null || new FileInfo(outcome.Path).Length <= 44)
                throw new InvalidOperationException($"No audio was saved: {outcome.Error}");
            Console.WriteLine("Radio recording retry with decoded backup stream: OK");
        }
        finally
        {
            limit.Cancel();
            await server.ConfigureAwait(false);
        }
    }

    private static async Task ServeAsync(TcpListener listener, byte[] wav, CancellationToken token)
    {
        try
        {
            while (true)
            {
                var accepted = await listener.AcceptTcpClientAsync(token).ConfigureAwait(false);
                _ = ReplyAsync(accepted, wav, token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private static async Task ReplyAsync(TcpClient accepted, byte[] wav, CancellationToken token)
    {
        using var client = accepted;
        try
        {
            var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            var request = await reader.ReadLineAsync(token).ConfigureAwait(false);
            while (await reader.ReadLineAsync(token).ConfigureAwait(false) is { Length: > 0 }) { }
            bool found = request?.Contains(" /station.wav ", StringComparison.Ordinal) == true;
            var status = found ? "200 OK" : "404 Not Found";
            var head = Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Type: audio/wav\r\nContent-Length: {(found ? wav.Length : 0)}\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(head, token).ConfigureAwait(false);
            if (found && request?.StartsWith("HEAD ", StringComparison.Ordinal) != true)
                await stream.WriteAsync(wav, token).ConfigureAwait(false);
        }
        catch (IOException) { }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private static byte[] CreateWav()
    {
        const int sampleRate = 44100;
        const int samples = sampleRate * 20;
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + samples * 2);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)1);
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);
        writer.Write((short)2);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(samples * 2);
        for (var index = 0; index < samples; index++)
            writer.Write((short)(Math.Sin(index * 2 * Math.PI * 440 / sampleRate) * 1000));
        return stream.ToArray();
    }
}
