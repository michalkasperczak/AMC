"""Behavior tests for the Sonos Roam 2 AirPlay 2 compatibility shim."""

from __future__ import annotations

import asyncio
from types import SimpleNamespace
import unittest
from unittest.mock import patch

from amc_wx_lite import airplay_alac_compat as compat


class AlacFrameTests(unittest.TestCase):
    def test_frame_preserves_stereo_pcm_and_has_verbatim_header(self):
        pcm = bytes(range(256)) * 5 + bytes(range(128))
        frame = compat.alac_verbatim_stereo_s16le(pcm)
        self.assertEqual(len(frame), 1411)
        self.assertEqual(frame[:3], bytes((0x20, 0, 0x02)))
        bits = int.from_bytes(frame, "big") >> 1
        self.assertEqual(bits >> (len(pcm) * 8), 0x100001)
        big = (bits & ((1 << (len(pcm) * 8)) - 1)).to_bytes(len(pcm), "big")
        little = bytearray(len(pcm))
        little[0::2] = big[1::2]
        little[1::2] = big[0::2]
        self.assertEqual(bytes(little), pcm)

    def test_wrong_size_rejected(self):
        with self.assertRaises(ValueError):
            compat.alac_verbatim_stereo_s16le(b"\0" * 1407)

    def test_only_verified_roam_model_is_selected(self):
        self.assertTrue(compat.needs_alac(SimpleNamespace(
            device_info=SimpleNamespace(model_str="Roam 2"))))
        self.assertFalse(compat.needs_alac(SimpleNamespace(
            device_info=SimpleNamespace(model_str="Denon Home 200"))))
        self.assertFalse(compat.needs_alac(SimpleNamespace()))


class StreamContextTests(unittest.IsolatedAsyncioTestCase):
    async def test_alac_context_is_scoped_to_one_stream_and_cleared(self):
        seen = []

        async def fake_stream(source):
            await asyncio.sleep(0)
            seen.append((source, compat._alac_stream.get()))

        receiver = SimpleNamespace(stream=SimpleNamespace(stream_file=fake_stream))
        with patch.object(compat, "_install_patch", return_value=True):
            await asyncio.gather(
                compat.stream_file(receiver, "sonos", alac=True),
                compat.stream_file(receiver, "other", alac=False),
            )
        self.assertCountEqual(seen, [("sonos", True), ("other", False)])
        self.assertFalse(compat._alac_stream.get())


if __name__ == "__main__":
    unittest.main()
