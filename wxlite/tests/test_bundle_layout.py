"""Package layout checks on explicit synthetic files; not an executable test."""
import importlib.util
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import pytest
from datetime import datetime, timedelta, timezone

path = Path(__file__).resolve().parents[1] / "tools" / "build_bundle.py"
spec = importlib.util.spec_from_file_location("lite_bundle_under_test", path)
assert spec is not None and spec.loader is not None
bundle = importlib.util.module_from_spec(spec)
spec.loader.exec_module(bundle)


def _prepare_sonos_dependency_sources(
    runtime_site: Path, source_site: Path,
) -> None:
    runtime_site.mkdir(parents=True, exist_ok=True)
    source_site.mkdir(parents=True, exist_ok=True)
    for name in bundle.SONOS_LOCAL_SHARED_METADATA:
        (runtime_site / name).mkdir(exist_ok=True)
    for names in bundle.SONOS_LOCAL_TEST_PACKAGES.values():
        for name in names:
            path = source_site / name
            if name.endswith(".py"):
                path.write_text("", encoding="utf-8")
            else:
                path.mkdir()
                marker = "METADATA" if name.endswith(".dist-info") else "__init__.py"
                (path / marker).write_text("test", encoding="utf-8")


def _prepare_apple_music_dependency_sources(source_site: Path) -> None:
    source_site.mkdir(parents=True, exist_ok=True)
    for names in bundle.APPLE_MUSIC_TEST_PACKAGES.values():
        for name in names:
            path = source_site / name
            if name.endswith(".py"):
                path.write_text("# synthetic test dependency\n", encoding="utf-8")
            else:
                path.mkdir()
                marker = "METADATA" if name.endswith(".dist-info") else "__init__.py"
                (path / marker).write_text("test", encoding="utf-8")


def test_python_package_matches_isolated_runtime_app_path():
    with tempfile.TemporaryDirectory() as folder:
        target = Path(folder)
        copied = bundle.copy_python_code(target)
        assert (target / "app" / "amc_wx_lite" / "__main__.py").is_file()
        assert (target / "app" / "amc_wx_lite" / "spotify_source.py").is_file()
        assert (target / "app" / "amc_wx_lite" / "tidal_source.py").is_file()
        assert (target / "app" / "amc_wx_lite" / "sonos_source.py").is_file()
        assert (target / "app" / "amc_wx_lite" / "frontier_smart_source.py").is_file()
        assert (target / "app" / "amc_wx_lite" / "airplay_alac_compat.py").is_file()
        assert "app/amc_wx_lite/airplay_alac_compat.py" in copied
        assert (
            target / "app" / "amc_wx_lite" / "locales" / "en_legacy.json"
        ).is_file()
        assert (
            target / "app" / "amc_wx_lite" / "locales" / "template.json"
        ).is_file()
        assert "app/amc_wx_lite/locales/en_legacy.json" in copied
        assert (target / "requirements-tidal-test.txt").is_file()
        assert (target / "requirements-sonos-local-test.txt").is_file()
        assert (target / "requirements-apple-music-test.txt").is_file()
        assert (target / "app" / "amc_wx_lite" / "apple_music_account.py").is_file()
        assert (target / "app" / "amc_wx_lite" / "apple_music_source.py").is_file()
        assert not (target / "AMC-wx-Lite.cmd").exists()


def test_airplay_alac_module_is_in_both_release_profiles():
    with tempfile.TemporaryDirectory() as folder:
        for profile_name in ("test", "public"):
            target = Path(folder) / profile_name
            copied = bundle.copy_python_code(target, bundle.profile_from_id(profile_name))
            relative = "app/amc_wx_lite/airplay_alac_compat.py"
            assert (target / relative).is_file()
            assert relative in copied
            resolver = "app/amc_wx_lite/airplay_ffmpeg.py"
            assert (target / resolver).is_file()
            assert resolver in copied


def test_python_package_replaces_stale_locale_resources():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        source = root / "source"
        source_package = source / "amc_wx_lite"
        source_locales = source_package / "locales"
        source_locales.mkdir(parents=True)
        (source_package / "__init__.py").write_text("", encoding="utf-8")
        (source_locales / "en.json").write_text('{"language": "en"}', encoding="utf-8")

        target = root / "bundle"
        stale = target / "app" / "amc_wx_lite" / "locales" / "stale.json"
        stale.parent.mkdir(parents=True)
        stale.write_text("{}", encoding="utf-8")

        copied = bundle.copy_python_code(target, source_wxlite=source)

        assert not stale.exists()
        assert (stale.parent / "en.json").read_text(encoding="utf-8") == (
            '{"language": "en"}'
        )
        assert "app/amc_wx_lite/locales/en.json" in copied


def test_public_python_package_contains_frontier_sonos_and_omits_apple_music():
    with tempfile.TemporaryDirectory() as folder:
        target = Path(folder)
        package = target / "app" / "amc_wx_lite"
        package.mkdir(parents=True)
        for name in bundle.PROFILE_GATED_SERVICE_MODULES:
            (package / name).write_text("stary prywatny modul", encoding="utf-8")

        copied = bundle.copy_python_code(target, bundle.profile_from_id("public"))

        assert "app/amc_wx_lite/gui.py" in copied
        assert (target / "requirements-tidal-test.txt").is_file()
        assert (target / "requirements-sonos-local-test.txt").is_file()
        assert not (target / "requirements-apple-music-test.txt").exists()
        assert not (package / "apple_music_account.py").exists()
        assert not (package / "apple_music_credentials.py").exists()
        assert not (package / "apple_music_library.py").exists()
        assert not (package / "apple_music_source.py").exists()
        assert not (package / "apple_music_links.py").exists()
        profile = bundle.profile_from_id("public")
        assert (package / "frontier_smart_source.py").is_file()
        assert (package / "sonos_source.py").is_file()
        assert (package / "heos_client.py").is_file()
        assert (package / "heos_source.py").is_file()
        assert (package / "heos_service.py").is_file()
        for name, capability in bundle.PROFILE_GATED_SERVICE_MODULES.items():
            if capability in profile.capabilities:
                assert (package / name).is_file()
                assert f"app/amc_wx_lite/{name}" in copied
            else:
                assert not (package / name).exists()
                assert f"app/amc_wx_lite/{name}" not in copied


