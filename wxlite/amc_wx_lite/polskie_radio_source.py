"""Publiczny katalog podcastów Polskiego Radia, bez zależności od wx.

Serwis nie udostępnia udokumentowanego API. Odczytujemy wyłącznie dane
publicznych stron; nie zgadujemy adresów plików audio ani pustych kanałów RSS.
"""

from __future__ import annotations

import html
import json
import re
import time
import urllib.parse
import urllib.request
from dataclasses import dataclass
from html.parser import HTMLParser

from .list_model import Row

BASE = "https://www.polskieradio.pl"
_SCRIPT = re.compile(r"self\.__next_f\.push\((\[[\s\S]*?\])\)</script>")
_OBJECT = re.compile(r'\{"id":"[0-9a-fA-F-]{36}","title":')
_SLUG = re.compile(r"^[a-z0-9][a-z0-9-]*$")
_CATEGORIES = (
    ("jedynka", "Podcasty z audycji"),
    ("polskie-radio", "Podcasty oryginalne"),
    ("dla-dzieci", "Dla dzieci"),
    ("publicystyka", "Publicystyka"),
    ("true-crime", "True crime"),
    ("historia", "Historia"),
    ("spoleczenstwo", "Społeczeństwo"),
    ("audiobooki", "Audiobooki"),
    ("sluchowiska", "Słuchowiska"),
    ("powiesci-radiowe", "Powieści radiowe"),
    ("muzyka", "Muzyka"),
    ("kultura", "Kultura"),
    ("reportaze", "Reportaże"),
    ("ekologia", "Ekologia"),
    ("folk", "Folk"),
    ("international", "International"),
)
_STATIONS = (
    ("jedynka", "Jedynka"), ("dwojka", "Dwójka"),
    ("trojka", "Trójka"), ("czworka", "Czwórka"),
    ("polskie-radio-24", "Polskie Radio 24"),
    ("polskie-radio-dzieciom", "Polskie Radio Dzieciom"),
    ("polskie-radio-chopin", "Polskie Radio Chopin"),
    ("polskie-radio-dla-ukrainy", "Polskie Radio dla Ukrainy"),
    ("polskie-radio-dla-zagranicy-pl", "Polskie Radio dla Zagranicy"),
)


class PolskieRadioError(RuntimeError):
    """Błąd z komunikatem przeznaczonym dla użytkownika."""


def _text(value: object) -> str:
    return " ".join(html.unescape(value).split()) if isinstance(value, str) else ""


def _path(slug: str) -> str:
    if not _SLUG.fullmatch(slug):
        raise PolskieRadioError("Nieprawidłowy adres podcastu")
    return slug


def _objects(document: str) -> list[dict]:
    """Odczytaj pełne obiekty JSON z ramek Next Flight bez wykonywania JS."""
    result: list[dict] = []
    seen: set[tuple[str, str]] = set()
    decoder = json.JSONDecoder()
    for script in _SCRIPT.finditer(document):
        try:
            frame = json.loads(script.group(1))
        except ValueError:
            continue
        if not isinstance(frame, list) or len(frame) < 2 or not isinstance(frame[1], str):
            continue
        payload = frame[1]
        for match in _OBJECT.finditer(payload):
            try:
                obj, _ = decoder.raw_decode(payload, match.start())
            except ValueError:
                continue
            if not isinstance(obj, dict):
                continue
            key = (str(obj.get("id", "")), str(obj.get("slug", "")))
            if key not in seen:
                seen.add(key)
                result.append(obj)
    return result


def root_rows() -> list[Row]:
    return [
        Row("pr:top", "Najczęściej słuchane", "folder", service_kind="prTop"),
        Row("pr:stations", "Według anteny", "folder", service_kind="prStations"),
        Row("pr:categories", "Według kategorii", "folder", service_kind="prCategories"),
    ]


class _Links(HTMLParser):
    def __init__(self) -> None:
        super().__init__()
        self.links: list[tuple[str, str]] = []
        self._active: list[tuple[str, list[str]]] = []

    def handle_starttag(self, tag: str, attrs: list[tuple[str, str | None]]) -> None:
        if tag == "a":
            self._active.append((dict(attrs).get("href") or "", []))

    def handle_data(self, data: str) -> None:
        for _, chunks in self._active:
            chunks.append(data)

    def handle_endtag(self, tag: str) -> None:
        if tag == "a" and self._active:
            href, chunks = self._active.pop()
            self.links.append((href, _text("".join(chunks))))


def _links(document: str) -> list[tuple[str, str]]:
    parser = _Links()
    parser.feed(document)
    return parser.links


def _navigation_rows(document: str, *, stations: bool) -> list[Row]:
    links = _links(document)
    found: list[tuple[str, str]] = []
    started = False
    stop_slugs: set[str] = set()
    if not stations:
        stop_slugs = {
            str(obj.get("slug") or "").removeprefix("/podcasty/")
            for obj in _objects(document)
            if obj.get("type") == "podcast"
        }
    for href, name in links:
        parts = href.strip("/").split("/")
        if not stations and href.removeprefix("/podcasty/") in stop_slugs and started:
            break
        if len(parts) != 2 or parts[0] != "podcasty" or not _SLUG.fullmatch(parts[1]):
            if started and stations:
                break
            continue
        slug = parts[1]
        if stations:
            if not started and not (slug == "jedynka" and name == "Jedynka"):
                continue
            started = True
        else:
            started = True
        if name and len(name) <= 65 and (slug, name) not in found:
            found.append((slug, name))
    if stations:
        if len(found) < 4:
            found = list(_STATIONS)
        kind = "station"
    else:
        if len(found) < 6:
            found = list(_CATEGORIES)
        kind = "category"
    return [Row(f"pr:{kind}:{slug}", name, "folder", url=f"{BASE}/podcasty/{slug}", service_id=slug, service_kind="prStation" if stations else "prCategory") for slug, name in found]


