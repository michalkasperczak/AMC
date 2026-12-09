"""Nagrywanie Radia: ustawienia profilu, skroty i kontrakt hosta."""

from __future__ import annotations

import json
import sqlite3
import sys
import tempfile
from datetime import datetime, timezone
from pathlib import Path
from types import SimpleNamespace

import pytest

sys.path.insert(0, str(Path(__file__).resolve().parent))
from test_gui_logic import install_wx_stub

install_wx_stub()

import amc_wx_lite.gui as gui
from amc_wx_lite.gui import LiteFrame, radio_timeshift_label
from amc_wx_lite.host_client import LiteHostClient
from amc_wx_lite.library_db import LibraryDatabase, LibraryItem
from amc_wx_lite.list_model import Row
from amc_wx_lite.navigation import (
    LibraryView, Navigator, OpenRecordingMonitor, SessionId, View,
)
from amc_wx_lite.profile_layout import read_only_mirror
from amc_wx_lite.radio_recording import (
    RadioRecordingHistoryEntry,
    RadioRecordingPreferences,
    active_recording_rows,
    available_recorded_files,
    current_station_recording_label,
    format_duration,
    preferences_from_amc_state,
    preferences_with_overrides,
    recording_history_from_amc_state,
    recording_history_payload_from_event,
    recording_history_rows,
    recent_recording_history,
    station_activity_rows,
)
from amc_wx_lite.radio_source import RadioSource
from amc_wx_lite.shortcuts import (
    Action,
    Chord,
    FRONTIER_SMART_SUPPORTED_ACTIONS,
    SESSION_INDEPENDENT_ACTIONS,
    SONOS_SUPPORTED_ACTIONS,
    SPOTIFY_SUPPORTED_ACTIONS,
    TIDAL_SUPPORTED_ACTIONS,
    WIIM_SUPPORTED_ACTIONS,
    resolve,
)
from amc_wx_lite.state_store import Station, StationList


def test_selected_station_uses_current_favorite_row_after_url_edit() -> None:
    old = Station("stacja-1", "Hermanice", "https://example.invalid/old")
    row = Row(
        item_id=old.id,
        title=old.name,
        kind="station",
        url="https://example.invalid/live",
    )
    frame = SimpleNamespace(
        stations=StationList([old]),
        navigator=SimpleNamespace(sessions={
            SessionId.RADIO: SimpleNamespace(
                model=SimpleNamespace(selected_row=row)
            ),
        }),
    )
    selected = LiteFrame._selected_station(frame)
    assert selected is not None
    assert selected.id == old.id
    assert selected.url == row.url
    assert old.url == "https://example.invalid/old"


def test_current_station_recording_label_never_confuses_background_station() -> None:
    payload = {
        "recordings": [
            {
                "stationId": "radio-poznan",
                "stationName": "Radio Poznań",
                "state": "recording",
                "paused": False,
            },
            {
                "stationId": "radio-opole",
                "stationName": "Radio Opole",
                "state": "paused",
                "paused": True,
            },
        ]
    }

    assert current_station_recording_label(payload, "radio-poznan") == "nagrywanie"
    assert current_station_recording_label(payload, "radio-opole") == (
        "nagrywanie wstrzymane"
    )
    assert current_station_recording_label(payload, "radio-inne") == ""
    assert "radio-poznan" not in current_station_recording_label(
        payload, "radio-poznan"
    )


def test_current_station_recording_label_names_transition_states() -> None:
    assert current_station_recording_label(
        {"recordings": [{"stationId": "x", "state": "starting"}]}, "x"
    ) == "przygotowywanie nagrania"
    assert current_station_recording_label(
        {"recordings": [{"stationId": "x", "state": "stopping"}]}, "x"
    ) == "zatrzymywanie nagrania"
    assert current_station_recording_label({"count": 1}, "x") == ""


def test_terminal_recording_event_becomes_sanitized_private_history() -> None:
    payload = recording_history_payload_from_event({
        "recordingId": "techniczne-id",
        "stationId": "radio-test",
        "stationName": " Radio Test ",
        "path": r"D:\Nagrania\test.mp3",
        "outcome": "Stopped",
        "error": "",
        "scheduleName": " Poranna audycja ",
        "startedUtcTicks": 100,
        "finishedUtcTicks": 200,
        "savedFileCount": 1,
        "technicalObject": {"nie": "zapisuj"},
    })
    assert payload == {
        "id": "techniczne-id",
        "stationId": "radio-test",
        "stationName": "Radio Test",
        "path": r"D:\Nagrania\test.mp3",
        "outcome": "stopped",
        "reason": "",
        "scheduleName": "Poranna audycja",
        "startedUtcTicks": 100,
        "finishedUtcTicks": 200,
        "savedFileCount": 1,
    }


def test_gui_persists_terminal_recording_once_in_private_state() -> None:
    saves = []
    state = SimpleNamespace(recording_history=[{
        "id": "techniczne-id", "stationName": "stara nazwa"
    }])
    frame = SimpleNamespace(
        state=state,
        store=SimpleNamespace(save=lambda saved: saves.append(saved.recording_history.copy())),
        _recording_history_persist_error=False,
    )
    event = {
        "recordingId": "techniczne-id",
        "stationId": "radio-test",
        "stationName": "Nowa nazwa",
        "outcome": "Completed",
        "savedFileCount": 1,
    }
    assert LiteFrame._remember_recording_result(frame, event) is True
    assert len(state.recording_history) == 1
    assert state.recording_history[0]["stationName"] == "Nowa nazwa"
    assert len(saves) == 1


def test_profile_recording_settings_and_station_folder_reach_one_payload() -> None:
    raw = {
        "radio": {
            "recordingFormat": "Aac",
            "recordingBitrateKbps": 255,
            "recordingsFolder": r"D:\Nagrania ogolne",
            "stations": [
                {
                    "id": "trojka",
                    "recordingFolder": r"D:\Nagrania Trojki",
                }
            ],
        }
    }
    preferences = preferences_from_amc_state(raw)
    payload = preferences.payload_for(
        Station("trojka", "Polskie Radio Trójka", "https://example.invalid/live")
    )
    assert payload == {
        "stationId": "trojka",
        "stationName": "Polskie Radio Trójka",
        "url": "https://example.invalid/live",
        "format": "Aac",
        "bitrateKbps": 256,
        "folderPreset": "radio",
        "folder": r"D:\Nagrania Trojki",
    }


def test_separate_station_folders_preserve_explicit_station_folder() -> None:
    station = Station("one", "Radio One", "https://example.invalid/live")
    base = RadioRecordingPreferences(
        default_folder=r"D:\Radio",
        station_folders={"one": r"D:\Custom"},
    )
    enabled = preferences_with_overrides(base, separate_station_folders=True)
    assert enabled.payload_for(station)["folder"] == r"D:\Custom"
    assert "separateStationFolders" not in enabled.payload_for(station)
    other = Station("two", "Radio Two", station.url)
    assert enabled.payload_for(other)["separateStationFolders"] is True
    assert "separateStationFolders" not in base.payload_for(other)


def test_empty_podcast_folder_is_resolved_by_windows_host_not_python_guess() -> None:
    preferences = preferences_from_amc_state({
        "radio": {
            "usePodcastDownloadsFolderForRecordings": True,
            "recordingFormat": 4,
        },
        "podcasts": {"downloadsFolder": ""},
    })
    payload = preferences.payload_for(Station("id", "Stacja", "https://example.invalid"))
    assert payload["folderPreset"] == "podcasts"
    assert payload["format"] == "Wav"
    assert "folder" not in payload


def test_private_recording_preferences_override_profile_without_losing_station_folders() -> None:
    base = RadioRecordingPreferences(
        format="Mp3",
        bitrate_kbps=192,
        default_folder=r"D:\Profil",
        folder_preset="podcasts",
        station_folders={"one": r"D:\Stacja"},
        prefer_station_folder_in_new_schedules=True,
    )
    effective = preferences_with_overrides(
        base,
        recording_format="Flac",
        bitrate_kbps=255,
        default_folder=r"D:\AMC Python",
        override_default_folder=True,
        prefer_station_folder=False,
    )
    assert effective.format == "Flac"
    assert effective.bitrate_kbps == 256
    assert effective.default_folder == r"D:\AMC Python"
    assert effective.folder_preset == "radio"
    assert effective.radio_default_folder == r"D:\AMC Python"
    assert effective.station_folders == {"one": r"D:\Stacja"}
    assert effective.prefer_station_folder_in_new_schedules is False


def test_empty_private_recording_folder_means_hosts_system_default() -> None:
    effective = preferences_with_overrides(
        RadioRecordingPreferences(default_folder=r"D:\Profil"),
        default_folder="",
        override_default_folder=True,
    )
    assert effective.default_folder is None


