"""Regression coverage for the archive changes tracked in AMC PR 4."""
from types import SimpleNamespace
import threading
from amc_wx_lite import menu_model, command_palette
from amc_wx_lite import radioarchiwista_source as archive
from amc_wx_lite.navigation import SessionId
from amc_wx_lite.shortcuts import Action, Chord, resolve, describe, RADIOARCHIWISTA_SUPPORTED_ACTIONS


def test_archive_download_commands(monkeypatch):
    monkeypatch.setenv("AMC_RELEASE_PROFILE", "test")
    session = SessionId.RADIOARCHIWISTA
    menu = {i.action: i for m in menu_model.menus_for_session(session) for i in m.items}
    palette = {i.action: i for i in command_palette.entries_for_session(session)}
    help_rows = dict(describe("Radio Archiwista", set(RADIOARCHIWISTA_SUPPORTED_ACTIONS)))
    for letter, action in [("S", Action.RADIOARCHIWISTA_SAVE_AS), ("D", Action.RADIOARCHIWISTA_DOWNLOAD)]:
        key = "Ctrl+" + letter
        assert resolve(Chord(letter, ctrl=True), player_view=False, radio_session=False, radioarchiwista_session=True) is action
        assert menu[action].needs_radioarchiwista_recording
        assert menu[action].shortcut == palette[action].shortcut == key
        assert key in help_rows
        assert not any(i.action == action for i in command_palette.entries_for_session(SessionId.FILES))


def test_latest_fetches_concurrently_without_losing_partial_success(tmp_path, monkeypatch):
    source = archive.RadioarchiwistaSource(tmp_path)
    stamp = "2026-10-29T19:00:00Z"
    stations = tuple(archive.StationRecord(x, x, x) for x in ["b", "a", "missing"])
    index = archive.StationsIndex(stations, 1, latest_hour_started_at=stamp)
    monkeypatch.setattr(source, "stations", lambda **kw: (index, False))
    barrier = threading.Barrier(3, timeout=5)

    def fetch(station, year, month, day, force):
        barrier.wait()
        if station.slug == "missing":
            raise archive.RadioarchiwistaError("fixture")
        return (SimpleNamespace(station_name=station.slug, item_id=station.slug, utc_started_at=stamp),), False

    monkeypatch.setattr(source, "_station_day", fetch)
    result, when = source.latest_recordings()
    assert [r.item_id for r in result] == ["a", "b"]
    assert when == stamp
    assert source.recording_by_id("a") is result[0]
