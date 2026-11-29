"""ALAC compatibility for Sonos Roam 2 with the pinned pyatv 0.18.0.

pyatv 0.18.0 negotiates raw PCM for AirPlay 2. Sonos Roam 2 accepts that
session but plays silence. A verbatim ALAC frame fixes the tested receiver.
The patch is process-wide, but a ContextVar limits it to the selected stream.
"""

from __future__ import annotations

from contextvars import ContextVar
from importlib.metadata import version
from threading import Lock
from typing import Any


_alac_stream: ContextVar[bool] = ContextVar("amc_airplay_alac_stream", default=False)
_install_lock = Lock()


def needs_alac(config: Any) -> bool:
    """Target only the Sonos model verified with physical playback."""
    info = getattr(config, "device_info", None)
    model = getattr(info, "model_str", "")
    return isinstance(model, str) and model.strip().casefold() == "roam 2"


def alac_verbatim_stereo_s16le(pcm: bytes) -> bytes:
    """Wrap 352 stereo S16LE frames in an uncompressed ALAC frame."""
    if len(pcm) != 352 * 2 * 2:
        raise ValueError("Nieprawidłowa długość ramki AirPlay")
    big = bytearray(len(pcm))
    big[0::2] = pcm[1::2]
    big[1::2] = pcm[0::2]
    # 23 bits: stereo, zero flags, isNotCompressed=1; then big-endian samples.
    bits = ((0x100001 << (len(big) * 8)) | int.from_bytes(big, "big")) << 1
    return bits.to_bytes(len(big) + 3, "big")


def _install_patch() -> bool:
    """Install the narrow shim only for the exact bundled pyatv version."""
    if version("pyatv") != "0.18.0":
        return False
    from pyatv.protocols.raop.protocols.airplayv2 import AirPlayV2

    with _install_lock:
        if getattr(AirPlayV2, "_amc_alac_compat_installed", False):
            return True
        original_setup = AirPlayV2.setup_audio_stream
        original_packet = AirPlayV2.send_audio_packet

        async def setup_audio_stream(self, control_client_port: int) -> None:
            if not _alac_stream.get():
                return await original_setup(self, control_client_port)
            original_rtsp_setup = self.rtsp.setup

            async def setup_alac(*args, **kwargs):
                body = kwargs.get("body")
                if isinstance(body, dict) and "streams" in body:
                    body = {**body, "streams": [dict(item) for item in body["streams"]]}
                    body["streams"][0]["audioFormat"] = 0x40000
                    body["streams"][0]["ct"] = 2
                    kwargs["body"] = body
                return await original_rtsp_setup(*args, **kwargs)

            self.rtsp.setup = setup_alac
            try:
                return await original_setup(self, control_client_port)
            finally:
                self.rtsp.setup = original_rtsp_setup

        async def send_audio_packet(self, transport, rtp_header: bytes, audio: bytes):
            if _alac_stream.get():
                audio = alac_verbatim_stereo_s16le(audio)
            return await original_packet(self, transport, rtp_header, audio)

        AirPlayV2.setup_audio_stream = setup_audio_stream
        AirPlayV2.send_audio_packet = send_audio_packet
        AirPlayV2._amc_alac_compat_installed = True
    return True


async def stream_file(receiver: Any, source: Any, *, alac: bool) -> None:
    if not alac:
        await receiver.stream.stream_file(source)
        return
    if not _install_patch():
        from .airplay_adapter import AirPlayUnavailable
        raise AirPlayUnavailable("Ta wersja składnika AirPlay nie obsługuje głośnika Sonos Roam 2")
    token = _alac_stream.set(True)
    try:
        await receiver.stream.stream_file(source)
    finally:
        _alac_stream.reset(token)