def test_shared_podcast_folder_keeps_the_separate_radio_folder_for_return() -> None:
    base = RadioRecordingPreferences(
        default_folder=r"D:\Nagrania radia",
        folder_preset="radio",
        radio_default_folder=r"D:\Nagrania radia",
    )
    shared = preferences_with_overrides(
        base,
        use_podcast_downloads_folder=True,
        podcast_downloads_folder=r"D:\Podcasty",
        override_podcast_downloads_folder=True,
    )
    assert shared.folder_preset == "podcasts"
    assert shared.default_folder == r"D:\Podcasty"
    assert shared.radio_default_folder == r"D:\Nagrania radia"
    returned = preferences_with_overrides(
        shared,
        use_podcast_downloads_folder=False,
    )
    assert returned.folder_preset == "radio"
    assert returned.default_folder == r"D:\Nagrania radia"


def test_timeshift_choices_explain_duration_and_storage_in_polish() -> None:
    assert radio_timeshift_label(10) == "10 minut, w pamięci"
    assert radio_timeshift_label(60) == "1 godzina, na dysku"
    assert radio_timeshift_label(120) == "2 godziny, na dysku"
    assert radio_timeshift_label(720) == "12 godzin, na dysku"


def test_radio_source_keeps_recording_preferences_from_the_same_profile_read() -> None:
    with tempfile.TemporaryDirectory() as directory:
        base = Path(directory)
        profile = base / "profile"
        profile.mkdir()
        (profile / "state.json").write_text(json.dumps({
            "radio": {
                "recordingFormat": "Flac",
                "recordingBitrateKbps": 192,
                "stations": [{
                    "id": "live",
                    "name": "YouTube na żywo",
                    "streamUrl": "https://www.youtube.com/watch?v=abc",
                    "isInLibrary": True,
                }],
            }
        }), encoding="utf-8")
        source = RadioSource(read_only_mirror(
            local_dir=base / "local",
            profile_dir=profile,
            lite_settings_dir=base / "lite",
        ))
        snapshot = source.load()
        assert snapshot.recording.format == "Flac"
        assert snapshot.stations[0].name == "YouTube na żywo"


def test_recording_shortcuts_have_the_scope_of_full_amc() -> None:
    # Ctrl+R i Shift+Spacja: lista i odtwarzacz Radia.
    for player in (False, True):
        assert resolve(Chord("R", ctrl=True), player_view=player, radio_session=True) is Action.RECORD_TOGGLE
        assert resolve(Chord("Space", shift=True), player_view=player, radio_session=True) is Action.RECORD_PAUSE
        for radio_session in (False, True):
            assert resolve(Chord("R", alt=True), player_view=player, radio_session=radio_session) is Action.VIEW_ACTIVE_RECORDINGS
            assert resolve(Chord("R", alt=True, shift=True), player_view=player, radio_session=radio_session) is Action.VIEW_RECORDED_RADIO_FILES
    # Gole R/T tylko odtwarzacz Radia; na liscie zostaja natywnej kontrolce.
    assert resolve(Chord("R"), player_view=True, radio_session=True) is Action.RECORD_TOGGLE
    assert resolve(Chord("T"), player_view=True, radio_session=True) is Action.RECORD_SPLIT
    assert resolve(Chord("R"), player_view=False, radio_session=True) is None
    assert resolve(Chord("T"), player_view=False, radio_session=True) is None
    # W plikach R steruje losowaniem, ale nigdy nie uruchamia nagrania.
    assert (
        resolve(Chord("R"), player_view=True, radio_session=False)
        is Action.TOGGLE_SHUFFLE
    )
    assert resolve(Chord("T"), player_view=True, radio_session=False) is None


def test_stop_all_recordings_is_global_in_surfaces_and_execution() -> None:
    from amc_wx_lite import menu_model

    assert Action.RECORD_STOP_ALL in SESSION_INDEPENDENT_ACTIONS
    for supported in (
        TIDAL_SUPPORTED_ACTIONS,
        SPOTIFY_SUPPORTED_ACTIONS,
        WIIM_SUPPORTED_ACTIONS,
        SONOS_SUPPORTED_ACTIONS,
        FRONTIER_SMART_SUPPORTED_ACTIONS,
    ):
        assert Action.RECORD_STOP_ALL in supported

    for session in (
        SessionId.RADIO,
        SessionId.TIDAL,
        SessionId.SPOTIFY,
        SessionId.WIIM,
        SessionId.SONOS,
        SessionId.FRONTIER_SMART,
    ):
        navigator = Navigator()
        navigator.active = session
        calls: list[str] = []
        messages: list[str] = []
        frame = SimpleNamespace(
            navigator=navigator,
            announcer=SimpleNamespace(say=messages.append),
            _stop_all_radio_recordings=lambda: calls.append("stop"),
            _global_transient_previews=True,
            messages=SimpleNamespace(custom_seek_seconds=60),
        )
        LiteFrame._dispatch(frame, Action.RECORD_STOP_ALL)
        assert calls == ["stop"], session
        assert messages == [], session

        menu_item = next(
            entry
            for menu in menu_model.menus_for_session(session)
            for entry in menu.items
            if entry.action is Action.RECORD_STOP_ALL
        )
        assert menu_item.shortcut == "Ctrl+Alt+Shift+R"
        assert menu_item.needs_radio_session is False


def test_recording_bookmark_shortcuts_do_not_steal_letter_navigation() -> None:
    assert resolve(
        Chord("B"), player_view=True, radio_session=True
    ) is Action.ADD_BOOKMARK
    assert resolve(
        Chord("B", ctrl=True, shift=True), player_view=True, radio_session=True
    ) is Action.ADD_NAMED_BOOKMARK
    assert resolve(
        Chord("B", ctrl=True, shift=True), player_view=True, radio_session=True
    ) is Action.ADD_NAMED_BOOKMARK

    for chord, expected in (
        (Chord("B"), Action.ADD_BOOKMARK),
        (Chord("B", ctrl=True, shift=True), Action.ADD_NAMED_BOOKMARK),
        (Chord("B", ctrl=True, shift=True), Action.ADD_NAMED_BOOKMARK),
    ):
        assert resolve(
            chord,
            player_view=False,
            radio_session=True,
            radio_recording_context=True,
        ) is expected
    assert resolve(
        Chord("B"),
        player_view=False,
        radio_session=True,
        radio_recording_context=False,
    ) is None


def test_ctrl_r_nie_jest_polykany_przez_kontekstowy_akcelerator_menu() -> None:
    """Ctrl+R obsługuje hook okna, nie stan pozycji menu wxWidgets."""
    from amc_wx_lite import menu_model

    item = next(
        entry
        for menu in menu_model.build_menus()
        for entry in menu.items
        if entry.action is Action.RECORD_TOGGLE
    )
    assert item.shortcut == "Ctrl+R"
    assert item.needs_radio_session
    assert item.accelerator is False


def test_host_client_methods_send_only_documented_recording_operations() -> None:
    client = LiteHostClient("unused")
    calls: list[tuple[str, dict | None, float]] = []

    def call(op, args=None, *, timeout=20.0):
        calls.append((op, args, timeout))
        return {"ok": True}

    client.call = call  # type: ignore[method-assign]
    payload = {"stationId": "id", "stationName": "Nazwa", "url": "https://x"}
    client.toggle_radio_recording(payload)
    client.toggle_radio_recording_pause("id", "https://x")
    client.split_radio_recording("id", "https://x")
    client.add_radio_recording_bookmark("id", "https://x", "Gość audycji")
    client.stop_all_radio_recordings()
    client.radio_recording_status()
    client.radio_recording_history()
    assert [entry[0] for entry in calls] == [
        "radio.recordingToggle",
        "radio.recordingPauseToggle",
        "radio.recordingSplit",
        "radio.recordingBookmark",
        "radio.recordingStopAll",
        "radio.recordingStatus",
        "radio.recordingHistory",
    ]
    assert calls[3][1] == {
        "stationId": "id",
        "url": "https://x",
        "name": "Gość audycji",
    }


def test_gui_adds_quick_radio_recording_bookmark_with_user_facing_message() -> None:
    class Runner:
        def submit(self, key, work, done, failed):
            assert key == "radio-recording-bookmark"
            try:
                done(work())
            except Exception as error:
                failed(error)

    class Client:
        def __init__(self):
            self.call = None

        def add_radio_recording_bookmark(self, station_id, url, name):
            self.call = (station_id, url, name)
            return {
                "state": "added",
                "positionSeconds": 65,
                "affectedCount": 1,
                "recordingCount": 1,
            }

    messages: list[str] = []
    client = Client()
    frame = SimpleNamespace(
        client=client,
        runner=Runner(),
        _recording_station=lambda: Station(
            "radio-test", "Radio Test", "https://example.invalid/live"
        ),
        announcer=SimpleNamespace(say=messages.append),
    )
    LiteFrame._add_radio_recording_bookmark(frame, named=False)
    assert client.call == (
        "radio-test", "https://example.invalid/live", None
    )
    assert messages == ["Dodano zakładkę nagrania: 1:05"]


