"""Presets for individual Radio Archiwista recordings."""

from __future__ import annotations

from dataclasses import replace
from types import SimpleNamespace

from amc_wx_lite import i18n, menu_model, profile_presets
from amc_wx_lite.gui import LiteFrame
from amc_wx_lite.command_palette import entries_for_session
from amc_wx_lite.list_model import Row
from amc_wx_lite.navigation import Navigator, PlayMedia, SessionId, View
from amc_wx_lite.profile_presets import ResolvedPreset
from amc_wx_lite.radioarchiwista_source import (
    ArchiveRecording,
    RadioarchiwistaError,
    RadioarchiwistaSource,
    recording_item_id,
    recording_preset_parts,
    recording_rows,
)
from amc_wx_lite.shortcuts import (
    ASSIGN_PRESET_ACTIONS,
    PRESET_ACTIONS,
    chord_from_canonical,
    describe,
    resolve,
)


def _recording(*, url: str = "https://example.invalid/new.mp3") -> ArchiveRecording:
    started = "2026-11-28T10:00:00Z"
    return ArchiveRecording(
        station_slug="poznan",
        station_name="Radio Poznań",
        item_id=recording_item_id("poznan", started),
        title="28 listopada 2026, 11:00",
        audio_url=url,
        duration_seconds=3600,
        local_date_label="28 listopada 2026",
        local_hour_label="11:00",
        local_label="28 listopada 2026, 11:00",
        utc_started_at=started,
        hour=11,
    )


def test_hour_row_saves_a_playable_recording_with_user_facing_title():
    recording = _recording()
    row = recording_rows((recording,))[0]
    target = profile_presets.target_from_row(SessionId.RADIOARCHIWISTA, row)
    assert target is not None
    assert target.target_id == recording.item_id
    assert target.target_kind == "rarchRecording"
    assert target.location is None
    assert target.title == "Radio Poznań, 28 listopada 2026, 11:00"
    assert profile_presets.target_from_row(
        SessionId.RADIOARCHIWISTA, replace(row, url=None)
    ) is None
    assert profile_presets.target_from_row(
        SessionId.RADIOARCHIWISTA, replace(row, item_id="rarch:rec:other:2026-11-28T10-00-00Z")
    ) is None


def test_saved_recording_is_resolved_again_from_its_stable_id(monkeypatch):
    old = _recording(url="https://example.invalid/old.mp3")
    new = _recording(url="https://example.invalid/fresh.mp3")
    source = object.__new__(RadioarchiwistaSource)
    source._recent_recordings = {old.item_id: old}
    calls = []
    monkeypatch.setattr(source, "recordings", lambda *parts: (
        calls.append(parts) or (new,), False
    ))
    monkeypatch.setattr(source, "position_for", lambda item_id: 85.0)
    monkeypatch.setattr(source, "apply_aliases", lambda rows: rows)

    row = source.preset_recording_row(old.item_id)

    assert calls == [("poznan", 2026, 11, 28)]
    assert row is not None
    assert row.url == new.audio_url
    assert row.position_seconds == 85.0
    assert row.duration_ticks == 3600 * 10_000_000
    assert row.title == "Radio Poznań, 28 listopada 2026, 11:00"



def test_recording_near_utc_midnight_is_found_in_next_local_day(monkeypatch):
    started = "2026-11-28T23:00:00Z"
    recording = replace(
        _recording(),
        item_id=recording_item_id("poznan", started),
        utc_started_at=started,
        local_date_label="29 listopada 2026",
        local_hour_label="00:00",
        local_label="29 listopada 2026, 00:00",
        title="29 listopada 2026, 00:00",
    )
    source = object.__new__(RadioarchiwistaSource)
    calls = []
    def day_records(slug, year, month, day):
        calls.append((slug, year, month, day))
        if day == 28:
            raise RadioarchiwistaError("Day shard missing")
        return (recording,), False
    monkeypatch.setattr(source, "recordings", day_records)
    monkeypatch.setattr(source, "position_for", lambda _item_id: 0.0)
    monkeypatch.setattr(source, "apply_aliases", lambda rows: rows)

    row = source.preset_recording_row(recording.item_id)

    assert calls == [("poznan", 2026, 11, 28), ("poznan", 2026, 11, 29)]
    assert row is not None
    assert row.url == recording.audio_url


def test_missing_or_malformed_recording_preset_does_not_play(monkeypatch):
    recording = _recording()
    source = object.__new__(RadioarchiwistaSource)
    calls = []
    monkeypatch.setattr(source, "recordings", lambda *parts: (
        calls.append(parts) or (), False
    ))
    assert source.preset_recording_row(recording.item_id) is None
    assert calls == [("poznan", 2026, 11, 28), ("poznan", 2026, 11, 29)]
    assert recording_preset_parts("rarch:rec:../bad:2026-11-28T10-00-00Z") is None
    assert recording_preset_parts("rarch:rec:poznan:2026-02-30T10-00-00Z") is None
    assert source.preset_recording_row("rarch:rec:../bad:2026-11-28T10-00-00Z") is None
    assert len(calls) == 2


