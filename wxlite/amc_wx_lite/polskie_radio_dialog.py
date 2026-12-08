"""Natywny katalog Polskiego Radia otwierany z sesji Podcasty i YouTube."""

from __future__ import annotations

from collections.abc import Callable
from dataclasses import dataclass

import wx

from .async_gate import BackgroundRunner
from .list_model import Row
from .live_region import announce_status
from .polskie_radio_source import PolskieRadioSource, root_rows
from .radio_recording import format_duration
from .shortcuts import Chord, readable_shortcut


TITLE = "Podcasty Polskiego Radia"
LEVELS = {
    "prTop": "top",
    "prStations": "stations",
    "prCategories": "categories",
    "prStation": "station",
    "prCategory": "category",
    "prSeries": "series",
}
KEYS = {
    "Return": "Otwórz wybraną pozycję lub odtwórz odcinek",
    "Back": "Wróć o poziom wyżej",
    "Left": "Podaj długość zaznaczonego odcinka",
    "F5": "Odśwież bieżącą listę",
    "Ctrl+C": "Skopiuj nazwę",
    "Ctrl+Shift+C": "Skopiuj link do strony",
    "Alt+Return": "Pokaż właściwości",
    "Escape": "Zamknij katalog",
}


@dataclass(frozen=True, slots=True)
class Location:
    kind: str = "root"
    slug: str = ""
    title: str = TITLE
    selected_id: str | None = None


class PolskieRadioDialog(wx.Dialog):
    def __init__(
        self,
        parent: wx.Window,
        source: PolskieRadioSource,
        runner: BackgroundRunner,
        key_chord: Callable[[wx.KeyEvent], Chord],
        copy_text: Callable[[str], bool],
        show_properties: Callable[[wx.Window, Row], None],
        location: tuple[Location, ...] = (),
    ) -> None:
        super().__init__(parent, title=TITLE, size=(710, 530))
        self.SetName(TITLE)
        self.source = source
        self.runner = runner
        self.key_chord = key_chord
        self.copy_text = copy_text
        self.show_properties = show_properties
        self.history = list(location[:-1])
        self.current = location[-1] if location else Location()
        self.rows: list[Row] = []
        self.episode: Row | None = None
        self.busy = False
        self.closed = False
        self.heading = wx.StaticText(self, label=self.current.title)
        self.items = wx.ListBox(self, name=self.current.title)
        self.status = wx.StaticText(self, label="")
        close = wx.Button(self, wx.ID_CANCEL, "&Zamknij")
        close.SetName("Zamknij katalog podcastów Polskiego Radia")
        layout = wx.BoxSizer(wx.VERTICAL)
        layout.Add(self.heading, 0, wx.ALL, 12)
        layout.Add(self.items, 1, wx.LEFT | wx.RIGHT | wx.EXPAND, 12)
        layout.Add(self.status, 0, wx.ALL | wx.EXPAND, 12)
        layout.Add(close, 0, wx.RIGHT | wx.BOTTOM | wx.ALIGN_RIGHT, 12)
        self.SetSizer(layout)
        self.SetEscapeId(wx.ID_CANCEL)
        self.Bind(wx.EVT_CHAR_HOOK, self._on_key)
        self.items.Bind(wx.EVT_LISTBOX_DCLICK, self._activate)
        self.items.Bind(wx.EVT_KEY_DOWN, self._on_key)
        self.items.SetFocus()
        if self.current.kind == "root":
            self._display(self.current, root_rows())
        else:
            wx.CallAfter(self._load, self.current)

    @property
    def location(self) -> tuple[Location, ...]:
        row = self._selected()
        current = Location(
            self.current.kind, self.current.slug, self.current.title,
            row.item_id if row else self.current.selected_id,
        )
        return (*self.history, current)

    def _selected(self) -> Row | None:
        index = self.items.GetSelection()
        return self.rows[index] if 0 <= index < len(self.rows) else None

    def _announce(self, message: str) -> None:
        announce_status(self.status, message)

    def _display(self, location: Location, rows: list[Row]) -> None:
        self.current = location
        self.rows = rows
        self.heading.SetLabel(location.title)
        self.items.SetName(location.title)
        self.items.Set([row.title for row in rows])
        if rows:
            index = next(
                (i for i, row in enumerate(rows) if row.item_id == location.selected_id), 0
            )
            self.items.SetSelection(index)
        self.items.SetFocus()

    def _load(
        self, target: Location, *, refresh: bool = False, depth_change: int = 0,
    ) -> None:
        if self.closed or self.busy:
            return
        if target.kind == "root":
            if depth_change < 0:
                self.history.pop()
            self._display(target, root_rows())
            self._announce("Wybierz część katalogu")
            return
        self.busy = True
        previous = self.location[-1]
        self._announce("Odświeżam listę" if refresh else f"Wczytuję: {target.title}")

        def loaded(rows: list[Row]) -> None:
            if self.closed:
                return
            self.busy = False
            if depth_change > 0:
                self.history.append(previous)
            elif depth_change < 0:
                self.history.pop()
            self._display(target, rows)
            self._announce(f"{len(rows)} pozycji" if rows else "Brak pozycji")

        def failed(_error: Exception) -> None:
            if not self.closed:
                self.busy = False
                self._announce("Nie można pobrać listy Polskiego Radia. Spróbuj ponownie")

        self.runner.submit(
            "polskie-radio-catalog",
            lambda: self.source.load(target.kind, target.slug, refresh=refresh),
            loaded, failed,
        )

    def _activate(self, _event: wx.Event | None = None) -> None:
        row = self._selected()
        if row is None or self.busy:
            return
        if row.service_kind == "prEpisode":
            if row.service_id:
                self.episode = row
                self.EndModal(wx.ID_OK)
            else:
                self._announce(row.activation_message or "Odcinek niedostępny")
            return
        level = LEVELS.get(row.service_kind)
        if level:
            self._load(Location(level, row.service_id or "", row.title), depth_change=1)

    def _announce_episode_duration(self) -> None:
        row = self._selected()
        if row is not None and row.service_kind == "prEpisode":
            if row.duration_ticks > 0:
                self._announce(f"Długość: {format_duration(row.duration_ticks / 10_000_000)}")
            else:
                self._announce("Brak informacji o długości odcinka")

    def _on_key(self, event: wx.KeyEvent) -> None:
        chord = self.key_chord(event)
        key = chord.canonical
        if key == "F1" or key == "Ctrl+F1":
            help_text = "\n".join(
                f"{readable_shortcut(k)}  {label}"
                for k, label in KEYS.items()
            )
            wx.MessageBox(help_text, "Skróty katalogu Polskiego Radia", wx.OK, self)
            self.items.SetFocus()
        elif wx.Window.FindFocus() is not self.items:
            event.Skip()
        elif key == "Return":
            self._activate()
        elif key == "Left":
            self._announce_episode_duration()
        elif key == "Back" and self.history:
            self._load(self.history[-1], depth_change=-1)
        elif key == "F5":
            self._load(self.location[-1], refresh=True)
        elif key in ("Ctrl+C", "Ctrl+Shift+C"):
            row = self._selected()
            value = (row.url if chord.shift else row.title) if row else None
            if not value:
                self._announce("Brak linku" if chord.shift else "Brak pozycji")
            elif self.copy_text(value):
                self._announce("Skopiowano link do strony" if chord.shift else "Skopiowano nazwę")
        elif key == "Alt+Return":
            if (row := self._selected()) is not None:
                self.show_properties(self, row)
                self.items.SetFocus()
        else:
            event.Skip()