def test_problem_report_endpoint_is_optional_validated_and_isolated_by_profile():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        source = root / "source"
        source_package = source / "amc_wx_lite"
        source_package.mkdir(parents=True)
        (source_package / "__init__.py").write_text("", encoding="utf-8")
        endpoints = {
            "test": "https://amc-sygnalista-test.example.workers.dev/v1/report",
            "public": "https://amc-sygnalista.example.workers.dev/v1/report",
        }
        for profile_id, endpoint in endpoints.items():
            source_name = bundle.PROBLEM_REPORT_ENDPOINT_SOURCE_RESOURCES[profile_id]
            (source_package / source_name).write_text(endpoint + "\n", encoding="utf-8")

        for profile_id in ("public", "test"):
            target = root / profile_id
            copied = bundle.copy_python_code(
                target,
                bundle.profile_from_id(profile_id),
                source,
            )
            relative = "app/amc_wx_lite/problem-report-endpoint.txt"
            assert relative in copied
            assert (target / relative).read_text(encoding="utf-8") == endpoints[profile_id] + "\n"

        test_source = bundle.PROBLEM_REPORT_ENDPOINT_SOURCE_RESOURCES["test"]
        (source_package / test_source).write_text(
            "https://user:secret@example.test/v1/report?token=bad\n",
            encoding="utf-8",
        )
        try:
            bundle.copy_python_code(root / "invalid", source_wxlite=source)
        except SystemExit as error:
            assert "prostym adresem HTTPS" in str(error)
        else:
            raise AssertionError("Nieprawidłowy endpoint nie może trafić do paczki")


def test_missing_problem_report_endpoint_removes_stale_packaged_resource():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        source = root / "source"
        (source / "amc_wx_lite").mkdir(parents=True)
        (source / "amc_wx_lite" / "__init__.py").write_text("", encoding="utf-8")
        target = root / "bundle"
        stale = target / "app" / "amc_wx_lite" / bundle.PROBLEM_REPORT_ENDPOINT_RESOURCE
        stale.parent.mkdir(parents=True)
        stale.write_text("https://stary.example/v1/report\n", encoding="utf-8")

        copied = bundle.copy_python_code(target, source_wxlite=source)

        assert not stale.exists()
        assert "app/amc_wx_lite/problem-report-endpoint.txt" not in copied


def test_local_youtube_oauth_configuration_is_never_packaged():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        source = root / "source"
        source_package = source / "amc_wx_lite"
        source_package.mkdir(parents=True)
        (source_package / "__init__.py").write_text("", encoding="utf-8")
        client_id = "123456789012-example.apps.googleusercontent.com"
        (source_package / bundle.YOUTUBE_OAUTH_CLIENT_ID_RESOURCE).write_text(
            client_id + "\n",
            encoding="utf-8",
        )
        client_secret = "syntetyczny-sekret-klienta"
        (source_package / bundle.YOUTUBE_OAUTH_CLIENT_SECRET_RESOURCE).write_text(
            client_secret + "\n",
            encoding="utf-8",
        )

        relative = "app/amc_wx_lite/youtube-oauth-client-id.txt"
        secret_relative = "app/amc_wx_lite/youtube-oauth-client-secret.txt"
        for profile_id in ("test", "public"):
            target = root / profile_id
            package = target / "app" / "amc_wx_lite"
            package.mkdir(parents=True)
            (package / bundle.YOUTUBE_OAUTH_CLIENT_ID_RESOURCE).write_text(
                "stary-identyfikator\n", encoding="utf-8"
            )
            (package / bundle.YOUTUBE_OAUTH_CLIENT_SECRET_RESOURCE).write_text(
                "stary-sekret\n", encoding="utf-8"
            )

            copied = bundle.copy_python_code(
                target,
                bundle.profile_from_id(profile_id),
                source,
            )

            assert relative not in copied
            assert secret_relative not in copied
            assert not (target / relative).exists()
            assert not (target / secret_relative).exists()


def test_incomplete_youtube_oauth_configuration_is_not_packaged():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        source = root / "source"
        source_package = source / "amc_wx_lite"
        source_package.mkdir(parents=True)
        (source_package / "__init__.py").write_text("", encoding="utf-8")
        (source_package / bundle.YOUTUBE_OAUTH_CLIENT_ID_RESOURCE).write_text(
            "123456789012-example.apps.googleusercontent.com\n",
            encoding="utf-8",
        )

        target = root / "test"
        copied = bundle.copy_python_code(
            target,
            bundle.profile_from_id("test"),
            source,
        )

        assert not any("youtube-oauth-client" in item for item in copied)
        assert not (
            target / "app" / "amc_wx_lite" / bundle.YOUTUBE_OAUTH_CLIENT_ID_RESOURCE
        ).exists()
        assert not (
            target
            / "app"
            / "amc_wx_lite"
            / bundle.YOUTUBE_OAUTH_CLIENT_SECRET_RESOURCE
        ).exists()


def test_public_package_rejects_all_google_login_configuration():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        source = root / "source"
        source_package = source / "amc_wx_lite"
        source_package.mkdir(parents=True)
        (source_package / "__init__.py").write_text("", encoding="utf-8")
        (source_package / bundle.YOUTUBE_OAUTH_PUBLIC_CLIENT_ID_RESOURCE).write_text(
            "123456789012-example.apps.googleusercontent.com\n", encoding="utf-8"
        )
        (source_package / bundle.YOUTUBE_OAUTH_PUBLIC_BROKER_RESOURCE).write_text(
            "https://oauth.example.test/v1/google/token\n", encoding="utf-8"
        )
        (source_package / bundle.YOUTUBE_OAUTH_CLIENT_SECRET_RESOURCE).write_text(
            "sekret-ktory-nie-moze-trafic-do-paczki\n", encoding="utf-8"
        )

        public_target = root / "public"
        copied = bundle.copy_python_code(
            public_target, bundle.profile_from_id("public"), source
        )
        package = public_target / "app" / "amc_wx_lite"
        for resource in (
            bundle.YOUTUBE_OAUTH_CLIENT_ID_RESOURCE,
            bundle.YOUTUBE_OAUTH_CLIENT_SECRET_RESOURCE,
            bundle.YOUTUBE_OAUTH_PUBLIC_CLIENT_ID_RESOURCE,
            bundle.YOUTUBE_OAUTH_PUBLIC_BROKER_RESOURCE,
        ):
            assert not (package / resource).exists()
            assert all(Path(name).name != resource for name in copied)

        test_target = root / "test"
        bundle.copy_python_code(test_target, bundle.profile_from_id("test"), source)
        test_package = test_target / "app" / "amc_wx_lite"
        assert not (test_package / bundle.YOUTUBE_OAUTH_PUBLIC_CLIENT_ID_RESOURCE).exists()
        assert not (test_package / bundle.YOUTUBE_OAUTH_PUBLIC_BROKER_RESOURCE).exists()


