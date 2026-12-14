"""AirTandem receivers for an explicit AMC session. Never capture the desktop."""
from __future__ import annotations

import asyncio
import json
from pathlib import Path
import re
import subprocess
import threading
import time

from .airplay_adapter import AirPlayDevice, AirPlayUnavailable

HELPER = Path(__file__).resolve().parents[2] / "host" / "amc_app_audio.exe"
PREFIX = "tandem/"
_lock = threading.Lock()
_snapshot = ()
_updated = 0.0


def parse_scan(msg):
    keys, names = msg["keys"], msg["speakers"]
    if len(keys) != len(names) or len(set(keys)) != len(keys):
        raise ValueError()
    result = []
    for i, (key, name) in enumerate(zip(keys, names)):
        if not re.fullmatch("[0-9a-f]{16}", key) or not isinstance(name, str) or not name.strip():
            raise ValueError()
        suffix = f", numer {names[:i].count(name)+1}" if names.count(name) > 1 else ""
        result.append(AirPlayDevice(PREFIX + key, " ".join(name.split()) + suffix + ", AirTandem"))
    return tuple(result)


def scan(refresh=False):
    global _updated, _snapshot
    if not HELPER.is_file():
        return ()
    with _lock:
        if not refresh and time.monotonic() - _updated < 45:
            return _snapshot
        try:
            raw = subprocess.run([str(HELPER), "--pcm"], input=b"", stdout=subprocess.PIPE,
                                 stderr=subprocess.DEVNULL, timeout=9, check=True,
                                 creationflags=subprocess.CREATE_NO_WINDOW)
            _snapshot = parse_scan(json.loads(raw.stdout.splitlines()[0]))
            _updated = time.monotonic()
            return _snapshot
        except (OSError, subprocess.SubprocessError, ValueError, LookupError, TypeError):
            return ()


def group(device_id, devices):
    if not device_id.startswith(PREFIX):
        return next((d for d in devices if d.device_id == device_id), None)
    keys = device_id[len(PREFIX):].split("+")
    by_key = {d.device_id: d for d in devices}
    if not 1 <= len(keys) <= 8 or len(set(keys)) != len(keys):
        return None
    try:
        labels = [by_key[PREFIX + k].name for k in keys]
    except KeyError:
        return None
    return AirPlayDevice(device_id, " oraz ".join(labels))


def overlaps(left, right):
    if left.startswith(PREFIX) and right.startswith(PREFIX):
        return bool(set(left[len(PREFIX):].split("+")) & set(right[len(PREFIX):].split("+")))
    return left == right


def display(device):
    return device.name if device.device_id.startswith(PREFIX) else "AirPlay: " + device.name


async def stream(route, position, command):
    # A separate process receives only PCM decoded from this session's material.
    # No app PID, credential or source URL is passed to the receiver helper.
    if route.stopped:
        return
    route.loop = asyncio.get_running_loop()
    route.task = asyncio.current_task()
    helper = decoder = None
    options = dict(stderr=subprocess.DEVNULL, stdout=subprocess.PIPE,
                   creationflags=subprocess.CREATE_NO_WINDOW)
    try:
        helper = await asyncio.create_subprocess_exec(str(HELPER), "--pcm",
                                                      stdin=subprocess.PIPE, **options)
        devices = parse_scan(json.loads(await asyncio.wait_for(helper.stdout.readline(), 9)))
        if route.stopped:
            return
        if not group(route.device.device_id, devices):
            raise AirPlayUnavailable("Wybrany głośnik jest niedostępny.")
        ids = [d.device_id for d in devices]
        indices = [ids.index(PREFIX+k) for k in route.device.device_id[len(PREFIX):].split("+")]
        helper.stdin.write((json.dumps([0, indices])+"\n").encode())
        await helper.stdin.drain()
        # Feed silence during negotiation so HTTP receivers can start consuming.
        helper.stdin.transport.set_write_buffer_limits(high=14116)
        reply = asyncio.create_task(helper.stdout.readline())
        try:
            async with asyncio.timeout(23):
                while not reply.done():
                    helper.stdin.write(bytes(3529))
                    await helper.stdin.drain()
                    await asyncio.sleep(.02)
                state = json.loads(reply.result())
                if state == "duplicate":
                    raise AirPlayUnavailable("Wybierz jeden protokół dla każdego głośnika.")
                if state != "playing":
                    raise AirPlayUnavailable("Nie udało się połączyć z głośnikiem.")
        finally:
            reply.cancel()
        decoder = await asyncio.create_subprocess_exec(*command(route.ffmpeg, route.source, position),
                                                       stdin=subprocess.DEVNULL, **options)
        while not route.stopped:
            try:
                block = await asyncio.wait_for(decoder.stdout.readexactly(3528), 12)
            except asyncio.IncompleteReadError as ex:
                block = ex.partial
                if not block:
                    if await decoder.wait() or not route.ready.is_set():
                        raise IOError()
                    break
            volume = 30 if route.volume is None else min(100, max(0, int(route.volume)))
            helper.stdin.write(bytes([volume])+block.ljust(3528, b"\0"))
            await asyncio.wait_for(helper.stdin.drain(), 5)
            route.ready.set()
    finally:
        if helper and helper.stdin:
            helper.stdin.close()
        for child in (decoder, helper):
            if child and child.returncode is None:
                if child is decoder:
                    child.kill()
                try:
                    await asyncio.wait_for(child.communicate(), 1.5)
                except (TimeoutError, BrokenPipeError, ConnectionResetError):
                    if child.returncode is None:
                        child.kill()
                    await child.wait()

def _preferences(owner):
    path = getattr(getattr(owner, "store", None), "path", None)
    if path:
        return Path(path).with_name("preferred-receivers.json")


def preferred(owner, devices):
    import hashlib
    path = _preferences(owner)
    if not path:
        return devices
    try:
        order = json.loads(path.read_text(encoding="utf-8"))
        if not isinstance(order, list):
            return devices
        def rank(device):
            key = hashlib.sha256(device.device_id.encode()).hexdigest()
            return order.index(key) if key in order else len(order)
        return tuple(sorted(devices, key=rank))
    except (OSError, ValueError):
        return devices


def remember(owner, target):
    """Rank successful methods first without automatically sending any audio."""
    import hashlib
    path = _preferences(owner)
    if not path or not target or not target.startswith(("cast:", "airplay:")):
        return
    ids = [target]
    if target.startswith("airplay:tandem/"):
        ids = ["airplay:tandem/" + k for k in target.split("/", 1)[1].split("+")]
    keys = [hashlib.sha256(i.encode()).hexdigest() for i in ids]
    try:
        old = json.loads(path.read_text(encoding="utf-8"))
        if isinstance(old, list):
            keys.extend(x for x in old if isinstance(x, str) and re.fullmatch("[0-9a-f]{64}", x) and x not in keys)
    except (OSError, ValueError):
        pass
    try:
        tmp = path.with_suffix(".tmp")
        tmp.write_text(json.dumps(keys[:64]), encoding="utf-8")
        tmp.replace(path)
    except OSError:
        pass


def share_scan(msg):
    global _snapshot, _updated
    if "keys" in msg and _lock.acquire(blocking=False):
        try:
            _snapshot = parse_scan(msg)
            _updated = time.monotonic()
        finally:
            _lock.release()
