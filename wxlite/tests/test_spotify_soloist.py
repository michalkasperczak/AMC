from __future__ import annotations

import io
import json
import subprocess
from pathlib import Path

import pytest

from amc_wx_lite.release_profile import PUBLIC_PROFILE, TEST_PROFILE
from amc_wx_lite.spotify_soloist import (
    SoloistManager,
    SoloistSetupError,
    request_lossless_quality,
    soloist_credential_target,
)


class FakeCredentialStore:
    def __init__(self) -> None:
        self.value: bytes | None = None

    def read(self) -> bytes | None:
        return self.value

    def write(self, value: bytes) -> None:
        self.value = value


def test_lossless_request_updates_global_and_paired_user_prefs(tmp_path: Path) -> None:
    settings = tmp_path / "settings"
    global_prefs = settings / "prefs"
    user_prefs = settings / "Users" / "account" / "prefs"
    user_prefs.parent.mkdir(parents=True)
    global_prefs.write_text(
        "other.setting=keep\naudio.play_bitrate_enumeration=3\n", encoding="utf-8"
    )
    user_prefs.write_text(
        "audio.play_bitrate_non_metered_enumeration=3\n", encoding="utf-8"
    )

    request_lossless_quality(tmp_path)
    for prefs in (global_prefs, user_prefs):
        content = prefs.read_text(encoding="utf-8")
        assert content.count("audio.play_bitrate_enumeration=5") == 1
        assert content.count("audio.play_bitrate_non_metered_enumeration=5") == 1
        assert content.count("audio.play_bitrate_non_metered_migrated=true") == 1
        assert "\n=3" not in content
    assert "other.setting=keep" in global_prefs.read_text(encoding="utf-8")


def test_soloist_key_is_only_in_credential_store(tmp_path: Path) -> None:
    executable = tmp_path / "soloist.exe"
    executable.write_bytes(b"test binary")
    credentials = FakeCredentialStore()
    manager = SoloistManager(
        tmp_path / "ui" / "state.json", profile=TEST_PROFILE,
        credential_store=credentials, local_app_data=tmp_path / "local",
    )
    setup = manager.save(executable, "secret-key")
    assert setup.key_saved
    assert credentials.value == b"secret-key"
    raw = manager.settings_path.read_text(encoding="utf-8")
    assert "secret-key" not in raw
    assert json.loads(raw)["executable"] == str(executable)
    assert json.loads(raw)["data_directory"] == str(manager.data_directory)
    assert manager.setup() == setup


def test_soloist_profiles_have_separate_credentials_and_data(tmp_path: Path) -> None:
    assert soloist_credential_target(TEST_PROFILE) != soloist_credential_target(PUBLIC_PROFILE)
    test = SoloistManager(
        tmp_path / "test" / "state.json", profile=TEST_PROFILE,
        credential_store=FakeCredentialStore(), local_app_data=tmp_path,
    )
    public = SoloistManager(
        tmp_path / "public" / "state.json", profile=PUBLIC_PROFILE,
        credential_store=FakeCredentialStore(), local_app_data=tmp_path,
    )
    assert test.data_directory != public.data_directory
    assert test.cache_directory != public.cache_directory
    assert test.settings_path != public.settings_path


def test_soloist_rejects_missing_executable_without_storing_key(tmp_path: Path) -> None:
    credentials = FakeCredentialStore()
    manager = SoloistManager(
        tmp_path / "ui" / "state.json", credential_store=credentials,
        local_app_data=tmp_path,
    )
    with pytest.raises(SoloistSetupError, match="soloist.exe"):
        manager.save(tmp_path / "missing" / "soloist.exe", "secret-key")
    assert credentials.value is None
    assert not manager.settings_path.exists()


def test_start_uses_loopback_and_hides_process_output(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch,
) -> None:
    executable = tmp_path / "soloist.exe"
    executable.write_bytes(b"test binary")
    manager = SoloistManager(
        tmp_path / "ui" / "state.json", credential_store=FakeCredentialStore(),
        local_app_data=tmp_path,
    )
    manager.save(executable, "secret-key")
    seen: dict[str, object] = {}

    monkeypatch.setattr("amc_wx_lite.spotify_soloist._verify_publisher", lambda _: None)

    def store(args, **opts):
        assert args[1] == "setup-api-key" and "secret-key" not in args
        assert opts["input"] == b"secret-key\n"
        assert opts["stderr"] == opts["stdout"] == subprocess.DEVNULL
        return subprocess.CompletedProcess(args, 0)

    monkeypatch.setattr("amc_wx_lite.spotify_soloist.subprocess.run", store)

    class FakeProcess:
        stdout = io.BytesIO()
        def poll(self) -> None:
            return None

    def fake_popen(args: list[str], **options: object) -> FakeProcess:
        seen["args"] = args
        seen["options"] = options
        seen["starts"] = int(seen.get("starts", 0)) + 1
        return FakeProcess()

    monkeypatch.setattr("amc_wx_lite.spotify_soloist.subprocess.Popen", fake_popen)
    monkeypatch.setattr("amc_wx_lite.spotify_soloist.time.sleep", lambda _seconds: None)
    manager.start()
    manager.start()
    assert seen["starts"] == 1
    assert seen["args"][-2:] == ["--ws", "127.0.0.1:0"]
    assert "secret-key" not in seen["args"] and "--api-key" not in seen["args"]
    assert "--verbose" in seen["args"]
    assert seen["options"]["stdout"] is subprocess.PIPE
    assert seen["options"]["stderr"] is subprocess.STDOUT
    assert "audio.play_bitrate_enumeration=5" in (
        manager.data_directory / "settings" / "prefs"
    ).read_text(encoding="utf-8")


