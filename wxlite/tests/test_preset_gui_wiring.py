"""Preset execution through the real LiteFrame methods, without opening wx UI."""

from __future__ import annotations

import json
from types import SimpleNamespace

import pytest

from amc_wx_lite import command_palette, menu_model
from amc_wx_lite.gui import LiteFrame
from amc_wx_lite.shortcuts import (
    Action, Chord, describe, describe_action, keyboard_help_announcement,
)
from amc_wx_lite.state_store import StateStore
from test_gui_logic import FakeKeyEvent
from amc_wx_lite.navigation import Navigator, OpenTidalContainer, PlayTidalContainer, PlayTidalTrack, SessionId
from amc_wx_lite.list_model import Row
from amc_wx_lite.profile_presets import PresetTarget, ResolvedPreset


def _frame(tmp_path):
    profile = tmp_path / "state.json"
    profile.write_text(json.dumps({"sessionPresets": {"entriesBySession": {"tidal": []}}}), encoding="utf-8")
    navigator = Navigator()
    navigator.switch_session(SessionId.TIDAL)
    spoken = []
    intents = []
    state = SimpleNamespace(preset_overrides={})
    frame = SimpleNamespace(
        navigator=navigator,
        state=state,
        layout=SimpleNamespace(state_json=profile),
        announcer=SimpleNamespace(say=spoken.append),
        store=SimpleNamespace(save=lambda _state: None),
        _preset_inputs=lambda _session: (state.preset_overrides, []),
        _run=lambda result: intents.extend(result),
        _last_preset_slot_by_session={},
    )
    frame.runner = SimpleNamespace(
        submit=lambda _name, work, done, _failed: done(work())
    )
    frame._play_tidal_native_container = lambda intent: LiteFrame._play_tidal_native_container(frame, intent)
    return frame, spoken, intents


@pytest.mark.parametrize("profile", ["test", "public"])
@pytest.mark.parametrize("digit, slot", [(1, 1), (0, 10)])
def test_local_folder_preset_routes_through_help_menu_palette_and_keyboard(
    monkeypatch, tmp_path, profile, digit, slot,
):
    monkeypatch.setenv("AMC_RELEASE_PROFILE", profile)
    monkeypatch.setattr("amc_wx_lite.gui._windows_virtual_key_down", lambda key: key == 0x12)
    frame, spoken, _intents = _frame(tmp_path)
    frame.navigator.switch_session(SessionId.FILES)
    frame.navigator.session.model.replace([
        Row("dir:music", "Muzyka do pracy", "folder", path=str(tmp_path / "Muzyka")),
    ])
    store = StateStore(tmp_path / "private")
    frame.store = store
    frame.state = store.load()
    frame._preset_inputs = lambda _session: (frame.state.preset_overrides, [])
    frame._current_preset_target = lambda: LiteFrame._current_preset_target(frame)
    frame._on_key = lambda event: LiteFrame._on_key(frame, event)
    frame._dispatch = lambda action: LiteFrame._dispatch(frame, action)
    frame._assign_preset = lambda slot: LiteFrame._assign_preset(frame, slot)
    frame._activate_preset = lambda slot: LiteFrame._activate_preset(frame, slot)
    frame.filter_box = SimpleNamespace(GetValue=lambda: "")
    opened = []
    frame._open_library = opened.append
    chord = Chord(str(digit), ctrl=True, alt=True, shift=True)
    action = Action[f"ASSIGN_PRESET_{slot}"]
    menu = next(item for branch in menu_model.menus_for_session(SessionId.FILES)
                for item in branch.items if item.action is action)
    palette = next(item for item in command_palette.entries_for_session(SessionId.FILES)
                   if item.action is action)
    assert menu.shortcut == palette.shortcut == chord.canonical
    assert menu.needs_preset_target
    assert palette.name == f"Przypisz do presetu {slot}"
    assert LiteFrame._shortcut_action_for_help(frame, chord) is action
    assert LiteFrame._action_available_in_active_session(frame, action)
    description = describe_action(action, "Pliki lokalne")
    assert description in keyboard_help_announcement(chord, action, "Pliki lokalne")
    assert (chord.canonical, description) in describe("Pliki lokalne")

    assign = FakeKeyEvent(ord("!" if digit else ")"), ctrl=True, shift=True,
                          raw_code=ord(str(digit)))
    LiteFrame._on_list_shortcut_hook(frame, assign)
    assert spoken[-1] == f"Zapisano preset {digit}: Muzyka do pracy"

    # Read a fresh store, as AMC does after a restart.
    frame.state = store.load()
    monkeypatch.setattr("amc_wx_lite.gui._windows_virtual_key_down", lambda key: False)
    assert frame.state.preset_overrides[SessionId.FILES.value][0]["slot"] == slot
    LiteFrame._on_list_shortcut_hook(
        frame, FakeKeyEvent(ord(str(digit)), ctrl=True, shift=True),
    )
    assert opened == [str(tmp_path / "Muzyka")]
    frame.navigator.session.model.replace([Row("parent", "Wyżej", "parent")])
    assert not LiteFrame._action_available_in_active_session(frame, action)


