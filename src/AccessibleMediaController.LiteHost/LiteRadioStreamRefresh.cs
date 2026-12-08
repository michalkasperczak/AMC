using System.IO;
using System.Net.Http;
using System.Security.Authentication;
using System.Text.Json;
using AccessibleMediaController.Core.Sessions;
using AccessibleMediaController.LiteHost.Protocol;
using AccessibleMediaController.Windows.Services;

namespace AccessibleMediaController.LiteHost;

internal sealed class LiteRadioStreamRefresh(
    LiteProfileMutationStore? profile,
    LiteRadioRecordingCoordinator recordings,
    Action<string, object> publish) : IDisposable
{
    private readonly RadioBrowserClient _catalog = new();

    internal async Task<string?> FindAsync(MediaItem item, CancellationToken cancellationToken)
    {
        if (profile is null || item.Source is not { } address
            || YouTubeSourceResolver.IsYouTubeUrl(address))
            return null;

        try
        {
            if (profile.ReadRadioStreamIdentity(item.Id, address) is not { } station)
                return null;
            return await _catalog.FindReplacementAsync(
                station.CatalogId, station.Name, station.Homepage, address, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested
            && error is HttpRequestException or JsonException or IOException or TimeoutException
                or UnauthorizedAccessException or LiteRequestException
                or AuthenticationException or OperationCanceledException)
        {
            DiagnosticLog.Warning("radio-catalog", $"Nie można odświeżyć adresu stacji: {error.GetType().Name}.");
            return null;
        }
    }

    internal bool SaveVerified(MediaItem item, string previous)
    {
        if (profile is null || item.Source is not { } replacement) return false;
        try
        {
            if (!profile.TryReplaceRadioStream(item.Id, previous, replacement)) return false;
            recordings.ReplaceScheduledStream(item.Id, previous, replacement);
            publish("radio.streamUpdated", new
            {
                stationId = item.Id, title = item.Title, previousUrl = previous, url = replacement
            });
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException
            or JsonException or LiteRequestException or ObjectDisposedException)
        {
            DiagnosticLog.Warning("radio-catalog", $"Nie zapisano nowego adresu stacji: {error.GetType().Name}.");
            return false;
        }
    }

    internal object Refresh(JsonElement args)
    {
        var stationId = LiteArgs.RequireText(args, "stationId");
        var previous = LiteArgs.RequireText(args, "url");
        var item = new MediaItem
        {
            Id = stationId,
            Source = previous,
            Title = LiteArgs.RequireText(args, "title"),
            Kind = MediaItemKind.Station
        };
        using var limit = new CancellationTokenSource(RadioMediaOutput.StreamRecoveryTimeout);
        try
        {
            var replacement = FindAsync(item, limit.Token).GetAwaiter().GetResult();
            if (replacement is null || !RadioMediaOutput.CanReadStreamAsync(replacement, limit.Token)
                    .GetAwaiter().GetResult())
                return new { status = "unavailable" };
            limit.Token.ThrowIfCancellationRequested();
            item.Source = replacement;
            return new { status = SaveVerified(item, previous) ? "updated" : "unchanged" };
        }
        catch (OperationCanceledException) when (limit.IsCancellationRequested)
        {
            return new { status = "unavailable" };
        }
    }

    public void Dispose() => _catalog.Dispose();
}