def test_public_gui_imports_with_spotify_and_sonos():
    with tempfile.TemporaryDirectory() as folder:
        target = Path(folder)
        bundle.copy_python_code(target, bundle.profile_from_id("public"))
        environment = dict(os.environ)
        environment["AMC_RELEASE_PROFILE"] = "public"
        # Kopia pakietu ma być pierwsza, ale potomny interpreter nadal
        # potrzebuje tej samej instalacji wxPython co proces testowy. Samo
        # zastąpienie PYTHONPATH ścieżką ``app`` dawało wynik zależny od tego,
        # czy wx było globalnie zainstalowane, a w prywatnym runtime mogło
        # wręcz zaimportować inną, już zainstalowaną kopię AMC.
        environment["PYTHONPATH"] = os.pathsep.join(
            [str(target / "app"), *(entry for entry in sys.path if entry)]
        )

        result = subprocess.run(
            [
                sys.executable,
                "-c",
                (f"import sys; sys.path.insert(0, {str(target / 'app')!r}); "
                    f"sys.path.insert(1, {str(Path(__file__).parent)!r}); "
                    "from test_gui_logic import install_wx_stub; install_wx_stub(); "
                    "import amc_wx_lite.gui as gui; "
                    "assert gui._RELEASE_PROFILE.profile_id == 'public'; "
                    "assert hasattr(gui, 'TidalSource'); "
                    "assert gui.SpotifyPlaylistDialog.__module__ == 'amc_wx_lite.service_playlist_dialog'; "
                    "assert 'amc_wx_lite.spotify_playlist_dialog' not in sys.modules; "
                    "assert 'amc_wx_lite.spotify_source' in sys.modules; "
                    "assert hasattr(gui, 'SonosPayloadError'); "
                    "assert hasattr(gui, 'FrontierSmartPayloadError')"
                ),
            ],
            cwd=target,
            env=environment,
            capture_output=True,
            text=True,
            timeout=30,
        )
        assert result.returncode == 0, result.stderr or result.stdout


def test_bundle_manifest_profile_is_explicit_and_public_is_restricted():
    public = bundle.profile_from_id("public")
    manifest = bundle.initial_manifest(public, "a" * 40, False)

    assert manifest["releaseProfileSchema"] == 1
    assert manifest["releaseProfile"] == "public"
    assert manifest["displayName"] == "AMC Public"
    assert "displayVersion" in manifest
    assert manifest["version"] == bundle.project_version()
    assert manifest["installId"] == "AMC.Public.win-x64"
    assert manifest["updateChannel"] == "stable"
    assert "heos" in manifest["sessions"]
    assert manifest["sessions"] == [
        session for session in bundle.profile_from_id("test").session_ids
        if session != "appleMusic"
    ]
    assert "spotify" in " ".join(manifest["capabilities"]).casefold()
    assert manifest["credentialNamespace"] != (
        bundle.profile_from_id("test").credential_namespace
    )


def test_both_profiles_reject_retired_librespot_component():
    for profile_id in ("public", "test"):
        profile = bundle.profile_from_id(profile_id)
        try:
            bundle.validate_profile_files(
                profile,
                ["host/LibrespotHost/amc_spotify_librespot_host.exe"],
            )
        except SystemExit:
            pass
        else:
            raise AssertionError(f"LibreSpot nie moze trafic do profilu {profile_id}")


def test_public_profile_rejects_any_listed_private_service_module():
    public = bundle.profile_from_id("public")
    for name, capability in bundle.PROFILE_GATED_SERVICE_MODULES.items():
        if capability in public.capabilities:
            bundle.validate_profile_files(public, [f"app/amc_wx_lite/{name}"])
            continue
        try:
            bundle.validate_profile_files(public, [f"app/amc_wx_lite/{name}"])
        except SystemExit as error:
            assert "Publiczny pakiet AMC" in str(error)
        else:
            raise AssertionError(
                f"Publiczny profil nie moze zawierac prywatnego modulu {name}"
            )


def test_apple_music_requirements_are_pinned_and_test_only():
    requirements = (
        Path(__file__).resolve().parents[1]
        / "requirements-apple-music-test.txt"
    ).read_text(encoding="utf-8")
    assert (
        "applemusic @ git+https://github.com/LunaParker/apple-music-py.git@"
        "1d698359155d9b70d640234a1489165a06e6e01b"
    ) in requirements
    for requirement in (
        "playwright==1.65.0",
        "greenlet==3.5.6",
        "httpx==0.28.1",
        "httpcore==1.0.9",
        "anyio==4.16.0",
    ):
        assert requirement in requirements
    assert ">=" not in requirements

    public = bundle.profile_from_id("public")
    try:
        bundle.validate_profile_files(
            public,
            ["requirements-apple-music-test.txt"],
        )
    except SystemExit as error:
        assert "Publiczny pakiet AMC" in str(error)
    else:
        raise AssertionError("Zależności Apple Music nie mogą trafić do Public")


def test_public_profile_rejects_apple_music_runtime_dependencies():
    public = bundle.profile_from_id("public")
    for relative in (
        "runtime/Lib/site-packages/applemusic/__init__.py",
        "runtime/Lib/site-packages/applemusic-0.0.1.dist-info/METADATA",
        "runtime/Lib/site-packages/playwright/__init__.py",
        "runtime/Lib/site-packages/playwright-1.65.0.dist-info/METADATA",
    ):
        try:
            bundle.validate_profile_files(public, [relative])
        except SystemExit as error:
            assert "Publiczny pakiet AMC" in str(error)
        else:
            raise AssertionError(f"Publiczny profil nie może zawierać {relative}")


def test_test_profile_copies_complete_apple_music_dependencies():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        source = root / "apple-music-venv" / "Lib" / "site-packages"
        target = root / "bundle"
        _prepare_apple_music_dependency_sources(source)

        copied = bundle.copy_apple_music_dependencies(
            target,
            bundle.profile_from_id("test"),
            source,
        )

        assert copied
        destination = target / "runtime" / "Lib" / "site-packages"
        for names in bundle.APPLE_MUSIC_TEST_PACKAGES.values():
            for name in names:
                assert (destination / name).exists()
        bundle.validate_apple_music_dependencies(
            target,
            bundle.profile_from_id("test"),
        )


def test_public_profile_does_not_copy_apple_music_dependencies():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        source = root / "apple-music-venv" / "Lib" / "site-packages"
        target = root / "bundle"
        _prepare_apple_music_dependency_sources(source)

        copied = bundle.copy_apple_music_dependencies(
            target,
            bundle.profile_from_id("public"),
            source,
        )

        assert copied == []
        assert not (target / "runtime" / "Lib" / "site-packages").exists()


def test_file_integrity_contains_hash_and_exact_size_for_every_file():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        (root / "one.bin").write_bytes(b"1234")
        (root / "two.bin").write_bytes(b"abc")
        manifest = {"files": ["one.bin", "two.bin", "one.bin"]}
        bundle.add_file_integrity(manifest, root)
        assert manifest["files"] == ["one.bin", "two.bin"]
        assert set(manifest["fileHashes"]) == set(manifest["files"])
        assert manifest["fileSizes"] == {"one.bin": 4, "two.bin": 3}


