"""Accessible, service-aware search over AMC rows.

The module is deliberately free of wx so matching and result labels can be
verified without starting the application or disturbing a recording.
"""

from __future__ import annotations

from dataclasses import dataclass
from enum import Enum
import unicodedata

from .list_model import Row
from .navigation import LibraryView, SessionId


SESSION_LABELS: dict[SessionId, str] = {
    SessionId.FILES: "Pliki lokalne",
    SessionId.LISTEN: "Odsłuch",
    SessionId.RADIO: "Radio",
    SessionId.PODCASTS: "Podcasty i YouTube",
    SessionId.TIDAL: "TIDAL",
    SessionId.WIIM: "WiiM",
    SessionId.SONOS: "Sonos",
    SessionId.SPOTIFY: "Spotify",
    SessionId.FRONTIER_SMART: "Frontier Smart",
    SessionId.RADIOARCHIWISTA: "Radio Archiwista",
    SessionId.APPLE_MUSIC: "Apple Music",
    SessionId.HEOS: "HEOS",
}


class SearchResultAction(Enum):
    OPEN = "open"
    RELATIONS = "relations"
    TOGGLE_PLAYBACK = "togglePlayback"
    QUEUE = "queue"
    PLAY_NEXT = "playNext"
    PLAY_NEXT_TOGGLE = "playNextToggle"
    FAVORITE = "favorite"
    LIBRARY = "library"
    PLAYLIST = "playlist"
    PRESET = "preset"
    INFORMATION = "information"
    DOWNLOAD = "download"
    SAVE_AS = "saveAs"


@dataclass(frozen=True, slots=True)
class SearchEntry:
    """One result plus its private navigation target.

    ``session_label`` and :attr:`accessible_label` are the only values meant
    for screen-reader output.  IDs and view values remain model data.
    """

    session_id: SessionId
    row: Row
    source_view: LibraryView | None = None
    parent_id: str | None = None
    # Rodzaj wyniku publicznego katalogu służy tylko do materializacji po
    # Enterze. Nie trafia do nazwy dostępnej ani tekstu wiersza.
    remote_kind: str | None = None
    # Jawna nazwa rodzaju używana tylko w oknie wyników. Pozwala adapterom
    # opisać element bez dopisywania tego samego tekstu do każdej pozycji
    # zwykłej, jednorodnej listy.
    result_kind_label: str = ""

    @property
    def session_label(self) -> str:
        return SESSION_LABELS[self.session_id]

    @property
    def accessible_label(self) -> str:
        parts = [self.row.title]
        if self.kind_label:
            parts.append(self.kind_label)
        parts.extend(self.detail_parts)
        parts.append(self.session_label)
        return ", ".join(part for part in parts if part)

    @property
    def detail_parts(self) -> tuple[str, ...]:
        """Nie powtarzaj wykonawcy już obecnego na początku szczegółów."""
        artist = self.row.artist_name.strip()
        detail = self.row.detail.strip()
        if artist and detail == artist:
            detail = ""
        elif artist and detail.startswith(artist + ", "):
            detail = detail[len(artist) + 2:]
        return tuple(part for part in (artist, detail) if part and part != self.row.title)

    @property
    def kind_label(self) -> str:
        return self.result_kind_label.strip() or self.row.kind_label


def normalize_search_text(value: str) -> str:
    """Case- and accent-insensitive text, matching full AMC semantics."""

    decomposed = unicodedata.normalize("NFKD", value.casefold())
    return "".join(char for char in decomposed if not unicodedata.combining(char))


def query_words(query: str) -> tuple[str, ...]:
    return tuple(
        word
        for word in normalize_search_text(query).split()
        if word
    )


def record_query(history: list[str], query: str, *, limit: int = 50) -> list[str]:
    """Newest-first, case-insensitive history with a strict size limit."""

    value = query.strip()
    if not value:
        return list(history[:limit])
    key = value.casefold()
    return [
        value,
        *(item for item in history if item.strip().casefold() != key),
    ][:limit]


def matches(entry: SearchEntry, words: tuple[str, ...]) -> bool:
    """Require every word in intentional user-facing metadata."""

    if not words:
        return False
    row = entry.row
    searchable = normalize_search_text(" ".join((
        row.title,
        row.artist_name,
        entry.kind_label,
        row.detail,
        entry.session_label,
    )))
    if all(word in searchable for word in words):
        return True
    if row.kind != "track" or not row.artist_name:
        return False
    # Local track metadata follows the same punctuation rules as ranking.
    music_words = _music_match_key(" ".join(words)).split()
    music_metadata = _music_match_key(f"{row.artist_name} {row.title}")
    return bool(music_words) and all(word in music_metadata for word in music_words)


def search(entries: list[SearchEntry], query: str) -> list[SearchEntry]:
    """Return stable, de-duplicated results in source order."""

    words = query_words(query)
    if not words:
        return []
    result: list[SearchEntry] = []
    seen: set[tuple[SessionId, str]] = set()
    for entry in entries:
        identity = (entry.session_id, entry.row.item_id)
        if identity in seen or not matches(entry, words):
            continue
        seen.add(identity)
        result.append(entry)
    return result


def _music_match_key(value: str) -> str:
    """Compare artist and title fields while tolerating dictation punctuation."""

    text = normalize_search_text(value).replace("ł", "l")
    text = text.translate(str.maketrans("", "", "'’‘ʼ"))
    return " ".join(
        "".join(char if char.isalnum() else " " for char in text).split()
    )


_RESULT_KIND_ORDER = {
    "artist": 0,
    "podcast": 0,
    "channel": 0,
    "album": 1,
    "folder": 1,
    "track": 2,
    "episode": 2,
    "recording": 2,
    "playlist": 3,
}


def order_search_results(
    entries: list[SearchEntry],
    query: str,
    sessions: tuple[SessionId, ...],
) -> list[SearchEntry]:
    """Shared order for every current and future search source.

    Within each service an exact artist and title pair promotes the track.
    For other queries, kinds keep their established order and exact titles
    lead their kind. Equal results retain the provider's order.
    """

    session_rank = {session: index for index, session in enumerate(sessions)}
    term = normalize_search_text(query.strip())

    def title_rank(entry: SearchEntry) -> int:
        if not term:
            return 3
        title = normalize_search_text(entry.row.title)
        if title == term:
            return 0
        if title.startswith(term):
            return 1
        if term in title:
            return 2
        return 3

    music_term = _music_match_key(query)

    def music_pair_rank(entry: SearchEntry) -> int:
        row = entry.row
        if " " not in music_term or row.kind != "track" or not row.artist_name:
            return 1
        title = _music_match_key(row.title)
        if not title:
            return 1
        credits = (row.artist_name, *row.artist_name.split(", "))
        for credit in credits:
            artist = _music_match_key(credit)
            if artist and music_term in (f"{artist} {title}", f"{title} {artist}"):
                return 0
        return 1

    return sorted(
        entries,
        key=lambda entry: (
            session_rank.get(entry.session_id, len(session_rank)),
            music_pair_rank(entry),
            _RESULT_KIND_ORDER.get(entry.row.kind, 4),
            title_rank(entry),
        ),
    )
