from io import BytesIO
from types import SimpleNamespace
import pytest
from amc_wx_lite.list_model import Row
from amc_wx_lite.navigation import Navigator, SessionId, PlayMedia
from amc_wx_lite.polskie_radio_local import Collections, commands, download, filename


def episode(key):
    return Row(key, "Rozmowa " + key, "episode", service_kind="prEpisode",
               service_id=f"https://cdn6.polskieradio.pl/{key}.mp3", duration_ticks=20000000)


@pytest.mark.parametrize("shelf", ["favorites", "queue", "list:Żółć"])
def test_profile_order_reopen_and_remove(tmp_path, shelf):
    path = tmp_path / "profile.sqlite3"
    collection = Collections(path)
    for key in ("b", "a"):
        assert collection.toggle(shelf, episode(key))
    rows = Collections(path).rows(shelf)
    assert [r.item_id for r in rows] == ["b", "a"]
    assert rows[0].service_id == episode("b").service_id
    if shelf.startswith("list:"):
        assert collection.rows("lists")[0].title == "Żółć"
    assert not collection.toggle(shelf, rows[0])
    assert [r.item_id for r in collection.rows(shelf)] == ["a"]
    assert not Collections(tmp_path / "other.sqlite3").rows(shelf)


def test_play_next_and_previous_use_audio_not_public_page():
    nav = Navigator()
    nav.switch_session(SessionId.PODCASTS)
    rows = (episode("a"), episode("b"))
    nav.play_polskie_radio_episode(rows[0], rows)
    for forward, index in [(True, 1), (False, 0)]:
        play = next(i for i in nav.step_playback_source(forward) if isinstance(i, PlayMedia))
        assert play.source == rows[index].service_id and play.duration_seconds == 2


@pytest.mark.parametrize("size", [3, 5])
def test_download_no_overwrite_partial_or_network(tmp_path, size):
    row = episode("a")
    target = tmp_path / filename(row)
    data = BytesIO(b"abc")
    data.headers = {"Content-Type": "audio/mpeg", "Content-Length": str(size)}
    data.status = 200
    opener = SimpleNamespace(open=lambda *a, **k: data)
    if size == 3:
        download(row, target, opener)
        with pytest.raises(FileExistsError):
            download(row, target, opener)
        assert target.read_bytes() == b"abc"
    else:
        with pytest.raises(ValueError):
            download(row, target, opener)
        assert not target.exists()
    assert not list(tmp_path.glob("*.part"))


def test_series_and_unavailable_episode():
    series = Row("s", "Seria", "podcast", service_kind="prSeries", service_id="seria")
    unavailable = Row("e", "Odcinek", "episode", service_kind="prEpisode")
    assert "Ctrl+Shift+L" in commands(series, True, "top")
    for row in (series, unavailable, None):
        assert not {"Ctrl+D", "Ctrl+Shift+Q", "Ctrl+Shift+P"} & commands(row, True, "top").keys()
    assert "Back" not in commands(None, False, "root")


def test_catalog_dispatch_focus_help_and_palette(tmp_path, monkeypatch):
    from amc_wx_lite import polskie_radio_dialog as dialog
    from unittest.mock import Mock
    # Exercise handlers on inert controls. No wx.App or native windows.
    class Catalog:
        pass
    for name in ("_commands", "_on_key", "_selected", "_display", "_load", "_activate",
                 "_execute", "_dispatch", "location"):
        setattr(Catalog, name, getattr(dialog.PolskieRadioDialog, name))
    ui = Catalog()
    ui.store = Collections(tmp_path / "data.sqlite3")
    ui.closed = ui.busy = False
    ui.history = []
    ui.items = Mock()
    ui.heading = Mock()
    ui.items.GetSelection.return_value = 0
    ui._announce = Mock()
    ui.EndModal = Mock()
    ui._download = Mock()
    ui._playlist = lambda: "list:Wieczór"
    ui.key_chord = lambda event: event
    monkeypatch.setattr(dialog, "wx", SimpleNamespace(Window=SimpleNamespace(FindFocus=lambda: ui.items),
                                                    MessageBox=None, OK=1, ID_CANCEL=2))
    ui._display(dialog.Location(), [episode("a")])
    labels = []
    monkeypatch.setattr(dialog.wx, "MessageBox", lambda text, *a: labels.append(text))
    ui._execute("F1")
    ui._execute("Ctrl+F1")
    assert labels[0] == labels[1]
    def choose(title, values):
        assert values == [line for line in labels[0].splitlines() if not line.startswith("Paleta poleceń")]
        return next(i for i,v in enumerate(values) if v.startswith("Pobierz"))
    ui._choose = choose
    ui._execute("Ctrl+Shift+K")
    ui._download.assert_called_once()
    for change, view in [("Ctrl+Shift+U","Ctrl+U"), ("Ctrl+Shift+Q","Ctrl+Q"), ("Ctrl+Shift+P","Ctrl+P")]:
        ui._on_key(SimpleNamespace(canonical=change))
        ui._execute(view)
        if view == "Ctrl+P":
            ui._execute("Return")
        assert ui._selected().title == "Rozmowa a"
        while ui.history:
            ui._execute("Escape")
        ui.EndModal.assert_not_called()
        ui._display(dialog.Location(), [episode("a")])
    ui.items.SetFocus.assert_called()
    ui._execute("Escape")
    ui.EndModal.assert_called_once()


def test_catalog_auto_advance_uses_audio_and_ignores_stale_end():
    nav = Navigator()
    nav.switch_session(SessionId.PODCASTS)
    rows = (episode("a"), episode("b"))
    nav.play_polskie_radio_episode(rows[0], rows)
    nav.switch_session(SessionId.FILES)
    assert not nav.continue_source_after_end(SessionId.PODCASTS, "old")
    intents = nav.continue_source_after_end(SessionId.PODCASTS, "a")
    play = next(i for i in intents if isinstance(i, PlayMedia))
    assert play.source == rows[1].service_id
    assert play.session_id == SessionId.PODCASTS
    assert nav.active is SessionId.FILES
    assert not nav.continue_source_after_end(SessionId.PODCASTS, "b")


def test_library_reopens_series(tmp_path):
    series = Row("pr:series:1", "Moja seria", "podcast", service_kind="prSeries", service_id="moja-seria")
    db = Collections(tmp_path / "profile.sqlite3")
    assert db.toggle("library", series)
    saved, = db.rows("library")
    assert (saved.title, saved.service_id) == ("Moja seria", "moja-seria")
    assert not db.toggle("library", saved)
    assert not db.rows("library")

def test_catalog_keeps_explicit_order_with_shuffle():
    nav = Navigator()
    nav.switch_session(SessionId.PODCASTS)
    rows = tuple(episode(str(n)) for n in range(6))
    nav.set_shuffle_enabled(SessionId.PODCASTS, True)
    nav.play_polskie_radio_episode(rows[0], rows)
    assert nav.session.playback_source_rows == rows
    nav.set_shuffle_enabled(SessionId.PODCASTS, False)
    nav.set_shuffle_enabled(SessionId.PODCASTS, True)
    assert nav.session.playback_source_rows == rows
