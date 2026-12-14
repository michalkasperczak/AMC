import sys
from pathlib import Path
from types import SimpleNamespace
import pytest
sys.path.insert(0,str(Path(__file__).parent))
from test_gui_logic import install_wx_stub
install_wx_stub()
from amc_wx_lite import gui, list_order, menu_model
from amc_wx_lite.list_model import Row
from amc_wx_lite.navigation import Navigator, View, SessionId, LibraryView, OpenTidalContainer, OpenSpotifyContainer
from amc_wx_lite.shortcuts import resolve, Action, Chord

@pytest.mark.parametrize("view,service", list(list_order.QUEUES.items())+[
    (LibraryView.SPOTIFY_CONTAINER,SessionId.SPOTIFY),(LibraryView.TIDAL_CONTAINER,SessionId.TIDAL)])
def test_context_cut_then_paste(view,service):
    nav=Navigator()
    nav.active=service
    state=nav.session
    state.view=View.LIST
    state.library_view=view
    state.tidal_context=OpenTidalContainer("a","playlists:1","Muzyka","playlist")
    state.spotify_context=OpenSpotifyContainer("b","list2","Muzyka","playlist")
    rows=[Row(str(i),name,"track",service_id=str(i)) for i,name in enumerate(["A","B","C","D"])]
    state.model.replace(rows,preferred_id="0")
    calls=[]
    def record(*args,**kw):
        calls.append(args)
        return {"status":"moved"}
    client=SimpleNamespace(place_service_items=record,call=record)
    frame=SimpleNamespace(navigator=nav,filter_box=SimpleNamespace(GetValue=lambda:""),
        announcer=SimpleNamespace(say=lambda text:None),client=client,
        _selected_action_rows=lambda:[rows[0]],_radioarchiwista_source=lambda:SimpleNamespace(place_queue=record),
        _spotify_queue_rows=rows,_tidal_queue_rows=rows,_sync_views=lambda:None,
        store=SimpleNamespace(save=record),state=SimpleNamespace(spotify_queue_items=[],tidal_queue_items=[]),
        _announce_after_native_list_update=lambda text:None,
        runner=SimpleNamespace(submit=lambda name,work,done,fail: work()))
    for key,action in (("X",Action.CUT_FILE),("V",Action.PASTE_OR_MOVE)):
        assert resolve(Chord(key,ctrl=True),player_view=False,radio_session=False,
                       editable_order=bool(list_order.context(nav))) is action
        assert any(it.action is action for m in menu_model.menus_for_session(service) for it in m.items if hasattr(it,"action"))
    gui.LiteFrame._cut_or_start_internal_playlist_move(frame)
    assert not calls
    assert frame._order_cut.plan(list_order.context(nav),rows,"3")==["1","2","0","3"]
    with pytest.raises(ValueError):frame._order_cut.plan(list_order.context(nav),rows[::-1],"2")
    with pytest.raises(ValueError):frame._order_cut.plan((view,"changed"),rows,"2")
    state.model.select_index(3)
    gui.LiteFrame._paste_internal_playlist_move(frame)
    assert len(calls)==1
    if view in (LibraryView.SPOTIFY_QUEUE,LibraryView.TIDAL_QUEUE):
        assert [r.title for r in state.model.rows]==["B","C","A","D"]
        assert state.model.selected_id=="0"
    if view in (LibraryView.SPOTIFY_CONTAINER,LibraryView.TIDAL_CONTAINER):
        assert calls[0][0]==service.value and calls[0][-1] is rows[3]

def test_no_album():
    nav=Navigator()
    nav.active=SessionId.SPOTIFY
    nav.session.library_view=LibraryView.SPOTIFY_CONTAINER
    nav.session.spotify_context=OpenSpotifyContainer("b","list2","Muzyka","album")
    assert list_order.context(nav) is None


@pytest.mark.parametrize("service",["tidal","spotify"])
def test_refresh_does_not_stack_the_same_playlist(service):
    nav=Navigator()
    nav.active=SessionId(service)
    intent=(OpenTidalContainer if service=="tidal" else OpenSpotifyContainer)("p","pid","Moja","playlist")
    apply=getattr(nav,"apply_"+service+"_container")
    for _ in range(3):
        apply(intent,"Moja",[Row("1","Utwór","track")],preferred_id="1")
    assert len(getattr(nav.session,service+"_history"))==1
    assert nav.session.model.selected_id=="1"
