"""Read-only source aggregation for the wxPython search window."""

from __future__ import annotations

from dataclasses import dataclass
import json
from pathlib import Path

from .library_source import LibrarySource
from .list_model import Row, rows_from_stations
from .navigation import LibraryView, SessionId
from .podcast_source import PodcastSource, subscription_rows
from .radio_source import RadioSource, SCOPE_LIBRARY
from .search_catalog import SearchEntry

TIDAL_VIEW_LIBRARY = "library"
TIDAL_VIEW_FAVORITES = "favorites"
TIDAL_VIEW_PLAYLISTS = "playlists"
TIDAL_VIEW_SONGS = "songs"
TIDAL_VIEW_ALBUMS = "albums"
TIDAL_VIEW_ARTISTS = "artists"


def spotify_cached_entries(
    loaded_rows: tuple[Row, ...], playback_history: list[dict],
    state_path: Path | None = None,
) -> tuple[SearchEntry, ...]:
    """Search loaded, historical and saved Spotify rows without a network request."""
    from .spotify_source import history_rows as spotify_history_rows, _row

    saved_rows: list[Row] = []
    if state_path is not None:
        try:
            raw = json.loads(Path(state_path).read_text(encoding="utf-8-sig"))
            spotify = raw.get("spotify") if isinstance(raw, dict) else None
            saved = spotify.get("cachedCollectionItems") if isinstance(spotify, dict) else None
            if isinstance(saved, list):
                for item in saved:
                    if not isinstance(item, dict):
                        continue
                    row = _row({**item, "kind": str(item.get("kind") or "").lower()})
                    if row is not None:
                        saved_rows.append(row)
        except (OSError, UnicodeError, ValueError):
            # The loaded page and history still work if the host is replacing
            # its state file during a background save.
            pass

    seen: set[str] = set()
    entries: list[SearchEntry] = []
    for row in (*loaded_rows, *spotify_history_rows(playback_history), *saved_rows):
        if (
            not row.service_id
            or row.kind not in (
                "track", "episode", "album", "artist", "playlist", "podcast"
            )
            or row.item_id in seen
        ):
            continue
        seen.add(row.item_id)
        entries.append(
            SearchEntry(SessionId.SPOTIFY, row, remote_kind="spotifyCatalog")
        )
    return tuple(entries)


def apple_music_cached_entries(
    loaded_rows: tuple[Row, ...],
    source_view: LibraryView | None,
) -> tuple[SearchEntry, ...]:
    """Search the currently loaded, sanitized Apple Music page.

    These rows already exist on the active list and can be selected there.
    Provider objects and identifiers remain outside the search presentation.
    """

    return tuple(
        SearchEntry(
            SessionId.APPLE_MUSIC,
            row,
            source_view,
        )
        for row in loaded_rows
        if row.kind != "loadMore" and bool(row.item_id) and bool(row.title)
    )


@dataclass(frozen=True, slots=True)
class SearchCollection:
    entries: tuple[SearchEntry, ...]
    warnings: tuple[str, ...] = ()


