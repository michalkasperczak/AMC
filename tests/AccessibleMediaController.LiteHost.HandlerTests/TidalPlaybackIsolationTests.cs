using System.Text.Json;
using AccessibleMediaController.LiteHost;
using AccessibleMediaController.LiteHost.Protocol;

namespace AccessibleMediaController.LiteHost.HandlerTests;

internal static class TidalPlaybackIsolationTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        using var host = new LiteEngineHandlers(
            timeshiftMinutes: 1, queueStore: null, enableTidalNativePlayback: true);
        var handlers = host.Build();
        var events = new LiteEventSink(_ => { });

        JsonElement Call(string operation, object args)
        {
            var request = new LiteRequest
            {
                Id = "isolation",
                Op = operation,
                Args = JsonSerializer.SerializeToElement(args)
            };
            return JsonSerializer.SerializeToElement(handlers[operation](request, events));
        }

        Call("transport.setVolume", new { sessionId = "tidal", volume = 72 });
        Call("transport.setVolume", new { sessionId = "podcasts", volume = 24 });
        var tidal = Call("transport.status", new { sessionId = "tidal" });
        var podcast = Call("transport.status", new { sessionId = "podcasts" });
        Check(tidal.GetProperty("volume").GetInt32() == 72,
            "TIDAL zachowuje własną głośność.");
        Check(podcast.GetProperty("volume").GetInt32() == 24,
            "Podcast zachowuje własną głośność.");

        Call("transport.toggleMute", new { sessionId = "tidal" });
        tidal = Call("transport.status", new { sessionId = "tidal" });
        podcast = Call("transport.status", new { sessionId = "podcasts" });
        Check(tidal.GetProperty("muted").GetBoolean(),
            "Wyciszenie TIDAL dotyczy jego wyjścia.");
        Check(!podcast.GetProperty("muted").GetBoolean(),
            "Wyciszenie TIDAL nie dotyka podcastu.");

        Call("transport.stop", new { sessionId = "tidal" });
        podcast = Call("transport.status", new { sessionId = "podcasts" });
        Check(podcast.GetProperty("volume").GetInt32() == 24,
            "Stop TIDAL nie zmienia transportu podcastu.");
        Console.WriteLine("TidalPlaybackIsolationTests: OK");
    }
}
