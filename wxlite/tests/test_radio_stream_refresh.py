from types import SimpleNamespace

import pytest

from test_gui_logic import install_wx_stub

install_wx_stub()

from amc_wx_lite import i18n, menu_model
from amc_wx_lite.command_palette import entries_for_session
from amc_wx_lite.gui import LiteFrame, _LIST_CONTEXT_ACTION_GROUPS
from amc_wx_lite.list_model import ListModel, Row
from amc_wx_lite.navigation import LibraryView, SessionId, View
from amc_wx_lite.shortcuts import Action, command_presentation, describe


def test_shared_name_availability_and_help():
    action = Action.REFRESH_RADIO_STREAM
    presentation = command_presentation(action)
    commands = {entry.action: entry for entry in entries_for_session(SessionId.RADIO)}
    menus = {entry.action: entry for menu in menu_model.menus_for_session(SessionId.RADIO)
             for entry in menu.items}
    assert commands[action].name == presentation.name
    assert not commands[action].shortcut
    assert menus[action].label.replace("&", "") == presentation.name
    assert ("Bez skrótu", presentation.description) in describe("Radio", {action})
    assert any(action in group for group in _LIST_CONTEXT_ACTION_GROUPS)
    assert action not in {entry.action for entry in entries_for_session(SessionId.FILES)}
    assert action not in {entry.action for entry in entries_for_session(SessionId.RADIO, player_view=True)}


@pytest.mark.parametrize("kind,url,view,library,may_edit,present,expected", [
    ("station", "https://a.example.net/live", View.LIST, None, False, True, True),
    ("station", "https://www.youtube.com/@station/live", View.LIST, None, False, True, False),
    ("station", "https://a.example.net/live", View.PLAYER, None, False, True, False),
    ("station", "https://a.example.net/live", View.LIST, LibraryView.ACTIVE_RADIO_RECORDINGS, False, True, False),
    ("station", "https://a.example.net/live", View.LIST, None, True, True, False),
    ("station", "https://a.example.net/live", View.LIST, None, False, False, False),
    ("folder", None, View.LIST, None, False, False, False),
])
def test_same_gate_checks_station_and_view(kind, url, view, library, may_edit, present, expected):
    frame = SimpleNamespace(client=object(), radio=SimpleNamespace(may_edit=may_edit),
                            stations=SimpleNamespace(find=lambda _id: object() if present else None))
    row = Row("station", "Radio", kind, url=url)
    frame.navigator = SimpleNamespace(active=SessionId.RADIO, view=view, session=SimpleNamespace(
        library_view=library, model=SimpleNamespace(selected_row=row)))
    frame._can_refresh_selected_radio_stream = lambda: LiteFrame._can_refresh_selected_radio_stream(frame)
    assert LiteFrame._action_available_in_active_session(frame, Action.REFRESH_RADIO_STREAM) == expected


def test_verified_event_updates_the_radios_backing_row_without_switching_views():
    identity, previous, url = "station", "https://a.example.net/old", "https://a.example.net/new"
    station = SimpleNamespace(url=previous)
    model = ListModel([Row(identity, "Radio", "station", url=previous)], identity)
    state = SimpleNamespace(model=model, view=View.PLAYER)
    messages = []
    frame = SimpleNamespace(navigator=SimpleNamespace(active=SessionId.RADIO,
                            sessions={SessionId.RADIO: state}),
                            stations=SimpleNamespace(find=lambda _id: station),
                            announcer=SimpleNamespace(say=messages.append))
    LiteFrame._apply_radio_stream_update(frame, {
        "stationId": identity, "title": "Radio", "previousUrl": previous, "url": url,
    })
    assert model.selected_row.url == url == station.url
    assert model.selected_id == identity
    assert messages == [i18n.tr("radio.stream.updated", title="Radio")]
