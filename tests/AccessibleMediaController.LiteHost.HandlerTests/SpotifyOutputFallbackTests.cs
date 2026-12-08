namespace AccessibleMediaController.LiteHost.HandlerTests;

internal static class SpotifyOutputFallbackTests
{
    private static readonly LiteSpotifyChromeDevice Dac = new("endpoint", "Test DAC");

    public static async Task Run()
    {
        await UsesDefaultWhenConfiguredDeviceIsMissing();
        await UsesDefaultWhenChromeDoesNotSeeConfiguredDevice();
        await MovesAnActiveRouteOnlyWhenTheDeviceDisappears();
        Console.WriteLine("Spotify Windows audio fallback: OK");
    }

    private static async Task UsesDefaultWhenConfiguredDeviceIsMissing()
    {
        var fixture = new Fixture();
        using var output = fixture.Create();
        await output.ApplyPlaybackOutputAsync(CancellationToken.None);
        Equal(new string?[] { null }, fixture.Applied);
        Equal(1, fixture.Fallbacks);

        await output.ApplyPlaybackOutputAsync(CancellationToken.None);
        Equal(new string?[] { null, null }, fixture.Applied);
        Equal(1, fixture.Fallbacks);
    }

    private static async Task UsesDefaultWhenChromeDoesNotSeeConfiguredDevice()
    {
        var fixture = new Fixture { Devices = [Dac], RejectNamedSink = true };
        using var output = fixture.Create();
        await output.ApplyPlaybackOutputAsync(CancellationToken.None);
        Equal(new string?[] { Dac.Name, null }, fixture.Applied);
        Equal(1, fixture.Fallbacks);
    }

    private static async Task MovesAnActiveRouteOnlyWhenTheDeviceDisappears()
    {
        var fixture = new Fixture { Devices = [Dac] };
        using var output = fixture.Create();
        await output.ApplyPlaybackOutputAsync(CancellationToken.None);
        await output.ApplyPlaybackOutputAsync(CancellationToken.None, checkOnlyForLoss: true);
        Equal(new string?[] { Dac.Name }, fixture.Applied);
        Equal(0, fixture.Fallbacks);

        fixture.Devices = [];
        await output.ApplyPlaybackOutputAsync(CancellationToken.None, checkOnlyForLoss: true);
        await output.ApplyPlaybackOutputAsync(CancellationToken.None, checkOnlyForLoss: true);
        Equal(new string?[] { Dac.Name, null }, fixture.Applied);
        Equal(1, fixture.Fallbacks);
    }

    private static void Equal(string?[] expected, List<string?> actual)
    {
        if (!expected.SequenceEqual(actual))
            throw new InvalidOperationException("Niewłaściwa kolejność prób ustawienia wyjścia Spotify.");
    }

    private static void Equal(int expected, int actual)
    {
        if (expected != actual)
            throw new InvalidOperationException($"Liczba zdarzeń przełączenia: {actual}, oczekiwano {expected}.");
    }

    private sealed class Fixture
    {
        public IReadOnlyList<LiteSpotifyChromeDevice> Devices { get; set; } = [];
        public bool RejectNamedSink { get; init; }
        public List<string?> Applied { get; } = [];
        public int Fallbacks { get; private set; }

        public LiteSpotifyChromeOutput Create()
        {
            var output = new LiteSpotifyChromeOutput(
                _ => throw new InvalidOperationException("Nie wolno otwierać sesji Spotify w tym teście."),
                Dac.Id, "test",
                () => Devices,
                (name, _) =>
                {
                    Applied.Add(name);
                    return Task.FromResult(name is null || !RejectNamedSink);
                });
            output.DefaultOutputFallback += (_, _) => ++Fallbacks;
            return output;
        }
    }
}
