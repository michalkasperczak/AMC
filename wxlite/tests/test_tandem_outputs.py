from types import SimpleNamespace
import asyncio
import json
import sys
import threading
from amc_wx_lite import tandem_outputs as t
from amc_wx_lite.network_output_cycle import NetworkOutputChoice

def devices():
    return t.parse_scan({"keys":["a"*16,"b"*16], "speakers":["Salon, UPnP","Salon, UPnP"]})


def test_device_identity_and_validation():
    a,b=devices()
    assert a.name != b.name and "tandem/" not in str(a)
    both=a.device_id+"+"+"b"*16
    assert t.group(both,[b,a]).name==a.name+" oraz "+b.name
    assert t.overlaps(both,b.device_id)
    assert t.group(both,[a]) is None
    assert t.group(both+"+"+"b"*16,[a,b]) is None
    assert not t.overlaps("external",a.device_id)


def test_success_ranks_only_same_profile(tmp_path):
    owner=SimpleNamespace(store=SimpleNamespace(path=tmp_path/"state.json"))
    a,b=devices()
    items=[NetworkOutputChoice("airplay:"+d.device_id,d.name) for d in (a,b)]
    t.remember(owner, items[1].device_id)
    assert t.preferred(owner,items)[0]==items[1]
    assert "Salon" not in t._preferences(owner).read_text()
    assert list(t.preferred(None,items))==items


def test_isolated_pcm_and_rediscovery(monkeypatch,tmp_path):
    # Simulate the transport and a finite decoder. No local or network playback.
    real=asyncio.create_subprocess_exec
    output=tmp_path/"frames"
    script="""import sys,json
print(json.dumps({'keys':['b'*16,'a'*16],'speakers':['B','A']}),flush=True)
i=json.loads(sys.stdin.buffer.readline())
assert i==[0,[1]],i
print(json.dumps('playing'),flush=True)
data=sys.stdin.buffer.read()
open(sys.argv[1],'wb').write(data)
"""
    async def launch(*args,**kw):
        kw.pop("creationflags",None)
        if args[-1]=="--pcm":
            return await real(sys.executable,"-c",script,str(output),**kw)
        return await real(sys.executable,"-c","import sys;sys.stdout.buffer.write(b'x'*3529)",**kw)
    monkeypatch.setattr(asyncio,"create_subprocess_exec",launch)
    route=SimpleNamespace(stopped=False,device=devices()[0],volume=23,ready=threading.Event(),
                          ffmpeg="decoder",source="track")
    asyncio.run(t.stream(route,0,lambda *_:["decode"]))
    assert route.ready.is_set()
    data=output.read_bytes()
    assert data.endswith(bytes([23])+b"x"*3528+bytes([23])+b"x"+bytes(3527))
    assert len(data)%3529==0
