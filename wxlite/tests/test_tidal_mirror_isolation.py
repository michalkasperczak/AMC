"""Native TIDAL owns a decoder separate from local files and podcasts."""

from amc_wx_lite.network_audio import retire_displaced_mirrors


class Router:
    def __init__(self) -> None:
        self.routes = {"files": object(), "podcasts": object(), "tidal": object()}
        self.disabled: list[str] = []
        self.event = None

    def disable(self, session: str) -> dict:
        self.disabled.append(session)
        return {}


def test_tidal_and_podcast_do_not_retire_each_others_mirrors() -> None:
    router = Router()
    retire_displaced_mirrors(router, "tidal.nativePlay", {})
    assert router.disabled == []
    retire_displaced_mirrors(router, "media.play", {"sessionId": "podcasts"})
    assert router.disabled == []