def test_gui_toggle_uses_station_label_and_profile_preferences() -> None:
    class Runner:
        def submit(self, key, work, done, failed):
            assert key == "radio-recording-command"
            try:
                done(work())
            except Exception as error:
                failed(error)

    class Client:
        def __init__(self):
            self.payload = None

        def toggle_radio_recording(self, payload):
            self.payload = payload
            return {"action": "starting", "recordingId": "techniczne-id"}

    messages: list[str] = []
    station = Station("stacja-1", "Radio Test", "https://example.invalid/live")
    client = Client()
    preferences = RadioRecordingPreferences(format="Mp3", bitrate_kbps=160)
    frame = SimpleNamespace(
        client=client,
        runner=Runner(),
        radio=SimpleNamespace(load=lambda previous: SimpleNamespace(recording=preferences)),
        _radio_snapshot=object(),
        _recording_station=lambda: station,
        _refresh_recording_status=lambda: None,
        announcer=SimpleNamespace(say=messages.append),
    )
    LiteFrame._toggle_radio_recording(frame)
    assert client.payload["stationName"] == "Radio Test"
    assert client.payload["bitrateKbps"] == 160
    # Odpowiedz hosta nie jest jeszcze potwierdzeniem istnienia pliku.
    # Jedyny komunikat startu wypowiada recordingStarted po otwarciu pliku.
    assert messages == []


def test_gui_toggle_announces_stopping_without_technical_values() -> None:
    class Runner:
        def submit(self, key, work, done, failed):
            assert key == "radio-recording-command"
            try:
                done(work())
            except Exception as error:
                failed(error)

    class Client:
        def toggle_radio_recording(self, _payload):
            return {
                "action": "stopping",
                "recordingId": "techniczne-id",
                "stationId": "stacja-1",
            }

    messages: list[str] = []
    station = Station("stacja-1", "Radio Test", "https://example.invalid/live")
    frame = SimpleNamespace(
        client=Client(),
        runner=Runner(),
        radio=SimpleNamespace(load=lambda previous: SimpleNamespace(
            recording=RadioRecordingPreferences()
        )),
        _radio_snapshot=object(),
        _recording_station=lambda: station,
        _refresh_recording_status=lambda: None,
        announcer=SimpleNamespace(say=messages.append),
    )
    LiteFrame._toggle_radio_recording(frame)
    assert messages == ["Zatrzymuję nagrywanie: Radio Test"]
    assert "techniczne-id" not in messages[0]


@pytest.mark.parametrize(
    ("response", "expected"),
    [
        (
            {"action": "stopping", "scheduledCount": 1},
            "Zatrzymuję zaplanowane nagrywanie: Radio Test. "
            "Bieżący termin nie wznowi się automatycznie",
        ),
        (
            {"action": "stopping", "scheduledCount": 1, "alreadyStopping": True},
            "Nagranie stacji Radio Test jest już zatrzymywane. "
            "Po zakończeniu ponów Ctrl+R, aby rozpocząć nowe",
        ),
    ],
)
def test_gui_toggle_explains_scheduled_stop_and_repeat(response, expected) -> None:
    station = Station("stacja-1", "Radio Test", "https://example.invalid/live")
    messages: list[str] = []
    frame = SimpleNamespace(
        client=SimpleNamespace(toggle_radio_recording=lambda _payload: response),
        runner=SimpleNamespace(submit=lambda _key, work, done, _failed: done(work())),
        radio=SimpleNamespace(load=lambda previous: SimpleNamespace(
            recording=RadioRecordingPreferences()
        )),
        _radio_snapshot=object(),
        _refresh_recording_status=lambda: None,
        announcer=SimpleNamespace(say=messages.append),
    )
    LiteFrame._toggle_recording_for_station(frame, station)
    assert messages == [expected]


def test_manual_started_event_confirms_file_start_without_path() -> None:
    messages: list[str] = []
    refreshes: list[str] = []
    frame = SimpleNamespace(
        _window_alive=lambda: True,
        announcer=SimpleNamespace(say=messages.append),
        _refresh_recording_status=lambda: refreshes.append("status"),
        navigator=SimpleNamespace(
            sessions={
                SessionId.RADIO: SimpleNamespace(library_view=LibraryView.FAVORITES),
            }
        ),
    )
    LiteFrame._handle_engine_event(frame, "radio.recordingStarted", {
        "stationName": "Radio Test",
        "path": r"D:\Nagrania\radio-test.mp3",
        "scheduleName": "",
    })
    assert messages == ["Nagrywanie rozpoczęte: Radio Test"]
    assert refreshes == ["status"]


def test_scheduled_due_event_distinguishes_connection_from_file_start() -> None:
    messages: list[str] = []
    refreshes: list[str] = []
    frame = SimpleNamespace(
        _window_alive=lambda: True,
        announcer=SimpleNamespace(say=messages.append),
        _refresh_recording_status=lambda: refreshes.append("status"),
        navigator=SimpleNamespace(
            sessions={
                SessionId.RADIO: SimpleNamespace(library_view=LibraryView.FAVORITES),
            }
        ),
    )
    LiteFrame._handle_engine_event(frame, "radio.recordingScheduled", {
        "stationName": "Radio Test",
        "scheduleName": "Poranna audycja",
        "recordingId": "techniczne-id",
    })
    LiteFrame._handle_engine_event(frame, "radio.recordingStarted", {
        "stationName": "Radio Test",
        "path": r"D:\Nagrania\radio-test.mp3",
        "scheduleName": "Poranna audycja",
    })
    assert messages == [
        "Sprawdzam połączenie dla zaplanowanego nagrania: Radio Test",
        "Rozpoczęto zaplanowane nagrywanie: Radio Test",
    ]
    assert refreshes == ["status", "status"]
    assert "techniczne-id" not in messages[0]


def test_scheduled_terminal_event_refreshes_persisted_schedule_state() -> None:
    messages: list[str] = []
    refreshes: list[str] = []
    frame = SimpleNamespace(
        _window_alive=lambda: True,
        announcer=SimpleNamespace(say=messages.append),
        _refresh_recording_status=lambda: refreshes.append("recording-status"),
        _refresh_persisted_radio_schedules=lambda: refreshes.append(
            "schedule-status"
        ),
        _remember_recording_result=lambda _payload: True,
        navigator=SimpleNamespace(
            sessions={
                SessionId.RADIO: SimpleNamespace(library_view=LibraryView.FAVORITES),
                SessionId.FILES: SimpleNamespace(library_view=LibraryView.ALL_FILES),
            }
        ),
    )

    LiteFrame._handle_engine_event(frame, "radio.recordingStopped", {
        "stationName": "Radio Test",
        "scheduleName": "Poranna audycja",
        "path": r"D:\Nagrania\radio-test.mp3",
        "savedFileCount": 1,
    })

    assert refreshes == ["schedule-status", "recording-status"]
    assert messages == [
        "Zatrzymano zaplanowane nagrywanie Radio Test: radio-test.mp3"
    ]


def test_station_rows_expose_playback_and_recording_without_technical_values() -> None:
    from amc_wx_lite.list_model import Row

    rows = [
        Row("radio-1", "Radio Pierwsze", "station", detail="stereo"),
        Row("radio-2", "Radio Drugie", "station"),
    ]
    decorated = station_activity_rows(
        rows,
        transport_status={
            "engine": "radio",
            "loadedId": "radio-1",
            "paused": False,
        },
        recording_status={
            "recordings": [
                {"stationId": "radio-1", "state": "recording", "recordingId": "sekret"},
                {"stationId": "radio-2", "state": "paused", "recordingId": "sekret-2"},
            ]
        },
    )
    assert decorated[0].detail == "stereo"
    assert decorated[0].state_detail == "odtwarzane, nagrywane"
    assert decorated[1].state_detail == "nagrywanie wstrzymane"
    assert "sekret" not in " ".join(row.state_detail for row in decorated)


def test_station_activity_refresh_replaces_old_state_instead_of_repeating_it() -> None:
    from amc_wx_lite.list_model import Row

    first = station_activity_rows(
        [Row("radio", "Radio", "station")],
        transport_status={"engine": "radio", "loadedId": "radio", "paused": False},
        recording_status={"recordings": []},
    )
    second = station_activity_rows(
        first,
        transport_status={"engine": "radio", "loadedId": "radio", "paused": True},
        recording_status={"recordings": []},
    )
    assert second[0].state_detail == "odtwarzanie wstrzymane"


