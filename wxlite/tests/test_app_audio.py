import json
from types import SimpleNamespace
import pytest
from amc_wx_lite import app_audio, menu_model
from amc_wx_lite.command_palette import entries_for_session
from amc_wx_lite.navigation import SessionId
from amc_wx_lite.shortcuts import Action, Chord, resolve, keyboard_help_announcement, _help_entries

def test_application_session_command_parity(monkeypatch):
    action = Action.APP_AUDIO
    key = Chord("F5",ctrl=True,alt=True)
    assert any(e[2] is action for e in _help_entries())
    for profile in ("test","public"):
        monkeypatch.setenv("AMC_RELEASE_PROFILE",profile)
        for sid in SessionId:
            if profile=="public" and sid is SessionId.APPLE_MUSIC:
                continue
            for player in (False,True):
                items=[i for m in menu_model.menus_for_session(sid,player_view=player) for i in m.items if i.action is action]
                assert len(items)==1,(profile,sid,player)
                entries=[e for e in entries_for_session(sid,player_view=player) if e.action is action]
                assert len(entries)==1 and app_audio.TITLE in entries[0].name
                assert entries[0].shortcut==items[0].shortcut=="Ctrl+Alt+F5"
                assert resolve(key,player_view=player,radio_session=sid is SessionId.RADIO) is action
                assert app_audio.TITLE in keyboard_help_announcement(key,action,"Radio")

def test_explicit_choices_only():
    for invalid in [None,{},[""],[object()],[{"id":"123"}]]:
        with pytest.raises(ValueError):
            app_audio.labels(invalid)
    assert app_audio.labels(["Pokój","Pokój"]) == ["Pokój, numer 1","Pokój, numer 2"]
    for index,ids in ((-1,[0]),(0,[]),(0,[2]),(0,[-1])):
        assert app_audio.request(index,ids,["Muzyka"],["Salon","Kuchnia"]) is None
    assert json.loads(app_audio.request(0,[0,1],["Muzyka"],["Salon","Kuchnia"])) == [0,[0,1]]

def test_stale_worker_cannot_restart_a_stopped_session():
    state=SimpleNamespace(closed=False,gen=8)
    app_audio.AppAudioFrame.on_data(state,7,"playing")
    state.closed=True
    app_audio.AppAudioFrame.on_data(state,8,"playing")

def test_refresh_during_capture_is_rejected():
    spoken=[]
    state=SimpleNamespace(closed=False,active=True,say=spoken.append)
    app_audio.AppAudioFrame.scan(state)
    assert state.active and "Zatrzymaj" in spoken[0]