def test_status_distinguishes_running_from_paired(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch,
) -> None:
    executable = tmp_path / "soloist.exe"
    executable.write_bytes(b"test binary")
    manager = SoloistManager(
        tmp_path / "ui" / "state.json", credential_store=FakeCredentialStore(),
        local_app_data=tmp_path,
    )
    manager.save(executable, "secret-key")
    monkeypatch.setattr("amc_wx_lite.spotify_soloist._verify_publisher", lambda _: None)
    current_code = 3

    def fake_run(args: list[str], **_options: object) -> subprocess.CompletedProcess[bytes]:
        code = 0 if args[-1] == "status" else current_code
        return subprocess.CompletedProcess(args, code, b"", b"private data")

    monkeypatch.setattr("amc_wx_lite.spotify_soloist.subprocess.run", fake_run)
    assert "Wybierz urządzenie" in manager.status()
    current_code = 0
    assert "gotowy do odtwarzania" in manager.status()


@pytest.mark.parametrize("codec,bps,expected", [
    ("FLAC", 931000, "FLAC, bezstratny. 931 kb/s."),
    ("vorbis", 160000, "Vorbis, stratny. 160 kb/s."),
    ("AAC", 0, "AAC, stratny. Przepływność niedostępna."),
    ("private secret", 160000, ""),
])
def test_decoder_whitelist(codec, bps, expected):
    from amc_wx_lite.spotify_soloist import _DecoderReport
    report = _DecoderReport()
    report.consume(io.BytesIO((
        "secret-key bitrate: 320000 bits/s\nOpening sink for playback.\n"
        f"[debug] codec: {codec}\n[debug] bitrate: {bps} bits/s\n"
        "secret metadata\nbitrate: 999000 bits/s\n"
    ).encode()))
    assert report.text == ("Ostatni odczyt dekodera Soloist. " + expected if expected else "")
    report.consume(io.BytesIO(b"Opening sink for playback.\ncodec: private\n"))
    assert not report.text
    report.consume(io.BytesIO(b"Opening sink for playback.\ncodec: FLAC\n"
                              b"bitrate: 800000 bits/s\nsample rate: 44100 Hz\n"))
    assert report.text.endswith("800 kb/s. 44100 Hz.")


def test_untrusted_or_failed_setup_never_falls_back_to_command_line(tmp_path, monkeypatch):
    exe = tmp_path / "soloist.exe"
    exe.touch()
    manager = SoloistManager(tmp_path / "state.json", credential_store=FakeCredentialStore(),
                             local_app_data=tmp_path)
    manager.save(exe, "secret-key")
    monkeypatch.setattr(subprocess, "Popen", lambda *a, **k: pytest.fail("unexpected launch"))
    def reject(_):
        raise SoloistSetupError("signature")
    monkeypatch.setattr("amc_wx_lite.spotify_soloist._verify_publisher", reject)
    with pytest.raises(SoloistSetupError, match="signature"):
        manager.start()
    monkeypatch.setattr("amc_wx_lite.spotify_soloist._verify_publisher", lambda _: None)
    monkeypatch.setattr(subprocess, "run", lambda *a, **k: subprocess.CompletedProcess([], 1))
    with pytest.raises(SoloistSetupError, match="nie zapisał"):
        manager.start()


def test_nvda_status_preserves_title_and_web_fallback():
    from types import SimpleNamespace
    from amc_wx_lite.gui import LiteFrame
    shown = []
    frame = SimpleNamespace(status_bar=SimpleNamespace(show=shown.append),
                            _spotify_soloist_manager=SimpleNamespace(decoder_report=lambda: "FLAC."))
    for source, expected in [
        ("Spotify Soloist, parametry strumienia niedostępne, Song", "FLAC. Song"),
        ("Spotify Web, Song", "Spotify Web, Song"),
    ]:
        LiteFrame._update_native_playback_status(frame, dict(
            currentPlaybackText=source, sessionId="spotify", playing=True))
        assert shown[-1] == expected
