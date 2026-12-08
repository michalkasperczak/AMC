from datetime import datetime, timezone
from types import SimpleNamespace

import pytest

from test_gui_logic import install_wx_stub

install_wx_stub()

from amc_wx_lite import mutation_dialogs, radio_schedule_dialogs as module
from amc_wx_lite.radio_schedule_settings import (
    DEFAULT_FILE_NAME_TEMPLATE, NAMED_FILE_NAME_TEMPLATE, validate_file_name_template,
)


START = datetime(2032, 1, 3, 10, 0, tzinfo=timezone.utc)
TICKS = int(START.timestamp()) * 10_000_000 + module.DOTNET_UNIX_EPOCH_TICKS


@pytest.fixture
def schedule(monkeypatch):
    monkeypatch.setattr(module, "_now_ticks", lambda: TICKS - 1)
    window = module.RadioSchedulesDialog.__new__(module.RadioSchedulesDialog)
    plan = {
        "id": "plan-1", "name": "", "stationId": "station-1", "stationName": "Radio",
        "enabled": True, "nextStartUtcTicks": TICKS, "durationMinutes": 45,
        "segmentMinutes": 10, "fileNameTemplate": DEFAULT_FILE_NAME_TEMPLATE,
        "recurrence": "SelectedDays", "activeDays": ["Monday", "Wednesday"],
        "suppressedOccurrenceStartUtcTicks": TICKS,
    }
    other = {"id": "plan-2"}
    commits, spoken, focus = [], [], []
    window._schedules = [plan, other]
    window._selected_schedule = lambda: plan
    window._station_neighbor_index = lambda _direction: None
    window._wake = True
    window._active_ids = set()
    window._announce = spoken.append
    window.schedule_list = SimpleNamespace(SetFocus=lambda: focus.append(True))
    window._commit = lambda plans, wake, **kwargs: commits.append((plans, wake, kwargs))
    return SimpleNamespace(
        window=window, plan=plan, other=other, commits=commits, spoken=spoken, focus=focus,
    )


def key(window, code, *, ctrl=False, shift=False):
    return SimpleNamespace(
        GetKeyCode=lambda: code, GetEventObject=lambda: window.schedule_list,
        ControlDown=lambda: ctrl, ShiftDown=lambda: shift, AltDown=lambda: False,
    )


@pytest.mark.parametrize("code, minutes", [("WXK_LEFT", 40), ("WXK_RIGHT", 50)])
def test_duration_changes_by_five_and_keeps_start_and_recurrence(schedule, code, minutes):
    window = schedule.window
    window._on_key(key(window, getattr(module.wx, code), ctrl=True))
    [(plans, wake, result)] = schedule.commits
    assert plans == [dict(schedule.plan, durationMinutes=minutes), schedule.other]
    assert wake and result["preferred_id"] == schedule.plan["id"]
    expected_end = datetime.fromtimestamp(START.timestamp() + minutes * 60, timezone.utc).astimezone()
    assert result["success_message"] == (
        f"Długość nagrania {minutes} minut. Koniec o {expected_end.hour}:{expected_end.minute:02d}"
    )


@pytest.mark.parametrize("duration, segment, code, reason", [
    (5, 0, "WXK_LEFT", "co najmniej minutę"),
    (44, 39, "WXK_LEFT", "Długość części"),
    (10_078, 0, "WXK_RIGHT", "najwyżej tydzień"),
])
def test_duration_respects_existing_plan_constraints(schedule, duration, segment, code, reason):
    schedule.plan.update(durationMinutes=duration, segmentMinutes=segment)
    schedule.window._on_key(key(schedule.window, getattr(module.wx, code), ctrl=True))
    assert not schedule.commits
    assert reason in schedule.spoken[-1]


def test_f1_ctrl_f1_and_palette_use_the_same_list_commands(schedule):
    window = schedule.window
    window._on_key(key(window, module.wx.WXK_F1))
    window._on_key(key(window, module.wx.WXK_F1, ctrl=True))
    assert schedule.spoken[0] == schedule.spoken[1]
    help_text = schedule.spoken[0]
    for shortcut in ("F2", "Shift+F2", "Ctrl+Lewo", "Ctrl+Prawo"):
        assert f"{shortcut} " in help_text
    events = []
    window._show_context_menu = events.append
    palette = key(window, ord("K"), ctrl=True, shift=True)
    window._on_key(palette)
    assert events == [palette]


@pytest.mark.parametrize("shift, ok, value, custom_template", [
    (True, True, "{stacja} {data}", False),
    (True, False, "{stacja} {data}", False),
    (False, True, "Poranna audycja", False),
    (False, True, "Poranna audycja", True),
])
def test_quick_text_dialog_edits_the_intended_field(
    monkeypatch, schedule, shift, ok, value, custom_template,
):
    window = schedule.window
    if custom_template:
        schedule.plan["fileNameTemplate"] = "Własny {czas}"
    opened = []

    class Field:
        def __init__(self, _owner, **fields):
            opened.append(fields)

        def __enter__(self):
            return self

        def __exit__(self, *_args):
            pass

        def ShowModal(self):
            return module.wx.ID_OK if ok else module.wx.ID_CANCEL

    Field.value = value
    monkeypatch.setattr(module, "RenameItemDialog", Field)
    window._on_key(key(window, module.wx.WXK_F2, shift=shift))
    [fields] = opened
    expected = dict(schedule.plan)
    if shift:
        assert fields["field_name"] == "Szablon nazwy pliku"
        assert fields["validate"] is validate_file_name_template
        assert fields["value"] == schedule.plan["fileNameTemplate"]
        expected["fileNameTemplate"] = value
    else:
        assert fields["field_name"] == "Nazwa harmonogramu"
        assert fields["value"] == "" and fields["validate"] is None
        expected["name"] = value
        if not custom_template:
            expected["fileNameTemplate"] = NAMED_FILE_NAME_TEMPLATE
    if ok:
        [(plans, _, result)] = schedule.commits
        assert plans == [expected, schedule.other]
        assert result["preferred_id"] == schedule.plan["id"]
    else:
        assert not schedule.commits and schedule.focus == [True]


def test_bad_template_keeps_editor_open_and_returns_to_the_field(monkeypatch):
    feedback, focus, closed = [], [], []
    monkeypatch.setattr(mutation_dialogs.wx, "MessageBox", lambda *args: feedback.append(args[0]))
    editor = SimpleNamespace(
        value="{zły-token}",
        GetTitle=lambda: "Szablon",
        field=SimpleNamespace(SetFocus=lambda: focus.append(True)),
    )
    event = SimpleNamespace(Skip=lambda: closed.append(True))
    mutation_dialogs.RenameItemDialog._validate_entry(editor, event, validate_file_name_template)
    assert "Nieznany token" in feedback[0]
    assert focus == [True] and not closed
    editor.value = "{czas}"
    mutation_dialogs.RenameItemDialog._validate_entry(editor, event, validate_file_name_template)
    assert closed == [True]


def test_running_and_archived_plans_do_not_offer_quick_edits(schedule, monkeypatch):
    window = schedule.window
    for active, archived in ((True, False), (False, True)):
        window._active_ids = {schedule.plan["id"]} if active else set()
        monkeypatch.setattr(window, "_is_archived", lambda _item: archived)
        window._announce_list_help()
        assert "Shift+F2 " not in schedule.spoken[-1]
        assert "Ctrl+Lewo " not in schedule.spoken[-1]
        window._on_key(key(window, module.wx.WXK_RIGHT, ctrl=True))
        assert ("rozpoczął" if active else "minął") in schedule.spoken[-1]
        assert not schedule.commits
