"""Natywny katalog Polskiego Radia otwierany z sesji Podcasty i YouTube."""

from __future__ import annotations

from collections.abc import Callable
from dataclasses import dataclass

import wx
import sqlite3
import uuid
from pathlib import Path
from .polskie_radio_local import Collections, commands, download, filename, VIEWS, TOGGLES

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
        self.store = Collections(Path(parent.layout.state_json).with_name("polskie-radio.sqlite3"))
        self.sequence = ()
        self.request = 0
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
        self.items.Bind(wx.EVT_CONTEXT_MENU, self._menu)
        self.items.SetFocus()
        if self.current.kind == "root":
            self._display(self.current, root_rows())
        else:
            self._load(self.current)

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
        if target.kind in ("favorites", "queue", "library", "lists", "list"):
            try:
                rows = self.store.rows(target.slug or target.kind)
            except sqlite3.Error:
                self._announce("Nie można otworzyć lokalnego zbioru")
                return
            if depth_change > 0:
                self.history.append(self.location[-1])
            elif depth_change < 0:
                self.history.pop()
            self._display(target, rows)
            self._announce(f"{len(rows)} pozycji" if rows else "Brak pozycji")
            return
        if target.kind == "root":
            if depth_change < 0:
                self.history.pop()
            self._display(target, root_rows())
            self._announce("Wybierz część katalogu")
            return
        self.busy = True
        self.request += 1
        request = self.request
        previous = self.location[-1]
        self._announce("Odświeżam listę" if refresh else f"Wczytuję: {target.title}")

        def loaded(rows: list[Row]) -> None:
            if self.closed or request != self.request:
                return
            self.busy = False
            if depth_change > 0:
                self.history.append(previous)
            elif depth_change < 0:
                self.history.pop()
            self._display(target, rows)
            self._announce(f"{len(rows)} pozycji" if rows else "Brak pozycji")

        def failed(_error: Exception) -> None:
            if not self.closed and request == self.request:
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
                if self.current.kind in ("queue", "list"):
                    self.sequence = tuple(r for r in self.rows if r.service_kind == "prEpisode" and r.service_id)
                self.episode = row
                self.EndModal(wx.ID_OK)
            else:
                self._announce(row.activation_message or "Odcinek niedostępny")
            return
        if row.service_kind == "prList":
            self._load(Location("list", row.service_id, row.title), depth_change=1)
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

    def _commands(self):
        if self.busy:
            return {"Escape": "Anuluj wczytywanie"}
        return commands(self._selected(), bool(self.history), self.current.kind)

    def _on_key(self, event):
        key = self.key_chord(event).canonical
        if key == "Escape" or wx.Window.FindFocus() is self.items:
            if key in self._commands():
                self._execute(key)
                return
        event.Skip()

    def _menu(self, event):
        menu = wx.Menu()
        try:
            for key, label in self._commands().items():
                if key == "Shift+F10":
                    continue
                item = menu.Append(wx.ID_ANY, f"{label} ({readable_shortcut(key)})")
                menu.Bind(wx.EVT_MENU, lambda _, k=key: wx.CallAfter(self._execute, k), item)
            self.items.PopupMenu(menu)
        finally:
            menu.Destroy()

    def _choose(self, title, labels):
        with wx.SingleChoiceDialog(self, title, TITLE, labels) as dialog:
            dialog.SetSelection(0)
            result = dialog.GetSelection() if dialog.ShowModal() == wx.ID_OK else None
        self.items.SetFocus()
        return result

    def _playlist(self):
        names = [entry.title for entry in self.store.rows("lists")]
        index = self._choose("Wybierz playlistę", ["Nowa playlista…", *names])
        if index is None:
            return None
        if index:
            return "list:" + names[index-1]
        with wx.TextEntryDialog(self, "Nazwa playlisty", TITLE) as dialog:
            name = dialog.GetValue().strip() if dialog.ShowModal() == wx.ID_OK else ""
        self.items.SetFocus()
        if name:
            return "list:" + next((n for n in names if n.casefold() == name.casefold()), name)
        return None

    def _download(self, row):
        with wx.FileDialog(self, "Pobierz odcinek Polskiego Radia",
                           defaultFile=filename(row), style=wx.FD_SAVE) as dialog:
            target = Path(dialog.GetPath()) if dialog.ShowModal() == wx.ID_OK else None
        self.items.SetFocus()
        if target is None:
            return
        suffix = Path(filename(row)).suffix
        if target.suffix.lower() != suffix:
            target = Path(str(target) + suffix)
        owner = self.GetParent()
        def notify(message):
            if self.closed:
                if owner:
                    owner.announcer.say(message)
            else:
                self._announce(message)
        self._announce("Pobieram odcinek")
        self.runner.submit("polskie-radio-download-" + uuid.uuid4().hex,
                           lambda: download(row, target),
                           lambda name: notify("Pobrano odcinek. " + name),
                           lambda error: notify("Plik już istnieje. Wybierz inną nazwę"
                               if isinstance(error, FileExistsError) else "Nie udało się pobrać odcinka"))

    def _execute(self, key):
        if self.closed or key not in self._commands():
            return
        try:
            self._dispatch(key)
        except (sqlite3.Error, OSError):
            self._announce("Nie można odczytać lub zapisać lokalnego zbioru")

    def _dispatch(self, key):
        row = self._selected()
        if key in ("F1", "Ctrl+F1", "Ctrl+Shift+K"):
            choices = self._commands()
            if key == "Ctrl+Shift+K":
                choices.pop(key)
            labels = [f"{label} ({readable_shortcut(k)})" for k, label in choices.items()]
            if key == "Ctrl+Shift+K":
                choice = self._choose("Paleta poleceń", labels)
                if choice is not None:
                    self._execute(list(choices)[choice])
            else:
                wx.MessageBox("\n".join(labels), "Skróty katalogu Polskiego Radia", wx.OK, self)
                self.items.SetFocus()
        elif key == "Shift+F10":
            self._menu(None)
        elif key in ("Escape", "Back"):
            if self.busy:
                self.request += 1
                self.busy = False
                self._announce("Anulowano wczytywanie")
                self.items.SetFocus()
            elif self.history:
                self._load(self.history[-1], depth_change=-1)
            else:
                self.EndModal(wx.ID_CANCEL)
        elif key in VIEWS:
            kind, label = VIEWS[key]
            self._load(Location(kind, "", label), depth_change=1)
        elif key in TOGGLES or key == "Ctrl+Shift+P":
            shelf = TOGGLES.get(key) or self._playlist()
            if not shelf:
                return
            index = self.items.GetSelection()
            added = self.store.toggle(shelf, row)
            if self.current.kind == shelf or (self.current.kind == "list" and self.current.slug == shelf):
                self._load(self.location[-1])
                if self.rows:
                    self.items.SetSelection(min(index, len(self.rows)-1))
            name = next((title for kind, title in VIEWS.values() if kind == shelf), shelf[5:])
            self._announce(("Dodano do zbioru " if added else "Usunięto ze zbioru ") + name)
        elif key == "Ctrl+D":
            self._download(row)
        elif key == "Return":
            self._activate()
        elif key == "Left":
            self._announce_episode_duration()
        elif key == "F5":
            self._load(self.location[-1], refresh=True)
        elif key in ("Ctrl+C", "Ctrl+Shift+C"):
            if self.copy_text(row.url if key == "Ctrl+Shift+C" else row.title):
                self._announce("Skopiowano link do strony" if key == "Ctrl+Shift+C" else "Skopiowano nazwę")
        elif key == "Alt+Return":
            self.show_properties(self, row)
            self.items.SetFocus()