def test_build_label_is_user_facing_date_and_source_revision():
    class Result:
        def __init__(self, stdout):
            self.stdout = stdout

    original = bundle.subprocess.run
    try:
        bundle.subprocess.run = lambda args, **kwargs: Result(
            "7C246DBA1234567890ABCDEF1234567890ABCDEF\n"
            if "rev-parse" in args else ""
        )
        label = bundle.build_label(
            datetime(2026, 10, 13, tzinfo=timezone.utc),
            content_id="A1B2C3D4",
        )
    finally:
        bundle.subprocess.run = original
    assert label == (
        "2026.10.13-7c246dba1234567890abcdef1234567890abcdef-a1b2c3d4"
    )


def test_build_time_keeps_one_stable_user_facing_local_label():
    fields = bundle.build_time_fields(
        datetime(2026, 10, 22, 21, 25, 43, tzinfo=timezone(timedelta(hours=2)))
    )

    assert fields == {
        "created": "2026-10-22T19:25:43+00:00",
        "displayVersion": "22.10.2026, 21:25",
    }


def test_source_identity_marks_untracked_source_as_working_copy():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        subprocess.run(["git", "init", "-q"], cwd=root, check=True)
        subprocess.run(
            ["git", "config", "user.email", "test@example.invalid"],
            cwd=root,
            check=True,
        )
        subprocess.run(
            ["git", "config", "user.name", "AMC test"],
            cwd=root,
            check=True,
        )
        tracked = root / "tracked.txt"
        tracked.write_text("zatwierdzone", encoding="utf-8")
        subprocess.run(["git", "add", "tracked.txt"], cwd=root, check=True)
        subprocess.run(["git", "commit", "-qm", "fixture"], cwd=root, check=True)
        (root / "new-source.py").write_text("print('nowe')", encoding="utf-8")

        original_repo = bundle.REPO
        try:
            bundle.REPO = root
            revision, dirty = bundle.git_source_identity()
        finally:
            bundle.REPO = original_repo

        assert len(revision) == 40
        assert dirty is True


def test_source_identity_ignores_only_release_scratch_directories():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        subprocess.run(["git", "init", "-q"], cwd=root, check=True)
        subprocess.run(
            ["git", "config", "user.email", "test@example.invalid"],
            cwd=root,
            check=True,
        )
        subprocess.run(
            ["git", "config", "user.name", "AMC test"],
            cwd=root,
            check=True,
        )
        tracked = root / "tracked.txt"
        tracked.write_text("zatwierdzone", encoding="utf-8")
        subprocess.run(["git", "add", "tracked.txt"], cwd=root, check=True)
        subprocess.run(["git", "commit", "-qm", "fixture"], cwd=root, check=True)
        output = root / ".test-output" / "candidate" / "artifact.bin"
        temporary = root / ".test-tmp" / "probe" / "trace.txt"
        output.parent.mkdir(parents=True)
        temporary.parent.mkdir(parents=True)
        output.write_bytes(b"artifact")
        temporary.write_text("trace", encoding="utf-8")

        original_repo = bundle.REPO
        try:
            bundle.REPO = root
            revision, dirty = bundle.git_source_identity()
        finally:
            bundle.REPO = original_repo

        assert len(revision) == 40
        assert dirty is False


def test_build_label_marks_tracked_changes_as_working_copy():
    assert bundle.build_label(
        datetime(2026, 10, 14, tzinfo=timezone.utc),
        revision="1fe0f900",
        dirty=True,
        content_id="a1b2c3d4",
    ) == "2026.10.14-1fe0f900-a1b2c3d4-robocza"


def test_bundle_identity_changes_when_any_packaged_file_changes():
    first = bundle.bundle_identity({"AMC.exe": "a" * 64})
    second = bundle.bundle_identity({"AMC.exe": "b" * 64})
    assert first != second


def test_refresh_mode_updates_the_visible_build_identity():
    source = path.read_text(encoding="utf-8")
    assert 'manifest["bundleId"] = bundle_identity(manifest["fileHashes"])' in source
    assert 'manifest["buildLabel"] = build_label(' in source
    assert "manifest.update(build_time_fields())" in source


def test_promotion_verifies_full_candidate_and_installed_package():
    promotion = (
        path.parent / "Promote-AMCPythonTestBuild.ps1"
    ).read_text(encoding="utf-8")
    assert "--untracked-files=all" in promotion
    assert "Test-BundleIntegrity -Root $candidateRoot" in promotion
    assert "Test-BundleIntegrity -Root $InstallRoot" in promotion
    assert "$expectedRuntime" in promotion
    assert "runningExecutable" in promotion


def test_distribution_notices_follow_source_in_both_bundle_modes():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        source, target = root / "source", root / "bundle"
        source.mkdir()
        target.mkdir()
        (source / "THIRD_PARTY_NOTICES.md").write_text("Third-party terms")
        (source / "LICENSE").write_text("Proposed own-code license")
        copied = bundle.copy_distribution_notices(target, source)
        assert copied == ["THIRD_PARTY_NOTICES.md", "LICENSE"]
        assert (target / "LICENSE").read_text() == "Proposed own-code license"

        (source / "LICENSE").unlink()
        with pytest.raises(SystemExit, match="LICENSE"):
            bundle.copy_distribution_notices(target, source)
        assert (target / "LICENSE").read_text() == "Proposed own-code license"


def test_production_launcher_is_copied_as_canonical_entry_point():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        source, target = root / "publish", root / "bundle"
        source.mkdir()
        (source / "AMC.exe").write_bytes(b"SYNTHETIC_LAUNCHER")
        copied = bundle.copy_launcher(target, source)
        assert copied == ["AMC.exe"]
        assert (target / "AMC.exe").read_bytes() == b"SYNTHETIC_LAUNCHER"


def test_startup_file_selection_covers_interface_launcher_and_host():
    files = [
        "AMC.exe",
        "AMC-Python-Updater.exe",
        "app/amc_wx_lite/__main__.py",
        "runtime/python.exe",
        "runtime/pythonw.exe",
        "runtime/LICENSE.txt",
        "host/amc_lite_host.exe",
        "host/AccessibleMediaController.Core.dll",
        "host/LibrespotHost/amc_spotify_librespot_host.exe",
        "host/LibrespotHost/provenance-amc-host.json",
        "host/readme.md",
    ]
    selected = bundle.select_startup_files(files, "host")
    assert "AMC.exe" in selected
    assert "app/amc_wx_lite/__main__.py" in selected
    assert "runtime/python.exe" in selected
    assert "runtime/pythonw.exe" in selected
    assert "host/amc_lite_host.exe" in selected
    assert "host/AccessibleMediaController.Core.dll" in selected
    assert "host/LibrespotHost/amc_spotify_librespot_host.exe" in selected
    assert "host/LibrespotHost/provenance-amc-host.json" in selected
    assert "AMC-Python-Updater.exe" not in selected
    assert "host/readme.md" not in selected


