"""Verify targets and skip material already present before a streaming write."""

from __future__ import annotations

from collections import defaultdict
from dataclasses import dataclass

from .list_model import Row
from .search_catalog import _music_match_key
from .service_picker import ServiceDestination


class PlaylistWriteError(ValueError):
    """A short status which is safe to announce."""


@dataclass(frozen=True, slots=True)
class PlaylistAppendResult:
    target: str
    added: int
    existing: int
    missing: int

    @property
    def message(self) -> str:
        return (
            f"{self.target}. Dodano: {self.added}. "
            f"Już było: {self.existing}. Bez potwierdzenia: {self.missing}."
        )


def _items(payload: object, field: str = "items") -> list[dict]:
    if not isinstance(payload, dict) or payload.get("warning") or payload.get("available") is False:
        raise PlaylistWriteError("Usługa nie potwierdziła pełnego odczytu.")
    rows = payload.get(field)
    if not isinstance(rows, list) or not all(isinstance(row, dict) for row in rows):
        raise PlaylistWriteError("Usługa zwróciła niepełną listę.")
    return rows


def streaming_playlist_targets(client, service: str) -> dict[str, ServiceDestination]:
    if service == "spotify":
        rows = _items(client.spotify_playlist_targets(), "playlists")
        key, title = "id", "name"
    elif service == "tidal":
        rows = _items(client.tidal_collection_view("playlists"))
        key, title = "externalId", "title"
    else:
        raise PlaylistWriteError("Ta usługa nie obsługuje tego zapisu.")
    return {
        row[key]: ServiceDestination(row[key], row[title], row.get("accessibleLabel") or row[title])
        for row in rows
        if isinstance(row.get(key), str) and row[key].strip()
        and isinstance(row.get(title), str) and row[title].strip()
    }


def _container_items(client, service: str, kind: str, external_id: str, name: str) -> list[dict]:
    if service == "tidal":
        return _items(client.tidal_container_items(
            item_id=external_id, external_id=external_id, title=name, kind=kind,
        ))
    for limit in (150, 1000, 10000):
        payload = client.spotify_container_items(
            external_id=external_id, title=name, kind=kind, loaded_count=limit,
        )
        rows = _items(payload)
        if not payload.get("hasMore"):
            return rows
    raise PlaylistWriteError("Nie udało się odczytać całej playlisty Spotify.")


def _payload_items(client, service: str, rows: tuple[Row, ...]) -> tuple[dict, ...]:
    items = []
    for row in rows:
        if not row.service_id:
            continue
        if row.kind == "album":
            items.extend(_container_items(client, service, "album", row.service_id, row.title))
            continue
        items.append({
            "id": row.item_id, "externalId": row.service_id, "kind": row.kind,
            "title": row.title, "artist": row.artist_name, "durationTicks": row.duration_ticks,
            "relatedAlbumTitle": row.related_album_title,
        })
    unique: dict[str, dict] = {}
    supported = {"track", "episode"} if service == "spotify" else {"track", "video"}
    for item in items:
        identity = item.get("externalId")
        if (
            isinstance(identity, str) and identity and item.get("kind") in supported
            and item.get("isAvailable") is not False and item.get("title") and item.get("id")
        ):
            unique.setdefault(identity, item)
    return tuple(unique.values())


def _metadata_key(item: dict) -> tuple[str, str, str, str]:
    return (
        str(item.get("kind") or ""),
        _music_match_key(str(item.get("artist") or "")),
        _music_match_key(str(item.get("title") or "")),
        _music_match_key(str(item.get("relatedAlbumTitle") or "")),
    )


def _length(item: dict) -> int:
    value = item.get("durationTicks")
    return value if type(value) is int and value > 0 else 0


def append_streaming_playlists(
    client, service: str, ids: list[str], rows: tuple[Row, ...],
) -> tuple[tuple[str, PlaylistAppendResult], ...]:
    targets = streaming_playlist_targets(client, service)
    items = _payload_items(client, service, rows)
    if not items:
        raise PlaylistWriteError("Brak dostępnych utworów do dodania.")
    save = client.spotify_playlist_add_items if service == "spotify" else client.tidal_playlist_add_items
    results = []
    for identity in dict.fromkeys(ids):
        target = targets.get(identity)
        if target is None:
            results.append((identity, PlaylistAppendResult(
                "Playlista jest niedostępna na bieżącym koncie", 0, 0, len(items),
            )))
            continue
        try:
            before = _container_items(client, service, "playlist", identity, target.name)
        except Exception:
            results.append((identity, PlaylistAppendResult(target.name, 0, 0, len(items))))
            continue
        known_ids = {row.get("externalId") for row in before}
        existing, additions = 0, []
        track_lengths = defaultdict(set)
        for item in before:
            if length := _length(item):
                track_lengths[_metadata_key(item)].add(length)
        for item in items:
            key = _metadata_key(item)
            length = _length(item)
            same_metadata = length and all(key) and any(
                abs(length - existing_length) <= 3 * 10_000_000
                for existing_length in track_lengths[key]
            )
            if item["externalId"] in known_ids or same_metadata:
                existing += 1
            else:
                additions.append(item)
                if length:
                    track_lengths[key].add(length)
        if not additions:
            results.append((identity, PlaylistAppendResult(target.name, 0, existing, 0)))
            continue
        requests = [{
            "itemId": item["id"], "externalId": item["externalId"],
            "kind": item["kind"], "title": item["title"], "artist": item.get("artist") or "",
        } for item in additions]
        confirmed = 0
        for start in range(0, len(requests), 50):
            batch = requests[start:start + 50]
            try:
                response = save([identity], batch)
            except Exception:
                break
            count = response.get("added") if isinstance(response, dict) else None
            if type(count) is int and 0 <= count <= len(batch):
                confirmed += count
            if count != len(batch):
                break
        if confirmed != len(requests):
            # A timeout can follow a successful POST. Refresh once and never
            # repeat a blind write after an unconfirmed response.
            try:
                refreshed = _container_items(client, service, "playlist", identity, target.name)
            except Exception:
                refreshed = []
            now = {row.get("externalId") for row in refreshed}
            confirmed = max(confirmed, sum(row["externalId"] in now for row in requests))
        results.append((identity, PlaylistAppendResult(
            target.name, confirmed, existing, len(requests) - confirmed,
        )))
    return tuple(results)