def test_radio_playlist_contents_receive_live_playback_and_recording_state() -> None:
    """Stan stacji musi być dostępny także wewnątrz playlisty radiowej."""
    from amc_wx_lite.list_model import Row

    navigator = Navigator()
    navigator.switch_session(SessionId.RADIO)
    navigator.apply_radio_view(
        LibraryView.PLAYLIST_CONTENTS,
        "Playlista — Poranek",
        [Row("radio", "Radio Poznań", "station")],
        playlist_id="poranek",
    )
    frame = LiteFrame.__new__(LiteFrame)
    frame.navigator = navigator
    frame.options = SimpleNamespace(
        radio_playback_state_position="before",
        radio_recording_state_position="after",
    )
    frame._transport_status_by_session = {
        SessionId.RADIO: {
            "engine": "radio",
            "loadedId": "radio",
            "paused": False,
        }
    }
    frame._last_status = {}
    frame._last_recording_status = {
        "recordings": [{"stationId": "radio", "state": "recording"}]
    }
    synchronized: list[bool] = []
    frame._sync_views = lambda: synchronized.append(True)

    LiteFrame._apply_radio_activity_status(frame)

    row = navigator.session.model.rows[0]
    assert row.title == "Radio Poznań"
    assert row.state_prefix == "odtwarzane"
    assert row.state_detail == "nagrywane"
    assert synchronized == [True]


def test_recording_duration_label_is_neutral_and_readable() -> None:
    assert format_duration(0) == "0:00"
    assert format_duration(65) == "1:05"
    assert format_duration(3661) == "1:01:01"


def test_active_recordings_are_one_accessible_row_per_station() -> None:
    rows = active_recording_rows({
        "recordings": [
            {
                "recordingId": "techniczne-id-1",
                "stationId": "trojka",
                "stationName": "Polskie Radio Trójka",
                "url": "https://example.invalid/live",
                "state": "paused",
                "path": r"D:\Nagrania\Polskie Radio Trójka 2026-10-19.mp3",
                "durationSeconds": 65,
                "completedFileCount": 2,
            },
            {
                "recordingId": "techniczne-id-2",
                "stationId": "trojka",
                "stationName": "Polskie Radio Trójka",
                "state": "recording",
            },
        ]
    })
    assert len(rows) == 1
    assert rows[0].title == "Polskie Radio Trójka 2026-10-19"
    assert rows[0].url == "https://example.invalid/live"
    assert rows[0].detail == ""
    assert "techniczne-id" not in f"{rows[0].title} {rows[0].detail}"
    assert rows[0].service_id == "techniczne-id-1"


def test_enter_on_active_recording_opens_its_capture_not_live_station() -> None:
    nav = Navigator()
    nav.switch_session(SessionId.RADIO)
    rows = active_recording_rows({"recordings": [{
        "recordingId": "internal-456",
        "stationId": "radio-1",
        "stationName": "Radio Test",
        "url": "https://example.invalid/live",
        "path": r"D:\Nagrania\audycja.mp3",
        "state": "recording",
    }]})
    nav.apply_radio_view(LibraryView.ACTIVE_RADIO_RECORDINGS, "Nagrywane", rows)
    intent = nav.activate_selected()[0]
    assert isinstance(intent, OpenRecordingMonitor)
    assert intent.recording_id == "internal-456"
    assert nav.session.view is View.LIST
    assert nav.session.now_playing_id is None


def test_active_recording_rename_uses_f2_only_in_recording_view() -> None:
    from amc_wx_lite import menu_model
    from amc_wx_lite.shortcuts import resolve

    active = resolve(
        Chord("F2"), player_view=False, radio_session=True,
        radio_recording_context=True,
    )
    ordinary = resolve(
        Chord("F2"), player_view=False, radio_session=True,
        radio_recording_context=False,
    )
    assert active is Action.RENAME_ACTIVE_RECORDING
    assert ordinary is Action.STATION_EDIT
    menu_item = next(
        item for menu in menu_model.build_menus() for item in menu.items
        if item.action is Action.RENAME_ACTIVE_RECORDING
    )
    assert menu_item.shortcut == "F2"
    assert menu_item.needs_active_radio_recording_view
    assert "trwającego nagrania" in menu_item.label


def test_active_recording_enter_is_exposed_as_monitor_command() -> None:
    from amc_wx_lite import menu_model
    from amc_wx_lite.command_palette import entries_for_session
    from amc_wx_lite.shortcuts import describe, resolve

    active = resolve(
        Chord("Return"), player_view=False, radio_session=True,
        radio_recording_context=True,
    )
    ordinary = resolve(
        Chord("Return"), player_view=False, radio_session=True,
        radio_recording_context=False,
    )
    assert active is Action.OPEN_RECORDING_MONITOR
    assert ordinary is Action.ACTIVATE
    alternate = resolve(
        Chord("Return", ctrl=True), player_view=False, radio_session=True,
        radio_recording_context=True,
    )
    ordinary_ctrl = resolve(
        Chord("Return", ctrl=True), player_view=False, radio_session=True,
        radio_recording_context=False,
    )
    assert alternate is Action.OPEN_RECORDING_MONITOR_ALTERNATE
    assert ordinary_ctrl is not Action.OPEN_RECORDING_MONITOR_ALTERNATE
    menu_item = next(
        item for menu in menu_model.build_menus() for item in menu.items
        if item.action is Action.OPEN_RECORDING_MONITOR
    )
    assert menu_item.shortcut == "Return"
    assert menu_item.needs_active_radio_recording_view
    assert "nagrywany materiał" in menu_item.label
    assert any(
        entry.action is Action.OPEN_RECORDING_MONITOR
        and entry.name == menu_item.label.replace("&", "")
        for entry in entries_for_session(SessionId.RADIO)
    )
    assert any(
        shortcut == "Enter (Nagrywane)"
        and "nagrywany materiał" in description
        for shortcut, description in describe("Radio", {Action.OPEN_RECORDING_MONITOR})
    )
    alternate_item = next(
        item for menu in menu_model.build_menus() for item in menu.items
        if item.action is Action.OPEN_RECORDING_MONITOR_ALTERNATE
    )
    assert alternate_item.shortcut == "Ctrl+Return"
    assert alternate_item.needs_active_radio_recording_view
    assert any(
        entry.action is Action.OPEN_RECORDING_MONITOR_ALTERNATE
        for entry in entries_for_session(SessionId.RADIO)
    )
    assert any(
        shortcut == "Ctrl+Enter (Nagrywane)"
        and "drugim trybie" in description
        for shortcut, description in describe(
            "Radio", {Action.OPEN_RECORDING_MONITOR_ALTERNATE}
        )
    )


def test_recording_monitor_and_rename_client_routes_keep_ids_out_of_labels() -> None:
    client = LiteHostClient("unused")
    calls = []

    def call(op, args=None, *, timeout=20.0):
        calls.append((op, args, timeout))
        return {"ok": True}

    client.call = call  # type: ignore[method-assign]
    client.radio_recording_monitor("internal-456", "start", volume=42)
    client.radio_recording_monitor("internal-456", "seek", seconds=93)
    client.radio_recording_monitor(
        "internal-456", "start", start_position="beginning",
        monitor_token="second-dialog",
    )
    client.radio_recording_monitor(
        "internal-456", "stop", monitor_token="first-dialog",
    )
    client.stop_radio_recording("internal-456")
    client.rename_active_radio_recording("internal-456", "Nowa audycja")
    assert [item[0] for item in calls] == [
        "radio.recordingMonitor", "radio.recordingMonitor",
        "radio.recordingMonitor", "radio.recordingMonitor", "radio.recordingStopOne",
        "radio.recordingRename",
    ]
    assert calls[0][1] == {
        "recordingId": "internal-456", "action": "start", "volume": 42,
        "seconds": 0, "rate": 1.0, "startPosition": "live",
    }
    assert calls[1][1]["seconds"] == 93
    assert calls[2][1]["startPosition"] == "beginning"
    assert calls[2][1]["monitorToken"] == "second-dialog"
    assert calls[3][1]["monitorToken"] == "first-dialog"
    assert calls[4][1] == {"recordingId": "internal-456"}
    assert calls[5][1] == {"recordingId": "internal-456", "name": "Nowa audycja"}


def test_radio_navigator_accepts_active_recordings_and_back_returns_to_stations() -> None:
    nav = Navigator()
    nav.switch_session(SessionId.RADIO)
    rows = active_recording_rows({
        "recordings": [{
            "stationId": "stacja",
            "stationName": "Radio Test",
            "url": "https://example.invalid/live",
            "state": "recording",
            "durationSeconds": 5,
        }]
    })
    nav.apply_radio_view(LibraryView.ACTIVE_RADIO_RECORDINGS, "Nagrywane", rows)
    assert nav.session.library_view is LibraryView.ACTIVE_RADIO_RECORDINGS
    intent = nav.go_to_parent()[0]
    assert intent.view is None
    assert intent.target_session_id is SessionId.RADIO


