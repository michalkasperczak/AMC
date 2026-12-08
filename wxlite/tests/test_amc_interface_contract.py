"""Contract checks for the recording history, Recycle Bin and schedule list."""

from pathlib import Path
from types import SimpleNamespace

import pytest

from test_gui_logic import install_wx_stub

install_wx_stub()

from amc_wx_lite import command_palette, gui, menu_model
from amc_wx_lite.list_model import Row
from amc_wx_lite.navigation import LibraryView, Navigator, SessionId, View
from amc_wx_lite.shortcuts import (
    Action, Chord, command_presentation, describe, keyboard_help_announcement,
    readable_shortcut, resolve,
)
from amc_wx_lite.state_store import StateStore


@pytest.mark.parametrize("profile", ["test", "public"])
@pytest.mark.parametrize("key, action, direction", [
    ("Up", Action.PREVIOUS_RECORDING_WITH_SAME_FIRST_WORD, -1),
    ("Down", Action.NEXT_RECORDING_WITH_SAME_FIRST_WORD, 1),
])
def test_recording_history_command_across_surfaces(monkeypatch, profile, key, action, direction):
    monkeypatch.setenv("AMC_RELEASE_PROFILE", profile)
    navigator = Navigator()
    navigator.session.library_view = LibraryView.RECORDED_RADIO_FILES
    navigator.session.model.replace([Row("1", "Wylęgała", "track", path="Wylęgała.mp3")])
    invoked = []
    frame = SimpleNamespace(
        navigator=navigator,
        _jump_to_matching_recording=invoked.append,
        messages=SimpleNamespace(custom_seek_seconds=30),
    )
    chord = Chord(key, ctrl=True)
    presentation = command_presentation(action)
    assert presentation.shortcut == chord.canonical
    menu = next(
        item for branch in menu_model.menus_for_session(
            SessionId.FILES, recording_history=True,
        )
        for item in branch.items if item.action is action
    )
    assert menu.label == presentation.name
    assert menu.shortcut == presentation.shortcut
    assert menu.needs_selection and not menu.accelerator
    entry = next(
        item for item in command_palette.entries_for_session(
            SessionId.FILES, recording_history=True,
        ) if item.action is action
    )
    assert entry.name == presentation.name
    assert entry.shortcut == readable_shortcut(chord.canonical)
    active = dict(
        player_view=False, radio_session=False, files_session=True, recording_history=True
    )
    assert resolve(chord, **active) is action
    assert gui.LiteFrame._shortcut_action_for_help(frame, chord) is action
    assert gui.LiteFrame._action_available_in_active_session(frame, action)
    assert presentation.description in keyboard_help_announcement(chord, action, "Pliki lokalne")
    assert (entry.shortcut, presentation.description) in describe(
        "Pliki lokalne", recording_history=True
    )
    gui.LiteFrame._dispatch(frame, action)
    assert invoked == [direction]

    navigator.session.model.replace([Row("failed", "Nieudane", "track")])
    assert not gui.LiteFrame._action_available_in_active_session(frame, action)
    for session, player, history in (
        (SessionId.FILES, False, False),
        (SessionId.FILES, True, True),
        (SessionId.RADIO, False, True),
    ):
        assert action not in {
            entry.action for entry in command_palette.entries_for_session(
                session, player_view=player, recording_history=history,
            )
        }
        assert resolve(
            chord, player_view=player, radio_session=session is SessionId.RADIO,
            files_session=session is SessionId.FILES, recording_history=history,
        ) is None


def test_existing_custom_key_survives_outside_recording_history():
    chord = Chord("Up", ctrl=True)
    options = dict(
        player_view=False, radio_session=False, files_session=True,
        shortcut_overrides={Action.REPORT_PROBLEM: chord.canonical},
    )
    assert resolve(chord, **options) is Action.REPORT_PROBLEM
    assert resolve(chord, recording_history=True, **options) is Action.PREVIOUS_RECORDING_WITH_SAME_FIRST_WORD


def test_history_jump_respects_visible_order_and_first_word_in_the_real_filename():
    navigator = Navigator()
    navigator.session.library_view = LibraryView.RECORDED_RADIO_FILES
    rows = [
        Row("1", "Zatrzymane, Wylęgała poranek", "track", path=r"D:\a\Wylęgała poranek.mp3"),
        Row("2", "Nieudane, Wylęgała", "track"),
        Row("3", "Wylęgała", "track", path=r"D:\b\Wylęgałami noc.mp3"),
        Row("4", "Ukryty przez filtr", "track", path=r"D:\c\Wylęgała ukryta.mp3"),
        Row("5", "Inna etykieta", "track", path=r"D:\c\WYLĘGAŁA wieczór.mp3"),
        Row("6", "Nagranie bez drugiego słowa", "track", path=r"D:\c\Wylęgała.flac"),
    ]
    model = navigator.session.model
    model.replace(rows)
    actions = []
    spoken = []
    visible = SimpleNamespace(
        visible_rows=lambda: [row for row in rows if row.item_id != "4"],
        select_item_ids=lambda ids: actions.append(ids),
        sync_cursor=lambda: actions.append(model.selected_id),
    )
    frame = SimpleNamespace(
        navigator=navigator,
        _active_list=lambda: visible,
        announcer=SimpleNamespace(say=spoken.append),
    )
    frame._action_available_in_active_session = (
        lambda action: gui.LiteFrame._action_available_in_active_session(frame, action)
    )
    for direction, expected in ((1, "5"), (1, "6"), (1, "6"), (-1, "5"), (-1, "1"), (-1, "1")):
        gui.LiteFrame._jump_to_matching_recording(frame, direction)
        assert model.selected_id == expected
    assert actions == [[], "5", [], "6", [], "5", [], "1"]
    assert spoken == [
        "Brak następnego nagrania o tym samym pierwszym słowie",
        "Brak poprzedniego nagrania o tym samym pierwszym słowie",
    ]
    navigator.session.view = View.PLAYER
    assert not gui.LiteFrame._action_available_in_active_session(
        frame, Action.NEXT_RECORDING_WITH_SAME_FIRST_WORD
    )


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