def test_free_tidal_slot_saves_immediately_and_plays_selected_track(tmp_path) -> None:
    frame, spoken, intents = _frame(tmp_path)
    frame._current_preset_target = lambda: PresetTarget(
        "tidal:track:123", "tidal-track", "Wybrany utwór", "123"
    )

    LiteFrame._assign_preset(frame, 2)

    assert frame.state.preset_overrides["tidal"][0]["slot"] == 2
    assert spoken[-1] == "Zapisano preset 2: Wybrany utwór"
    LiteFrame._activate_preset(frame, 2)
    assert any(isinstance(intent, PlayTidalTrack) for intent in intents)


def test_tidal_album_and_playlist_presets_start_native_full_container(tmp_path) -> None:
    for kind in ("album", "playlist"):
        frame, spoken, intents = _frame(tmp_path)
        frame._current_preset_target = lambda kind=kind: PresetTarget(
            f"tidal:{kind}:456", f"tidal-{kind}", "Cały kontener", "456"
        )
        frame._tidal_native_adapter = object()
        opened = []
        started = []
        tracks = [
            Row("tidal:track:1", "Pierwszy", "track", service_id="1"),
            Row("tidal:track:2", "Drugi", "track", service_id="2"),
        ]

        def open_container(intent, *, after_open):
            opened.append(intent)
            frame.navigator.session.model.replace(tracks)
            after_open()

        frame._open_tidal_container = open_container
        frame._play_tidal_native_row = lambda row: started.append(row) or True
        LiteFrame._assign_preset(frame, 5)
        LiteFrame._activate_preset(frame, 5)

        assert len(opened) == 1 and isinstance(opened[0], OpenTidalContainer)
        assert (opened[0].kind, opened[0].service_id) == (kind, "456")
        assert started == [tracks[0]]
        assert intents == []
        assert spoken[-1] == "Zapisano preset 5: Cały kontener"


def test_ctrl_enter_album_uses_same_native_container_as_preset(tmp_path) -> None:
    frame, spoken, _intents = _frame(tmp_path)
    frame._tidal_native_adapter = object()
    opened = []
    started = []
    first = Row("tidal:track:1", "Pierwszy", "track", service_id="1")

    def open_container(intent, *, after_open):
        opened.append(intent)
        frame.navigator.session.model.replace([first])
        after_open()

    frame._open_tidal_container = open_container
    frame._play_tidal_native_row = lambda row: started.append(row) or True
    LiteFrame._play_tidal_container(frame, PlayTidalContainer(
        item_id="tidal:album:456", title="Cała płyta",
        service_id="456", kind="album",
    ))
    assert len(opened) == 1 and isinstance(opened[0], OpenTidalContainer)
    assert started == [first]
    assert spoken == []


def test_tidal_container_preset_never_falls_back_to_original_player(tmp_path) -> None:
    frame, spoken, intents = _frame(tmp_path)
    frame._current_preset_target = lambda: PresetTarget(
        "tidal:album:456", "tidal-album", "Cała płyta", "456"
    )
    frame._tidal_native_adapter = None
    LiteFrame._assign_preset(frame, 5)
    LiteFrame._activate_preset(frame, 5)
    assert spoken[-1] == "Odtwarzacz TIDAL w AMC jest niedostępny"
    assert intents == []


def test_english_preset_labels_menu_and_missing_target(tmp_path) -> None:
    from amc_wx_lite import i18n, menu_model
    from amc_wx_lite.profile_presets import choices

    old_language = i18n.active_language()
    try:
        i18n.configure("en")
        labels = choices(())
        assert labels[0].label == "1, empty, Ctrl+Shift+1"
        assert labels[10].label == "-, empty, Ctrl+Shift+minus"
        assert labels[11].label == "=, empty, Ctrl+Shift+equals sign"
        menu = next(
            item for item in menu_model.menus_for_session(SessionId.TIDAL)
            if item.title == "Pres&ets"
        )
        assert len(menu.items) == 23
        assert menu.items[0].label == "&Run preset 1"
        assert menu.items[9].label == "&Run preset 0"
        assert menu.items[13].label == "Assign selected item to preset 1 (&1)"
        assert menu.items[22].label == "Assign selected item to preset 10 (&0)"
        frame, spoken, _intents = _frame(tmp_path)
        frame._current_preset_target = lambda: None
        LiteFrame._assign_preset(frame, 3)
        assert spoken == [
            "Select a TIDAL track, album, playlist, or artist in the list "
            "and try assigning the preset again"
        ]
    finally:
        i18n.configure(old_language)


def test_selected_tidal_row_without_catalog_id_is_named_in_both_languages(tmp_path) -> None:
    from amc_wx_lite import i18n
    from amc_wx_lite.list_model import Row

    frame, spoken, _intents = _frame(tmp_path)
    frame._current_preset_target = lambda: None
    frame.navigator.session.model.replace([
        Row("tidal:track:missing", "Widoczny utwór", "track", service_kind="track")
    ])
    old_language = i18n.active_language()
    try:
        for language, expected in (
            ("pl", "Element Widoczny utwór nie ma danych katalogowych TIDAL potrzebnych do zapisania presetu"),
            ("en", "Widoczny utwór lacks the TIDAL catalog details needed to save a preset"),
        ):
            i18n.configure(language)
            LiteFrame._assign_preset(frame, 1)
            assert spoken[-1] == expected
    finally:
        i18n.configure(old_language)
