using System.Text.Json;
using System.Text.Json.Serialization;
using AccessibleMediaController.Core.Presentation;
using AccessibleMediaController.Core.Sessions;
using AccessibleMediaController.Core.Tidal;

namespace AccessibleMediaController.LiteHost.Protocol;

/// <summary>
/// Waski kontrakt katalogu TIDAL. Token nigdy nie przechodzi przez JSON-lines;
/// frontend wysyla tylko tozsamosc widocznego kontenera, a host zwraca dane
/// potrzebne do kolejnej listy. Identyfikatory pozostaja polami modelu i nie sa
/// gotowymi etykietami dostepnosciowymi.
/// </summary>
public static class LiteTidalCatalogContract
{
    public const string AccountStatusOperation = "tidal.accountStatus";
    public const string ConfigureOperation = "tidal.configure";
    public const string LoginOperation = "tidal.login";
    public const string DisconnectOperation = "tidal.disconnect";
    public const string SearchOperation = "tidal.search";
    public const string ContainerItemsOperation = "tidal.containerItems";
    public const string CollectionViewOperation = "tidal.collectionView";
    public const string MembershipOperation = "tidal.collectionMembership";
    public const string PlaylistCreateOperation = "tidal.playlistCreate";
    public const string PlaylistAddItemsOperation = "tidal.playlistAddItems";
    public const string PlaylistPlaceOperation = "tidal.playlistPlaceBefore";
    public const string PlaylistRemoveItemsOperation = "tidal.playlistRemoveItems";

    private static readonly IReadOnlyDictionary<string, MediaItemKind> Kinds =
        new Dictionary<string, MediaItemKind>(StringComparer.OrdinalIgnoreCase)
        {
            ["album"] = MediaItemKind.Album,
            ["artist"] = MediaItemKind.Artist,
            ["playlist"] = MediaItemKind.Playlist
        };

    private static readonly IReadOnlyDictionary<string, MediaItemKind> CollectionKinds =
        new Dictionary<string, MediaItemKind>(StringComparer.OrdinalIgnoreCase)
        {
            ["track"] = MediaItemKind.Track,
            ["video"] = MediaItemKind.Video,
            ["album"] = MediaItemKind.Album,
            ["artist"] = MediaItemKind.Artist,
            ["playlist"] = MediaItemKind.Playlist
        };

    private static readonly IReadOnlyDictionary<string, ArtistBrowseSection> ArtistSections =
        new Dictionary<string, ArtistBrowseSection>(StringComparer.OrdinalIgnoreCase)
        {
            ["albums"] = ArtistBrowseSection.Albums,
            ["tracks"] = ArtistBrowseSection.Tracks,
            ["similarArtists"] = ArtistBrowseSection.SimilarArtists
        };

    public static LiteTidalAccountStatusResult CreateAccountStatus(
        bool configured,
        bool connected,
        string? accountDisplayName,
        string? redirectUri = null)
    {
        var name = CleanLabel(accountDisplayName);
        var label = !configured
            ? "Konto TIDAL nie jest skonfigurowane."
            : connected
                ? name.Length == 0
                    ? "Konto TIDAL jest połączone."
                    : $"Konto TIDAL jest połączone: {name}."
                : "Konto TIDAL nie jest połączone.";
        return new(configured, connected, label, name.Length == 0 ? null : name, redirectUri);
    }

    public static LiteTidalLoginResult CreateLoginResult(string? accountDisplayName)
    {
        var name = CleanLabel(accountDisplayName);
        return new(
            true,
            name.Length == 0
                ? "Zalogowano konto TIDAL."
                : $"Zalogowano konto TIDAL: {name}.");
    }

    public static LiteTidalLoginResult CreateDisconnectResult() =>
        new(false, "Odłączono konto katalogu TIDAL w tym profilu AMC. Połączenie odtwarzacza pozostaje osobne.");

    public static string ReadClientId(JsonElement args)
    {
        var value = LiteArgs.RequireText(args, "clientId").Trim();
        if (value.Length is < 1 or > 256 || value.Any(char.IsWhiteSpace))
            throw new LiteRequestException(
                "Wpisz poprawny identyfikator aplikacji TIDAL. Nie wpisuj Client Secret.");
        return value;
    }