def test_dependency_licenses_are_not_dropped_from_host_package():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        source, target = root / "host", root / "bundle"
        (source / "licenses" / "tempo-engines").mkdir(parents=True)
        (source / "amc_lite_host.exe").write_bytes(b"SYNTHETIC_LAYOUT_FIXTURE_NOT_EXECUTABLE")
        (source / "licenses" / "tempo-engines" / "license.txt").write_text("Synthetic license marker")
        copied, _ = bundle.copy_host(target, source)
        assert (target / "host" / "licenses" / "tempo-engines" / "license.txt").read_text() == "Synthetic license marker"
        assert "host/licenses/tempo-engines/license.txt" in copied


def test_apple_music_web_helper_is_excluded_from_public_host_package():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        source = root / "source"
        source.mkdir()
        (source / "amc_lite_host.exe").write_bytes(b"SYNTHETIC_HOST")
        web = source / "apple-music-web"
        web.mkdir()
        (web / "amc_apple_music_web_host.exe").write_bytes(b"SYNTHETIC_WEB")

        public_files, _ = bundle.copy_host(root / "public", source)
        assert not (root / "public" / "host" / "apple-music-web").exists()
        assert not any("apple-music-web" in item for item in public_files)

        test_files, _ = bundle.copy_host(
            root / "test", source, include_apple_music_web=True,
        )
        assert (root / "test" / "host" / "apple-music-web"
                / "amc_apple_music_web_host.exe").is_file()
        assert "host/apple-music-web/amc_apple_music_web_host.exe" in test_files


def test_host_can_be_staged_without_touching_running_host_folder():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        source, target = root / "source", root / "bundle"
        source.mkdir()
        (source / "amc_lite_host.exe").write_bytes(b"NEW_SYNTHETIC_HOST")
        old_host = target / "host"
        old_host.mkdir(parents=True)
        old_executable = old_host / "amc_lite_host.exe"
        old_executable.write_bytes(b"RUNNING_SYNTHETIC_HOST")

        copied, _ = bundle.copy_host(target, source, "host-next")

        assert old_executable.read_bytes() == b"RUNNING_SYNTHETIC_HOST"
        assert (target / "host-next" / "amc_lite_host.exe").read_bytes() == b"NEW_SYNTHETIC_HOST"
        assert "host-next/amc_lite_host.exe" in copied


def test_host_subfolder_rejects_path_traversal():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        source = root / "source"
        source.mkdir()
        (source / "amc_lite_host.exe").write_bytes(b"SYNTHETIC")
        try:
            bundle.copy_host(root / "bundle", source, "../outside")
        except SystemExit as error:
            assert "bezpieczna nazwa" in str(error)
        else:
            raise AssertionError("folder hosta nie moze wychodzic poza pakiet")


def test_embedded_path_is_patched_in_copy_not_source():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        runtime = root / "source"
        runtime.mkdir()
        text = "python314.zip\n.\nLib/site-packages\n"
        (runtime / "python314._pth").write_text(text)
        bundle.copy_runtime(root / "bundle", runtime)
        assert "../app" in (root / "bundle" / "runtime" / "python314._pth").read_text().splitlines()
        assert (runtime / "python314._pth").read_text() == text


def test_runtime_can_be_reused_in_place_during_bundle_update():
    with tempfile.TemporaryDirectory() as folder:
        target = Path(folder) / "bundle"
        runtime = target / "runtime"
        runtime.mkdir(parents=True)
        marker = runtime / "python.exe"
        marker.write_bytes(b"sprawdzony-runtime")
        copied = bundle.copy_runtime(target, runtime)
        assert marker.read_bytes() == b"sprawdzony-runtime"
        assert "runtime/python.exe" in copied


def test_pinned_tidal_dependencies_are_copied_into_enabled_profiles():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        target = root / "bundle"
        runtime_site = target / "runtime" / "Lib" / "site-packages"
        source_site = root / "private-venv" / "Lib" / "site-packages"
        runtime_site.mkdir(parents=True)
        source_site.mkdir(parents=True)
        for name in bundle.TIDAL_SHARED_METADATA:
            (runtime_site / name).mkdir()
        for name in ("certifi", "idna"):
            module = runtime_site / name
            module.mkdir()
            (module / "__init__.py").write_text("", encoding="utf-8")
        (runtime_site / "typing_extensions.py").write_text("", encoding="utf-8")
        for module_name, metadata_name in bundle.TIDAL_TEST_PACKAGES.values():
            module = source_site / module_name
            module.mkdir()
            (module / "__init__.py").write_text("", encoding="utf-8")
            metadata = source_site / metadata_name
            metadata.mkdir()
            (metadata / "METADATA").write_text("test", encoding="utf-8")

        copied = bundle.copy_tidal_test_dependencies(
            target, bundle.profile_from_id("test"), source_site
        )
        assert "runtime/Lib/site-packages/tidalapi/__init__.py" in copied
        assert (runtime_site / "tidalapi-0.8.11.dist-info" / "METADATA").is_file()
        assert bundle.copy_tidal_test_dependencies(
            target, bundle.profile_from_id("test"), source_site
        ) == []
        bundle.validate_tidal_test_dependencies(target, bundle.profile_from_id("test"))
        public_target = root / "bundle-public"
        public_site = public_target / "runtime" / "Lib" / "site-packages"
        public_site.mkdir(parents=True)
        for name in bundle.TIDAL_SHARED_METADATA:
            (public_site / name).mkdir()
        public_copied = bundle.copy_tidal_test_dependencies(
            public_target, bundle.profile_from_id("public"), source_site
        )
        assert "runtime/Lib/site-packages/tidalapi/__init__.py" in public_copied
        bundle.validate_tidal_test_dependencies(
            public_target, bundle.profile_from_id("public")
        )


def test_tidal_dependency_gate_rejects_missing_from_both_profiles():
    with tempfile.TemporaryDirectory() as folder:
        target = Path(folder)
        for profile_name in ("test", "public"):
            profile = bundle.profile_from_id(profile_name)
            try:
                bundle.validate_tidal_test_dependencies(target, profile)
            except SystemExit as error:
                assert "pełny build" in str(error)
            else:
                raise AssertionError(f"{profile_name} bez tidalapi musi odmówić odświeżenia")
        bundle.validate_profile_files(
            bundle.profile_from_id("public"),
            ["runtime/Lib/site-packages/tidalapi/session.py"],
        )


def test_pinned_sonos_dependencies_are_copied_into_both_profiles():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        target = root / "bundle"
        runtime_site = target / "runtime" / "Lib" / "site-packages"
        source_site = root / "sonos-venv" / "Lib" / "site-packages"
        _prepare_sonos_dependency_sources(runtime_site, source_site)

        copied = bundle.copy_sonos_local_dependencies(
            target, bundle.profile_from_id("test"), source_site
        )
        assert "runtime/Lib/site-packages/soco/__init__.py" in copied
        assert "runtime/Lib/site-packages/xmltodict.py" in copied
        assert (runtime_site / "lxml-6.1.3.dist-info" / "METADATA").is_file()
        assert bundle.copy_sonos_local_dependencies(
            target, bundle.profile_from_id("test"), source_site
        ) == []
        bundle.validate_sonos_local_dependencies(
            target, bundle.profile_from_id("test")
        )

        public_target = root / "bundle-public"
        public_runtime = public_target / "runtime" / "Lib" / "site-packages"
        public_runtime.mkdir(parents=True)
        for name in bundle.SONOS_LOCAL_SHARED_METADATA:
            (public_runtime / name).mkdir()
        public_copied = bundle.copy_sonos_local_dependencies(
            public_target, bundle.profile_from_id("public"), source_site
        )
        assert "runtime/Lib/site-packages/soco/__init__.py" in public_copied
        bundle.validate_sonos_local_dependencies(
            public_target, bundle.profile_from_id("public")
        )