def test_recording_preset_plays_one_fresh_item_without_moving_cursor():
    navigator = Navigator()
    navigator.switch_session(SessionId.RADIOARCHIWISTA)
    selected = Row("rarch:station:other", "Inna stacja", "folder")
    navigator.session.model.replace([selected])
    target = Row(
        _recording().item_id, "Radio Poznań, 28 listopada 2026, 11:00",
        "recording", url="https://example.invalid/fresh.mp3",
        position_seconds=85.0, duration_ticks=3600 * 10_000_000,
    )

    events = navigator.activate_radioarchiwista_preset(target, open_player=False)

    assert isinstance(events[0], PlayMedia)
    assert events[0].source == target.url
    assert events[0].position_seconds == 85.0
    assert navigator.session.model.selected_id == selected.item_id
    assert navigator.session.view is View.LIST
    assert navigator.session.playback_source_rows == (target,)
    assert not navigator.session.radioarchiwista_queue_active


def test_recording_preset_commands_remain_in_menu_palette_and_help():
    menus = menu_model.menus_for_session(SessionId.RADIOARCHIWISTA)
    menu_actions = {
        item.action: item for menu in menus for item in menu.items
        if item.action is not None
    }
    palette_actions = {
        item.action: item for item in entries_for_session(SessionId.RADIOARCHIWISTA)
    }
    help_rows = dict(describe("Radio Archiwista"))
    for slot in (1, 5, 10):
        assign = ASSIGN_PRESET_ACTIONS[slot]
        run = PRESET_ACTIONS[slot]
        assign_chord = f"Ctrl+Alt+Shift+{slot % 10}"
        run_chord = f"Ctrl+Shift+{slot % 10}"
        assert resolve(chord_from_canonical(assign_chord), player_view=False,
                       radio_session=False) is assign
        assert menu_actions[assign].shortcut == assign_chord
        assert palette_actions[assign].shortcut == assign_chord
        assert assign_chord in help_rows
        assert menu_actions[run].shortcut == run_chord
        assert palette_actions[run].shortcut == run_chord
        assert run_chord in help_rows
    assert menu_actions[ASSIGN_PRESET_ACTIONS[1]].needs_preset_target


def test_archive_preset_supported_types_are_spoken_in_both_languages():
    original = i18n.active_language()
    try:
        i18n.configure("pl")
        assert "pojedyncze nagranie" in i18n.tr("presets.assign.types.archive")
        assert "Nagranie" in i18n.tr("presets.activate.archiveMissing", slot="1")
        i18n.configure("en")
        assert "one recording" in i18n.tr("presets.assign.types.archive")
        assert "recording" in i18n.tr("presets.activate.archiveMissing", slot="1")
    finally:
        i18n.configure(original)

def _preset_frame(monkeypatch, entry, lookup):
    navigator = Navigator()
    navigator.switch_session(SessionId.RADIOARCHIWISTA)
    selected = Row("rarch:station:other", "Inna stacja", "folder")
    navigator.session.model.replace([selected])
    spoken = []
    played = []
    calls = []
    source = SimpleNamespace(preset_recording_row=lambda item_id: (
        calls.append(item_id) or lookup(item_id)
    ))
    frame = SimpleNamespace(
        navigator=navigator,
        layout=SimpleNamespace(state_json="unused"),
        announcer=SimpleNamespace(say=spoken.append),
        _preset_inputs=lambda _session: ({}, []),
        _last_preset_slot_by_session={},
        _radioarchiwista_source=lambda: source,
        _session_open_player_on_preset=lambda _session: False,
        _run=lambda events: played.extend(events),
    )
    frame.runner = SimpleNamespace(
        submit=lambda _name, work, done, _failed: done(work())
    )
    monkeypatch.setattr(
        profile_presets, "resolve_preset",
        lambda *_args, **_kwargs: ResolvedPreset(entry),
    )
    return frame, selected, calls, spoken, played


def test_gui_recording_preset_reloads_then_plays_current_catalog_url(monkeypatch):
    recording = _recording(url="https://example.invalid/current.mp3")
    entry = profile_presets.target_from_row(
        SessionId.RADIOARCHIWISTA, recording_rows((recording,))[0]
    ).as_entry(4)
    fresh = Row(
        recording.item_id, "Radio Poznań, 28 listopada 2026, 11:00",
        "recording", url=recording.audio_url, position_seconds=85.0,
        duration_ticks=3600 * 10_000_000,
    )
    frame, selected, calls, spoken, played = _preset_frame(
        monkeypatch, entry, lambda _item_id: fresh
    )

    LiteFrame._activate_preset(frame, 4)

    assert calls == [recording.item_id]
    assert len(played) == 2 and isinstance(played[0], PlayMedia)
    assert played[0].source == recording.audio_url
    assert played[0].position_seconds == 85.0
    assert frame.navigator.session.model.selected_id == selected.item_id
    assert frame._last_preset_slot_by_session[SessionId.RADIOARCHIWISTA] == 4
    assert spoken == []


def test_gui_missing_recording_preset_announces_without_playing(monkeypatch):
    recording = _recording()
    entry = profile_presets.target_from_row(
        SessionId.RADIOARCHIWISTA, recording_rows((recording,))[0]
    ).as_entry(7)
    frame, selected, calls, spoken, played = _preset_frame(
        monkeypatch, entry, lambda _item_id: None
    )

    LiteFrame._activate_preset(frame, 7)

    assert calls == [recording.item_id]
    assert spoken == ["Nagranie z presetu 7 nie jest już dostępne w katalogu"]
    assert played == []
    assert frame.navigator.session.model.selected_id == selected.item_id
    assert frame._last_preset_slot_by_session == {}