    private static string CleanLabel(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var text = string.Join(
            " ",
            value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length <= 200 ? text : text[..200];
    }

    public static string ReadSearchQuery(JsonElement args)
    {
        var query = LiteArgs.RequireText(args, "query").Trim();
        if (query.Length == 0)
            throw new LiteRequestException("Wpisz tekst do wyszukania w TIDAL.");
        if (query.Length > 200)
            throw new LiteRequestException("Tekst wyszukiwania TIDAL jest zbyt długi.");
        return query;
    }

    public static LiteTidalContainerResult CreateSearchResult(
        IReadOnlyList<MediaItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new LiteTidalContainerResult(
            "Wyniki wyszukiwania TIDAL",
            items
                .Where(item => item.IsAvailable
                    && item.Kind is MediaItemKind.Track or MediaItemKind.Video
                        or MediaItemKind.Album or MediaItemKind.Artist or MediaItemKind.Playlist
                    && !string.IsNullOrWhiteSpace(item.Id)
                    && !string.IsNullOrWhiteSpace(item.Title)
                    && !string.IsNullOrWhiteSpace(item.ExternalId))
                .Select(LiteTidalCatalogItem.FromMediaItem)
                .DistinctBy(item => item.Id, StringComparer.Ordinal)
                .ToArray());
    }

    public static LiteTidalContainerRequest ReadRequest(JsonElement args)
    {
        var itemId = LiteArgs.RequireText(args, "itemId").Trim();
        var externalId = LiteArgs.RequireText(args, "externalId").Trim();
        var title = LiteArgs.RequireText(args, "title").Trim();
        var kindName = LiteArgs.RequireText(args, "kind").Trim();
        if (!Kinds.TryGetValue(kindName, out var kind))
            throw new LiteRequestException("Ten rodzaj elementu TIDAL nie jest kontenerem.");
        if (!ExternalIdMatchesKind(externalId, kind))
            throw new LiteRequestException("Element TIDAL ma nieprawidłową tożsamość katalogową.");

        ArtistBrowseSection? section = null;
        if (LiteArgs.ReadText(args, "artistSection") is { } sectionName)
        {
            if (kind != MediaItemKind.Artist
                || !ArtistSections.TryGetValue(sectionName.Trim(), out var parsed))
            {
                throw new LiteRequestException(
                    "Wybrana kategoria nie należy do wykonawcy TIDAL.");
            }
            section = parsed;
        }

        return new LiteTidalContainerRequest(
            new MediaItem
            {
                Id = itemId,
                ExternalId = externalId,
                Title = title,
                Artist = LiteArgs.ReadText(args, "artist")?.Trim() ?? string.Empty,
                Kind = kind,
                PublicUri = LiteArgs.ReadText(args, "publicUri")?.Trim()
            },
            section);
    }

    public static LiteTidalContainerResult CreateResult(
        MediaItem container,
        ArtistBrowseSection? section,
        IReadOnlyList<MediaItem> items)
    {
        ArgumentNullException.ThrowIfNull(container);
        ArgumentNullException.ThrowIfNull(items);
        var label = section is not null
            ? section.Value.Label()
            : container.Kind switch
            {
                MediaItemKind.Album => "Album",
                MediaItemKind.Artist => "Wykonawca",
                MediaItemKind.Playlist => "Playlista",
                _ => "TIDAL"
            };
        return new LiteTidalContainerResult(
            $"{label}, {container.Title}",
            items
                .Where(item => item.IsAvailable
                    && item.Kind is MediaItemKind.Track or MediaItemKind.Video
                        or MediaItemKind.Album or MediaItemKind.Artist or MediaItemKind.Playlist
                    && !string.IsNullOrWhiteSpace(item.Id)
                    && !string.IsNullOrWhiteSpace(item.Title)
                    && !string.IsNullOrWhiteSpace(item.ExternalId))
                .Select(LiteTidalCatalogItem.FromMediaItem)
                .DistinctBy(item => item.Id, StringComparer.Ordinal)
                .ToArray());
    }

    public static string ReadCollectionView(JsonElement args)
    {
        var view = LiteArgs.RequireText(args, "view").Trim().ToLowerInvariant();
        return view is "library" or "favorites" or "playlists"
            or "songs" or "albums" or "artists"
            ? view
            : throw new LiteRequestException("Nieznany widok kolekcji TIDAL.");
    }

    public static LiteTidalCollectionViewResult CreateCollectionViewResult(
        string view,
        IReadOnlyList<MediaItem> items,
        string warning = "")
    {
        var filtered = view switch
        {
            "favorites" => items.Where(item => item.IsAvailable
                && TidalCollectionSemantics.UsesFavorites(item.Kind)
                && item.IsFavorite),
            "songs" => items.Where(item => item.IsAvailable
                && item.Kind == MediaItemKind.Track
                && item.IsFavorite),
            "playlists" => items.Where(item => item.IsAvailable
                && item.Kind == MediaItemKind.Playlist
                && item.IsInLibrary),
            "albums" => items.Where(item => item.IsAvailable
                && item.Kind == MediaItemKind.Album
                && item.IsInLibrary),
            "artists" => items.Where(item => item.IsAvailable
                && item.Kind == MediaItemKind.Artist
                && item.IsInLibrary),
            _ => items.Where(item => item.IsAvailable
                && TidalCollectionSemantics.UsesLibrary(item.Kind)
                && item.IsInLibrary)
        };
        var heading = view switch
        {
            "favorites" => "Ulubione TIDAL",
            "playlists" => "Playlisty TIDAL",
            "songs" => "Utwory TIDAL",
            "albums" => "Albumy TIDAL",
            "artists" => "Wykonawcy TIDAL",
            _ => "Biblioteka TIDAL"
        };
        return new LiteTidalCollectionViewResult(
            heading,
            filtered.Select(LiteTidalCatalogItem.FromMediaItem)
                .DistinctBy(item => item.Id, StringComparer.Ordinal)
                .ToArray(),
            warning);
    }

    public static LiteTidalMembershipRequest ReadMembershipRequest(JsonElement args)
    {
        var mode = LiteArgs.RequireText(args, "mode").Trim().ToLowerInvariant();
        if (mode is not ("favorite" or "library"))
            throw new LiteRequestException("Nieznany rodzaj kolekcji TIDAL.");
        if (!args.TryGetProperty("items", out var rawItems)
            || rawItems.ValueKind != JsonValueKind.Array)
        {
            throw new LiteRequestException("Nie przekazano elementów TIDAL.");
        }

        var items = new List<MediaItem>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var raw in rawItems.EnumerateArray())
        {
            if (raw.ValueKind != JsonValueKind.Object) continue;
            var id = LiteArgs.RequireText(raw, "itemId").Trim();
            var externalId = LiteArgs.RequireText(raw, "externalId").Trim();
            var title = LiteArgs.RequireText(raw, "title").Trim();
            var kindName = LiteArgs.RequireText(raw, "kind").Trim();
            if (!CollectionKinds.TryGetValue(kindName, out var kind)
                || !ExternalIdMatchesKind(externalId, kind))
            {
                throw new LiteRequestException(
                    "Element TIDAL ma nieprawidłową tożsamość katalogową.");
            }
            var expectedMode = TidalCollectionSemantics.UsesFavorites(kind)
                ? "favorite"
                : "library";
            if (!string.Equals(mode, expectedMode, StringComparison.Ordinal))
            {
                throw new LiteRequestException(mode == "favorite"
                    ? "Do Ulubionych TIDAL można dodać utwory i materiały wideo."
                    : "Do Biblioteki TIDAL można dodać albumy, wykonawców i playlisty.");
            }
            if (!seen.Add(id)) continue;
            items.Add(new MediaItem
            {
                Id = id,
                ExternalId = externalId,
                Title = title,
                Artist = LiteArgs.ReadText(raw, "artist")?.Trim() ?? string.Empty,
                Kind = kind,
                PublicUri = LiteArgs.ReadText(raw, "publicUri")?.Trim()
            });
        }
        if (items.Count == 0)
            throw new LiteRequestException("Brak elementów TIDAL możliwych do zapisania.");

        bool? requestedAddition = null;
        if (args.TryGetProperty("add", out var add))
        {
            if (add.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                throw new LiteRequestException("Pole add musi mieć wartość logiczną.");
            requestedAddition = add.GetBoolean();
        }
        return new LiteTidalMembershipRequest(mode, items, requestedAddition);
    }

    public static string ReadPlaylistName(JsonElement args)
    {
        var name = LiteArgs.RequireText(args, "name").Trim();
        if (name.Length is < 1 or > 100)
            throw new LiteRequestException("Nazwa playlisty TIDAL musi mieć od 1 do 100 znaków.");
        return name;
    }

    public static LiteTidalPlaylistAddRequest ReadPlaylistAddRequest(JsonElement args)
    {
        if (!args.TryGetProperty("playlistExternalIds", out var rawPlaylists)
            || rawPlaylists.ValueKind != JsonValueKind.Array)
            throw new LiteRequestException("Wybierz playlistę TIDAL.");
        var playlistIds = rawPlaylists.EnumerateArray()
            .Where(value => value.ValueKind == JsonValueKind.String)
            .Select(value => value.GetString()?.Trim() ?? string.Empty)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (playlistIds.Length is < 1 or > 20
            || playlistIds.Any(id => !ExternalIdMatchesKind(id, MediaItemKind.Playlist)))
            throw new LiteRequestException("Wybierz od 1 do 20 playlist TIDAL.");
        if (!args.TryGetProperty("items", out var rawItems)
            || rawItems.ValueKind != JsonValueKind.Array)
            throw new LiteRequestException("Wybierz utwór lub album TIDAL.");
        var items = new List<MediaItem>();
        foreach (var raw in rawItems.EnumerateArray())
        {
            if (raw.ValueKind != JsonValueKind.Object) continue;
            var kindName = LiteArgs.RequireText(raw, "kind").Trim();
            if (!CollectionKinds.TryGetValue(kindName, out var kind)
                || kind is not (MediaItemKind.Track or MediaItemKind.Video or MediaItemKind.Album))
                throw new LiteRequestException("Do playlisty TIDAL można dodać utwór, wideo albo album.");
            var externalId = LiteArgs.RequireText(raw, "externalId").Trim();
            if (!ExternalIdMatchesKind(externalId, kind))
                throw new LiteRequestException("Element TIDAL ma nieprawidłową tożsamość katalogową.");
            items.Add(new MediaItem
            {
                Id = LiteArgs.RequireText(raw, "itemId").Trim(),
                ExternalId = externalId,
                Title = LiteArgs.RequireText(raw, "title").Trim(),
                Artist = LiteArgs.ReadText(raw, "artist")?.Trim() ?? string.Empty,
                Kind = kind
            });
        }
        if (items.Count is < 1 or > 500)
            throw new LiteRequestException("Wybierz od 1 do 500 elementów TIDAL.");
        return new LiteTidalPlaylistAddRequest(playlistIds, items);
    }

    public static LiteTidalPlaylistRemoveRequest ReadPlaylistRemoveRequest(JsonElement args)
    {
        var playlistId = LiteArgs.RequireText(args, "playlistExternalId").Trim();
        if (!ExternalIdMatchesKind(playlistId, MediaItemKind.Playlist))
            throw new LiteRequestException("Nie wskazano otwartej playlisty TIDAL.");
        if (!args.TryGetProperty("itemIds", out var rawItems)
            || rawItems.ValueKind != JsonValueKind.Array)
            throw new LiteRequestException("Wybierz pozycje playlisty TIDAL.");
        var itemIds = rawItems.EnumerateArray()
            .Where(value => value.ValueKind == JsonValueKind.String)
            .Select(value => value.GetString()?.Trim() ?? string.Empty)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        if (itemIds.Length is < 1 or > 500
            || itemIds.Any(id => id.Length > 200 || !id.Contains(":entry:", StringComparison.Ordinal)))
            throw new LiteRequestException("Wybierz od 1 do 500 pozycji otwartej playlisty TIDAL.");
        return new LiteTidalPlaylistRemoveRequest(playlistId, itemIds);
    }

    private static bool ExternalIdMatchesKind(string externalId, MediaItemKind kind)
    {
        var prefix = kind switch
        {
            MediaItemKind.Track => "tracks:",
            MediaItemKind.Video => "videos:",
            MediaItemKind.Album => "albums:",
            MediaItemKind.Artist => "artists:",
            MediaItemKind.Playlist => "playlists:",
            _ => string.Empty
        };
        return prefix.Length > 0
            && externalId.StartsWith(prefix, StringComparison.Ordinal)
            && externalId.Length > prefix.Length;
    }
}

public sealed record LiteTidalMembershipRequest(
    string Mode,
    IReadOnlyList<MediaItem> Items,
    bool? RequestedAddition);

public sealed record LiteTidalPlaylistAddRequest(
    IReadOnlyList<string> PlaylistExternalIds,
    IReadOnlyList<MediaItem> Items);

public sealed record LiteTidalPlaylistRemoveRequest(
    string PlaylistExternalId,
    IReadOnlyList<string> ItemIds);

public sealed record LiteTidalAccountStatusResult(
    [property: JsonPropertyName("configured")] bool Configured,
    [property: JsonPropertyName("connected")] bool Connected,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("accountDisplayName")] string? AccountDisplayName,
    [property: JsonPropertyName("redirectUri")] string? RedirectUri);

