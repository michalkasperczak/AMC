from types import SimpleNamespace as NS
from amc_wx_lite import gui as g
from amc_wx_lite.list_model import Row
from amc_wx_lite.recognition_actions import select_catalog_match

def test_local_status():
    log=[]
    s=g.NativeStatusBar(NS(SetStatusText=lambda t,i:log.append(t)))
    s.show('Radio, około 128 kb/s, 48 kHz')
    assert log==['Radio, 128 kilobitów na sekundę, 48 kHz']
    s.detailed=True
    s.show('Radio, około 128 kb/s, 48 kHz')
    assert 'około' in log[-1]
    assert g.concise_parameters('około 128 osób')=='około 128 osób'

def test_album_left():
    row=Row("one","Album","album",artist_name="Don McLean",duration_ticks=2180*10000000)
    for f in (g.LiteFrame._announce_spotify_information,g.LiteFrame._announce_tidal_information):
        said=[]
        stub=NS(announcer=NS(say=said.append))
        f(stub,row,('duration','artist'))
        assert said==['36:20']
        stub._detailed_hints=True
        f(stub,row,('duration','artist'))
        assert said[-1]=='36:20, Don McLean'

def test_spotify_fallback_album():
    sent=[]
    def find(query):
        sent.append(query)
        return {'heading':'Test','items':[dict(kind='track', id='spotify-track-1',externalId='test123',title='Snieg',artist='Malgorzata',relatedAlbumTitle='ABC' if len(sent)>1 else 'XYZ',relatedAlbumExternalId='abc')]}
    entry=dict(title='Śnieg',artist='Małgorzata',album='ABC')
    frame=NS(client=NS(spotify_search=find),_recognition_query=g.LiteFrame._recognition_query)
    match=g.LiteFrame._resolve_recognition_match(frame,entry,'spotify')
    assert match and match['albumTitle']=='ABC'
    assert sent==['Małgorzata Śnieg','track:"Śnieg" artist:"Małgorzata" album:"ABC"']
    assert g.LiteFrame._resolve_recognition_match(frame,entry,'spotify')
    assert len(sent)==3

def test_version_and_ambiguity():
    entry=dict(title="Nie pada śnieg",artist="Małgorzata")
    c=dict(entry,service="spotify",serviceId="aa")
    assert select_catalog_match(entry,[dict(c,title="Nie pada śnieg - Live")]) is None
    assert select_catalog_match(entry,[c,dict(c,serviceId="ab")]) is None
    assert select_catalog_match(entry,[dict(c,artist="Malgorzata")])
    assert not select_catalog_match(dict(entry,title="Zamek"),[dict(c,title="Podzamek")])
