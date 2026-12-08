"""Small accessible dialogs for explicit changes to files and named items."""

from __future__ import annotations

from collections.abc import Callable

import wx

from . import i18n
from .accessible_controls import name_editor


class RenameItemDialog(wx.Dialog):
    """Jednoznacznie nazwane pole zmiany nazwy, bez technicznych wartości."""

    def __init__(
        self,
        parent: wx.Window,
        *,
        title: str,
        prompt: str,
        field_name: str,
        value: str,
        help_text: str = "",
        validate: Callable[[str], str] | None = None,
    ) -> None:
        super().__init__(parent, title=title)
        panel = wx.Panel(self)
        inner = wx.BoxSizer(wx.VERTICAL)
        if help_text:
            help_label = wx.StaticText(panel, label=help_text)
            help_label.Wrap(460)
            inner.Add(help_label, 0, wx.ALL | wx.EXPAND, 10)
        label = wx.StaticText(panel, label=prompt)
        self.field = wx.TextCtrl(panel, value=value, size=(420, -1))
        name_editor(self.field, field_name)
        inner.Add(label, 0, wx.LEFT | wx.RIGHT | wx.TOP, 10)
        inner.Add(self.field, 0, wx.ALL | wx.EXPAND, 10)
        panel.SetSizer(inner)

        buttons = self.CreateStdDialogButtonSizer(wx.OK | wx.CANCEL)
        if validate is not None:
            self.Bind(wx.EVT_BUTTON, lambda event: self._validate_entry(event, validate), id=wx.ID_OK)
        outer = wx.BoxSizer(wx.VERTICAL)
        outer.Add(panel, 1, wx.EXPAND)
        outer.Add(buttons, 0, wx.ALL | wx.ALIGN_RIGHT, 10)
        self.SetSizer(outer)
        self.Fit()
        self.field.SetFocus()
        self.field.SelectAll()

    def _validate_entry(self, event, validate: Callable[[str], str]) -> None:
        try:
            validate(self.value)
        except ValueError as error:
            wx.MessageBox(i18n.ui_text(str(error)), self.GetTitle(), wx.OK | wx.ICON_WARNING, self)
            self.field.SetFocus()
            return
        event.Skip()

    @property
    def value(self) -> str:
        return self.field.GetValue().strip()



class RecycleFilesDialog(wx.Dialog):
    """Confirm with Enter and return No on Escape or window close."""

    def __init__(self, parent: wx.Window, label: str) -> None:
        super().__init__(parent, title="Przenieś pliki do Kosza")
        message = wx.StaticText(self)
        message.SetLabelText(
            f"Przenieść do Kosza: {label}?\n\n"
            "Pliki zostaną też usunięte z AMC. Można je odzyskać z systemowego Kosza."
        )
        message.Wrap(460)
        yes = wx.Button(self, wx.ID_YES, label="&Tak")
        no = wx.Button(self, wx.ID_NO, label="&Nie")
        yes.SetName("Tak")
        no.SetName("Nie")
        buttons = wx.StdDialogButtonSizer()
        buttons.AddButton(yes)
        buttons.AddButton(no)
        buttons.Realize()
        layout = wx.BoxSizer(wx.VERTICAL)
        layout.Add(message, 0, wx.ALL | wx.EXPAND, 12)
        layout.Add(buttons, 0, wx.ALL | wx.ALIGN_RIGHT, 12)
        self.SetSizerAndFit(layout)
        self.SetAffirmativeId(wx.ID_YES)
        self.SetEscapeId(wx.ID_NO)
        yes.SetDefault()
        yes.SetFocus()
