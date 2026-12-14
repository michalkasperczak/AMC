from amc_wx_lite.cast_media import stream_mime, cast_source
from amc_wx_lite.airplay_pcm import Pcm
from amc_wx_lite.mirror_airplay import ffmpeg_command
from email.message import Message
from contextlib import nullcontext
from types import SimpleNamespace
import asyncio
import io


def test_pcm_preserves_samples_and_only_pads_last_frame():
    async def check():
        pcm = Pcm(io.BytesIO(bytes(range(16))))
        assert await pcm.readframes(3) == bytes(range(12))
        assert await pcm.readframes(3) == bytes(range(12,16)) + bytes(8)
        assert not await pcm.readframes(3)
    asyncio.run(check())
    args = ffmpeg_command("ffmpeg", "song.flac", 0)
    assert "mp3" not in args and "pcm_s16le" in args


def test_cast_station_type_and_redirect():
    url = "https://example.invalid/live"
    assert cast_source(url+".m3u8?id=2")[1] == "application/vnd.apple.mpegurl"
    for mime, expected in (("audio/aacp","audio/aac"), ("audio/x-flac","audio/flac"),
                           ("application/octet-stream","application/vnd.apple.mpegurl")):
        def probe(req, timeout):
            assert req.method == "HEAD"
            headers = Message()
            headers["Content-Type"] = mime
            return nullcontext(SimpleNamespace(headers=headers, geturl=lambda: url+".m3u8"))
        assert stream_mime(url, "audio/mpeg", probe=probe) == expected


def test_only_station_lists_offer_speaker_selection():
    from amc_wx_lite.shortcuts import Action, Chord, resolve, _help_entries
    for session, flag, action in (
        ("wiim_session", "wiim_streams", Action.PLAY_ON_WIIM_SPEAKER),
        ("sonos_session", "sonos_own_streams", Action.PLAY_ON_SONOS_SPEAKER)
    ):
        for player, station in ((False, True), (False, False), (True, True)):
            result = resolve(Chord("Right"), player_view=player, radio_session=False,
                             **{session:True,flag:station})
            assert result is (action if station and not player else None)
        assert any(entry[2] is action and "głośniku" in entry[1] for entry in _help_entries())
