from types import SimpleNamespace
from unittest.mock import Mock, patch

import pytest

from amc_wx_lite import gui, radio_backup as rb
from amc_wx_lite.state_store import LiteState, StateStore, Station
from amc_wx_lite.host_client import LiteHostClient
from amc_wx_lite.navigation import SessionId
from amc_wx_lite.command_palette import entries_for_session
from amc_wx_lite.menu_model import menus_for_session
from amc_wx_lite.shortcuts import Action, Chord, command_presentation, describe_action, resolve


def test_private_fallback_store(tmp_path):
    store = StateStore(tmp_path)
    frame = SimpleNamespace(state=LiteState(), store=store)
    first, second = next(iter(rb._PAIRS.items()))
    assert rb._PAIRS["https://stream13.polskieradio.pl/pr3/pr3.sdp/playlist.m3u8"] == "http://mp3.polskieradio.pl:8904/;.mp3"
    for primary, other in rb._PAIRS.items():
        assert rb.backup_for(frame.state, "one", primary) == other
        assert rb.backup_for(frame.state, "one", other) == primary
    assert rb.backup_for(frame.state, "one", first + "?token=private") == ""
    assert rb.save_backup(frame, "one", first, "")
    assert rb.backup_for(store.load(), "one", first) == ""
    assert rb.playback_args(frame, "one", first) == {"backup_url": ""}
    assert rb.save_backup(frame, "one", second, first)
    assert rb.backup_for(store.load(), "one", second) == first
    with patch.object(store, "save", side_effect=OSError):
        assert not rb.save_backup(frame, "one", second, "https://example.org/radio")
    assert rb.backup_for(frame.state, "one", second) == first


@pytest.mark.parametrize("bad", ["file:///tmp", "https://", "https://:1", "http://host:99999",
                                 "http://user:secret@localhost", "http://a b", "http://["])
def test_bad_address(bad):
    assert not rb.valid_backup(bad)
    assert rb.read_backups({"a": bad}) == {}


def test_only_private_fallback_changes_no_schedule_or_host(tmp_path):
    station = Station("s", "One", "https://example.org/1")
    frame = SimpleNamespace(state=LiteState(), store=StateStore(tmp_path),
                            _selected_station=lambda: station, _restore_focus_after_dialog=Mock(),
                            announcer=Mock())
    with patch.object(gui, "StationDialog") as window:
        dialog = window.return_value.__enter__.return_value
        dialog.ShowModal.return_value = gui.wx.ID_OK
        dialog.values = (station.name, station.url)
        dialog.backup_url = "https://example.org/2"
        gui.LiteFrame._station_edit(frame)
        dialog.ShowModal.return_value = -50000
        dialog.backup_url = ""
        gui.LiteFrame._station_edit(frame)
        assert window.call_args.kwargs["backup_url"] == "https://example.org/2"
        assert frame.store.load().radio_backup_urls == {"s": "https://example.org/2"}
        assert frame._restore_focus_after_dialog.call_count == 2


def test_swap_and_play():
    def field(value):
        obj = Mock()
        obj.value = value
        obj.GetValue.side_effect = lambda: obj.value
        obj.ChangeValue.side_effect = lambda v: setattr(obj, "value", v)
        return obj
    dialog = SimpleNamespace(url_field=field("https://a"), backup_field=field("https://b"),
                             backup_url="https://b")
    gui.StationDialog._swap_streams(dialog, None)
    assert (dialog.url_field.value, dialog.backup_field.value) == ("https://b", "https://a")
    dialog.url_field.SetFocus.assert_called_once()
    client = Mock()
    LiteHostClient.play_station(client, "https://b", volume=35, title="Test", item_id="1", backup_url="https://a")
    assert client.call.call_args.args[1]["backupUrl"] == "https://a"
    LiteHostClient.play_station(client, "https://b", volume=35, title="Test", item_id="1")
    assert "backupUrl" not in client.call.call_args.args[1]


def test_common_commands():
    for key, action in [("Ctrl+N", Action.STATION_ADD), ("F2", Action.STATION_EDIT)]:
        cmd = command_presentation(action)
        assert resolve(Chord(key.split("+")[-1], ctrl="+" in key), player_view=False, radio_session=True) is action
        assert describe_action(action, "Radio") == cmd.description
        item = next(i for m in menus_for_session(SessionId.RADIO) for i in m.items if i.action is action)
        entry = next(i for i in entries_for_session(SessionId.RADIO) if i.action is action)
        assert item.label.replace("&", "") == cmd.name == entry.name
        assert item.shortcut == entry.shortcut == key
        assert item.needs_radio_session
        assert all(i.action is not action for i in entries_for_session(SessionId.PODCASTS))


def test_suggestion_follows_edits_until_the_user_takes_over():
    first, second = list(rb._PAIRS)[:2]
    dialog = SimpleNamespace(_auto_backup=True, _suggested_for=first,
                             url_field=Mock(), backup_field=Mock())
    dialog.url_field.GetValue.return_value = second
    gui.StationDialog._update_backup_suggestion(dialog)
    dialog.backup_field.ChangeValue.assert_called_once_with(rb._PAIRS[second])
    dialog.url_field.GetValue.return_value = "https://example.org/new"
    gui.StationDialog._update_backup_suggestion(dialog)
    dialog.backup_field.ChangeValue.assert_called_with("")
    gui.StationDialog._manual_backup(dialog, Mock())
    dialog.url_field.GetValue.return_value = first
    gui.StationDialog._update_backup_suggestion(dialog)
    assert dialog.backup_field.ChangeValue.call_count == 2
