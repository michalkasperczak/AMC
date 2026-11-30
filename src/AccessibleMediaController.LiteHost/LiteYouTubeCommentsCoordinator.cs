using System.Text.Json;
using AccessibleMediaController.Core.YouTube;
using AccessibleMediaController.LiteHost.Protocol;

namespace AccessibleMediaController.LiteHost;

/// <summary>Anonymous public comments, separate from account and playback.</summary>
internal sealed class LiteYouTubeCommentsCoordinator : IDisposable
{
    private readonly YouTubeCommentClient _client = new();

    internal IReadOnlyDictionary<string, Func<LiteRequest, LiteEventSink, object?>> Handlers() =>
        new Dictionary<string, Func<LiteRequest, LiteEventSink, object?>>(StringComparer.Ordinal)
        {
            [LiteYouTubeCommentsContract.Operation] = (request, _) => Read(request.Args)
        };

    private object Read(JsonElement args)
    {
        var videoId = LiteYouTubeCommentsContract.ReadVideoId(args);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            var page = _client.ReadAsync(videoId, timeout.Token).GetAwaiter().GetResult();
            return LiteYouTubeCommentsContract.CreateResult(page);
        }
        catch (InvalidOperationException exception) when (exception.Message is
                   "YouTube chwilowo ograniczył odczyt komentarzy. Spróbuj później."
                   or "YouTube odmówił odczytu komentarzy tego filmu."
                   or "Nie udało się pobrać komentarzy YouTube.")
        {
            throw new LiteRequestException(exception.Message);
        }
        catch (InvalidDataException exception) when (exception.Message is
                   "YouTube zwrócił powtarzającą się stronę komentarzy."
                   or "YouTube zwrócił nieprawidłowy znacznik strony komentarzy."
                   or "Odpowiedź komentarzy YouTube jest zbyt duża."
                   or "YouTube zwrócił nieczytelne komentarze.")
        {
            throw new LiteRequestException(exception.Message);
        }
        catch (OperationCanceledException)
        {
            throw new LiteRequestException("YouTube nie odpowiedział w bezpiecznym czasie.");
        }
        catch (HttpRequestException)
        {
            throw new LiteRequestException("Nie udało się połączyć z YouTube.");
        }
        catch
        {
            throw new LiteRequestException("Nie udało się pobrać komentarzy YouTube.");
        }
    }

    public void Dispose() => _client.Dispose();
}
