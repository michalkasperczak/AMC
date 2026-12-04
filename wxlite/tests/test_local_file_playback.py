"""Plik spoza listy gra i AMC o tym wie.

Plik otwarty z Eksploratora, Total Commandera albo oknem „Otwórz plik” szedł do
silnika z pominięciem nawigatora. Grał, ale F6 mówił „Nic nie jest
odtwarzane”. Gdy wcześniej grało coś z listy, F6 otwierał tamten utwór, a Page
Down włączał następny plik z tamtego folderu.
"""

from __future__ import annotations

from pathlib import Path
from types import SimpleNamespace

from amc_wx_lite import gui
from amc_wx_lite.list_model import Row
from amc_wx_lite.navigation import Announce, LibraryView, Navigator, PlayTrack, SessionId, View
from amc_wx_lite.shell_requests import ShellRequest

FOLDER = r"D:\Muzyka\Girih"


def _tracks(folder: str, *names: str) -> list[Row]:
    rows = []
    for name in names:
        path = f"{folder}\\{name}.flac"
        rows.append(Row(f"file:{path}", name, "track", path=path))
    return rows


def test_file_from_outside_is_current_for_f6_and_page_down() -> None:
    nav = Navigator()
    rows = _tracks(FOLDER, "01 Lustro", "02 Rama", "03 Drzwi")
    opened = rows[1]

    intents = nav.play_local_file(opened.path, "02 Rama")
    assert intents == [PlayTrack(
        opened.path, opened.item_id, "02 Rama",
        session_id=SessionId.LISTEN, position_seconds=0.0,
    )]
    nav.switch_session(SessionId.LISTEN)
    # Odtwarzacz otwiera się dopiero na F6, jak dotąd.
    assert nav.session.view is View.LIST
    # Zanim folder się wczyta, Page Down nie ma dokąd iść, ale nie szuka
    # żywej kolejki hosta i nie skacze nigdzie indziej.
    assert nav.step_playback_source(True) == [
        Announce("To ostatni element listy źródłowej")
    ]

    nav.apply_folder(FOLDER, rows, preferred_id=opened.item_id)

    assert nav.show_player() == [Announce("Odtwarzacz, 02 Rama")]
    assert nav.session.view is View.PLAYER
    assert nav.step_playback_source(True) == [
        Announce("To ostatni element listy źródłowej")
    ]


def test_both_histories_open_local_files_without_forcing_a_start_position(tmp_path) -> None:
    from amc_wx_lite.download_history import DownloadEntry, download_rows

    path = tmp_path / "nagrany i pobrany.mp3"
    path.touch()
    download_row, = download_rows([DownloadEntry(str(path), "Pobrany", "podcast_audio", 0)])
    recording_row = Row("recording:1", "Nagranie", "track", path=str(path))
    for view, row in (
        (LibraryView.RECORDED_RADIO_FILES, recording_row),
        (LibraryView.DOWNLOADED_FILES, download_row),
    ):
        nav = Navigator()
        nav.active = SessionId.FILES
        nav.apply_library_view(view, "Historia", [row])
        intent, _announcement = nav.activate_selected()
        assert isinstance(intent, PlayTrack)
        assert intent.path == str(path)
        assert intent.item_id == row.item_id
        assert intent.position_seconds is None


def test_file_from_outside_replaces_track_played_earlier_from_the_list() -> None:
    nav = Navigator()
    old = _tracks(r"C:\Inne", "stary", "drugi")
    nav.apply_folder(r"C:\Inne", old, preferred_id=old[0].item_id)
    nav.activate_selected(open_player_on_activation=False)
    rows = _tracks(FOLDER, "01 Lustro", "02 Rama", "03 Drzwi")

    nav.play_local_file(rows[1].path, "02 Rama")
    nav.switch_session(SessionId.LISTEN)

    assert nav.show_player() == [Announce("Odtwarzacz, 02 Rama")]
    assert nav.sessions[SessionId.FILES].now_playing_id == old[0].item_id
    assert nav.sessions[SessionId.FILES].folder_path == r"C:\Inne"