class SearchSources:
    """Build the searchable cached catalogue without modifying the profile."""

    def __init__(
        self,
        library: LibrarySource,
        radio: RadioSource,
        podcasts: PodcastSource,
        tidal: object | None,
        radioarchiwista: object | None = None,
    ) -> None:
        self.library = library
        self.radio = radio
        self.podcasts = podcasts
        self.tidal = tidal
        self.radioarchiwista = radioarchiwista

    def collect(self, session_ids: tuple[SessionId, ...]) -> SearchCollection:
        return self._collect(session_ids, None)

    def collect_query(self, session_ids: tuple[SessionId, ...], query: str) -> SearchCollection:
        """Collect saved matches without hydrating every podcast episode."""
        return self._collect(session_ids, query)

    def _collect(self, session_ids: tuple[SessionId, ...], query: str | None) -> SearchCollection:
        entries: list[SearchEntry] = []
        warnings: list[str] = []
        for session_id in session_ids:
            try:
                entries.extend(self._session_entries(session_id, query))
                if session_id is SessionId.PODCASTS and query is not None:
                    if sum(entry.session_id is SessionId.PODCASTS and entry.row.kind == "episode"
                           for entry in entries) >= 2_000:
                        warnings.append("Pokazano najwyżej 2000 odcinków. Zawęź wyszukiwanie.")
            except Exception:
                # One unavailable profile/service must not erase valid global
                # results from the other sessions.  The dialog receives only
                # a short, intentional label, never the exception repr.
                warnings.append(
                    f"Nie udało się odczytać zapisanych danych: "
                    f"{self._session_label(session_id)}"
                )
        return SearchCollection(tuple(entries), tuple(warnings))

    def _session_entries(self, session_id: SessionId, query: str | None) -> list[SearchEntry]:
        if session_id is SessionId.FILES:
            view = self.library.load_view("all_files")
            return [
                SearchEntry(SessionId.FILES, row, LibraryView.ALL_FILES)
                for row in view.rows
            ]
        if session_id is SessionId.RADIO:
            # Only durable Library entries can currently be selected again in
            # the wx browser.  Online Radio Browser results will be added by
            # the remote-search endpoint; cached one-off residue must not be
            # presented as an Enter target that immediately disappears.
            snapshot = self.radio.load(scope=SCOPE_LIBRARY)
            if snapshot.load_error:
                raise RuntimeError(snapshot.load_error)
            return [
                SearchEntry(SessionId.RADIO, row, None)
                for row in rows_from_stations(snapshot.as_payload())
            ]
        if session_id is SessionId.PODCASTS:
            return [
                SearchEntry(
                    SessionId.PODCASTS,
                    row,
                    LibraryView.PODCAST_LIBRARY
                    if row.kind == "podcast"
                    else LibraryView.PODCAST_EPISODES,
                    parent_id=row.parent_id,
                )
                for row in (self.podcasts.search_rows() if query is None
                            else [*subscription_rows(self.podcasts.subscriptions()),
                                  *self.podcasts.search_rows_matching(query)])
            ]
        if session_id is SessionId.TIDAL:
            if self.tidal is None:
                return []
            results: list[SearchEntry] = []
            for source, target in (
                (TIDAL_VIEW_LIBRARY, LibraryView.TIDAL_LIBRARY),
                (TIDAL_VIEW_FAVORITES, LibraryView.TIDAL_FAVORITES),
                (TIDAL_VIEW_PLAYLISTS, LibraryView.TIDAL_PLAYLISTS),
            ):
                result = self.tidal.load_view(source)
                results.extend(
                    SearchEntry(SessionId.TIDAL, row, target)
                    for row in result.rows
                )
            return results
        if session_id is SessionId.RADIOARCHIWISTA:
            # Stacje z ważnego cache i ulubione nagrania z profilu;
            # globalne wyszukiwanie nie schodzi do sieci (źródło gwarantuje
            # to w ``search_rows``).
            if self.radioarchiwista is None:
                return []
            rows = self.radioarchiwista.search_rows()
            return [
                SearchEntry(
                    SessionId.RADIOARCHIWISTA,
                    row,
                    LibraryView.RADIOARCHIWISTA_FAVORITES
                    if row.kind == "recording"
                    else LibraryView.RADIOARCHIWISTA_STATIONS,
                )
                for row in rows
            ]
        # WiiM i Sonos nie udają globalnego katalogu. Ich rzeczywiście
        # wczytane listy są migawkami stanu nawigatora i dokłada je warstwa
        # GUI przez wspólny kontrakt ``speaker_search_entries``.
        return []

    @staticmethod
    def _session_label(session_id: SessionId) -> str:
        return {
            SessionId.FILES: "Pliki lokalne",
            SessionId.RADIO: "Radio",
            SessionId.PODCASTS: "Podcasty i YouTube",
            SessionId.TIDAL: "TIDAL",
            SessionId.WIIM: "WiiM",
            SessionId.SONOS: "Sonos",
            SessionId.FRONTIER_SMART: "Frontier Smart",
            SessionId.SPOTIFY: "Spotify",
            SessionId.RADIOARCHIWISTA: "Radio Archiwista",
            SessionId.APPLE_MUSIC: "Apple Music",
        }[session_id]
