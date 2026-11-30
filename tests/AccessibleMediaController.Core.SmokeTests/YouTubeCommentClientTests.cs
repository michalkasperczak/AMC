using System.Net;
using AccessibleMediaController.Core.YouTube;

internal static class YouTubeCommentClientTests
{
    internal static void Run()
    {
        ReadsAnonymousCommentsAndSkipsReplies();
        UnreadableResponseIsNotPresentedAsEmptyComments();
        ReportsFailureWithoutEchoingServerText();
        RejectsUnsafeVideoId();
        Console.WriteLine("OK: anonimowe komentarze YouTube (4 scenariusze)");
    }

    internal static void RunLive()
    {
        using var client = new YouTubeCommentClient();
        var page = client.ReadAsync("aqz-KE-bpKQ", CancellationToken.None)
            .GetAwaiter().GetResult();
        Assert(page.Comments.Count > 0, "Publiczny film testowy nie zwrócił komentarzy.");
        Console.WriteLine($"OK: anonimowo odczytano {page.Comments.Count} komentarzy");
    }

    private static void ReadsAnonymousCommentsAndSkipsReplies()
    {
        var handler = new QueueHandler(
            Json("""{"contents":{"twoColumnWatchNextResults":{"results":{"continuationItemRenderer":{"continuationEndpoint":{"continuationCommand":{"token":"FIRST"}}}}}}}"""),
            Json("""{"continuationItems":[{"commentEntityPayload":{"properties":{"content":{"content":"Witaj"},"publishedTime":"2 days ago","replyLevel":0},"author":{"displayName":"@Anna"}}},{"commentEntityPayload":{"properties":{"content":{"content":"Odpowiedź"},"replyLevel":1},"author":{"displayName":"@Inny"}}}]}"""));
        using var client = new YouTubeCommentClient(new HttpClient(handler));
        var page = client.ReadAsync("abcdefghijk", CancellationToken.None)
            .GetAwaiter().GetResult();
        Assert(page.Comments.Count == 1 && !page.HasMore
               && page.Comments[0] == new YouTubeComment("Anna", "Witaj", "2 days ago"),
            "Klient nie odczytał komentarza głównego albo pomieszał go z odpowiedzią.");
        Assert(handler.Requests.Count == 2
               && handler.Requests.All(request => request.Host == "www.youtube.com"
                                          && request.Path == "/youtubei/v1/next"
                                          && request.Authorization is null)
               && handler.Requests[0].Body.Contains("\"videoId\":\"abcdefghijk\"", StringComparison.Ordinal)
               && handler.Requests[1].Body.Contains("\"continuation\":\"FIRST\"", StringComparison.Ordinal),
            "Żądania powinny używać stałego adresu YouTube i nie wymagać tokenu konta.");
    }

    private static void ReportsFailureWithoutEchoingServerText()
    {
        var handler = new QueueHandler(new HttpResponseMessage(HttpStatusCode.Forbidden)
        {
            Content = new StringContent("PRYWATNA-ODPOWIEDZ-SERWERA")
        });
        using var client = new YouTubeCommentClient(new HttpClient(handler));
        try
        {
            _ = client.ReadAsync("abcdefghijk", CancellationToken.None)
                .GetAwaiter().GetResult();
            throw new Exception("Odmowę YouTube przyjęto jako sukces.");
        }
        catch (InvalidOperationException exception)
        {
            Assert(exception.Message == "YouTube odmówił odczytu komentarzy tego filmu."
                   && !exception.ToString().Contains("PRYWATNA-ODPOWIEDZ-SERWERA", StringComparison.Ordinal),
                "Odmowa ujawnia odpowiedź serwera albo ma niewłaściwy komunikat.");
        }
    }

    private static void UnreadableResponseIsNotPresentedAsEmptyComments()
    {
        var handler = new QueueHandler(Json("{}"));
        using var client = new YouTubeCommentClient(new HttpClient(handler));
        try
        {
            _ = client.ReadAsync("abcdefghijk", CancellationToken.None)
                .GetAwaiter().GetResult();
            throw new Exception("Zmieniony format odpowiedzi został uznany za brak komentarzy.");
        }
        catch (InvalidDataException exception)
        {
            Assert(exception.Message == "YouTube zwrócił nieczytelne komentarze.",
                "Zmiana formatu YouTube nie ma użytkowego komunikatu.");
        }
    }

    private static void RejectsUnsafeVideoId()
    {
        var handler = new QueueHandler();
        using var client = new YouTubeCommentClient(new HttpClient(handler));
        try
        {
            _ = client.ReadAsync("../sekret", CancellationToken.None)
                .GetAwaiter().GetResult();
            throw new Exception("Nieprawidłowy identyfikator przyjęto jako sukces.");
        }
        catch (InvalidDataException)
        {
            Assert(handler.Requests.Count == 0, "Niebezpieczne ID wysłano do sieci.");
        }
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body)
    };

    private sealed class QueueHandler(params HttpResponseMessage[] responses) : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses = new(responses);
        internal List<(string Host, string Path, string Body, string? Authorization)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add((request.RequestUri!.Host, request.RequestUri.AbsolutePath,
                await request.Content!.ReadAsStringAsync(cancellationToken),
                request.Headers.Authorization?.Parameter));
            return _responses.Dequeue();
        }
    }
}
