"""Match a text list to playable catalogue rows before appending to playlists."""

from __future__ import annotations

from dataclasses import dataclass
from pathlib import Path
import re
from typing import Callable

from .list_model import Row
from .radio_recording import format_duration
from .search_catalog import _music_match_key


_MAX_TEXT_BYTES = 256 * 1024
_CANDIDATE_LIMIT = 12


@dataclass(frozen=True, slots=True)
class TrackRequest:
    text: str
    title: str = ""
    artist: str = ""
    album: str = ""

    @classmethod
    def recognized(cls, entry: dict) -> TrackRequest:
        title, artist, album = (
            str(entry.get(key) or "").strip() for key in ("title", "artist", "album")
        )
        return cls(" ".join(part for part in (artist, title) if part), title, artist, album)


@dataclass(frozen=True, slots=True)
class TrackProposal:
    request: TrackRequest
    candidates: tuple[Row, ...]
    exact: Row | None


def read_track_list(path: str | Path) -> tuple[TrackRequest, ...]:
    with Path(path).open("rb") as file:
        data = file.read(_MAX_TEXT_BYTES + 1)
    if len(data) > _MAX_TEXT_BYTES:
        raise ValueError("Plik przekracza 256 kilobajtów. Wybierz krótszą listę utworów.")
    if data.startswith((b"\xff\xfe", b"\xfe\xff")):
        return parse_track_list(data.decode("utf-16"))
    try:
        return parse_track_list(data.decode("utf-8-sig"))
    except UnicodeDecodeError:
        return parse_track_list(data.decode("cp1250"))


def parse_track_list(text: str) -> tuple[TrackRequest, ...]:
    result: dict[str, TrackRequest] = {}
    for line in text.splitlines():
        line = line.strip()
        if not line or line.startswith("#"):
            continue
        parts = re.split(r"\t+|\s+[-–—]\s+", line, maxsplit=1)
        if len(parts) == 2 and all(value.strip() for value in parts):
            artist, title = (part.strip() for part in parts)
        else:
            artist, title = "", ""
        key = _music_match_key(line)
        if key:
            result.setdefault(key, TrackRequest(line, title, artist))
    return tuple(result.values())


def _artist_keys(row: Row) -> set[str]:
    return {_music_match_key(credit)
            for credit in (row.artist_name, *row.artist_name.split(", "))} - {""}


def _exact(request: TrackRequest, row: Row) -> bool:
    title = _music_match_key(row.title)
    artists = _artist_keys(row)
    if not title or not artists:
        return False
    if request.title:
        if not request.artist or (
            title != _music_match_key(request.title)
            or _music_match_key(request.artist) not in artists
        ):
            return False
        return not request.album or (
            _music_match_key(request.album) == _music_match_key(row.related_album_title)
        )
    term = _music_match_key(request.text)
    return any(term in (f"{artist} {title}", f"{title} {artist}") for artist in artists)


def propose_track(request: TrackRequest, candidates: tuple[Row, ...]) -> TrackProposal:
    rows = {}
    for row in candidates:
        if row.kind == "track" and row.service_id:
            rows.setdefault(row.service_id, row)
    all_rows = tuple(rows.values())
    exact = tuple(row for row in all_rows if _exact(request, row))
    words = set(_music_match_key(request.text).split())
    matching = tuple(
        row for row in all_rows if row not in exact
        and len(words & set(_music_match_key(f"{row.artist_name} {row.title}").split())) >= 2
    )
    return TrackProposal(
        request, (exact + matching)[:_CANDIDATE_LIMIT], exact[0] if len(exact) == 1 else None,
    )


def proposal_for(
    request: TrackRequest, lookup: Callable[[str], tuple[Row, ...]], *, spotify: bool,
) -> TrackProposal:
    if not request.text:
        return TrackProposal(request, (), None)
    query = " ".join(part for part in (request.artist, request.title) if part) or request.text
    rows = lookup(query)
    proposal = propose_track(request, rows)
    if spotify and not proposal.exact and request.artist and request.title:
        artist = request.artist.replace('"', ' ')
        title = request.title.replace('"', ' ')
        more = lookup(f'artist:"{artist}" track:"{title}"')
        return propose_track(request, (*rows, *more))
    return proposal


def track_label(row: Row) -> str:
    duration = format_duration(row.duration_ticks / 10_000_000) if row.duration_ticks > 0 else ""
    return ", ".join(
        part for part in (row.title, row.artist_name, row.related_album_title, duration) if part
    )
