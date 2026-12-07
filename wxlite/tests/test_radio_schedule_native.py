"""Verify the names on the native controls that Windows gives to NVDA."""

import ctypes
from ctypes import wintypes
from datetime import datetime, timedelta, timezone
import sys
from uuid import UUID

import pytest

wx = pytest.importorskip("wx")
if sys.platform != "win32" or getattr(wx, "_amc_stub", False):
    pytest.skip("requires native Windows wx in a separate process", allow_module_level=True)

from amc_wx_lite import i18n
from amc_wx_lite.accessible_controls import _editor_handles
from amc_wx_lite.radio_recording import RadioRecordingPreferences
from amc_wx_lite.radio_schedule_dialogs import RadioScheduleEditorDialog, RadioSchedulesDialog
from amc_wx_lite.radio_schedule_settings import DOTNET_UNIX_EPOCH_TICKS
from amc_wx_lite.state_store import Station


class _Variant(ctypes.Structure):
    _fields_ = [
        ("vt", ctypes.c_ushort), ("reserved", ctypes.c_ushort * 3),
        ("payload", ctypes.c_void_p * 2),
    ]


def _native_text(hwnd: int, slot: int) -> str:
    # IAccessible::get_accName and get_accValue take a VARIANT child ID.
    get_object = ctypes.OleDLL("oleacc").AccessibleObjectFromWindow
    pointer = ctypes.c_void_p()
    iid = (ctypes.c_ubyte * 16).from_buffer_copy(
        UUID("618736e0-3c3d-11cf-810c-00aa00389b71").bytes_le
    )
    get_object(wintypes.HWND(hwnd), wintypes.DWORD(0xFFFFFFFC), ctypes.byref(iid),
               ctypes.byref(pointer))
    table = ctypes.cast(pointer, ctypes.POINTER(ctypes.POINTER(ctypes.c_void_p))).contents
    child = _Variant()
    child.vt = 3  # VT_I4; the zero value selects the control itself.
    result = ctypes.c_void_p()
    try:
        get_text = ctypes.WINFUNCTYPE(
            ctypes.c_long, ctypes.c_void_p, _Variant, ctypes.POINTER(ctypes.c_void_p),
        )(table[slot])
        assert get_text(pointer, child, ctypes.byref(result)) == 0
        return ctypes.wstring_at(result)
    finally:
        if result.value:
            ctypes.windll.oleaut32.SysFreeString(result)
        ctypes.WINFUNCTYPE(ctypes.c_ulong, ctypes.c_void_p)(table[2])(pointer)


def test_native_schedule_editor_names_and_values_survive_reopening():
    app = wx.GetApp() or wx.App(False)
    parent = wx.Frame(None)
    try:
        for _ in range(2):
            dialog = RadioScheduleEditorDialog(
                parent, stations=[Station("demo", "Radio próbne", "https://example.invalid/radio")],
                recording=RadioRecordingPreferences(), global_wake=False,
                initial_start=datetime(2026, 12, 14, 8, 30).astimezone(),
            )
            try:
                plain_edits = (dialog.name, dialog.duration_hours, dialog.file_template, dialog.folder_path)
                for edit in plain_edits:
                    assert _native_text(edit.GetHandle(), 10) == edit.GetName()
                for spin in (*dialog.start_date._controls, *dialog.start_time._controls,
                             dialog.duration_minutes, dialog.split_minutes):
                    _, edit = _editor_handles(spin)
                    assert _native_text(edit, 10) == spin.GetName()
                    assert _native_text(edit, 11) == str(spin.GetValue())
                assert i18n.ui_text("grudzień") in _native_text(
                    _editor_handles(dialog.start_date._controls[1])[-1], 10
                )
                dialog.name.SetValue("Dwójka na miejscu")
                assert _native_text(dialog.name.GetHandle(), 11) == "Dwójka na miejscu"
                assert _native_text(dialog.file_template.GetHandle(), 11).startswith("{plan} - ")
            finally:
                dialog.Destroy()
                app.ProcessPendingEvents()
    finally:
        parent.Destroy()


def test_archive_view_names_focusable_choices_and_disables_expired_execution():
    app = wx.GetApp() or wx.App(False)
    parent = wx.Frame(None)
    common = {
        "stationId": "station", "stationName": "Radio próbne",
        "streamUrl": "https://example.invalid/radio", "recurrence": "Once",
    }
    future = int((datetime.now(timezone.utc) + timedelta(days=1)).timestamp() * 10_000_000)
    dialog = RadioSchedulesDialog(
        parent, stations=[], recording=RadioRecordingPreferences(),
        schedules=[
            dict(common, id="expired", name="Miniona audycja", enabled=False,
                 nextStartUtcTicks=DOTNET_UNIX_EPOCH_TICKS),
            dict(common, id="current", name="Plan na później", enabled=False,
                 nextStartUtcTicks=DOTNET_UNIX_EPOCH_TICKS + future),
        ],
        wake_scheduled_recordings=False, labels_payload={},
        commit=lambda *_: pytest.fail("Changing views cannot write schedules."),
    )
    try:
        assert _native_text(dialog.view_choice.GetHandle(), 10) == "Widok harmonogramów"
        assert dialog.schedule_list.GetString(0).startswith("Plan na później")
        dialog._choose_view(3, focus_list=False)
        assert dialog.view_choice.GetStringSelection() == "Archiwalne"
        assert "Termin minął" in dialog.schedule_list.GetString(0)
        assert dialog._selected_schedule()["id"] == "expired"
        assert not dialog.edit_button.IsEnabled()
        assert not dialog.toggle_button.IsEnabled()
        assert dialog.duplicate_button.IsEnabled()
    finally:
        dialog.Destroy()
        parent.Destroy()
        app.ProcessPendingEvents()
