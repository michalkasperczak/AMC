"""Lokalne zbiory katalogu Polskiego Radia, osobne dla każdego profilu."""
from contextlib import closing
from pathlib import Path
import os
import re
import sqlite3
import tempfile
from urllib.parse import urlsplit
from urllib.request import build_opener, HTTPRedirectHandler

from .list_model import Row

VIEWS = {"Ctrl+L": ("library", "Biblioteka"), "Ctrl+U": ("favorites", "Ulubione"),
         "Ctrl+Q": ("queue", "Kolejka"), "Ctrl+P": ("lists", "Playlisty")}
TOGGLES = {"Ctrl+Shift+L": "library", "Ctrl+Shift+U": "favorites", "Ctrl+Shift+Q": "queue"}


def commands(row, parent, view):
    result = {"Escape": "Wróć o poziom wyżej" if parent else "Zamknij katalog",
              "F5": "Odśwież bieżącą listę"}
    if parent:
        result["Back"] = result["Escape"]
    for key, (kind, title) in VIEWS.items():
        if view != kind:
            result[key] = "Otwórz widok „" + title + "”"
    if row:
        result["Return"] = "Odtwórz odcinek" if row.service_kind == "prEpisode" else "Otwórz"
        result["Ctrl+C"] = "Skopiuj nazwę"
        if row.url:
            result["Ctrl+Shift+C"] = "Skopiuj link do strony"
        if row.service_kind != "prList":
            result["Alt+Return"] = "Pokaż właściwości"
        if row.service_kind in ("prSeries", "prEpisode"):
            result["Ctrl+Shift+U"] = "Dodaj do ulubionych lub usuń z ulubionych"
        if row.service_kind == "prSeries":
            result["Ctrl+Shift+L"] = "Dodaj serię do biblioteki lub usuń ją z biblioteki"
        if row.service_kind == "prEpisode":
            result["Left"] = "Podaj długość odcinka"
            if row.service_id:
                result["Ctrl+Shift+Q"] = "Dodaj do kolejki lub usuń z kolejki"
                result["Ctrl+Shift+P"] = "Wybierz lub utwórz playlistę i zmień przynależność odcinka"
                result["Ctrl+D"] = "Pobierz odcinek do wybranego folderu"
            else:
                result.pop("Return")
    result.update({"F1": "Pomoc klawiatury", "Ctrl+F1": "Pomoc kontekstowa",
                   "Ctrl+Shift+K": "Paleta poleceń", "Shift+F10": "Menu czynności"})
    return result


def audio_url(url):
    parsed = urlsplit(url or "")
    return (parsed.scheme == "https" and (parsed.hostname or "").endswith(".polskieradio.pl")
            and not parsed.username and not parsed.password)


class Collections:
    def __init__(self, path):
        self.path = path

    def _open(self):
        db = sqlite3.connect(self.path, timeout=0.25)
        db.execute("""CREATE TABLE IF NOT EXISTS items(
            position INTEGER PRIMARY KEY, shelf TEXT, id TEXT, title TEXT, kind TEXT,
            service TEXT, resource TEXT, page TEXT, parent TEXT, ticks INTEGER,
            detail TEXT, description TEXT, UNIQUE(shelf, id))""")
        return db

    def toggle(self, shelf, row):
        with closing(self._open()) as db, db:
            if db.execute("DELETE FROM items WHERE shelf=? AND id=?",
                          (shelf, row.item_id)).rowcount:
                return False
            db.execute("""INSERT INTO items VALUES(NULL,?,?,?,?,?,?,?,?,?,?,?)""",
                       (shelf, row.item_id, row.title, row.kind, row.service_kind,
                        row.service_id, row.url, row.parent_id, row.duration_ticks,
                        row.detail, row.description))
            return True

    def rows(self, shelf):
        with closing(self._open()) as db:
            if shelf == "lists":
                return [Row(name, name[5:], "playlist", service_kind="prList", service_id=name)
                        for name, in db.execute(
                            "SELECT DISTINCT shelf FROM items WHERE shelf LIKE 'list:%' ORDER BY shelf")]
            return [Row(key, title, kind, service_kind=service, service_id=resource,
                        url=page, parent_id=parent, duration_ticks=ticks, detail=detail,
                        description=description)
                    for _, _, key, title, kind, service, resource, page, parent, ticks, detail, description
                    in db.execute("SELECT * FROM items WHERE shelf=? ORDER BY position", (shelf,))
                    if service == "prSeries" or not resource or audio_url(resource)]


class _AudioRedirect(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        if not audio_url(newurl):
            raise ValueError("Niedozwolony adres audio")
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def filename(row):
    ext = Path(urlsplit(row.service_id).path).suffix.lower()
    stem = re.sub(r'[<>:"/\\|?*\x00-\x1f]', "-", row.title)[:115].strip(" .")
    return "Polskie Radio - " + (stem or "Odcinek") + (ext if ext in (".m4a", ".aac", ".ogg", ".wav") else ".mp3")


def download(row, target, opener=None):
    if not audio_url(row.service_id):
        raise ValueError("Nieprawidłowy adres")
    if target.exists():
        raise FileExistsError
    opener = opener or build_opener(_AudioRedirect())
    with opener.open(row.service_id, timeout=30) as response:
        mime = response.headers.get("Content-Type", "").split(";")[0].lower()
        if response.status != 200 or not (mime.startswith("audio/") or mime == "application/octet-stream"):
            raise ValueError("Brak nagrania")
        expected = int(response.headers.get("Content-Length", -1))
        temp = tempfile.NamedTemporaryFile(dir=target.parent, suffix=".part", delete=False)
        try:
            with temp:
                while data := response.read(128 * 1024):
                    temp.write(data)
                size = temp.tell()
                if not size or expected >= 0 and expected != size:
                    raise ValueError("Niepełne nagranie")
            # Windows rename nie zastępuje istniejącego pliku, również po wyścigu.
            if os.name == "nt":
                os.rename(temp.name, target)
            else:
                os.link(temp.name, target)
        finally:
            Path(temp.name).unlink(missing_ok=True)
    return target.name