public sealed record LiteTidalLoginResult(
    [property: JsonPropertyName("connected")] bool Connected,
    [property: JsonPropertyName("message")] string Message);

public sealed record LiteTidalMembershipResult(
    [property: JsonPropertyName("added")] bool Added,
    [property: JsonPropertyName("changed")] int Changed,
    [property: JsonPropertyName("itemIds")] IReadOnlyList<string> ItemIds,
    [property: JsonPropertyName("message")] string Message);

public sealed record LiteTidalContainerRequest(
    MediaItem Container,
    ArtistBrowseSection? ArtistSection);

public sealed record LiteTidalContainerResult(
    [property: JsonPropertyName("heading")] string Heading,
    [property: JsonPropertyName("items")] IReadOnlyList<LiteTidalCatalogItem> Items);

public sealed record LiteTidalCollectionViewResult(
    [property: JsonPropertyName("heading")] string Heading,
    [property: JsonPropertyName("items")] IReadOnlyList<LiteTidalCatalogItem> Items,
    [property: JsonPropertyName("warning")] string Warning);

public sealed record LiteTidalCatalogItem(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("externalId")] string ExternalId,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("artist")] string Artist,
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("durationTicks")] long DurationTicks,
    [property: JsonPropertyName("publicUri")] string? PublicUri,
    [property: JsonPropertyName("relatedAlbumExternalId")] string? RelatedAlbumExternalId,
    [property: JsonPropertyName("relatedAlbumTitle")] string? RelatedAlbumTitle,
    [property: JsonPropertyName("relatedArtistExternalId")] string? RelatedArtistExternalId,
    [property: JsonPropertyName("relatedArtistName")] string? RelatedArtistName,
    [property: JsonPropertyName("collectionAddedUtcTicks")] long? CollectionAddedUtcTicks,
    [property: JsonPropertyName("isFavorite")] bool IsFavorite,
    [property: JsonPropertyName("isInLibrary")] bool IsInLibrary)
{
    public static LiteTidalCatalogItem FromMediaItem(MediaItem item) => new(
        item.Id,
        item.ExternalId!,
        item.Title,
        item.Artist,
        item.Kind.ToString().ToLowerInvariant(),
        Math.Max(0, item.Duration.Ticks),
        string.IsNullOrWhiteSpace(item.PublicUri) ? null : item.PublicUri,
        item.RelatedAlbumExternalId,
        item.RelatedAlbumTitle,
        item.RelatedArtistExternalId,
        item.RelatedArtistName,
        item.CollectionAddedUtcTicks,
        item.IsFavorite,
        item.IsInLibrary);
}
