"""Local Spotify Soloist bootstrap, separate from Spotify catalog OAuth.

Soloist is downloaded by the user from Spotify. AMC never redistributes it or
puts its API key into the normal profile, logs, or diagnostic output.
"""

from __future__ import annotations

import json
import os
import re
import subprocess
import threading
import sys
import time
from dataclasses import dataclass
from pathlib import Path

from .release_profile import ReleaseProfile, current_profile
from .tidalapi_session_store import WindowsCredentialStore


class SoloistSetupError(Exception):
    """An error safe to show to the user without leaking subprocess output."""


@dataclass(frozen=True)
class SoloistSetup:
    executable: Path
    data_directory: Path
    key_saved: bool


def soloist_credential_target(profile: ReleaseProfile) -> str:
    return f"{profile.credential_namespace}.SpotifySoloistApiKey.v1"


_QUALITY_PREFS = {
    "audio.play_bitrate_enumeration": "5",
    "audio.play_bitrate_non_metered_enumeration": "5",
    "audio.play_bitrate_non_metered_migrated": "true",
}


def request_lossless_quality(data_directory: Path) -> None:
    """Ask Soloist for its highest music tier before it starts.

    These engine preferences are not a guarantee of the delivered codec. The
    user's plan, track availability and network can lower the actual tier.
    """
    settings = data_directory / "settings"
    prefs_files = [settings / "prefs"]
    users = settings / "Users"
    try:
        if users.is_dir():
            prefs_files.extend(
                folder / "prefs" for folder in users.iterdir() if folder.is_dir()
            )
        for path in prefs_files:
            lines = path.read_text(encoding="utf-8").splitlines() if path.is_file() else []
            lines = [
                line for line in lines
                if line.split("=", 1)[0] not in _QUALITY_PREFS
            ]
            path.parent.mkdir(parents=True, exist_ok=True)
            temporary = path.with_suffix(".amc.tmp")
            temporary.write_text(
                "\n".join([*lines, *(f"{key}={value}" for key, value in _QUALITY_PREFS.items())])
                + "\n",
                encoding="utf-8",
            )
            temporary.replace(path)
    except (OSError, UnicodeError):
        raise SoloistSetupError(
            "Nie można ustawić żądanej jakości Lossless w Soloist."
        ) from None



def _verify_publisher(executable: Path) -> None:
    """Fail closed before handing a credential to a user-selected binary."""
    shell = Path(os.environ["SystemRoot"]) / "System32/WindowsPowerShell/v1.0/powershell.exe"
    script = (
        "$ErrorActionPreference = 'Stop'; "
        "$s = Get-AuthenticodeSignature -LiteralPath $env:AMC_SOLOIST_PATH; "
        "if ($s.Status -ne 'Valid' -or "
        "$s.SignerCertificate.GetNameInfo('SimpleName',$false) -ne 'Spotify AB') {exit 1}"
    )
    try:
        result = subprocess.run(
            [str(shell), "-NoProfile", "-NonInteractive", "-Command", script],
            env={**os.environ, "AMC_SOLOIST_PATH": str(executable),
                 "PSModulePath": str(shell.parent / "Modules")}, timeout=15,
            stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL,
            creationflags=subprocess.CREATE_NO_WINDOW,
        )
        if result.returncode == 0:
            return
    except (OSError, subprocess.TimeoutExpired):
        pass
    raise SoloistSetupError("Nie potwierdzono podpisu Spotify AB. Klucza nie przekazano.")


class _DecoderReport:
    """Only keep validated parameters of the last decoder, never raw log text."""

    _codecs = {
        "flac": "FLAC, bezstratny", "vorbis": "Vorbis, stratny",
        "ogg vorbis": "Vorbis, stratny", "ogg_vorbis": "Vorbis, stratny",
        "aac": "AAC, stratny", "mp3": "MP3, stratny", "opus": "Opus, stratny",
    }

    def __init__(self) -> None:
        self.text = ""

    def consume(self, pipe) -> None:
        codec = None
        remaining = 0
        with pipe:
            while line := pipe.readline(4096):
                if b"Opening sink for playback." in line:
                    remaining, codec, self.text = 12, None, ""
                    continue
                if not remaining:
                    continue
                remaining -= 1
                field = re.search(rb"\bcodec:\s*([a-zA-Z_ ]{1,32})\s*$", line)
                if field:
                    codec = self._codecs.get(field[1].decode("ascii").strip().lower())
                    if codec:
                        self.text = "Ostatni odczyt dekodera Soloist. " + codec + "."
                    continue
                rate = re.search(rb"\bbitrate:\s*(\d{1,8}) bits/s\s*$", line)
                if codec and rate:
                    bps = int(rate[1])
                    if 1000 <= bps <= 10000000:
                        number = f"{bps / 1000:g}".replace(".", ",")
                        self.text += f" {number} kb/s."
                    else:
                        self.text += " Przepływność niedostępna."
                    codec = None
                sample = re.search(rb"\bsample rate:\s*(\d{4,6}) Hz\s*$", line)
                if self.text and sample and 8000 <= int(sample[1]) <= 384000:
                    self.text += f" {int(sample[1])} Hz."
                    remaining = 0


