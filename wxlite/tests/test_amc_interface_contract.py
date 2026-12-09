"""Contract checks for the recording history, Recycle Bin and schedule list."""

from pathlib import Path
from types import SimpleNamespace

import pytest

from test_gui_logic import FakeKeyEvent, install_wx_stub

install_wx_stub()

from amc_wx_lite import command_palette, gui, list_sync, menu_model, radio_schedule_dialogs
from amc_wx_lite.list_model import Row
from amc_wx_lite.navigation import LibraryView, Navigator, SessionId
from amc_wx_lite.shortcuts import Action, Chord, describe, resolve
from amc_wx_lite.state_store import StateStore


@pytest.mark.parametrize("library_view", [
    LibraryView.RECORDED_RADIO_FILES, LibraryView.DOWNLOADED_FILES, None,
])
def test_file_lists_leave_selection_gestures_to_windows(library_view):
    import wx

    navigator = Navigator()
    navigator.session.library_view = library_view
    calls = []
    frame = SimpleNamespace(navigator=navigator, _on_key=lambda event: calls.append("AMC"))
    for key, shift in (
        (wx.WXK_UP, False), (wx.WXK_DOWN, False), (wx.WXK_SPACE, False),
        (wx.WXK_UP, True), (wx.WXK_DOWN, True),
    ):
        event = FakeKeyEvent(key, ctrl=True, shift=shift)
        event.Skip = lambda: calls.append("Windows")
        gui.LiteFrame._on_list_shortcut_hook(frame, event)
        chord = gui.chord_from_event(event)
        assert resolve(
            chord, player_view=False, radio_session=False, files_session=True,
        ) is None
    assert calls == ["Windows"] * 5


@pytest.mark.parametrize("profile", ["test", "public"])
def test_removed_recording_jumps_are_absent_from_command_surfaces(monkeypatch, profile):
    monkeypatch.setenv("AMC_RELEASE_PROFILE", profile)
    for arrow in ("Up", "Down"):
        chord = Chord(arrow, alt=True, shift=True)
        assert resolve(
            chord, player_view=False, radio_session=False, files_session=True,
        ) is None
    assert all(
        "SameFirstWord" not in item.action.value
        for branch in menu_model.menus_for_session(SessionId.FILES)
        for item in branch.items if item.action is not None
    )
    assert all(
        "SameFirstWord" not in entry.action.value
        for entry in command_palette.entries_for_session(SessionId.FILES)
    )
    assert all("pierwszym słowem" not in label for _, label in describe("Pliki lokalne"))


def test_incremental_search_uses_visible_titles_and_preserves_spoken_status(monkeypatch):
    navigator = Navigator()
    model = navigator.session.model
    model.replace([
        Row("a", "Adagio, koncert", "track"),
        Row("p", "Piosenka, koncert", "track"),
        Row("hidden", "Presto", "track"),
        Row("pr", "Preludium, koncert", "track", playback_state="Odtwarzanie"),
        Row("pro", "Zatrzymane, Program, koncert", "track", prefix_title="Program, koncert"),
        Row("r", "Rondo, koncert", "track"),
    ])
    shown = list_sync.model_row_texts(model, "koncert")
    assert shown[2].texts[0] == "Odtwarzanie, Preludium, koncert"
    cursor = [0]
    selected = {0, 3}
    timestamp = [10.0]
    monkeypatch.setattr(gui.time, "monotonic", lambda: timestamp[0])

    def move(index):
        cursor[0] = index
        selected.add(index)

    control = SimpleNamespace(
        model=model, _shown=shown, _shown_context=None, filter_query="koncert",
        _typed_prefix="", _prefix_typed_at=0.0, _prefix_view=None, _prefix_focus=-1,
        GetFocusedItem=lambda: cursor[0],
        GetFirstSelected=lambda: min(selected, default=-1),
        GetNextSelected=lambda index: min((item for item in selected if item > index), default=-1),
        Select=lambda index, value: selected.discard(index),
        _move_cursor=move,
    )
    for character, expected_id in (("P", "p"), ("r", "pr"), ("o", "pro"), ("z", "pro")):
        event = FakeKeyEvent(ord(character))
        event.GetUnicodeKey = lambda: ord(character)
        gui.MediaListCtrl._on_prefix_char(control, event)
        assert model.selected_id == expected_id
        assert selected == {cursor[0]}
        timestamp[0] += 0.4

    timestamp[0] += 1.3
    event = FakeKeyEvent(ord("R"))
    event.GetUnicodeKey = lambda: ord("R")
    gui.MediaListCtrl._on_prefix_char(control, event)
    assert model.selected_id == "r"


def test_recycle_option_round_trip_and_default_for_existing_profiles(tmp_path):
    store = StateStore(tmp_path)
    state = store.load_payload({"options": {}})
    assert not state.options.recycle_without_confirmation
    state.options.recycle_without_confirmation = True
    store.save(state)
    assert store.load().options.recycle_without_confirmation is True
    assert store.load_payload({
        "options": {"recycle_without_confirmation": "true"},
    }).options.recycle_without_confirmation is False


def test_recycle_dialog_uses_yes_for_enter_and_no_for_escape():
    from amc_wx_lite import mutation_dialogs

    source = Path(mutation_dialogs.__file__).read_text(encoding="utf-8")
    assert "SetAffirmativeId(wx.ID_YES)" in source
    assert "yes.SetDefault()" in source and "yes.SetFocus()" in source
    assert "SetEscapeId(wx.ID_NO)" in source
