"""Native wx ownership and shortcut regression. Run separately from wx stubs."""

from types import SimpleNamespace

import pytest

wx = pytest.importorskip("wx")
if getattr(wx, "_amc_stub", False):
    pytest.skip("native wx must run in its own process", allow_module_level=True)

from amc_wx_lite import gui


def test_time_commands_notify_the_monitor_window_when_parent_is_inactive(monkeypatch):
    app = wx.GetApp() or wx.App(False)
    parent = wx.Frame(None)
    monkeypatch.setattr(wx, "CallAfter", lambda *_args, **_kwargs: None)
    monitor = gui.RecordingMonitorDialog(
        parent, None, None, SimpleNamespace(recording_id="test"), 50,
    )
    events = []
    try:
        monkeypatch.setattr(parent, "IsActive", lambda: False)
        monkeypatch.setattr(monitor, "IsActive", lambda: True)
        monitor._announcer._notify = lambda *event: events.append(
            (event, monitor._announcer._status.GetLabel())
        )
        monitor._show_status({
            "firstSeconds": 30.0, "positionSeconds": 100.0, "endSeconds": 130.0,
        })
        for letter in "ERT":
            event = wx.KeyEvent(wx.wxEVT_CHAR_HOOK)
            event.SetKeyCode(ord(letter) - 64)
            event.SetRawKeyCode(ord(letter))
            event.SetControlDown(True)
            event.SetShiftDown(True)
            event.SetEventObject(monitor.timeline)
            assert monitor.timeline.GetEventHandler().ProcessEvent(event)

        status_control = monitor._announcer._status
        assert wx.GetTopLevelParent(status_control) is monitor
        assert all(event[1] == status_control.GetHandle() for event, _label in events)
        assert [label for _event, label in events] == [
            "Od początku dostępnego fragmentu 1:10",
            "Do końca bufora 0:30",
            "Dostępny fragment 1:40",
        ]
    finally:
        monitor.Destroy()
        parent.Destroy()