def test_public_profile_accepts_local_sonos_dependencies():
    bundle.validate_profile_files(
        bundle.profile_from_id("public"),
        ["runtime/Lib/site-packages/soco/core.py"],
    )


def test_pinned_librespot_source_matches_local_provenance_and_license_inventory():
    provenance = bundle.validate_librespot_package_source()
    assert provenance["sha256"] == bundle.LIBRESPOT_HOST_SHA256
    assert provenance["amcCommit"] == bundle.LIBRESPOT_AMC_COMMIT
    assert provenance["librespotRev"] == bundle.LIBRESPOT_REVISION
    assert provenance["build"] == bundle.LIBRESPOT_BUILD


def test_librespot_provenance_mismatch_refuses_before_writing_package():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        source = root / "source"
        licenses = root / "licenses"
        dependencies = licenses / "librespot-dependencies"
        source.mkdir()
        dependencies.mkdir(parents=True)
        shutil.copy2(
            bundle.LIBRESPOT_HOST_SOURCE / bundle.LIBRESPOT_HOST_BINARY,
            source / bundle.LIBRESPOT_HOST_BINARY,
        )
        provenance = json.loads(
            (
                bundle.LIBRESPOT_HOST_SOURCE / bundle.LIBRESPOT_HOST_PROVENANCE
            ).read_text(encoding="utf-8")
        )
        provenance["sha256"] = "0" * 64
        (source / bundle.LIBRESPOT_HOST_PROVENANCE).write_text(
            json.dumps(provenance), encoding="utf-8"
        )
        (licenses / "librespot-MIT.txt").write_text(
            "MIT License\nCopyright (c) 2015 Paul Lietar\n", encoding="utf-8"
        )
        (dependencies / "INDEX.txt").write_text(
            f"365 paczek\n{bundle.LIBRESPOT_REVISION}\n", encoding="utf-8"
        )
        (dependencies / "inventory.json").write_text(
            json.dumps([{"verified": True}] * 365), encoding="utf-8"
        )

        target = root / "bundle"
        try:
            bundle.copy_librespot_host(target, source_dir=source, licenses_dir=licenses)
        except SystemExit as error:
            assert "Niespojna proweniencja" in str(error)
        else:
            raise AssertionError("Niespojna proweniencja nie moze trafic do paczki")
        assert not target.exists()


def test_full_test_bundle_requires_tidal_venv_before_cleaning_candidate():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        target = root / "bundle"
        runtime = root / "runtime"
        target.mkdir()
        runtime.mkdir()
        marker = target / "do-not-touch.txt"
        marker.write_text("poprzedni kandydat", encoding="utf-8")
        original_argv = sys.argv
        try:
            sys.argv = [
                str(path), "--out", str(target), "--runtime", str(runtime),
                "--clean",
            ]
            try:
                bundle.main()
            except SystemExit as error:
                assert "--tidal-site-packages" in str(error)
            else:
                raise AssertionError("Test bez przypiętego venv musi odmówić")
        finally:
            sys.argv = original_argv
        assert marker.read_text(encoding="utf-8") == "poprzedni kandydat"


def test_full_test_bundle_requires_sonos_venv_before_cleaning_candidate():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        target = root / "bundle"
        runtime = root / "runtime"
        runtime_site = runtime / "Lib" / "site-packages"
        tidal_site = root / "tidal-venv" / "Lib" / "site-packages"
        target.mkdir()
        runtime_site.mkdir(parents=True)
        tidal_site.mkdir(parents=True)
        marker = target / "do-not-touch.txt"
        marker.write_text("poprzedni kandydat", encoding="utf-8")
        for name in bundle.TIDAL_SHARED_METADATA:
            (runtime_site / name).mkdir(exist_ok=True)
        for module_name, metadata_name in bundle.TIDAL_TEST_PACKAGES.values():
            module = tidal_site / module_name
            module.mkdir()
            (module / "__init__.py").write_text("", encoding="utf-8")
            metadata = tidal_site / metadata_name
            metadata.mkdir()
            (metadata / "METADATA").write_text("test", encoding="utf-8")

        original_argv = sys.argv
        try:
            sys.argv = [
                str(path), "--out", str(target), "--runtime", str(runtime),
                "--tidal-site-packages", str(tidal_site), "--clean",
            ]
            try:
                bundle.main()
            except SystemExit as error:
                assert "--sonos-site-packages" in str(error)
            else:
                raise AssertionError("Test bez przypiętego venv Sonosa musi odmówić")
        finally:
            sys.argv = original_argv
        assert marker.read_text(encoding="utf-8") == "poprzedni kandydat"


def test_full_test_bundle_requires_apple_music_venv_before_cleaning_candidate():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        target = root / "bundle"
        runtime = root / "runtime"
        runtime_site = runtime / "Lib" / "site-packages"
        tidal_site = root / "tidal-venv" / "Lib" / "site-packages"
        sonos_site = root / "sonos-venv" / "Lib" / "site-packages"
        target.mkdir()
        runtime_site.mkdir(parents=True)
        tidal_site.mkdir(parents=True)
        marker = target / "do-not-touch.txt"
        marker.write_text("poprzedni kandydat", encoding="utf-8")
        for name in bundle.TIDAL_SHARED_METADATA:
            (runtime_site / name).mkdir(exist_ok=True)
        for module_name, metadata_name in bundle.TIDAL_TEST_PACKAGES.values():
            module = tidal_site / module_name
            module.mkdir()
            (module / "__init__.py").write_text("", encoding="utf-8")
            metadata = tidal_site / metadata_name
            metadata.mkdir()
            (metadata / "METADATA").write_text("test", encoding="utf-8")
        _prepare_sonos_dependency_sources(runtime_site, sonos_site)

        original_argv = sys.argv
        try:
            sys.argv = [
                str(path), "--out", str(target), "--runtime", str(runtime),
                "--tidal-site-packages", str(tidal_site),
                "--sonos-site-packages", str(sonos_site), "--clean",
            ]
            try:
                bundle.main()
            except SystemExit as error:
                assert "--apple-music-site-packages" in str(error)
            else:
                raise AssertionError("Test bez przypiętego venv Apple Music musi odmówić")
        finally:
            sys.argv = original_argv
        assert marker.read_text(encoding="utf-8") == "poprzedni kandydat"


