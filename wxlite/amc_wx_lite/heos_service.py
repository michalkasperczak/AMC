"""Small HEOS operations facade for a background worker in AMC Test.

The caller owns view state and explicit target selection. These methods block
on the LAN, so none belongs on wx's GUI thread. Control methods are never
called by a read operation or retried automatically after an uncertain reply.
"""

from __future__ import annotations

from dataclasses import dataclass
from pathlib import Path
from threading import Lock

from .cast_media import CastFileShare, cast_source
from .cast_protocol import CastError
from .heos_client import HeosControlClient, HeosError, HeosPage
from .heos_presets import HeosPresetReference
from .heos_source import (
    HeosItem, HeosQueueItem, HeosSource, HeosStatus, HeosTarget,
    catalog_items, playback_status, queue_items, source_choices, target_choices,
)


@dataclass(frozen=True, slots=True)
class HeosCatalogPage:
    items: tuple[HeosItem, ...]
    next_start: int
    has_more: bool
    total: int | None


class HeosPresetUnavailable(HeosError):
    """A saved station is no longer present in its original HEOS folder."""


class HeosService:
    """One LAN host; a player or group leader is passed on each operation."""

    def __init__(self, client: HeosControlClient) -> None:
        self.client = client
        self._file_share: CastFileShare | None = None
        self._file_lock = Lock()
        self._closed = False

    def close(self) -> None:
        with self._file_lock:
            self._closed = True
            self._replace_file_share(None)
            self.client.close()

    def _replace_file_share(self, share: CastFileShare | None) -> None:
        previous, self._file_share = self._file_share, share
        if previous is not None:
            previous.close()

    def play_local_file(self, target: HeosTarget, path: str) -> None:
        """Share only the chosen audio file with the selected player or leader."""
        try:
            _, mime, local = cast_source(str(Path(path)))
        except (CastError, OSError, ValueError) as error:
            raise ValueError("Wybierz istniejący plik audio obsługiwany przez HEOS.") from error
        if local is None or not mime.startswith("audio/") or not target.address:
            raise ValueError("Wybierz plik audio i głośnik HEOS z adresem w sieci lokalnej.")
        with self._file_lock:
            if self._closed:
                raise HeosError("Połączenie z HEOS zostało zamknięte.")
            try:
                share = CastFileShare(
                    local, target.address, mime, receiver_port=1255, include_suffix=True,
                )
            except OSError as error:
                raise ValueError("Nie można udostępnić pliku głośnikowi w sieci lokalnej.") from error
            try:
                self.client.play_local_url(target.player_id, share.url)
            except Exception:
                share.close()
                raise
            self._replace_file_share(share)

    def targets(self) -> tuple[HeosTarget, ...]:
        return target_choices(self.client.players(), self.client.groups())

    def sources(self) -> tuple[HeosSource, ...]:
        return source_choices(self.client.sources())

    def catalog_page(self, source_id: str, container_id: str = "", *,
                     start: int = 0, limit: int = 100) -> HeosCatalogPage:
        page: HeosPage = self.client.browse_page(
            source_id, container_id or None, start=start, limit=limit,
        )
        return HeosCatalogPage(
            catalog_items(source_id, container_id, list(page.items), start=start),
            page.next_start, page.has_more, page.total,
        )

    def queue(self, player_id: str) -> tuple[HeosQueueItem, ...]:
        return queue_items(self.client.queue(player_id))

    def status(self, player_id: str) -> HeosStatus:
        state = self.client.player_state(player_id)
        return playback_status(
            state["play"], state["media"], state["volume"], state["mute"],
        )

    def play_item(self, player_id: str, item: HeosItem, *,
                  placement: str = "now", replace_confirmed: bool = False) -> None:
        if not item.can_play:
            raise ValueError("Ta pozycja HEOS nie jest odtwarzalna.")
        if item.media_type == "station":
            if placement != "now":
                raise ValueError("Stacji HEOS nie można dodać do kolejki.")
            if item.source_id == "1028" and item.preset_position is not None:
                self.client.play_preset(player_id, item.preset_position)
            else:
                self.client.play_station(
                    player_id, item.source_id, item.media_id, item.title,
                    parent_cid=item.parent_container_id,
                )
            return
        self.client.add_to_queue(
            player_id, item.source_id,
            cid=item.container_id or item.parent_container_id,
            mid=item.media_id,
            placement=placement, replace_confirmed=replace_confirmed,
        )

    def play_queue_item(self, player_id: str, item: HeosQueueItem) -> None:
        self.client.play_queue_if_current(
            player_id, item.queue_id, item.fingerprint,
        )

    def play_preset_station(self, reference: HeosPresetReference) -> str:
        """Resolve the saved media ID before playback; never trust its old index."""

        start = 0
        while start < 1000:
            page = self.catalog_page(
                reference.source_id, reference.container_id,
                start=start, limit=100,
            )
            item = next((
                candidate for candidate in page.items
                if candidate.media_id == reference.media_id
                and candidate.media_type == "station" and candidate.can_play
            ), None)
            if item is not None:
                self.play_item(reference.player_id, item)
                return item.title
            if not page.has_more or page.next_start <= start:
                break
            start = page.next_start
        raise HeosPresetUnavailable("Zapisanej stacji nie ma już w źródle HEOS.")

    def set_play_state(self, player_id: str, state: str) -> None:
        self.client.set_play_state(player_id, state)

    def next(self, player_id: str) -> None:
        self.client.next(player_id)

    def previous(self, player_id: str) -> None:
        self.client.previous(player_id)

    def set_volume(self, player_id: str, level: int) -> None:
        self.client.set_volume(player_id, level)

    def set_mute(self, player_id: str, muted: bool) -> None:
        self.client.set_mute(player_id, muted)
