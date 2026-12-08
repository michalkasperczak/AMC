using System.IO;
using System.Text.Json.Nodes;
using AccessibleMediaController.LiteHost;
using AccessibleMediaController.Windows.Services;
using Assert = AccessibleMediaController.LiteHost.HandlerTests.Program.Assert;

namespace AccessibleMediaController.LiteHost.HandlerTests;

internal static class RadioStreamRefreshTests
{
    private const string OldUrl = "https://audio.example.net/old";
    private const string NewUrl = "https://audio.example.net/new";
    private const string OtherUrl = "https://another.example.net/live";
    private const string Home = "https://station.example.net/";
    private const string Id = "radio:6cce6993-4870-4b2b-84ff-d2331c25209f";

    internal static void Run(string root)
    {
        Assert.Equal(NewUrl, RadioBrowserClient.SelectReplacement(
            [(NewUrl, Home), (OtherUrl, "https://another.example.net")], Home, OldUrl),
            "Homepage identifies which same-name station owns the candidate.");
        if (RadioBrowserClient.SelectReplacement([(NewUrl, Home), (OtherUrl, Home)], Home, OldUrl) is not null
            || RadioBrowserClient.SelectReplacement([(OldUrl, Home)], Home, OldUrl) is not null
            || RadioBrowserClient.SelectReplacement([(null, Home), ("http://localhost/radio", Home)], Home, OldUrl) is not null)
            throw new InvalidOperationException("Ambiguous, unchanged or unsuitable addresses must not replace a stream.");
        Assert.Equal(NewUrl, RadioBrowserClient.SelectReplacement([(NewUrl, Home), (NewUrl, Home)], Home, OldUrl),
            "Copies of the same stream must not make the result ambiguous.");

        var statePath = Path.Combine(root, "radio-refresh.json");
        File.WriteAllText(statePath, $$"""
        { "radio": {
          "stations": [{"id":"{{Id}}","name":"Moja nazwa","streamUrl":"{{OldUrl}}","isFavorite":true}],
          "recordingSchedules": [
            {"stationId":"{{Id}}","streamUrl":"{{OldUrl}}"},
            {"stationId":"{{Id}}","streamUrl":"{{OtherUrl}}"},
            {"stationId":"different","streamUrl":"{{OldUrl}}"} ]
          } }
        """);
        var profile = new LiteProfileMutationStore(
            Path.Combine(root, "library.db"), Path.Combine(root, "podcasts.db"), statePath, () => false);
        var identity = profile.ReadRadioStreamIdentity(Id, OldUrl);
        Assert.Equal(Id["radio:".Length..], identity?.CatalogId, "The Radio Browser UUID survives a custom name.");
        Assert.Equal(true, profile.TryReplaceRadioStream(Id, OldUrl, NewUrl), "A verified address is saved once.");
        Assert.Equal(false, profile.TryReplaceRadioStream(Id, OldUrl, OtherUrl), "A stale refresh cannot win again.");

        var radio = JsonNode.Parse(File.ReadAllText(statePath))!["radio"]!;
        var station = radio["stations"]![0]!;
        Assert.Equal("Moja nazwa", (string?)station["name"], "Stream recovery preserves the title.");
        Assert.Equal(true, (bool)station["isFavorite"]!, "Stream recovery preserves favourites.");
        Assert.Equal(NewUrl, (string?)station["streamUrl"], "The new address is persisted.");
        var schedules = radio["recordingSchedules"]!.AsArray();
        Assert.Equal(NewUrl, (string?)schedules[0]!["streamUrl"], "The linked schedule changes with the station.");
        Assert.Equal(OtherUrl, (string?)schedules[1]!["streamUrl"], "Explicit alternative schedule URL stays intact.");
        Assert.Equal(OldUrl, (string?)schedules[2]!["streamUrl"], "Another station keeps its address.");
        Assert.Equal(true, DefaultAudioOutputWatcher.ShouldRestore("chosen", "temporary-default", true),
            "Restoring a temporarily unavailable output uses the saved choice.");
        Assert.Equal(false, DefaultAudioOutputWatcher.ShouldRestore("chosen", "temporary-default", false),
            "Availability of an unrelated device does not change the routing.");
        Assert.Equal(false, DefaultAudioOutputWatcher.ShouldRestore("chosen", null, true),
            "Closed or already selected outputs are not rebuilt.");
        Console.WriteLine("Radio stream refresh matching and profile persistence: OK");
    }
}