def test_returning_to_folder_keeps_single_track_source_chosen_by_enter() -> None:
    """Ctrl+L wraca do folderu z grającym wierszem. Źródło z Enter zostaje,
    także gdy ma jeden wiersz (playlista z jednym utworem, preset)."""
    nav = Navigator()
    rows = _tracks(FOLDER, "01 Lustro", "02 Rama", "03 Drzwi")
    nav.apply_folder(r"D:\Playlista", [rows[1]], preferred_id=rows[1].item_id)
    nav.activate_selected(open_player_on_activation=False)
    assert nav.session.playback_source_rows == (rows[1],)

    nav.apply_folder(FOLDER, rows, preferred_id=rows[1].item_id)

    assert nav.session.playback_source_rows == (rows[1],)


def test_file_missing_from_folder_listing_keeps_its_own_source() -> None:
    """Folder hosta nie pokazuje np. playlist .m3u. Wtedy nie podmieniamy
    źródła na utwory, wśród których grającego pliku nie ma."""
    nav = Navigator()
    rows = _tracks(FOLDER, "01 Lustro", "02 Rama")
    playlist = FOLDER + r"\lista.m3u"

    nav.play_local_file(playlist, "lista")
    nav.apply_folder(FOLDER, rows, preferred_id=f"file:{playlist}")

    assert [row.item_id for row in nav.sessions[SessionId.LISTEN].playback_source_rows] == [
        f"file:{playlist}"
    ]


def test_shell_open_goes_through_navigator(tmp_path: Path, monkeypatch) -> None:
    song = tmp_path / "02 Rama.flac"
    song.write_bytes(b"")
    nav = Navigator()
    ran: list[object] = []
    folders: list[tuple[str, str | None]] = []
    frame = SimpleNamespace(
        navigator=nav,
        announcer=SimpleNamespace(say=lambda _message: None),
        _switch_session=nav.switch_session,
        _ensure_listen_session=lambda: True,
        _run=ran.extend,
        _open_folder=lambda path, preferred_id=None: folders.append((path, preferred_id)),
    )
    monkeypatch.setattr(gui, "_present_main_window", lambda _frame: None)

    gui.LiteFrame._handle_shell_request(
        frame, ShellRequest(files=(str(song),), add_to_queue=False)
    )

    assert ran == [PlayTrack(
        str(song), f"file:{song}", "02 Rama",
        session_id=SessionId.LISTEN, position_seconds=0.0,
    )]
    assert nav.sessions[SessionId.LISTEN].now_playing_id == f"file:{song}"
    assert folders == []


def test_listen_removes_only_naturally_finished_item() -> None:
    nav = Navigator()
    first, second = _tracks(FOLDER, "01 Lustro", "02 Rama")
    nav.play_local_file(first.path, first.title)
    nav.play_local_file(second.path, second.title)
    nav.switch_session(SessionId.LISTEN)
    assert len(nav.session.model.rows) == 2
    # Ręczne przejście nie usuwa pominiętej pozycji.
    nav.step_playback_source(False)
    assert len(nav.session.model.rows) == 2
    continuation = nav.finish_listen_after_end(first.item_id, remove=True)
    assert continuation[0] == PlayTrack(
        second.path, second.item_id, second.title,
        session_id=SessionId.LISTEN, position_seconds=0.0,
    )
    assert [row.item_id for row in nav.session.model.rows] == [second.item_id]


def test_listen_can_keep_finished_item_in_queue() -> None:
    nav = Navigator()
    only = _tracks(FOLDER, "01 Lustro")[0]
    nav.play_local_file(only.path, only.title)
    assert nav.finish_listen_after_end(only.item_id, remove=False) == []
    assert [row.item_id for row in nav.sessions[SessionId.LISTEN].model.rows] == [only.item_id]
