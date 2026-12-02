"""Search commands agree across execution, keys, menus, help and palette."""

from types import SimpleNamespace
from test_gui_logic import install_wx_stub

install_wx_stub()

from amc_wx_lite.gui import LiteFrame
from amc_wx_lite.command_palette import entries_for_session
from amc_wx_lite.menu_model import menus_for_session
from amc_wx_lite.navigation import SessionId
from amc_wx_lite.shortcuts import (
    Action, Chord, HEOS_SUPPORTED_ACTIONS,
    FRONTIER_SMART_SUPPORTED_ACTIONS, describe, resolve,
)


def test_loaded_device_search_parity():
    cases = (
        (SessionId.HEOS, "HEOS", HEOS_SUPPORTED_ACTIONS),
        (SessionId.FRONTIER_SMART, "Frontier Smart", FRONTIER_SMART_SUPPORTED_ACTIONS),
    )
    for session, label, supported in cases:
        order = ["files", session.value]
        menu = {item.action for section in menus_for_session(session, order)
                for item in section.items}
        palette = {entry.action for entry in entries_for_session(session, order)}
        help_rows = dict(describe(label, set(supported)))
        calls = []
        frame = SimpleNamespace(
            navigator=SimpleNamespace(active=session),
            announcer=SimpleNamespace(say=lambda message: calls.append(message)),
            _show_search=lambda *, all_services: calls.append(all_services),
        )
        for chord, action, global_scope in (
            ("Ctrl+F", Action.SEARCH_CURRENT, False),
            ("Ctrl+Shift+F", Action.SEARCH_ALL, True),
        ):
            assert action in supported
            assert action in menu
            assert action in palette
            assert chord in help_rows
            assert resolve(Chord(chord), player_view=False, radio_session=False,
                           heos_session=session is SessionId.HEOS) is action
            LiteFrame._dispatch(frame, action)
            assert calls[-1] is global_scope
        assert "wczytanej liście" in help_rows["Ctrl+F"]