def test_recording_history_keeps_success_failure_and_accessible_labels() -> None:
    now = datetime(2026, 10, 8, 12, 0, tzinfo=timezone.utc)
    ticks = int((now - datetime(1, 1, 1, tzinfo=timezone.utc)).total_seconds() * 10_000_000)
    entries = recording_history_from_amc_state({
        "radio": {
            "recordingHistory": [
                {
                    "id": "techniczne-udane",
                    "stationId": "radio-test",
                    "stationName": "Radio Test",
                    "path": r"D:\Nagrania\audycja.mp3",
                    "outcome": "Completed",
                    "finishedUtcTicks": ticks,
                    "savedFileCount": 1,
                },
                {
                    "id": "techniczne-nieudane",
                    "stationName": "Radio Awaria",
                    "outcome": 3,
                    "reason": "Brak połączenia.",
                    "finishedUtcTicks": ticks - 10_000_000,
                },
            ]
        }
    })
    rows = recording_history_rows(entries, now=now, path_probe=lambda path: "available")
    assert rows[0].title == "audycja"
    assert not rows[0].title.startswith("Nagrane")
    assert rows[0].path == r"D:\Nagrania\audycja.mp3"
    assert "techniczne-udane" not in rows[0].title
    assert rows[1].title == "Nieudane, Radio Awaria, Brak połączenia"
    assert rows[1].path is None
    assert rows[1].activation_message == (
        "Nagranie Radio Awaria nie powstało. Brak połączenia"
    )


def test_missing_recording_is_visible_but_enter_refuses_honestly() -> None:
    entries = recording_history_from_amc_state({
        "radio": {"recordingHistory": [{
            "id": "brak",
            "stationName": "Radio Test",
            "path": r"D:\Nagrania\brak.mp3",
            "outcome": "Stopped",
            "finishedUtcTicks": 1,
        }]}
    })
    row = recording_history_rows(entries, path_probe=lambda path: "missing")[0]
    assert row.title == "Brak pliku nagrania, brak"
    assert row.prefix_title == "brak"
    assert row.path is None
    nav = Navigator()
    nav.apply_library_view(LibraryView.RECORDED_RADIO_FILES, "Historia nagrywania", [row])
    message = nav.activate_selected()[0]
    assert "nie istnieje już na dysku" in message.text


def test_recent_missing_recording_remains_visible_after_restart() -> None:
    now = datetime.now(timezone.utc)
    ticks = int((now - datetime(1, 1, 1, tzinfo=timezone.utc)).total_seconds() * 10_000_000)
    entry = RadioRecordingHistoryEntry(
        "moved", "radio", "Radio Test", r"D:\Nagrania\przeniesione.mp3",
        "completed", "", "", ticks - 10_000_000, ticks, 1,
    )
    visible = recent_recording_history([], [entry], path_probe=lambda _: "missing")
    assert visible == (entry,)
    row = recording_history_rows(visible, path_probe=lambda _: "missing")[0]
    assert row.title == "Brak pliku nagrania, przeniesione"
    assert row.path is None
    assert "nie istnieje już na dysku" in row.activation_message


def test_recoverable_publication_failure_has_accurate_label() -> None:
    entry = RadioRecordingHistoryEntry(
        "recoverable", "radio", "Radio Test", r"D:\Nagrania\czesc.mp3",
        "interrupted", "Nie można zapisać gotowego pliku w wybranym folderze. "
        "Bezpieczna kopia pozostała w: C:\\kopie\\part.mp3.amc-partial",
        "", 0, 1, 1,
    )
    row = recording_history_rows([entry], path_probe=lambda _: "available")[0]
    assert row.title == "Kopia nagrania do odzyskania, czesc"

    failed_first_part = RadioRecordingHistoryEntry(
        "recoverable-first", "radio", "Radio Test", "", "failed",
        entry.reason, "", 0, 2, 0,
    )
    failed_row = recording_history_rows(
        [failed_first_part], path_probe=lambda _: "available"
    )[0]
    assert failed_row.title == "Kopia nagrania do odzyskania, Radio Test"
    assert "nie powstało" not in failed_row.activation_message


def test_recorded_files_merge_without_duplicates_and_include_outside_library() -> None:
    completed = RadioRecordingHistoryEntry(
        "historia", "radio", "Stara nazwa", r"D:\Nagrania\audycja.mp3",
        "completed", "", "", 0, 200, 1,
    )
    stopped = RadioRecordingHistoryEntry(
        "przerwane", "radio", "Radio Przerwane", r"D:\Nagrania\czesc.mp3",
        "stopped", "", "", 0, 300, 1,
    )
    files = [
        LibraryItem(
            "plik-1", "Audycja z Biblioteki", r"D:\Nagrania\audycja.mp3",
            650_000_000, True, True, True, True, 200,
        ),
        LibraryItem(
            "plik-2", "Nagranie poza Biblioteką", r"D:\Nagrania\nowe.mp3",
            0, False, True, False, True, 400,
        ),
        LibraryItem(
            "plik-3", "Część przerwana", r"D:\Nagrania\czesc.mp3",
            0, False, True, True, True, 300,
        ),
    ]
    rows = recording_history_rows(
        [completed, stopped],
        recorded_files=files,
        path_probe=lambda path: "available",
    )
    assert len(rows) == 3
    assert sum("audycja.mp3" in (row.path or "").casefold() for row in rows) == 1
    outside = next(row for row in rows if row.path and row.path.endswith("nowe.mp3"))
    assert outside.detail == ""
    interrupted = next(row for row in rows if row.title.startswith("Zatrzymane"))
    assert interrupted.path == r"D:\Nagrania\czesc.mp3"
    assert all("plik-" not in row.title for row in rows)


def test_recorded_view_drops_stale_database_rows_whose_files_are_gone() -> None:
    files = [
        LibraryItem("jest", "Jest", r"D:\Nagrania\jest.mp3", 0, False, True, True, True, 2),
        LibraryItem("brak", "Brak", r"D:\Nagrania\brak.mp3", 0, False, True, True, True, 1),
    ]
    states = {
        r"D:\Nagrania\jest.mp3": "available",
        r"D:\Nagrania\brak.mp3": "missing",
    }

    result = available_recorded_files(files, path_probe=states.__getitem__)

    assert [item.id for item in result] == ["jest"]


def test_recording_history_uses_cached_radio_snapshot_instead_of_reloading_profile() -> None:
    snapshot = object()
    captured: list[object] = []

    class Runner:
        def submit(self, key, work, done, failed):
            assert key == "radio-recording-history"
            captured.append(work())

    def unexpected_load(**_kwargs):
        raise AssertionError("Historia nagrań nie potrzebuje ponownego odczytu profilu")

    frame = SimpleNamespace(
        _radio_snapshot=snapshot,
        client=None,
        radio=SimpleNamespace(load=unexpected_load),
        state=SimpleNamespace(recording_history=[]),
        runner=Runner(),
    )
    LiteFrame._show_radio_recording_history(frame, announce=False)
    assert captured == [(snapshot, [], "")]


def test_visible_recording_history_does_not_merge_stale_archives_forever() -> None:
    source = (
        Path(__file__).parents[1] / "amc_wx_lite" / "gui.py"
    ).read_text(encoding="utf-8")
    method = source[source.index("def _show_radio_recording_history") :]
    method = method[:method.index("def _show_radio_schedules")]
    assert "recent_recording_history(" in method
    assert "current_entries, stored_entries, path_probe=path_probe" in method
    assert "recorded_radio_items" not in method
    assert "snapshot.recording_history" not in method


def test_recent_recording_history_survives_restart_without_dead_folder_rows() -> None:
    def entry(identifier: str, path: str, outcome: str, ticks: int):
        return RadioRecordingHistoryEntry(
            identifier, "radio", identifier, path, outcome, "", "", 0, ticks, 1
        )

    current = [entry("bieżące", r"D:\Nagrania\bieżące.mp3", "completed", 50)]
    stored = [
        entry("bieżące", r"D:\Nagrania\bieżące.mp3", "completed", 50),
        entry("dzisiejsze", r"D:\Nagrania\dzisiejsze.mp3", "completed", 40),
        entry("usunięte", r"D:\Nagrania\usunięte.mp3", "completed", 30),
        entry("nieudane", "", "failed", 20),
    ]
    states = {
        r"D:\Nagrania\bieżące.mp3": "available",
        r"D:\Nagrania\dzisiejsze.mp3": "available",
        r"D:\Nagrania\usunięte.mp3": "missing",
    }

    merged = recent_recording_history(
        current, stored, path_probe=lambda path: states[path]
    )

    assert [item.id for item in merged] == ["bieżące", "dzisiejsze", "nieudane"]