def test_full_bundle_omits_retired_librespot_host():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        host = root / "host-publish"
        launcher = root / "launcher-publish"
        updater = root / "updater-publish"
        runtime = root / "runtime-source"
        tidal_site = root / "tidal-venv" / "Lib" / "site-packages"
        sonos_site = root / "sonos-venv" / "Lib" / "site-packages"
        apple_music_site = root / "apple-music-venv" / "Lib" / "site-packages"
        unrelated_cwd = root / "unrelated-cwd"
        target = root / "bundle"
        for directory in (host, launcher, updater, runtime, unrelated_cwd):
            directory.mkdir()
        (host / "amc_lite_host.exe").write_bytes(b"SYNTHETIC_LITE_HOST")
        (launcher / "AMC.exe").write_bytes(b"SYNTHETIC_LAUNCHER")
        (updater / "AMC-Python-Updater.exe").write_bytes(b"SYNTHETIC_UPDATER")
        (runtime / "python.exe").write_bytes(b"SYNTHETIC_PYTHON")
        (runtime / "pythonw.exe").write_bytes(b"SYNTHETIC_PYTHONW")
        (runtime / "python314._pth").write_text("python314.zip\n", encoding="utf-8")
        runtime_site = runtime / "Lib" / "site-packages"
        runtime_site.mkdir(parents=True)
        tidal_site.mkdir(parents=True)
        for name in bundle.TIDAL_SHARED_METADATA:
            (runtime_site / name).mkdir()
        for module_name, metadata_name in bundle.TIDAL_TEST_PACKAGES.values():
            module = tidal_site / module_name
            module.mkdir()
            (module / "__init__.py").write_text("", encoding="utf-8")
            metadata = tidal_site / metadata_name
            metadata.mkdir()
            (metadata / "METADATA").write_text("test", encoding="utf-8")
        # TIDAL deklaruje współdzielone metadane tych samych przypiętych
        # zależności; syntetyczny runtime musi zawierać także ich moduły.
        for name in ("certifi", "idna"):
            module = runtime_site / name
            module.mkdir()
            (module / "__init__.py").write_text("", encoding="utf-8")
        (runtime_site / "typing_extensions.py").write_text("", encoding="utf-8")
        _prepare_sonos_dependency_sources(runtime_site, sonos_site)
        _prepare_apple_music_dependency_sources(apple_music_site)

        original_argv = sys.argv
        original_cwd = Path.cwd()
        try:
            sys.argv = [
                str(path),
                "--out", str(target),
                "--host", str(host),
                "--host-subdir", "host-next",
                "--launcher", str(launcher),
                "--updater", str(updater),
                "--runtime", str(runtime),
                "--tidal-site-packages", str(tidal_site),
                "--sonos-site-packages", str(sonos_site),
                "--apple-music-site-packages", str(apple_music_site),
            ]
            os.chdir(unrelated_cwd)
            assert bundle.main() == 0
        finally:
            os.chdir(original_cwd)
            sys.argv = original_argv

        manifest_path = target / "bundle-manifest.json"
        manifest = json.loads(manifest_path.read_text(encoding="utf-8"))
        assert manifest_path.stat().st_size < 8 * 1024 * 1024
        assert "librespotHost" not in manifest
        assert not any("librespot" in relative.casefold() for relative in manifest["files"])
        assert not any("librespot" in relative.casefold() for relative in manifest["startupFiles"])
        assert not (target / "host-next" / "LibrespotHost").exists()


def test_full_public_bundle_omits_librespot_and_has_complete_sizes():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        host = root / "host-publish"
        launcher = root / "launcher-publish"
        updater = root / "updater-publish"
        runtime = root / "runtime-source"
        target = root / "public-bundle"
        for directory in (host, launcher, updater, runtime):
            directory.mkdir()
        runtime_site = runtime / "Lib" / "site-packages"
        tidal_site = root / "tidal-venv" / "Lib" / "site-packages"
        sonos_site = root / "sonos-venv" / "Lib" / "site-packages"
        runtime_site.mkdir(parents=True)
        tidal_site.mkdir(parents=True)
        _prepare_sonos_dependency_sources(runtime_site, sonos_site)
        for name in bundle.TIDAL_SHARED_METADATA:
            (runtime_site / name).mkdir(exist_ok=True)
        for module_name, metadata_name in bundle.TIDAL_TEST_PACKAGES.values():
            module = tidal_site / module_name
            module.mkdir()
            (module / "__init__.py").write_text("", encoding="utf-8")
            metadata = tidal_site / metadata_name
            metadata.mkdir()
            (metadata / "METADATA").write_text("test", encoding="utf-8")
        (host / "amc_lite_host.exe").write_bytes(b"SYNTHETIC_LITE_HOST")
        (launcher / "AMC.exe").write_bytes(b"SYNTHETIC_LAUNCHER")
        (updater / "AMC-Python-Updater.exe").write_bytes(b"SYNTHETIC_UPDATER")
        (runtime / "python.exe").write_bytes(b"SYNTHETIC_PYTHON")
        (runtime / "pythonw.exe").write_bytes(b"SYNTHETIC_PYTHONW")
        (runtime / "python314._pth").write_text("python314.zip\n", encoding="utf-8")

        original_argv = sys.argv
        try:
            sys.argv = [
                str(path),
                "--out", str(target),
                "--profile", "public",
                "--tidal-site-packages", str(tidal_site),
                "--sonos-site-packages", str(sonos_site),
                "--host", str(host),
                "--launcher", str(launcher),
                "--updater", str(updater),
                "--runtime", str(runtime),
                "--clean",
            ]

            assert bundle.main() == 0
        finally:
            sys.argv = original_argv

        manifest = json.loads(
            (target / "bundle-manifest.json").read_text(encoding="utf-8")
        )
        assert manifest["releaseProfile"] == "public"
        assert "sonos" in manifest["sessions"]
        assert "sonos.local" in manifest["capabilities"]
        assert "librespotHost" not in manifest
        assert not any("librespot" in relative.casefold() for relative in manifest["files"])
        forbidden_modules = {
            name for name, capability in bundle.PROFILE_GATED_SERVICE_MODULES.items()
            if capability not in bundle.profile_from_id("public").capabilities
        }
        assert not any(
            Path(relative).name in forbidden_modules
            for relative in manifest["files"]
        )
        public_package = target / "app" / "amc_wx_lite"
        for resource in (
            bundle.YOUTUBE_OAUTH_CLIENT_ID_RESOURCE,
            bundle.YOUTUBE_OAUTH_CLIENT_SECRET_RESOURCE,
            bundle.YOUTUBE_OAUTH_PUBLIC_CLIENT_ID_RESOURCE,
            bundle.YOUTUBE_OAUTH_PUBLIC_BROKER_RESOURCE,
        ):
            assert not (public_package / resource).exists()
            assert not any(
                Path(relative).name == resource for relative in manifest["files"]
            )
        assert set(manifest["fileHashes"]) == set(manifest["files"])
        assert set(manifest["fileSizes"]) == set(manifest["files"])
        for relative in manifest["files"]:
            file_path = target / relative
            assert manifest["fileSizes"][relative] == file_path.stat().st_size
            assert manifest["fileHashes"][relative] == bundle.sha256(file_path)


