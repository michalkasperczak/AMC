"""Real wx list item labels and initial selection for Session Manager."""

import wx

from amc_wx_lite.gui import SessionSelectionDialog
from amc_wx_lite.navigation import SessionId


def test_real_wx_manager_items_keep_device_name_and_selection() -> None:
    app = wx.GetApp() or wx.App(False)
    parent = wx.Frame(None)
    dialog = SessionSelectionDialog(
        parent,
        SessionId.TIDAL,
        ["files", "tidal", "podcasts"],
        {SessionId.TIDAL: "Gotowa", SessionId.PODCASTS: "Gotowa"},
        device_labels={
            SessionId.TIDAL: "Denon USB",
            SessionId.PODCASTS: "Głośniki komputera",
        },
    )
    try:
        dialog.Show()
        wx.YieldIfNeeded()
        assert dialog.selected_session is SessionId.TIDAL
        assert dialog.session_list.GetStringSelection() == (
            "Sesja 2, Ctrl+2, TIDAL, włączona, gotowa, urządzenie: Denon USB"
        )
        dialog._order = (SessionId.TIDAL, SessionId.PODCASTS, SessionId.FILES)
        dialog._refresh_rows(SessionId.TIDAL)
        assert dialog.selected_session is SessionId.TIDAL
        assert dialog.session_list.GetStringSelection().startswith(
            "Sesja 1, Ctrl+1, TIDAL"
        )
        assert "urządzenie: Denon USB" in dialog.session_list.GetStringSelection()
        assert any(
            "urządzenie: Głośniki komputera" in row
            for row in dialog.session_list.GetStrings()
        )
    finally:
        dialog.Destroy()
        parent.Destroy()
        app.ProcessPendingEvents()
