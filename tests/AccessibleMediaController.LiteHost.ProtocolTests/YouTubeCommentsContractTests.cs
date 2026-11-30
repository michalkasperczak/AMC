using System.Text.Json;
using AccessibleMediaController.Core.YouTube;
using AccessibleMediaController.LiteHost.Protocol;

namespace AccessibleMediaController.LiteHost.ProtocolTests;

internal static class YouTubeCommentsContractTests
{
    internal static void Run()
    {
        AcceptsOnlyPublicYouTubeVideoAddresses();
        SerializesOnlyReadableCommentText();
        Console.WriteLine("OK: kontrakt anonimowych komentarzy YouTube (2 scenariusze)");
    }

    private static void AcceptsOnlyPublicYouTubeVideoAddresses()
    {
        using var valid = JsonDocument.Parse(
            """{"address":"https://www.youtube.com/watch?v=abcdefghijk"}""");
        Check(LiteYouTubeCommentsContract.ReadVideoId(valid.RootElement) == "abcdefghijk",
            "Poprawny film YouTube nie został rozpoznany.");
        foreach (var address in new[]
                 {
                     "https://youtube.com.evil.example/watch?v=abcdefghijk",
                     "http://www.youtube.com/watch?v=abcdefghijk",
                     "https://www.youtube.com/watch?v=../sekret",
                     "https://www.youtube.com/channel/UCabc"
                 })
        {
            using var invalid = JsonDocument.Parse("{\"address\":\"" + address + "\"}");
            try
            {
                _ = LiteYouTubeCommentsContract.ReadVideoId(invalid.RootElement);
                throw new Exception("Nieprawidłowy adres filmu został przyjęty.");
            }
            catch (LiteRequestException) { }
        }
    }

    private static void SerializesOnlyReadableCommentText()
    {
        var result = LiteYouTubeCommentsContract.CreateResult(new YouTubeCommentPage(
            [new YouTubeComment("Anna", "Dostępny komentarz", "2 dni temu")], true));
        var json = LiteJson.Serialize(result);
        Check(json.Contains("Dostępny komentarz", StringComparison.Ordinal)
              && json.Contains("Dalsze nie są wczytane", StringComparison.Ordinal)
              && !json.Contains("videoId", StringComparison.Ordinal)
              && !json.Contains("accessToken", StringComparison.Ordinal),
            "Odpowiedź zgubiła treść albo ujawniła techniczny identyfikator.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
