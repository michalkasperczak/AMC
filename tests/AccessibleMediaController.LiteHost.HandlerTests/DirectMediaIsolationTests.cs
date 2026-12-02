using System.Text.Json;
using AccessibleMediaController.LiteHost;
using AccessibleMediaController.LiteHost.Protocol;

namespace AccessibleMediaController.LiteHost.HandlerTests;

internal static class DirectMediaIsolationTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        var path = Path.Combine(Path.GetTempPath(),
            "amc-direct-isolation-" + Guid.NewGuid().ToString("N") + ".wav");
        try
        {
            using (var stream = File.Create(path))
            using (var writer = new BinaryWriter(stream))
            {
                const int sampleRate = 8_000;
                const int seconds = 30;
                const int dataBytes = sampleRate * seconds * 2;
                writer.Write("RIFF"u8);
                writer.Write(36 + dataBytes);
                writer.Write("WAVEfmt "u8);
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(sampleRate);
                writer.Write(sampleRate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write("data"u8);
                writer.Write(dataBytes);
                writer.Write(new byte[dataBytes]);
            }

            using var host = new LiteEngineHandlers(1, (LiteQueueStore?)null,
                enableRecordingMonitor: false);
            var handlers = host.Build();
            var events = new LiteEventSink(_ => { });
            JsonElement Call(string operation, object args)
            {
                var request = new LiteRequest
                {
                    Id = "direct-isolation", Op = operation,
                    Args = JsonSerializer.SerializeToElement(args)
                };
                return JsonSerializer.SerializeToElement(handlers[operation](request, events));
            }
            JsonElement Status(string sessionId) =>
                Call("transport.status", new { sessionId });
            bool Playing(string sessionId) => Status(sessionId).GetProperty("playing").GetBoolean();

            Call("files.play", new { path, id = "file:isolation", title = "Plik",
                volume = 0, rate = 1.0 });
            Call("media.play", new { sessionId = "podcasts", source = path,
                id = "episode:isolation", title = "Podcast", volume = 0, rate = 1.0 });
            Call("media.play", new { sessionId = "radioarchiwista", source = path,
                id = "archive:isolation", title = "Archiwum", volume = 0, rate = 1.0 });
            Check(SpinWait.SpinUntil(() => Playing("files") && Playing("podcasts")
                && Playing("radioarchiwista"), TimeSpan.FromSeconds(10)),
                "Trzy lokalne sesje powinny odtwarzać jednocześnie.");

            Call("transport.setVolume", new { sessionId = "podcasts", volume = 17 });
            Check(Status("podcasts").GetProperty("volume").GetInt32() == 17,
                "Głośność Podcastów nie została zapisana.");
            Check(Status("files").GetProperty("volume").GetInt32() == 0
                && Status("radioarchiwista").GetProperty("volume").GetInt32() == 0,
                "Głośność Podcastów zmieniła inne sesje.");
            Call("transport.pauseResume", new { sessionId = "podcasts" });
            Check(Status("podcasts").GetProperty("paused").GetBoolean(),
                "Podcast nie został wstrzymany.");
            Check(Playing("files") && Playing("radioarchiwista"),
                "Pauza podcastu wstrzymała inny tor.");
            Call("transport.stop", new { sessionId = "radioarchiwista" });
            Check(!Playing("radioarchiwista") && Playing("files"),
                "Stop archiwum zmienił odtwarzanie pliku.");
            Console.WriteLine("DirectMediaIsolationTests: OK");
        }
        finally
        {
            try { File.Delete(path); } catch (IOException) { }
        }
    }
}