def test_public_bundle_filters_private_runtime_dependencies_without_mutating_input():
    """Public must physically filter Apple/Playwright from a reused Test runtime."""
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        host = root / "host-publish"
        launcher = root / "launcher-publish"
        updater = root / "updater-publish"
        runtime = root / "test-runtime"
        target = root / "public-bundle"
        tidal_site = root / "tidal-venv" / "Lib" / "site-packages"
        sonos_site = root / "sonos-venv" / "Lib" / "site-packages"
        for directory in (host, launcher, updater, runtime):
            directory.mkdir()
        runtime_site = runtime / "Lib" / "site-packages"
        runtime_site.mkdir(parents=True)
        tidal_site.mkdir(parents=True)
        for name in bundle.TIDAL_SHARED_METADATA:
            (runtime_site / name).mkdir(exist_ok=True)
        for module_name, metadata_name in bundle.TIDAL_TEST_PACKAGES.values():
            module = tidal_site / module_name
            module.mkdir()
            (module / "__init__.py").write_text("", encoding="utf-8")
            metadata = tidal_site / metadata_name
            metadata.mkdir()
            (metadata / "METADATA").write_text("test", encoding="utf-8")
        _prepare_sonos_dependency_sources(runtime_site, sonos_site)
        for top_level, filename, contents in (
            ("applemusic", "__init__.py", "private Apple Music\n"),
            ("playwright", "__init__.py", "private Playwright\n"),
            ("httpx", "__init__.py", "shared httpx\n"),
            ("greenlet", "greenlet.pyd", "shared greenlet\n"),
        ):
            package = runtime_site / top_level
            package.mkdir()
            (package / filename).write_text(contents, encoding="utf-8")
        for metadata in ("applemusic-1.0.dist-info", "playwright-1.0.dist-info"):
            package = runtime_site / metadata
            package.mkdir()
            (package / "METADATA").write_text("private metadata\n", encoding="utf-8")
        cache = runtime_site / "httpx" / "__pycache__"
        cache.mkdir()
        (cache / "httpx.cpython-314.pyc").write_bytes(b"cache")
        (host / "amc_lite_host.exe").write_bytes(b"SYNTHETIC_LITE_HOST")
        (launcher / "AMC.exe").write_bytes(b"SYNTHETIC_LAUNCHER")
        (updater / "AMC-Python-Updater.exe").write_bytes(b"SYNTHETIC_UPDATER")
        (runtime / "python.exe").write_bytes(b"SYNTHETIC_PYTHON")
        (runtime / "pythonw.exe").write_bytes(b"SYNTHETIC_PYTHONW")
        (runtime / "python314._pth").write_text("python314.zip\n", encoding="utf-8")
        before = {
            path.relative_to(runtime): path.read_bytes()
            for path in runtime.rglob("*") if path.is_file()
        }

        original_argv = sys.argv
        try:
            sys.argv = [
                str(path), "--out", str(target), "--profile", "public", "--clean",
                "--host", str(host), "--launcher", str(launcher),
                "--updater", str(updater), "--runtime", str(runtime),
                "--tidal-site-packages", str(tidal_site),
                "--sonos-site-packages", str(sonos_site),
            ]
            assert bundle.main() == 0
        finally:
            sys.argv = original_argv

        manifest = json.loads((target / "bundle-manifest.json").read_text(encoding="utf-8"))
        actual = {
            path.relative_to(target).as_posix()
            for path in target.rglob("*") if path.is_file() and path.name != "bundle-manifest.json"
        }
        assert before == {
            path.relative_to(runtime): path.read_bytes()
            for path in runtime.rglob("*") if path.is_file()
        }
        assert not any(bundle.is_apple_music_dependency(relative) for relative in actual)
        assert not any(bundle.is_apple_music_dependency(relative) for relative in manifest["files"])
        assert "runtime/Lib/site-packages/httpx/__init__.py" in actual
        assert "runtime/Lib/site-packages/greenlet/greenlet.pyd" in actual
        assert "runtime/Lib/site-packages/httpx/__init__.py" in manifest["files"]
        assert "runtime/Lib/site-packages/greenlet/greenlet.pyd" in manifest["files"]
        assert not any("__pycache__" in relative or relative.endswith((".pyc", ".pyo")) for relative in actual)
        assert set(manifest["files"]) == actual
        assert set(manifest["fileHashes"]) == actual
        assert set(manifest["fileSizes"]) == actual
        for relative in manifest["files"]:
            file_path = target / relative
            assert manifest["fileHashes"][relative] == bundle.sha256(file_path)
            assert manifest["fileSizes"][relative] == file_path.stat().st_size


def test_test_runtime_copy_keeps_private_dependencies_and_shared_packages():
    with tempfile.TemporaryDirectory() as folder:
        root = Path(folder)
        runtime = root / "test-runtime"
        site = runtime / "Lib" / "site-packages"
        for package, filename in (
            ("applemusic", "__init__.py"),
            ("playwright", "__init__.py"),
            ("httpx", "__init__.py"),
            ("greenlet", "greenlet.pyd"),
        ):
            directory = site / package
            directory.mkdir(parents=True, exist_ok=True)
            (directory / filename).write_text(package, encoding="utf-8")

        copied = bundle.copy_runtime(root / "bundle", runtime, bundle.profile_from_id("test"))

        for relative in (
            "runtime/Lib/site-packages/applemusic/__init__.py",
            "runtime/Lib/site-packages/playwright/__init__.py",
            "runtime/Lib/site-packages/httpx/__init__.py",
            "runtime/Lib/site-packages/greenlet/greenlet.pyd",
        ):
            assert relative in copied
            assert (root / "bundle" / relative).is_file()
        bundle.validate_profile_files(bundle.profile_from_id("test"), copied)


def test_public_in_place_runtime_is_not_mutated_and_guard_rejects_private_remnants():
    with tempfile.TemporaryDirectory() as folder:
        target = Path(folder) / "bundle"
        private_file = target / "runtime" / "Lib" / "site-packages" / "applemusic" / "auth.py"
        private_file.parent.mkdir(parents=True)
        private_file.write_text("private", encoding="utf-8")

        copied = bundle.copy_runtime(target, target / "runtime", bundle.profile_from_id("public"))

        assert private_file.read_text(encoding="utf-8") == "private"
        try:
            bundle.validate_profile_files(bundle.profile_from_id("public"), copied)
        except SystemExit as error:
            assert "Publiczny pakiet AMC" in str(error)
        else:
            raise AssertionError("Publiczny runtime in-place z Apple Music musi zostać odrzucony")
