"""Private backup URLs for local playback. A saved empty override disables suggestions."""
from urllib.parse import urlsplit

ADD_LABEL = "Dodaj stację z opcjonalnym adresem zapasowym"
EDIT_LABEL = "Zmień nazwę lub adresy stacji"
EDIT_HELP = EDIT_LABEL + ". Możesz zamienić adres główny z zapasowym. Plany nagrań używają głównego."

# Match only exact audio endpoints. Never apply the audio stream to video or a regional feed.
_PAIRS = {
    f"https://stream{server}.polskieradio.pl/{slug}/{slug}.sdp/playlist.m3u8":
        f"http://{host}.polskieradio.pl:{port}/;.mp3"
    for server, slug, host, port in (
        (11, "pr1", "mp3", 8900), (12, "pr2", "stream3", 8902),
        (13, "pr3", "mp3", 8904), (14, "pr4", "stream3", 8906), (15, "pr24", "stream3", 8080),
    )
}
_SUGGESTED = {**_PAIRS, **{v: k for k, v in _PAIRS.items()}}


def valid_backup(url: str) -> bool:
    try:
        parts = urlsplit(url)
        return bool(
            len(url) <= 8192 and parts.scheme in ("http", "https")
            and parts.hostname and parts.username is None and parts.password is None
            and parts.port != 0 and not any(c.isspace() or ord(c) < 32 for c in url)
            and "\\" not in url
        )
    except ValueError:
        return False


def read_backups(raw: object) -> dict[str, str]:
    if not isinstance(raw, dict):
        return {}
    return {key: value for key, value in raw.items()
            if isinstance(key, str) and key and isinstance(value, str)
            and (not value or valid_backup(value))}


def backup_for(state, station_id: str, url: str) -> str:
    saved = getattr(state, "radio_backup_urls", {})
    value = saved.get(station_id, _SUGGESTED.get(url, ""))
    return value if value != url and valid_backup(value) else ""


def playback_args(frame, item_id: str, url: str) -> dict[str, str]:
    backup = backup_for(getattr(frame, "state", None), item_id, url)
    explicit = item_id in getattr(getattr(frame, "state", None), "radio_backup_urls", {})
    return {"backup_url": backup} if backup or explicit else {}


def save_backup(frame, station_id: str, url: str, value: str | None) -> bool:
    if value is None:
        return True
    if not station_id:
        return not value
    previous = frame.state.radio_backup_urls
    current = dict(previous)
    if value or url in _SUGGESTED:
        current[station_id] = value
    else:
        current.pop(station_id, None)
    if current == previous:
        return True
    frame.state.radio_backup_urls = current
    try:
        frame.store.save(frame.state)
    except (OSError, ValueError, TypeError):
        frame.state.radio_backup_urls = previous
        return False
    return True
