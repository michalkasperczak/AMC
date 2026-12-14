"""Keyboard-accessible selection of a second AMC audio target."""

import wx

from . import i18n


class MirrorDeviceDialog(wx.Dialog):
    def __init__(self, parent, session_name, devices, selected_id=None, *, information=""):
        super().__init__(parent, title=i18n.tr("mirror.title", session=session_name))
        self._ids = [None] + [device.device_id for device in devices]
        panel = wx.Panel(self)
        label = wx.StaticText(panel, label=i18n.tr("mirror.devices"))
        names = [i18n.tr("mirror.off")] + [device.label for device in devices]
        self._changed = False
        self.devices = wx.CheckListBox(
            panel,
            choices=[
                i18n.tr("mirror.selectedItem", name=name) if device_id == selected_id else name
                for device_id, name in zip(self._ids, names)
            ],
        )
        self.devices.SetName(i18n.tr("mirror.devices"))
        self.devices.SetSelection(self._ids.index(selected_id) if selected_id in self._ids else 0)
        if selected_id and selected_id.startswith("airplay:tandem/"):
            active = ["airplay:tandem/" + k for k in selected_id.split("/",1)[1].split("+")]
        else:
            active = [selected_id]
        checked = [i for i, key in enumerate(self._ids) if key in active]
        self.devices.SetCheckedItems(checked)
        if checked:
            self.devices.SetSelection(checked[0])
        self.devices.Bind(wx.EVT_CHECKLISTBOX, self._check)
        self.Bind(wx.EVT_BUTTON, self._accept, id=wx.ID_OK)
        hint = wx.StaticText(panel, label=("Spacja zaznacza do ośmiu wyjść AirTandem. Inne wyjścia wybieraj pojedynczo. Enter zatwierdza. " + information).strip())
        hint.Wrap(540)
        refresh = wx.Button(panel, wx.ID_REFRESH, i18n.tr("cast.refresh"))
        refresh.SetName(i18n.tr("cast.refresh"))
        inner = wx.BoxSizer(wx.VERTICAL)
        inner.Add(label, 0, wx.BOTTOM, 6)
        inner.Add(self.devices, 1, wx.EXPAND | wx.BOTTOM, 10)
        inner.Add(hint, 0, wx.EXPAND | wx.BOTTOM, 10)
        inner.Add(refresh)
        panel.SetSizer(inner)
        buttons = self.CreateStdDialogButtonSizer(wx.OK | wx.CANCEL)
        self.FindWindowById(wx.ID_OK).SetLabel(i18n.tr("mirror.choose"))
        self.FindWindowById(wx.ID_OK).SetName(i18n.tr("mirror.choose"))
        outer = wx.BoxSizer(wx.VERTICAL)
        outer.Add(panel, 1, wx.ALL | wx.EXPAND, 12)
        outer.Add(buttons, 0, wx.ALL | wx.ALIGN_RIGHT, 12)
        self.SetSizerAndFit(outer)
        self.SetMinSize((570, 320))
        refresh.Bind(wx.EVT_BUTTON, lambda event: self.EndModal(wx.ID_REFRESH))
        self.devices.Bind(wx.EVT_LISTBOX_DCLICK, self._accept)
        self.devices.SetFocus()

    def _check(self, event):
        i = event.GetInt()
        self.devices.SetSelection(i)
        self._changed = True
        if not self.devices.IsChecked(i):
            return
        multiple = (self._ids[i] or "").startswith("airplay:tandem/")
        for j in self.devices.GetCheckedItems():
            if j != i and (not multiple or not (self._ids[j] or "").startswith("airplay:tandem/")):
                self.devices.Check(j, False)
        if len(self.devices.GetCheckedItems()) > 8:
            self.devices.Check(i, False)
            wx.MessageBox("Możesz zaznaczyć do ośmiu głośników.", "Dublowanie", parent=self)

    def _accept(self, event):
        if self.selected_device_id and self.selected_device_id.startswith("airplay:tandem/"):
            names = [self.devices.GetString(i) for i in self._indices()]
            if wx.MessageBox("Przesłać dźwięk do " + ", ".join(names) +
                             "? Może to zastąpić bieżące odtwarzanie.",
                             "Dublowanie", wx.YES_NO | wx.NO_DEFAULT, self) != wx.YES:
                self.devices.SetFocus()
                return
        self.EndModal(wx.ID_OK)

    def _indices(self):
        current = self.devices.GetSelection()
        checked = list(self.devices.GetCheckedItems())
        if current == 0 or (not self._changed and current >= 0 and current not in checked):
            return [current]
        return checked

    @property
    def selected_device_id(self):
        ids = [self._ids[i] for i in self._indices()]
        if len(ids) > 1:
            return "airplay:tandem/" + "+".join(k.split("/",1)[1] for k in ids)
        return ids[0] if ids else None
