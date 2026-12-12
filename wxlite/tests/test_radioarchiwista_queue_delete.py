"""Selection after Delete in the Radio Archiwista queue."""

from __future__ import annotations

from types import SimpleNamespace

from test_gui_logic import install_wx_stub

install_wx_stub()

from amc_wx_lite import gui
from amc_wx_lite.list_model import Row
from amc_wx_lite.navigation import LibraryView, Navigator, SessionId


def _delete(
    selected: str, query: str = "", move_during_write: str | None = None,
) -> tuple[str | None, list[str]]:
    rows = [
        Row("a", "Nagranie A", "recording", url="https://example.test/a.mp3"),
        Row("b", "Nagranie B", "recording", url="https://example.test/b.mp3"),
        Row("c", "Inne C", "recording", url="https://example.test/c.mp3"),
        Row("d", "Nagranie D", "recording", url="https://example.test/d.mp3"),
    ]
    navigator = Navigator()
    navigator.active = SessionId.RADIOARCHIWISTA
    navigator.apply_radioarchiwista_rows(LibraryView.RADIOARCHIWISTA_QUEUE, rows)
    navigator.session.model.select_id(selected)
    remaining = list(rows)
    spoken: list[str] = []

    def toggle(recording, *, play_next, current_id):
        assert recording == selected and not play_next
        remaining[:] = [row for row in remaining if row.item_id != selected]
        return False

    source = SimpleNamespace(
        recording_by_id=lambda item_id: item_id,
        toggle_queue=toggle,
        queue_rows=lambda: list(remaining),
    )

    def submit(_slot, work, done, failed):
        try:
            result = work()
            if move_during_write:
                navigator.session.model.select_id(move_during_write)
            done(result)
        except Exception as error:
            failed(error)

    frame = SimpleNamespace(
        navigator=navigator,
        announcer=SimpleNamespace(say=spoken.append),
        runner=SimpleNamespace(submit=submit),
        filter_box=SimpleNamespace(GetValue=lambda: query),
        _radioarchiwista_source=lambda: source,
        _run=lambda effects: None,
    )
    gui.LiteFrame._toggle_radioarchiwista_queue(frame, play_next=False)
    return navigator.session.model.selected_id, spoken


def test_delete_middle_selects_next_visible_recording() -> None:
    selected, spoken = _delete("b")
    assert selected == "c"
    assert spoken == ["Usunięto z kolejki: Nagranie B"]


def test_delete_uses_filtered_neighbor() -> None:
    selected, spoken = _delete("b", "Nagranie")
    assert selected == "d"
    assert spoken == ["Usunięto z kolejki: Nagranie B"]


def test_delete_last_selects_previous_recording() -> None:
    selected, spoken = _delete("d")
    assert selected == "c"
    assert spoken == ["Usunięto z kolejki: Nagranie D"]


def test_delete_preserves_newer_selection_during_write() -> None:
    selected, spoken = _delete("b", move_during_write="d")
    assert selected == "d"
    assert spoken == ["Usunięto z kolejki: Nagranie B"]


def test_shift_enter_during_broadcast_dispatches_next_after_switching_view(tmp_path):
    from amc_wx_lite.radioarchiwista_source import RadioarchiwistaSource
    from test_radioarchiwista_followup import recording

    nav = Navigator()
    nav.active = SessionId.RADIOARCHIWISTA
    ten, eleven = (Row(str(h), f"Radio 357 {h}:00", "recording",
                       url=f"https://example.test/{h}.mp3") for h in (10, 11))
    nav.apply_radioarchiwista_rows(LibraryView.RADIOARCHIWISTA_HOURS, [ten, eleven])
    nav.session.model.select_id(ten.item_id)
    nav.activate_selected(open_player_on_activation=False)
    nav.session.model.select_id(eleven.item_id)
    source = RadioarchiwistaSource(tmp_path)
    source.recording_by_id = recording
    played = []
    removed = []
    frame = SimpleNamespace(
        _youtube_active_item_id=None,
        navigator=nav, _radioarchiwista_source=lambda: source,
        runner=SimpleNamespace(submit=lambda _, work, done, failed: done(work())),
        _window_alive=lambda: True, _playing_sessions={SessionId.RADIOARCHIWISTA},
        announcer=SimpleNamespace(say=lambda _: None),
        _play_media=lambda intent, session_id: played.append((intent.item_id, session_id)),
        _remove_archive_queue_completed=removed.append,
    )
    gui.LiteFrame._toggle_radioarchiwista_queue(frame, play_next=True)
    nav.switch_session(SessionId.FILES)
    ended = {"engine": "files", "sessionId": "radioarchiwista", "id": ten.item_id,
             "queueContinues": False}
    gui.LiteFrame._handle_engine_event(frame, "playback.ended", ended)
    gui.LiteFrame._handle_engine_event(frame, "playback.ended", ended)
    assert played == [(eleven.item_id, SessionId.RADIOARCHIWISTA)]
    assert removed == [ten.item_id]
    assert nav.active is SessionId.FILES