def test_recent_recording_history_checks_only_files_needed_for_visible_rows() -> None:
    entries = [
        RadioRecordingHistoryEntry(
            str(index), "radio", str(index), f"D:/Nagrania/{index}.mp3",
            "completed", "", "", 0, index, 1,
        )
        for index in range(200)
    ]
    checked: list[str] = []

    def path_probe(path: str) -> str:
        checked.append(path)
        return "available"

    result = recent_recording_history([], entries, path_probe=path_probe)
    assert [entry.id for entry in result] == [str(index) for index in range(199, 99, -1)]
    assert len(checked) == 100


def test_database_reads_recordings_outside_library_and_old_schema() -> None:
    with tempfile.TemporaryDirectory() as directory:
        path = Path(directory) / "library.db"
        connection = sqlite3.connect(path)
        connection.executescript("""
            CREATE TABLE local_items (
                id TEXT, title TEXT, path TEXT, duration_ticks INTEGER,
                is_favorite INTEGER, is_available INTEGER, is_in_library INTEGER,
                is_radio_recording INTEGER
            );
            INSERT INTO local_items VALUES
                ('1', 'Poza Biblioteką', 'D:\\Nagrania\\poza.mp3', 0, 0, 1, 0, 1),
                ('2', 'Zwykły plik', 'D:\\Muzyka\\zwykly.mp3', 0, 0, 1, 1, 0);
        """)
        connection.commit()
        connection.close()
        with LibraryDatabase(path) as database:
            items = database.recorded_radio_items()
        assert [item.title for item in items] == ["Poza Biblioteką"]
        assert items[0].radio_recording_completed_utc_ticks == 0


def test_transient_recording_preview_restores_session_view_and_selection() -> None:
    from amc_wx_lite.list_model import Row
    from amc_wx_lite.navigation import View

    nav = Navigator()
    original = Row(item_id="plik", title="Audycja", kind="track", path=r"D:\audycja.mp3")
    nav.apply_library_view(LibraryView.ALL_FILES, "Wszystkie pliki", [original])
    nav.activate_selected()
    assert nav.session.view is View.PLAYER
    snapshot = nav.capture_transient_navigation()

    nav.active = SessionId.RADIO
    nav.apply_radio_view(LibraryView.ACTIVE_RADIO_RECORDINGS, "Nagrywane", [])
    events = nav.restore_transient_navigation(snapshot)

    assert nav.active is SessionId.FILES
    assert nav.session.view is View.PLAYER
    assert nav.session.library_view is LibraryView.ALL_FILES
    assert nav.session.model.selected_id == "plik"
    assert events == [], "natywna kontrolka wypowie odzyskany element bez komunikatu Powrót"


def test_empty_active_recordings_have_an_exact_user_facing_count() -> None:
    nav = Navigator()

    events = nav.apply_radio_view(
        LibraryView.ACTIVE_RADIO_RECORDINGS,
        "Nagrywane",
        [],
    )

    assert len(events) == 1
    assert events[0].text == "zero elementów"


def test_recording_history_announces_short_heading_and_selected_position() -> None:
    nav = Navigator()
    row = Row(
        item_id="radio-recording-history:1",
        title="audycja",
        kind="track",
        path=r"D:\Nagrania\audycja.mp3",
    )

    events = nav.apply_library_view(
        LibraryView.RECORDED_RADIO_FILES,
        "Nagrane",
        [row],
        announce_count=False,
        announce_position=True,
    )

    assert events[0].text == "Nagrane, 1 z 1"
    assert "element" not in events[0].text


def test_recording_history_gui_uses_complete_single_item_announcement() -> None:
    """Alt+Shift+R korzysta z tej samej poprawki co Alt+R."""
    source = (
        Path(__file__).parents[1] / "amc_wx_lite" / "gui.py"
    ).read_text(encoding="utf-8")
    method = source[source.index("def _show_radio_recording_history") :]
    method = method[:method.index("def _show_radio_schedules")]
    assert "self._announce_transient_preview(events)" in method


def test_active_recordings_announce_view_position_once_not_in_each_row() -> None:
    nav = Navigator()
    nav.switch_session(SessionId.RADIO)
    rows = [
        Row(item_id="a1", title="pierwszy.mp3", kind="station"),
        Row(item_id="a2", title="drugi.mp3", kind="station"),
    ]

    nav.apply_radio_view(
        LibraryView.ACTIVE_RADIO_RECORDINGS,
        "Nagrywane",
        rows,
    )
    nav.session.model.select_id("a2")
    events = nav.apply_radio_view(
        LibraryView.ACTIVE_RADIO_RECORDINGS,
        "Nagrywane",
        rows,
        announce_position=True,
    )

    assert events[0].text == "Nagrywane, 2 z 2"
    assert [row.title for row in nav.session.model.rows] == [
        "pierwszy.mp3",
        "drugi.mp3",
    ]


def test_active_and_completed_recording_views_remember_separate_selection() -> None:
    nav = Navigator()
    nav.switch_session(SessionId.RADIO)
    active = [
        Row(item_id="a1", title="Nagrywane, jeden", kind="station"),
        Row(item_id="a2", title="Nagrywane, dwa", kind="station"),
    ]
    nav.apply_radio_view(LibraryView.ACTIVE_RADIO_RECORDINGS, "Nagrywane", active)
    nav.session.model.select_id("a2")
    nav.apply_radio_view(None, "Radio", [Row(item_id="s1", title="Stacja", kind="station")])
    nav.apply_radio_view(LibraryView.ACTIVE_RADIO_RECORDINGS, "Nagrywane", active)
    assert nav.session.model.selected_id == "a2"

    nav.active = SessionId.FILES
    completed = [
        Row(item_id="h1", title="jeden", kind="track"),
        Row(item_id="h2", title="dwa", kind="track"),
    ]
    nav.apply_library_view(
        LibraryView.RECORDED_RADIO_FILES,
        "Historia nagrywania",
        completed,
        announce_count=False,
    )
    nav.session.model.select_id("h2")
    nav.apply_library_view(LibraryView.ALL_FILES, "Wszystkie pliki", [])
    nav.apply_library_view(
        LibraryView.RECORDED_RADIO_FILES,
        "Historia nagrywania",
        completed,
        announce_count=False,
    )
    assert nav.session.model.selected_id == "h2"


def test_escape_and_backspace_share_the_recording_preview_exit_action() -> None:
    for chord in (Chord("Escape"), Chord("Back")):
        expected = (
            Action.CLOSE_LIST_PREVIEW
            if chord.key == "Escape"
            else Action.PARENT_FOLDER
        )
        assert resolve(chord, player_view=False, radio_session=True) is expected
        assert resolve(chord, player_view=False, radio_session=False) is expected


def test_recording_monitor_keys_announce_time_jump_live_and_stop_selected_recording(monkeypatch) -> None:
    from types import SimpleNamespace

    spoken = []
    issued = []
    monkeypatch.setattr(LiteFrame, "_screen_reader_modifier_down", staticmethod(lambda: False))
    timeline = object()
    dialog = SimpleNamespace(
        timeline=timeline,
        volume_slider=object(),
        rate_choice=object(),
        pause_button=object(),
        _snapshot={"firstSeconds": 30, "positionSeconds": 100,
                   "endSeconds": 130},
        _COMMANDS=gui.RecordingMonitorDialog._COMMANDS,
        _clock=gui.RecordingMonitorDialog._clock,
        _announcer=SimpleNamespace(say=spoken.append),
        _close=lambda _event: None,
        _issue=lambda action: issued.append(action),
        stop_recording_requested=False,
    )

    class Key:
        def __init__(self, code, *, ctrl=False, shift=False):
            self.code = code
            self.ctrl = ctrl
            self.shift = shift

        def GetKeyCode(self):
            return self.code

        def GetRawKeyCode(self):
            return -1

        def ControlDown(self):
            return self.ctrl

        def ShiftDown(self):
            return self.shift

        def AltDown(self):
            return False

        def Skip(self):
            raise AssertionError("Shortcut unexpectedly passed to a control")

    original_focus = getattr(gui.wx.Window, "FindFocus", None)
    gui.wx.Window.FindFocus = staticmethod(lambda: timeline)
    try:
        gui.RecordingMonitorDialog._on_key(dialog, Key(gui.wx.WXK_RETURN))
        assert issued == []
        gui.RecordingMonitorDialog._on_key(dialog, Key(gui.wx.WXK_END))
        gui.RecordingMonitorDialog._on_key(dialog, Key(ord("R"), ctrl=True, shift=True))
        gui.RecordingMonitorDialog._on_key(dialog, Key(ord("R"), ctrl=True))
    finally:
        if original_focus is None:
            del gui.wx.Window.FindFocus
        else:
            gui.wx.Window.FindFocus = original_focus

    assert spoken == ["Odsłuch nagrania", "0:30"]
    assert issued == ["live"]
    assert dialog.stop_recording_requested


