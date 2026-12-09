"""Render HEOS DTOs as ordinary AMC list rows with intentional spoken text."""

from __future__ import annotations

from collections.abc import Sequence

from .heos_source import HeosItem, HeosQueueItem, HeosSource, HeosStatus, HeosTarget
from .list_model import Row


def target_rows(targets: tuple[HeosTarget, ...]) -> tuple[Row, ...]:
    return tuple(Row(
        item_id=target.item_id,
        title=target.title,
        kind="heosGroup" if target.group_id else "device",
        service_id=target.player_id,
    ) for target in targets)


def source_rows(sources: tuple[HeosSource, ...]) -> tuple[Row, ...]:
    return tuple(Row(
        item_id=source.item_id,
        title=source.title,
        kind="heosSource",
        service_id=source.source_id,
    ) for source in sources)


def catalog_rows(items: tuple[HeosItem, ...]) -> tuple[Row, ...]:
    result: list[Row] = []
    for item in items:
        kind = {
            "wykonawca": "artist", "album": "album", "utwór": "track",
            "stacja": "station", "playlista": "playlist", "folder": "folder",
            "źródło": "heosSource",
        }.get(item.kind_label, "heosItem")
        result.append(Row(
            item_id=item.item_id,
            title=item.title,
            kind=kind,
            detail=item.detail,
            activation_message=(
                None if item.can_open or item.can_play
                else "Ta pozycja HEOS nie jest dostępna"
            ),
        ))
    return tuple(result)


def queue_rows(items: tuple[HeosQueueItem, ...]) -> tuple[Row, ...]:
    return tuple(Row(
        item_id=item.item_id,
        title=item.title,
        kind="track",
        detail=item.detail,
    ) for item in items)


def playing_item_id(
    items: Sequence[HeosTarget | HeosSource | HeosItem | HeosQueueItem],
    status: HeosStatus | None,
) -> str | None:
    """Find one row from the device's current media and queue identifiers."""
    if status is None or status.play_state not in {"play", "pause"}:
        return None

    matches = []
    for item in items:
        if isinstance(item, HeosQueueItem):
            if not status.queue_id or status.queue_id == "0" or item.queue_id != status.queue_id:
                continue
            if status.media_id and item.media_id:
                if item.media_id != status.media_id:
                    continue
            elif item.title.casefold() != status.title.casefold():
                # Queue positions can be reused after a queue replacement.
                continue
        elif isinstance(item, HeosItem):
            if (not item.can_play or not status.media_id or item.media_id != status.media_id
                    or item.media_type not in {"song", "track", "station"}):
                continue
            provider = item.playback_source_id or item.source_id
            # HEOS Favorites can report the ID of the actual provider during
            # playback even though the favorite belongs to the aggregate.
            if status.source_id != provider and provider != "1028":
                continue
        else:
            continue
        matches.append(item.item_id)
    return matches[0] if len(matches) == 1 else None