class SoloistManager:
    """Own an optional Soloist process for one AMC release profile."""

    def __init__(
        self,
        ui_state_path: Path,
        *,
        profile: ReleaseProfile | None = None,
        credential_store: object | None = None,
        local_app_data: Path | None = None,
    ) -> None:
        self.profile = profile or current_profile()
        self.settings_path = (Path(ui_state_path).parent / "spotify-soloist.json").resolve()
        root = local_app_data or Path(os.environ.get("LOCALAPPDATA", ""))
        if not root.is_absolute():
            raise SoloistSetupError("Nie można ustalić lokalnego katalogu danych Windows.")
        self.data_directory = root / self.profile.local_profile_folder / "soloist"
        self.cache_directory = root / self.profile.cache_folder / "soloist"
        self._store = credential_store
        self._report = _DecoderReport()
        self._process: subprocess.Popen[bytes] | None = None
        self._launch_lock = threading.Lock()
        self._closed = threading.Event()

    def _credential_store(self) -> object:
        if self._store is None:
            self._store = WindowsCredentialStore(
                self.profile,
                target_override=soloist_credential_target(self.profile),
                user_name_override=f"{self.profile.display_name} Spotify Soloist",
            )
        return self._store

    def _read_key(self) -> str | None:
        try:
            data = self._credential_store().read()
            return data.decode("utf-8") if data else None
        except Exception:
            raise SoloistSetupError("Nie można odczytać klucza Soloist z Menedżera poświadczeń Windows.") from None

    def setup(self) -> SoloistSetup | None:
        try:
            if not self.settings_path.is_file():
                return None
            values = json.loads(self.settings_path.read_text(encoding="utf-8"))
            if values.get("version") != 1 or not isinstance(values.get("executable"), str):
                raise ValueError()
            executable = Path(values["executable"])
            if not executable.is_absolute():
                raise ValueError()
            stored_data_directory = values.get("data_directory")
            if stored_data_directory is not None and stored_data_directory != str(self.data_directory):
                raise ValueError()
            return SoloistSetup(executable, self.data_directory, bool(self._read_key()))
        except SoloistSetupError:
            raise
        except (OSError, ValueError, TypeError, AttributeError):
            raise SoloistSetupError("Nie można odczytać konfiguracji Soloist.") from None

    def save(self, executable: str | Path, key: str) -> SoloistSetup:
        path = Path(executable).expanduser()
        if not path.is_absolute() or path.name.casefold() != "soloist.exe" or not path.is_file():
            raise SoloistSetupError("Wskaż istniejący plik soloist.exe pobrany ze Spotify.")
        if self._process is not None and self._process.poll() is None:
            raise SoloistSetupError("Przed zmianą klucza zamknij AMC i otwórz je ponownie.")
        if not isinstance(key, str) or not re.fullmatch(r"[!-~]{1,2048}", key.strip()):
            raise SoloistSetupError("Wpisz klucz Soloist z panelu Spotify for Developers.")
        try:
            self._credential_store().write(key.strip().encode("utf-8"))
        except Exception:
            raise SoloistSetupError("Nie można zapisać klucza w Menedżerze poświadczeń Windows.") from None
        self.settings_path.parent.mkdir(parents=True, exist_ok=True)
        temporary = self.settings_path.with_suffix(".tmp")
        try:
            temporary.write_text(
                json.dumps({"version": 1, "executable": str(path),
                            "data_directory": str(self.data_directory)}), encoding="utf-8"
            )
            temporary.replace(self.settings_path)
        except OSError:
            raise SoloistSetupError("Nie można zapisać ścieżki do Soloist.") from None
        return SoloistSetup(path, self.data_directory, True)

    def start(self) -> None:
        with self._launch_lock:
            if not self._closed.is_set():
                self._start_once()

    def _start_once(self) -> None:
        if self._process is not None and self._process.poll() is None:
            return
        setup = self.setup()
        if setup is None or not setup.executable.is_file():
            raise SoloistSetupError("Najpierw wskaż plik soloist.exe i zapisz klucz.")
        key = self._read_key()
        if not key:
            raise SoloistSetupError("Brakuje klucza Soloist w Menedżerze poświadczeń Windows.")
        if not re.fullmatch(r"[!-~]{1,2048}", key):
            raise SoloistSetupError("Wpisz ponownie klucz Soloist bez spacji.")
        _verify_publisher(setup.executable)
        self.data_directory.mkdir(parents=True, exist_ok=True)
        self.cache_directory.mkdir(parents=True, exist_ok=True)
        flags = subprocess.CREATE_NO_WINDOW if sys.platform == "win32" else 0
        try:
            stored = subprocess.run(
                [str(setup.executable), "setup-api-key", "--data-dir", str(self.data_directory)],
                input=key.encode("ascii") + b"\n", stdout=subprocess.DEVNULL,
                stderr=subprocess.DEVNULL, timeout=10, creationflags=flags,
            )
            if stored.returncode:
                raise SoloistSetupError(
                    "Soloist nie zapisał klucza. Sprawdź wersję 2.0 lub nowszą i zamknij drugą kopię."
                )
        except (OSError, subprocess.TimeoutExpired):
            raise SoloistSetupError("Nie udało się przekazać klucza do Soloist.") from None
        if self._closed.is_set():
            return
        request_lossless_quality(self.data_directory)
        try:
            process = subprocess.Popen(
                [str(setup.executable), "--device-name", self.profile.display_name,
                 "--verbose", "--data-dir", str(self.data_directory),
                 "--cache-dir", str(self.cache_directory),
                 "--ws", "127.0.0.1:0"],
                stdin=subprocess.DEVNULL, stdout=subprocess.PIPE,
                stderr=subprocess.STDOUT, creationflags=flags,
            )
        except OSError:
            raise SoloistSetupError("Nie udało się uruchomić Soloist.") from None
        self._process = process
        if self._closed.is_set():
            self.close()
            return
        self._report = _DecoderReport()
        threading.Thread(target=self._report.consume, args=(process.stdout,),
                         name="soloist-audio", daemon=True).start()
        # Detect an expired build or immediate configuration failure without
        # making the caller interpret untrusted stderr containing account data.
        time.sleep(0.2)
        exit_code = process.poll()
        if exit_code == 10:
            self._process = None
            raise SoloistSetupError("Wersja Soloist wygasła. Pobierz nową ze Spotify.")
        if exit_code is not None:
            self._process = None
            raise SoloistSetupError("Soloist zakończył działanie podczas uruchamiania.")

    def decoder_report(self) -> str:
        process = self._process
        return self._report.text if process is not None and process.poll() is None else ""

    def status(self) -> str:
        setup = self.setup()
        if setup is None or not setup.executable.is_file():
            return "Soloist nie jest skonfigurowany."
        flags = subprocess.CREATE_NO_WINDOW if sys.platform == "win32" else 0
        _verify_publisher(setup.executable)

        def check(*arguments: str) -> subprocess.CompletedProcess[bytes]:
            return subprocess.run(
                [str(setup.executable), "ctl", "--data-dir", str(self.data_directory),
                 *arguments], capture_output=True, timeout=8, check=False,
                creationflags=flags,
            )
        try:
            result = check("status")
        except (OSError, subprocess.TimeoutExpired):
            return "Nie można teraz sprawdzić stanu Soloist."
        if result.returncode == 0:
            # ctl now succeeds only after Connect login. Never speak arbitrary
            # stdout or stderr, which may contain account data.
            try:
                current = check("now", "--json")
            except (OSError, subprocess.TimeoutExpired):
                current = None
            if current is not None and current.returncode == 0:
                return ("Soloist jest połączony ze Spotify i gotowy do odtwarzania. "
                        + (self.decoder_report() or "Brak odczytu dekodera."))
            return "Soloist działa. Wybierz urządzenie AMC w aplikacji Spotify."
        return "Soloist nie działa lub nie można się z nim połączyć."

    def close(self) -> None:
        self._closed.set()
        process = self._process
        self._process = None
        if process is not None and process.poll() is None:
            process.terminate()