def test_recording_monitor_respects_radio_message_settings() -> None:
    from types import SimpleNamespace

    spoken = []
    shown = []
    dialog = SimpleNamespace(
        volume=42,
        status=SimpleNamespace(GetLabel=lambda: "Odsłuch. 2:50"),
        _announcer=SimpleNamespace(say=spoken.append, show=shown.append),
        _message_policy=gui.MessagePolicy(
            seek_messages=False, volume_messages=False,
            playback_messages=False,
        ),
    )
    for action in ("start", "pause", "resume", "volume", "seek",
                   "percent_seek", "live", "rate", "status"):
        gui.RecordingMonitorDialog._announce_action(
            dialog, action, {"playbackRate": 1.25},
        )
    assert spoken == []
    assert shown == [
        "Odsłuch nagrania", "Wstrzymano odsłuch", "Wznowiono odsłuch",
        "Głośność odsłuchu 42 procent", "Odsłuch. 2:50",
        "Odsłuch. 2:50", "Na żywo",
        gui.playback_rate_choice_label(1.25),
    ]

    dialog._message_policy = gui.MessagePolicy()
    gui.RecordingMonitorDialog._announce_action(dialog, "pause", {})
    gui.RecordingMonitorDialog._announce_action(dialog, "rate", {"playbackRate": 1.25})
    assert spoken == ["Wstrzymano odsłuch", gui.playback_rate_choice_label(1.25)]

    dialog._message_policy = gui.MessagePolicy(arrow_seek_messages=False)
    gui.RecordingMonitorDialog._announce_action(dialog, "seek", {})
    gui.RecordingMonitorDialog._announce_action(dialog, "percent_seek", {})
    assert spoken == [
        "Wstrzymano odsłuch", gui.playback_rate_choice_label(1.25),
        "Odsłuch. 2:50",
    ]

    dialog._message_policy = gui.MessagePolicy(enabled=False)
    gui.RecordingMonitorDialog._announce_action(dialog, "rate", {"playbackRate": 1.25})
    assert len(spoken) == 3


def test_recording_monitor_focuses_stable_control_after_start() -> None:
    from types import SimpleNamespace

    focused = []
    calls = []
    payload = {"paused": False, "positionSeconds": 20}
    dialog = SimpleNamespace(
        _closing=False, _busy=False, _pending=None,
        _requested_position=None, _stream="monitor-test",
        _monitor_token="test", recording_id="test", start_position="live",
        volume=50,
        client=SimpleNamespace(radio_recording_monitor=lambda _id, action, **_kwargs:
                               (calls.append(action), payload)[1]),
        runner=SimpleNamespace(submit=lambda _stream, work, done, _failed: done(work())),
        pause_button=SimpleNamespace(Enable=lambda: None,
                                     SetFocus=lambda: focused.append("pause")),
        timeline=SimpleNamespace(Enable=lambda: None,
                                 SetFocus=lambda: focused.append("timeline")),
        _timer=SimpleNamespace(Start=lambda _interval: None),
        _show_status=lambda _payload, **_kwargs: None,
        _announce_action=lambda _action, _payload: None,
    )
    gui.RecordingMonitorDialog._issue(dialog, "start")
    assert focused == ["pause"]
    gui.RecordingMonitorDialog._issue(dialog, "percent_seek", seconds=50)
    assert calls == ["start", "seek"]


def test_recording_monitor_timer_does_not_change_focused_slider(monkeypatch) -> None:
    from types import SimpleNamespace

    class Control:
        def __init__(self, *, label="", name="", value=0, minimum=0,
                     maximum=1, selection=0, enabled=True):
            self.label, self.name, self.value = label, name, value
            self.minimum, self.maximum = minimum, maximum
            self.selection, self.enabled = selection, enabled
            self.calls = []

        def GetLabel(self): return self.label
        def SetLabel(self, value):
            self.calls.append("label")
            self.label = value
        def GetName(self): return self.name
        def SetName(self, value):
            self.calls.append("name")
            self.name = value
        def GetValue(self): return self.value
        def SetValue(self, value):
            self.calls.append("value")
            self.value = value
        def GetMin(self): return self.minimum
        def GetMax(self): return self.maximum
        def SetRange(self, minimum, maximum):
            self.calls.append("range")
            self.minimum, self.maximum = minimum, maximum
        def GetSelection(self): return self.selection
        def SetSelection(self, value):
            self.calls.append("selection")
            self.selection = value
        def IsEnabled(self): return self.enabled
        def Enable(self, value):
            self.calls.append("enabled")
            self.enabled = value

    timeline = Control(value=20, minimum=0, maximum=100, name="Pozycja odsłuchu")
    status, time_label = Control(label="Poprzedni stan"), Control(label="Stary czas")
    volume = Control(value=50, name="Głośność odsłuchu 50 procent")
    rate = Control(selection=gui.PLAYBACK_RATES.index(1.0))
    pause = Control(label="Wstrzymaj odsłuch")
    dialog = SimpleNamespace(
        _clock=gui.RecordingMonitorDialog._clock, _snapshot={}, _syncing=False,
        volume=50, status=status, time_label=time_label, timeline=timeline,
        volume_slider=volume, rate_choice=rate, pause_button=pause,
    )
    monkeypatch.setattr(
        gui.wx.Window, "FindFocus", staticmethod(lambda: timeline), raising=False,
    )
    payload = {"firstSeconds": 0, "endSeconds": 120,
               "positionSeconds": 30, "volume": 50, "paused": False}

    gui.RecordingMonitorDialog._show_status(dialog, payload, passive=True)
    assert dialog._snapshot is payload
    assert status.GetLabel() == "Odsłuch. 0:30. Do końca bufora 1:30"
    assert timeline.calls == []
    assert volume.calls == rate.calls == pause.calls == []

    gui.RecordingMonitorDialog._show_status(dialog, payload, passive=False)
    assert timeline.calls == ["range", "value", "name"]
    assert status.calls == ["label", "name"]


@pytest.mark.parametrize(
    ("key_code", "raw_code", "ctrl", "shift", "expected_speech", "expected_rate"),
    [
        (5, 0x45, True, True, "1:10", None),
        (18, 0x52, True, True, "0:30", None),
        (20, 0x54, True, True, "1:40", None),
        (ord("<"), 0xBC, False, True, None, 0.75),
        (ord(">"), 0xBE, False, True, None, 1.25),
    ],
)
def test_recording_monitor_accepts_translated_windows_shortcuts(
    key_code, raw_code, ctrl, shift, expected_speech, expected_rate,
) -> None:
    """wx/MSW may expose a translated char while the physical VK remains."""
    spoken = []
    issued = []
    timeline = object()
    dialog = SimpleNamespace(
        timeline=timeline,
        volume_slider=object(),
        rate_choice=object(),
        pause_button=object(),
        _snapshot={"firstSeconds": 30, "positionSeconds": 100,
                   "endSeconds": 130, "playbackRate": 1.0},
        _COMMANDS=gui.RecordingMonitorDialog._COMMANDS,
        _clock=gui.RecordingMonitorDialog._clock,
        _announcer=SimpleNamespace(say=spoken.append),
        _issue=lambda action, **kwargs: issued.append((action, kwargs)),
    )

    class Key:
        def GetKeyCode(self):
            return key_code

        def GetRawKeyCode(self):
            return raw_code

        def ControlDown(self):
            return ctrl

        def ShiftDown(self):
            return shift

        def AltDown(self):
            return False

        def Skip(self):
            raise AssertionError("The recording shortcut must not pass through")

    original_focus = getattr(gui.wx.Window, "FindFocus", None)
    gui.wx.Window.FindFocus = staticmethod(lambda: timeline)
    try:
        gui.RecordingMonitorDialog._on_key(dialog, Key())
    finally:
        if original_focus is None:
            del gui.wx.Window.FindFocus
        else:
            gui.wx.Window.FindFocus = original_focus

    assert spoken == ([expected_speech] if expected_speech else [])
    assert issued == ([('rate', {'rate': expected_rate})] if expected_rate else [])


def test_recording_monitor_digits_seek_across_available_buffer_and_appear_in_commands(
    monkeypatch,
) -> None:
    # VK_0 also checks the real Windows modifier state. Keep this synthetic
    # event independent of whatever keys the user presses during the test.
    monkeypatch.setattr(gui, "_windows_virtual_key_down", lambda _key: False)
    issued = []
    dialog = SimpleNamespace(
        _snapshot={"firstSeconds": 30, "positionSeconds": 87, "endSeconds": 130},
        _COMMANDS=gui.RecordingMonitorDialog._COMMANDS,
        _issue=lambda action, **kwargs: issued.append((action, kwargs)),
    )
    key_type = sys.modules["test_gui_logic"].FakeKeyEvent
    expected = {"0": 30, "5": 80, "9": 120}
    discoverable = {chord for chord, kind, _ in
                    gui.RecordingMonitorDialog._discoverable_commands(dialog)
                    if kind == "percent"}
    assert discoverable == set("0123456789")
    for digit, target in expected.items():
        gui.RecordingMonitorDialog._on_key(dialog, key_type(ord(digit)))
        assert issued[-1] == ("percent_seek", {"seconds": target})


