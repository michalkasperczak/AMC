using System.Text.Json;
using System.Text.Json.Serialization;
using AccessibleMediaController.Core.YouTube;

namespace AccessibleMediaController.LiteHost.Protocol;

internal static class LiteYouTubeCommentsContract
{
    internal const string Operation = "youtube.comments";

    internal static string ReadVideoId(JsonElement args)
    {
        if (args.ValueKind != JsonValueKind.Object
            || !args.TryGetProperty("address", out var value)
            || value.ValueKind != JsonValueKind.String)
            throw new LiteRequestException("Wybierz film YouTube.");
        var address = value.GetString();
        if (string.IsNullOrWhiteSpace(address) || address.Length > 2048
            || !Uri.TryCreate(address, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || uri.UserInfo.Length != 0 || !uri.IsDefaultPort && uri.Port != 443)
            throw new LiteRequestException("Wybierz film YouTube.");
        var host = uri.Host.ToLowerInvariant();
        var path = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string? videoId = null;
        if (host == "youtu.be" && path.Length == 1)
            videoId = path[0];
        else if (host == "youtube.com" || host == "www.youtube.com" || host == "m.youtube.com")
        {
            if (path.Length == 1 && path[0].Equals("watch", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var part in uri.Query.TrimStart('?').Split('&'))
                {
                    var fields = part.Split('=', 2);
                    if (fields.Length == 2 && fields[0] == "v")
                    {
                        videoId = Uri.UnescapeDataString(fields[1]);
                        break;
                    }
                }
            }
            else if (path.Length == 2 && path[0] is "shorts" or "live" or "embed")
                videoId = path[1];
        }
        if (videoId is null || videoId.Length != 11
            || videoId.Any(character => !char.IsAsciiLetterOrDigit(character)
                                         && character is not '-' and not '_'))
            throw new LiteRequestException("Wybierz film YouTube.");
        return videoId;
    }

    internal static LiteYouTubeCommentsResult CreateResult(YouTubeCommentPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        var text = new System.Text.StringBuilder();
        if (page.Comments.Count == 0)
            text.Append("Brak komentarzy albo komentarze są wyłączone dla tego filmu.");
        else
        {
            text.Append("Komentarze YouTube: ").Append(page.Comments.Count).AppendLine(".").AppendLine();
            for (var index = 0; index < page.Comments.Count; index++)
            {
                var comment = page.Comments[index];
                text.Append(index + 1).Append(". ").Append(comment.Author);
                if (!string.IsNullOrEmpty(comment.PublishedAt))
                    text.Append(", ").Append(comment.PublishedAt);
                text.AppendLine().AppendLine(comment.Text).AppendLine();
            }
        }
        if (page.HasMore)
            text.AppendLine("Pokazano pierwsze komentarze. Dalsze nie są wczytane.");
        return new LiteYouTubeCommentsResult(text.ToString().TrimEnd());
    }
}

internal sealed record LiteYouTubeCommentsResult(
    [property: JsonPropertyName("text")] string Text);
