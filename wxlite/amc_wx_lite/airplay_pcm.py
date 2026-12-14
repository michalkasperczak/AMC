"""Adapt only AMC FFmpeg PCM pipes to the pinned RAOP source interface."""
import asyncio
import threading
from importlib.metadata import version

_gate = threading.Lock()


class Pcm:
    sample_rate = 44100
    channels = 2
    sample_size = 2
    duration = 0

    def __init__(self, pipe):
        self.pipe = pipe

    async def get_metadata(self):
        from pyatv.interface import MediaMetadata
        return MediaMetadata()

    async def readframes(self, nframes):
        if nframes <= 0:
            return b""
        size = nframes * self.channels * self.sample_size
        chunk = await asyncio.to_thread(self.pipe.read, size)
        if not chunk:
            return b""
        if len(chunk) % 4:
            raise ValueError("Niepełna próbka stereo AirPlay")
        return chunk.ljust(size, b"\x00")

    async def close(self):
        # The route owns FFmpeg and closes stdout after killing the producer.
        pass


def pcm_pipe(pipe):
    import pyatv.protocols.raop as raop
    if version("pyatv") != "0.18.0":
        raise RuntimeError("Niezgodna wersja składnika AirPlay")
    with _gate:
        original = raop.open_source
        if not getattr(original, "_amc_pcm", False):
            async def open_source(source, sample_rate, channels, sample_size):
                if not isinstance(source, Pcm):
                    return await original(source, sample_rate, channels, sample_size)
                if (sample_rate, channels, sample_size) != (44100, 2, 2):
                    raise ValueError("Odbiornik wymaga innego formatu AirPlay")
                return source
            open_source._amc_pcm = True
            raop.open_source = open_source
    return Pcm(pipe)