def test_active_recordings_intercept_both_enter_keys_before_native_list() -> None:
    key_type = sys.modules["test_gui_logic"].FakeKeyEvent
    routed = []
    frame = SimpleNamespace(
        navigator=SimpleNamespace(
            active=SessionId.RADIO,
            session=SimpleNamespace(library_view=LibraryView.ACTIVE_RADIO_RECORDINGS),
        ),
        _on_key=lambda event: routed.append(gui.chord_from_event(event).canonical),
    )
    for modified in (False, True):
        event = key_type(gui.wx.WXK_RETURN, ctrl=modified)
        LiteFrame._on_list_shortcut_hook(frame, event)
    assert routed == ["Return", "Ctrl+Return"]
    frame.navigator.session.library_view = LibraryView.FAVORITES
    untouched = key_type(gui.wx.WXK_RETURN, ctrl=True)
    untouched.Skip = lambda: routed.append("native")
    LiteFrame._on_list_shortcut_hook(frame, untouched)
    assert routed == ["Return", "Ctrl+Return", "native"]


def test_recording_monitor_repeated_arrows_accumulate_before_host_reply() -> None:
    submitted = []
    runner = SimpleNamespace(submit=lambda *args: submitted.append(args))
    dialog = SimpleNamespace(
        _closing=False, _busy=False, _pending=None, _requested_position=None,
        _snapshot={"firstSeconds": 30, "positionSeconds": 100, "endSeconds": 180},
        recording_id="recording-one", _monitor_token="dialog-one",
        volume=35, start_position="live", _stream="monitor-dialog-1",
        client=object(), runner=runner,
    )
    dialog._issue = lambda action, **kwargs: gui.RecordingMonitorDialog._issue(
        dialog, action, **kwargs,
    )
    gui.RecordingMonitorDialog._move(dialog, 10)
    gui.RecordingMonitorDialog._move(dialog, 10)
    assert dialog._pending == ("seek", 120, None, None)
    gui.RecordingMonitorDialog._move(dialog, -30)

    assert len(submitted) == 1
    assert dialog._pending == ("seek", 90, None, None)
    assert dialog._requested_position == 90


def test_recording_monitor_failure_clears_queued_seek() -> None:
    submitted = []
    spoken = []
    runner = SimpleNamespace(submit=lambda *args: submitted.append(args))
    status = SimpleNamespace(SetLabel=lambda _text: None, SetName=lambda _text: None)
    dialog = SimpleNamespace(
        _closing=False, _busy=False, _pending=None, _requested_position=None,
        _snapshot={"firstSeconds": 0, "positionSeconds": 100, "endSeconds": 180},
        recording_id="recording-one", _monitor_token="dialog-one",
        volume=35, start_position="live", _stream="monitor-dialog-1",
        client=object(), runner=runner, status=status,
        _timer=SimpleNamespace(Stop=lambda: None),
        _announcer=SimpleNamespace(say=spoken.append),
    )
    dialog._issue = lambda action, **kwargs: gui.RecordingMonitorDialog._issue(
        dialog, action, **kwargs,
    )
    gui.RecordingMonitorDialog._move(dialog, 10)
    gui.RecordingMonitorDialog._move(dialog, 10)
    submitted[0][3](RuntimeError("przerwano"))

    assert dialog._requested_position is None
    assert dialog._pending is None
    assert spoken == ["Nie można odsłuchać nagrania: przerwano"]


def test_closing_before_monitor_start_response_stops_only_that_dialog() -> None:
    calls = []
    submitted = []

    def monitor(recording_id, action, **kwargs):
        calls.append((recording_id, action, kwargs))
        return {"monitorToken": kwargs["monitor_token"]}

    runner = SimpleNamespace(submit=lambda stream, work, done, failed:
                             submitted.append((stream, work, done, failed)))
    dialog = SimpleNamespace(
        _closing=False, _busy=False, _stream="monitor-dialog-1",
        recording_id="recording-one", _monitor_token="dialog-one",
        volume=35, start_position="live", client=SimpleNamespace(
            radio_recording_monitor=monitor), runner=runner,
    )
    dialog._stop_after_close = lambda: gui.RecordingMonitorDialog._stop_after_close(dialog)

    gui.RecordingMonitorDialog._issue(dialog, "start")
    assert len(submitted) == 1
    submitted[0][1]()
    dialog._closing = True
    submitted[0][2]({"monitorToken": "dialog-one"})
    assert len(submitted) == 2
    submitted[1][1]()
    assert [(item[1], item[2]["monitor_token"]) for item in calls] == [
        ("start", "dialog-one"), ("stop", "dialog-one"),
    ]


def test_recording_monitor_enter_and_ctrl_enter_use_opposite_saved_start_modes(monkeypatch):
    from amc_wx_lite.navigation import OpenRecordingMonitor

    starts = []
    focused = []
    navigator = Navigator()
    navigator.active = SessionId.RADIO
    navigator.session.library_view = LibraryView.ACTIVE_RADIO_RECORDINGS

    class Dialog:
        stop_recording_requested = False

        def __init__(self, _parent, _client, _runner, _intent, _volume, start,
                     *, message_policy):
            starts.append(start)
            assert isinstance(message_policy, gui.MessagePolicy)
            assert not message_policy.announces_playback
            assert not message_policy.announces_volume

        def ShowModal(self):
            assert navigator.active is SessionId.RADIO
            assert navigator.session.library_view is LibraryView.ACTIVE_RADIO_RECORDINGS

        def Destroy(self):
            return None

    monkeypatch.setattr(gui, "RecordingMonitorDialog", Dialog)
    monkeypatch.setattr(gui, "current_profile", lambda: SimpleNamespace(
        capabilities={gui.RECORDING_MONITOR_CAPABILITY}
    ))
    frame = SimpleNamespace(
        navigator=navigator,
        client=object(),
        runner=object(),
        options=SimpleNamespace(volume=35, radio_recording_monitor_start="live"),
        messages=gui.MessagePolicy(
            seek_messages=False, volume_messages=False,
            playback_messages=False,
        ),
        _active_list=lambda: SimpleNamespace(SetFocus=lambda: focused.append(navigator.active)),
        _ensure_listen_session=lambda: True,
        _switch_session=navigator.switch_session,
    )
    for saved in ("live", "beginning"):
        frame.options.radio_recording_monitor_start = saved
        gui.LiteFrame._open_recording_monitor(
            frame, OpenRecordingMonitor("recording-id", "Nazwa")
        )
        gui.LiteFrame._open_recording_monitor(
            frame, OpenRecordingMonitor("recording-id", "Nazwa", alternate=True)
        )
    assert starts == ["live", "beginning", "beginning", "live"]
    assert focused == [SessionId.RADIO] * 4


def test_recording_monitor_alternate_dispatch_marks_navigation_intent():
    from amc_wx_lite.navigation import OpenRecordingMonitor

    routed = []
    frame = SimpleNamespace(
        navigator=SimpleNamespace(
            active=SessionId.RADIO,
            activate_selected=lambda: [OpenRecordingMonitor("recording-id", "Nazwa")],
        ),
        client=None,
        announcer=SimpleNamespace(say=lambda _message: None),
        _run=routed.append,
    )
    gui.LiteFrame._dispatch(frame, Action.OPEN_RECORDING_MONITOR_ALTERNATE)
    assert len(routed) == 1
    assert routed[0][0].recording_id == "recording-id"
    assert routed[0][0].alternate is True


def test_alternate_monitor_command_enabled_only_on_selected_active_recording():
    model = SimpleNamespace(selected_row=Row(
        "station", "Nagranie", "station", service_id="recording-id"
    ))
    state = SimpleNamespace(
        view=View.LIST,
        library_view=LibraryView.ACTIVE_RADIO_RECORDINGS,
        model=model,
    )
    frame = SimpleNamespace(navigator=SimpleNamespace(
        active=SessionId.RADIO, session=state
    ))
    assert LiteFrame._action_available_in_active_session(
        frame, Action.OPEN_RECORDING_MONITOR_ALTERNATE
    )
    model.selected_row = None
    assert not LiteFrame._action_available_in_active_session(
        frame, Action.OPEN_RECORDING_MONITOR_ALTERNATE
    )
    model.selected_row = Row(
        "station", "Nagranie", "station", service_id="recording-id"
    )
    state.library_view = LibraryView.FAVORITES
    assert not LiteFrame._action_available_in_active_session(
        frame, Action.OPEN_RECORDING_MONITOR_ALTERNATE
    )