def station_rows(document: str | None = None) -> list[Row]:
    if document is not None:
        return _navigation_rows(document, stations=True)
    return [Row(f"pr:station:{slug}", name, "folder", url=f"{BASE}/podcasty/{slug}", service_id=slug, service_kind="prStation") for slug, name in _STATIONS]


def category_rows(document: str | None = None) -> list[Row]:
    if document is not None:
        return _navigation_rows(document, stations=False)
    return [Row(f"pr:category:{slug}", name, "folder", url=f"{BASE}/podcasty/{slug}", service_id=slug, service_kind="prCategory") for slug, name in _CATEGORIES]


def series_rows(document: str, *, top: bool = False) -> list[Row]:
    found = []
    for obj in _objects(document):
        if top:
            if obj.get("label") != "Top10" or obj.get("type") != "podcast":
                continue
        elif "generateRss" not in obj:
            continue
        slug = str(obj.get("slug") or "").removeprefix("/podcasty/")
        if not _SLUG.fullmatch(slug):
            continue
        title = _text(obj.get("title"))
        if not title:
            continue
        station = obj.get("station") or obj.get("brand")
        if isinstance(station, dict):
            station = station.get("name") or station.get("title")
        detail = _text(station)
        found.append(Row(
            f"pr:series:{obj['id']}", title, "podcast",
            url=f"{BASE}/podcasty/{slug}", detail=detail,
            service_id=slug, service_kind="prSeries",
            description=_text(obj.get("description")),
        ))
    if top:
        return found[:10]
    return found


def episode_rows(document: str, series_slug: str) -> list[Row]:
    _path(series_slug)
    objects = _objects(document)
    series = next((o for o in objects if o.get("slug") == series_slug and "generateRss" in o), None)
    if series is None:
        raise PolskieRadioError("Nie udało się odczytać podcastu ze strony Polskiego Radia")
    series_id = series.get("id")
    found = []
    for obj in objects:
        if obj.get("podcastId") != series_id:
            continue
        slug = obj.get("slug")
        if not isinstance(slug, str) or not _SLUG.fullmatch(slug):
            continue
        audio = obj.get("audioContentUrl")
        parsed = urllib.parse.urlparse(audio if isinstance(audio, str) else "")
        safe_audio = parsed.scheme == "https" and parsed.hostname and parsed.hostname.endswith(".polskieradio.pl")
        title = _text(obj.get("title"))
        if not title:
            continue
        duration = obj.get("audioDuration")
        seconds = float(duration) if isinstance(duration, (int, float)) and not isinstance(duration, bool) else 0.0
        published = _text(obj.get("publishDate"))[:10]
        found.append(Row(
            f"pr:episode:{obj['id']}", title, "episode",
            url=f"{BASE}/podcasty/{series_slug}/{slug}",
            detail=published,
            service_id=audio if safe_audio else None,
            service_kind="prEpisode", parent_id=f"pr:series:{series_id}",
            duration_ticks=int(max(0, seconds) * 10_000_000),
            description=_text(obj.get("description")),
            activation_message=None if safe_audio else "Ten odcinek nie ma dostępnego pliku audio",
        ))
    return found


@dataclass
class PolskieRadioSource:
    ttl_seconds: int = 15 * 60

    def __post_init__(self) -> None:
        self._cache: dict[str, tuple[float, str]] = {}

    def fetch(self, path: str, *, refresh: bool = False) -> str:
        if path != "/":
            parts = path.strip("/").split("/")
            if not parts or parts[0] != "podcasty" or not all(_SLUG.fullmatch(p) for p in parts[1:]):
                raise PolskieRadioError("Nieprawidłowy adres katalogu")
        now = time.time()
        cached = self._cache.get(path)
        if cached and not refresh and now - cached[0] < self.ttl_seconds:
            return cached[1]
        request = urllib.request.Request(BASE + path, headers={"User-Agent": "AMC/1.0 (public podcast catalogue)", "Accept": "text/html"})
        try:
            with urllib.request.urlopen(request, timeout=20) as response:
                if response.url.split("/", 3)[:3] != BASE.split("/", 3)[:3]:
                    raise PolskieRadioError("Strona przekierowała poza Polskie Radio")
                raw = response.read(8 * 1024 * 1024 + 1)
        except (OSError, ValueError) as error:
            raise PolskieRadioError(f"Nie udało się pobrać katalogu Polskiego Radia: {error}") from error
        if len(raw) > 8 * 1024 * 1024:
            raise PolskieRadioError("Strona katalogu jest zbyt duża")
        document = raw.decode("utf-8", errors="replace")
        self._cache[path] = (now, document)
        return document

    def load(self, kind: str, slug: str = "", *, refresh: bool = False) -> list[Row]:
        if kind == "root":
            return root_rows()
        if kind == "stations":
            return station_rows(self.fetch("/podcasty/jedynka", refresh=refresh))
        if kind == "categories":
            return category_rows(self.fetch("/", refresh=refresh))
        if kind == "top":
            return series_rows(self.fetch("/", refresh=refresh), top=True)
        if kind in ("station", "category"):
            return series_rows(self.fetch(f"/podcasty/{_path(slug)}", refresh=refresh))
        if kind == "series":
            return episode_rows(self.fetch(f"/podcasty/{_path(slug)}", refresh=refresh), slug)
        raise PolskieRadioError("Nieznany widok katalogu Polskiego Radia")
