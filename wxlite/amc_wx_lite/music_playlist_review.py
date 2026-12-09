"""Keyboard review for tracks recognised in a plain-text list."""

from __future__ import annotations

import wx

from .list_model import Row
from .live_region import announce_status
from .music_playlist_import import TrackProposal, track_label


class MusicPlaylistReviewDialog(wx.Dialog):
    def __init__(self, parent, service: str, proposals: tuple[TrackProposal, ...]) -> None:
        super().__init__(parent, title=f"Sprawdź utwory przed dodaniem do {service}", size=(780, 530))
        self._proposals = proposals
        self._choices = [proposal.exact for proposal in proposals]
        self._skipped = set()
        self.SetName(f"Sprawdź utwory przed dodaniem do {service}")
        self.rows = wx.ListBox(self, choices=[self._label(index) for index in range(len(proposals))])
        self.rows.SetName("Dopasowania z pliku")
        self.rows.SetHelpText(
            "Strzałki wybierają wiersz. Enter otwiera propozycje, Delete pomija utwór. "
            "Tab przechodzi do przycisku Wybierz playlistę."
        )
        self.choose = wx.Button(self, label="Wybierz &nagranie…")
        self.skip = wx.Button(self, label="&Pomiń utwór")
        self.proceed = wx.Button(self, wx.ID_OK, "Wybierz &playlistę…")
        close = wx.Button(self, wx.ID_CANCEL, "Anuluj")
        self.status = wx.StaticText(self)
        self.status.SetName("Stan dopasowania")
        layout = wx.BoxSizer(wx.VERTICAL)
        layout.Add(self.rows, 1, wx.ALL | wx.EXPAND, 12)
        layout.Add(self.status, 0, wx.LEFT | wx.RIGHT | wx.BOTTOM, 12)
        buttons = wx.BoxSizer(wx.HORIZONTAL)
        for button in (self.choose, self.skip, self.proceed, close):
            buttons.Add(button, 0, wx.RIGHT, 8)
        layout.Add(buttons, 0, wx.LEFT | wx.BOTTOM, 12)
        self.SetSizer(layout)
        self.SetEscapeId(wx.ID_CANCEL)
        self.CentreOnParent()
        self.rows.Bind(wx.EVT_LISTBOX, lambda _event: self._update())
        self.rows.Bind(wx.EVT_LISTBOX_DCLICK, self._choose)
        self.rows.Bind(wx.EVT_CHAR_HOOK, self._on_key)
        self.choose.Bind(wx.EVT_BUTTON, self._choose)
        self.skip.Bind(wx.EVT_BUTTON, self._skip)
        if proposals:
            index = next((index for index, row in enumerate(self._choices) if row is None), 0)
            self.rows.SetSelection(index)
        self._update()
        self.rows.SetFocus()

    @property
    def selected_rows(self) -> tuple[Row, ...]:
        return tuple(row for row in self._choices if row is not None)

    def _label(self, index: int) -> str:
        proposal = self._proposals[index]
        row = self._choices[index]
        if row is not None:
            return f"{proposal.request.text} → {track_label(row)}, do dodania"
        if index in self._skipped:
            state = "pominięty"
        else:
            state = "wybierz nagranie lub pomiń" if proposal.candidates else "brak propozycji"
        return f"{proposal.request.text}, {state}"

    def _update(self, *, speak: bool = False) -> None:
        index = self.rows.GetSelection()
        valid = index != wx.NOT_FOUND
        self.choose.Enable(valid and bool(self._proposals[index].candidates))
        self.skip.Enable(valid and self._choices[index] is not None)
        count = len(self.selected_rows)
        self.proceed.Enable(count > 0)
        message = f"Do dodania: {count} z {len(self._proposals)}."
        if speak:
            announce_status(self.status, message)
        else:
            self.status.SetLabel(message)

    def _set_choice(self, index: int, row: Row | None) -> None:
        self._choices[index] = row
        if row is None:
            self._skipped.add(index)
        else:
            self._skipped.discard(index)
        self.rows.SetString(index, self._label(index))
        self.rows.SetSelection(index)
        self.rows.SetFocus()
        self._update(speak=True)

    def _choose(self, _event) -> None:
        index = self.rows.GetSelection()
        if index == wx.NOT_FOUND:
            return
        proposal = self._proposals[index]
        if not proposal.candidates:
            announce_status(self.status, "Brak nagrań do wyboru.")
            return
        choices = [track_label(row) for row in proposal.candidates]
        with wx.SingleChoiceDialog(self, proposal.request.text, "Wybierz nagranie", choices) as dialog:
            selected = self._choices[index]
            if selected in proposal.candidates:
                dialog.SetSelection(proposal.candidates.index(selected))
            if dialog.ShowModal() == wx.ID_OK and dialog.GetSelection() != wx.NOT_FOUND:
                self._set_choice(index, proposal.candidates[dialog.GetSelection()])
        self.rows.SetFocus()

    def _skip(self, _event) -> None:
        index = self.rows.GetSelection()
        if index != wx.NOT_FOUND:
            self._set_choice(index, None)

    def _on_key(self, event) -> None:
        key = event.GetKeyCode()
        if key in (wx.WXK_RETURN, wx.WXK_NUMPAD_ENTER) and not event.HasModifiers():
            self._choose(event)
        elif key == wx.WXK_DELETE and not event.HasModifiers():
            self._skip(event)
        else:
            event.Skip()
