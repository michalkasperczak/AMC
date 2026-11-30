"""AirPlay uses AMC's installed component without depending on another app."""

from __future__ import annotations

import json

from amc_wx_lite import airplay_ffmpeg


def _component(tmp_path, relative: str):
    root = tmp_path / "AccessibleMediaController" / "components" / "ffmpeg"
    root.mkdir(parents=True)
    (root / "current.json").write_text(
        json.dumps({"ExecutableRelativePath": relative}), encoding="utf-8"
    )
    return root


def test_prefers_amc_component_over_another_application_on_path(tmp_path, monkeypatch):
    relative = r"releases\verified\bin\ffmpeg.exe"
    root = _component(tmp_path, relative)
    executable = root / "releases" / "verified" / "bin" / "ffmpeg.exe"
    executable.parent.mkdir(parents=True)
    executable.write_bytes(b"ffmpeg")
    monkeypatch.setenv("LOCALAPPDATA", str(tmp_path))
    monkeypatch.setattr(airplay_ffmpeg.shutil, "which", lambda _: "other-app-ffmpeg.exe")

    assert airplay_ffmpeg.find_airplay_ffmpeg() == str(executable.resolve())


def test_rejects_component_path_escape_and_uses_legacy_fallback(tmp_path, monkeypatch):
    _component(tmp_path, r"..\..\..\outside\ffmpeg.exe")
    escaped = tmp_path / "outside" / "ffmpeg.exe"
    escaped.parent.mkdir()
    escaped.write_bytes(b"not AMC's component")
    monkeypatch.setenv("LOCALAPPDATA", str(tmp_path))
    monkeypatch.setattr(airplay_ffmpeg.shutil, "which", lambda _: "path-ffmpeg.exe")

    assert airplay_ffmpeg.find_airplay_ffmpeg() == "path-ffmpeg.exe"


def test_missing_or_malformed_component_keeps_existing_path_fallback(tmp_path, monkeypatch):
    monkeypatch.setenv("LOCALAPPDATA", str(tmp_path))
    monkeypatch.setattr(airplay_ffmpeg.shutil, "which", lambda _: "path-ffmpeg.exe")
    assert airplay_ffmpeg.find_airplay_ffmpeg() == "path-ffmpeg.exe"

    root = _component(tmp_path, "unused")
    (root / "current.json").write_text("{broken", encoding="utf-8")
    assert airplay_ffmpeg.find_airplay_ffmpeg() == "path-ffmpeg.exe"


def test_primary_and_mirror_routes_share_the_component_resolver(tmp_path, monkeypatch):
    from amc_wx_lite import airplay_adapter, airplay_primary, host_client, mirror_airplay

    executable = str(tmp_path / "ffmpeg.exe")
    monkeypatch.setattr(airplay_ffmpeg, "find_airplay_ffmpeg", lambda: executable)
    monkeypatch.setattr(airplay_adapter, "_library", lambda _: object())
    created = []

    class FakePrimary:
        def __init__(self, native, ffmpeg, event):
            created.append(("primary", ffmpeg))
            self.routes = {}

    class FakeMirror:
        def __init__(self, native, ffmpeg, event):
            created.append(("mirror", ffmpeg))

        def enable(self, session, device_id):
            return {"name": "Biuro", "synchronized": False}

    monkeypatch.setattr(airplay_primary, "PrimaryAirPlayRouter", FakePrimary)
    monkeypatch.setattr(mirror_airplay, "MirrorAirPlayRouter", FakeMirror)
    client = host_client.LiteHostClient("unused")
    client._primary_airplay_router()
    client.select_mirror_target("files", "airplay:receiver")

    assert created == [("primary", executable), ("mirror", executable)]
