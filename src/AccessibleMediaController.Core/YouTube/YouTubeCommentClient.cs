using System.Net;
using System.Text;
using System.Text.Json;

namespace AccessibleMediaController.Core.YouTube;

public sealed record YouTubeComment(string Author, string Text, string PublishedAt);
public sealed record YouTubeCommentPage(IReadOnlyList<YouTubeComment> Comments, bool HasMore);

/// <summary>
/// Bounded, anonymous read of the public comments shown by YouTube's web client.
/// This endpoint is internal and may change; keep it isolated from playback.
/// </summary>
public sealed class YouTubeCommentClient : IDisposable
{
    private static readonly Uri Endpoint =
        new("https://www.youtube.com/youtubei/v1/next?prettyPrint=false");
    private const int MaximumPages = 5;
    private const int MaximumComments = 100;
    private readonly HttpClient _http;
    private readonly bool _ownsHttp;

    public YouTubeCommentClient(HttpClient? httpClient = null)
    {
        _http = httpClient ?? new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(30),
            MaxResponseContentBufferSize = 4 * 1024 * 1024
        };
        _ownsHttp = httpClient is null;
    }

    public async Task<YouTubeCommentPage> ReadAsync(
        string videoId, CancellationToken cancellationToken)
    {
        if (videoId is null || videoId.Length != 11 || videoId.Any(character =>
                !char.IsAsciiLetterOrDigit(character) && character is not '-' and not '_'))
            throw new InvalidDataException("Wybierz film YouTube.");

        using var first = await PostAsync(new { videoId }, cancellationToken)
            .ConfigureAwait(false);
        var initial = GetPath(first.RootElement,
            "contents", "twoColumnWatchNextResults", "results");
        if (initial.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("YouTube zwrócił nieczytelne komentarze.");
        var token = FindToken(initial);
        if (token is null) return new YouTubeCommentPage([], false);

        var comments = new List<YouTubeComment>(MaximumComments);
        var seenTokens = new HashSet<string>(StringComparer.Ordinal);
        for (var pageNumber = 0;
             pageNumber < MaximumPages && token is not null && comments.Count < MaximumComments;
             pageNumber++)
        {
            if (token.Length > 8192)
                throw new InvalidDataException("YouTube zwrócił nieprawidłowy znacznik strony komentarzy.");
            if (!seenTokens.Add(token))
                throw new InvalidDataException("YouTube zwrócił powtarzającą się stronę komentarzy.");
            using var page = await PostAsync(new { continuation = token }, cancellationToken)
                .ConfigureAwait(false);
            CollectComments(page.RootElement, comments);
            token = FindNextCommentToken(page.RootElement);
        }
        return new YouTubeCommentPage(comments, token is not null);
    }

    private async Task<JsonDocument> PostAsync(object query, CancellationToken cancellationToken)
    {
        var body = JsonSerializer.Serialize(new
        {
            context = new
            {
                client = new
                {
                    clientName = "WEB",
                    clientVersion = "2.20251101.00.00",
                    hl = "en"
                }
            },
            query
        });
        // Flatten query into the same top-level shape as the web client.
        using var queryDocument = JsonDocument.Parse(JsonSerializer.Serialize(query));
        using var bodyDocument = JsonDocument.Parse(body);
        var root = new Dictionary<string, object?>
        {
            ["context"] = bodyDocument.RootElement.GetProperty("context").Clone()
        };
        foreach (var property in queryDocument.RootElement.EnumerateObject())
            root[property.Name] = property.Value.Clone();
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(root), Encoding.UTF8, "application/json")
        };
        request.Headers.UserAgent.ParseAdd("AMC-Test/1.0");
        using var response = await _http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(response.StatusCode switch
            {
                HttpStatusCode.TooManyRequests => "YouTube chwilowo ograniczył odczyt komentarzy. Spróbuj później.",
                HttpStatusCode.Forbidden => "YouTube odmówił odczytu komentarzy tego filmu.",
                _ => "Nie udało się pobrać komentarzy YouTube."
            });
        var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken)
            .ConfigureAwait(false);
        if (bytes.Length > 4 * 1024 * 1024)
            throw new InvalidDataException("Odpowiedź komentarzy YouTube jest zbyt duża.");
        try { return JsonDocument.Parse(bytes); }
        catch (JsonException)
        {
            throw new InvalidDataException("YouTube zwrócił nieczytelne komentarze.");
        }
    }

    private static JsonElement GetPath(JsonElement root, params string[] names)
    {
        foreach (var name in names)
        {
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty(name, out root)) return default;
        }
        return root;
    }

    private static string? FindToken(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            var command = GetPath(value, "continuationCommand", "token");
            if (command.ValueKind == JsonValueKind.String)
                return command.GetString();
            foreach (var property in value.EnumerateObject())
            {
                var token = FindToken(property.Value);
                if (!string.IsNullOrEmpty(token)) return token;
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
            foreach (var child in value.EnumerateArray())
            {
                var token = FindToken(child);
                if (!string.IsNullOrEmpty(token)) return token;
            }
        return null;
    }

    private static string? FindNextCommentToken(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            if (value.TryGetProperty("continuationItems", out var items)
                && items.ValueKind == JsonValueKind.Array && items.GetArrayLength() > 0)
            {
                var last = items[items.GetArrayLength() - 1];
                if (GetPath(last, "continuationItemRenderer").ValueKind == JsonValueKind.Object)
                    return FindToken(last);
            }
            foreach (var property in value.EnumerateObject())
            {
                var token = FindNextCommentToken(property.Value);
                if (token is not null) return token;
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
            foreach (var child in value.EnumerateArray())
            {
                var token = FindNextCommentToken(child);
                if (token is not null) return token;
            }
        return null;
    }

    private static void CollectComments(JsonElement value, List<YouTubeComment> comments)
    {
        if (comments.Count >= MaximumComments) return;
        if (value.ValueKind == JsonValueKind.Object)
        {
            if (value.TryGetProperty("commentEntityPayload", out var payload)
                && payload.ValueKind == JsonValueKind.Object)
            {
                var level = GetPath(payload, "properties", "replyLevel");
                if (level.ValueKind != JsonValueKind.Number || level.TryGetInt32(out var number) && number == 0)
                {
                    var content = GetPath(payload, "properties", "content", "content");
                    if (content.ValueKind == JsonValueKind.String)
                    {
                        var author = GetPath(payload, "author", "displayName");
                        var published = GetPath(payload, "properties", "publishedTime");
                        comments.Add(new YouTubeComment(
                            Clean(GetStringSafe(author), 120, "Autor nieznany").TrimStart('@'),
                            Clean(content.GetString(), 3000, "Komentarz bez treści"),
                            Clean(GetStringSafe(published), 80, "")));
                    }
                }
                return;
            }
            foreach (var property in value.EnumerateObject())
                CollectComments(property.Value, comments);
        }
        else if (value.ValueKind == JsonValueKind.Array)
            foreach (var child in value.EnumerateArray())
                CollectComments(child, comments);
    }

    private static string GetStringSafe(JsonElement value) =>
        value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    private static string Clean(string? value, int maximum, string fallback)
    {
        var text = new string((value ?? "")
            .Where(character => character is '\n' or '\t' || !char.IsControl(character))
            .ToArray()).Trim();
        return text.Length == 0 ? fallback :
            text.Length <= maximum ? text : text[..maximum].TrimEnd() + "…";
    }

    public void Dispose()
    {
        if (_ownsHttp) _http.Dispose();
    }
}
