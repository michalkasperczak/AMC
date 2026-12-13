"""Testy klienta protokolu.

Dwie warstwy:
 1. Parsowanie wierszy - czyste funkcje, bez procesu.
 2. Rozmowa z PRAWDZIWYM procesem potomnym (skrypt echo w Pythonie), zeby
    sprawdzic watki, kolejnosc odpowiedzi, EOF i zly JSON w strumieniu.

Testem zgodnosci z hostem C# jest osobny zestaw protokolu w .NET
(tests/AccessibleMediaController.LiteHost.ProtocolTests) - ten sam ksztalt
komunikatow sprawdzany po stronie silnika.
"""

from __future__ import annotations

import json
import subprocess
import sys
import tempfile
import time
from pathlib import Path

import amc_wx_lite.host_client as host_client_module
from amc_wx_lite.host_client import (
    HostError,
    HostUnavailable,
    LiteHostClient,
    Response,
    _hidden_process_options,
    classify,
    decode_line,
)


def _synthetic_bundle(
    tmp_path: Path,
    monkeypatch,
    declared_host_directory: str,
) -> tuple[Path, Path]:
    package = tmp_path / "app" / "amc_wx_lite"
    package.mkdir(parents=True)
    synthetic_module = package / "host_client.py"
    synthetic_module.write_text("# synthetic module location\n", encoding="utf-8")
    name = (
        "amc_lite_host.exe"
        if host_client_module.os.name == "nt"
        else "amc_lite_host"
    )
    current = tmp_path / declared_host_directory / name
    stale = tmp_path / "host-next" / name
    current.parent.mkdir(parents=True, exist_ok=True)
    stale.parent.mkdir(parents=True, exist_ok=True)
    current.write_bytes(b"current")
    stale.write_bytes(b"stale")
    (tmp_path / "bundle-manifest.json").write_text(
        json.dumps({"files": [f"{declared_host_directory}/{name}"]}),
        encoding="utf-8",
    )
    monkeypatch.delenv("AMC_LITE_HOST", raising=False)
    monkeypatch.setattr(host_client_module, "__file__", str(synthetic_module))
    return current, stale


def test_default_host_path_uses_manifest_instead_of_stale_host_next(
    tmp_path: Path,
    monkeypatch,
) -> None:
    current, stale = _synthetic_bundle(tmp_path, monkeypatch, "host")

    assert stale.is_file()
    assert host_client_module.default_host_path() == current


def test_default_host_path_keeps_declared_host_next_bundle(
    tmp_path: Path,
    monkeypatch,
) -> None:
    current, _stale = _synthetic_bundle(tmp_path, monkeypatch, "host-next")

    assert host_client_module.default_host_path() == current


# Atrapa SAMEGO TRANSPORTU (nie odtwarzania): mowi tym samym protokolem,
# zeby dalo sie zmierzyc zachowanie klienta bez Windows i bez karty dzwiekowej.
FAKE_HOST = r'''
import json, sys, time
print(json.dumps({"event": "host.ready", "data": {"pid": 1}}), flush=True)
sys.stderr.write("diagnostyka ktora NIE MOZE trafic do parsera\n")
sys.stderr.flush()
print("to nie jest json i ma byc pominiete", flush=True)
for line in sys.stdin:
    line = line.strip()
    if not line:
        continue
    try:
        request = json.loads(line)
    except json.JSONDecodeError:
        print(json.dumps({"id": 0, "error": {"message": "zly json"}}), flush=True)
        continue
    op = request.get("op")
    rid = request.get("id")
    if op == "slow":
        time.sleep(3)
    if op == "boom":
        print(json.dumps({"id": rid, "error": {"message": "nie znalazlem pliku"}}), flush=True)
        continue
    if op == "quit":
        break
    print(json.dumps({"id": rid, "result": {"op": op, "args": request.get("args")}}), flush=True)
    if op == "withEvent":
        print(json.dumps({"event": "playback.started", "data": {"title": "utwor"}}), flush=True)
'''


def fake_host_script() -> Path:
    path = Path(tempfile.gettempdir()) / "amc_wx_lite_fake_host.py"
    path.write_text(FAKE_HOST, encoding="utf-8")
    return path


def make_client(**kwargs) -> LiteHostClient:
    script = fake_host_script()

    def spawn(_cmd, **popen_kwargs):
        popen_kwargs.pop("creationflags", None)
        return subprocess.Popen([sys.executable, str(script)], **popen_kwargs)

    client = LiteHostClient(sys.executable, spawn=spawn, **kwargs)
    client.start()
    return client


def test_windows_host_process_has_two_independent_no_window_barriers() -> None:
    class StartupInfo:
        def __init__(self) -> None:
            self.dwFlags = 0
            self.wShowWindow = -1

    class ProcessModule:
        CREATE_NO_WINDOW = 0x08000000
        STARTF_USESHOWWINDOW = 0x00000001
        SW_HIDE = 0
        STARTUPINFO = StartupInfo

    options = _hidden_process_options("nt", ProcessModule)

    assert options["creationflags"] == ProcessModule.CREATE_NO_WINDOW
    startup = options["startupinfo"]
    assert startup.dwFlags & ProcessModule.STARTF_USESHOWWINDOW
    assert startup.wShowWindow == ProcessModule.SW_HIDE
    assert _hidden_process_options("posix", ProcessModule) == {}


# ------------------------------------------------------------- parsowanie


def test_bad_json_line_is_skipped_not_fatal() -> None:
    assert decode_line("{to nie json") is None
    assert decode_line("") is None
    assert decode_line("   ") is None
    assert decode_line("[1,2,3]") is None, "protokol to obiekty, nie listy"
    assert decode_line('{"id":1,"result":{}}') == {"id": 1, "result": {}}


def test_classify_separates_events_from_responses() -> None:
    kind, payload = classify({"event": "playback.started", "data": {"title": "x"}})
    assert kind == "event" and payload == ("playback.started", {"title": "x"})

    # Host C# zapisuje "id" jako NAPIS - to jest wlasciwy kontrakt.
    kind, payload = classify({"id": "7", "result": {"ok": True}})
    assert kind == "response"
    assert isinstance(payload, Response) and payload.request_id == "7" and payload.error is None

    kind, payload = classify({"id": "7", "error": {"message": "nie ma pliku"}})
    assert kind == "response" and payload.error == "nie ma pliku"  # type: ignore[union-attr]

    # Liczba tez ma byc przyjeta i znormalizowana do napisu.
    kind, payload = classify({"id": 7, "result": {}})
    assert kind == "response" and payload.request_id == "7"  # type: ignore[union-attr]

    assert classify({"cos": "innego"})[0] == "ignore"


def test_event_without_data_still_parses() -> None:
    kind, payload = classify({"event": "radio.nowPlaying"})
    assert kind == "event" and payload == ("radio.nowPlaying", {})


# ---------------------------------------------------- rozmowa z procesem


def test_call_returns_result_from_real_child_process() -> None:
    client = make_client()
    try:
        result = client.call("files.listFolder", {"path": "/m"})
        assert result["op"] == "files.listFolder"
        assert result["args"] == {"path": "/m"}
    finally:
        client.close()


def test_play_media_sends_stable_identity_source_and_resume_in_one_request() -> None:
    client = make_client()
    try:
        result = client.play_media(
            "https://example.invalid/watch?v=abc",
            item_id="episode-stable-id",
            title="Rozmowa tygodnia",
            volume=37,
            rate=1.25,
            position_seconds=91.5,
        )
        assert result["op"] == "media.play"
        assert result["args"] == {
            "source": "https://example.invalid/watch?v=abc",
            "id": "episode-stable-id",
            "title": "Rozmowa tygodnia",
            "volume": 37,
            "rate": 1.25,
            "positionSeconds": 91.5,
            "sessionId": "podcasts",
        }
        archive = client.play_media(
            "https://example.invalid/archive.mp3",
            item_id="archive-id",
            title="Archiwum",
            volume=37,
            rate=1.0,
            duration_seconds=3600.0,
            session_id="radioarchiwista",
        )
        assert archive["args"]["durationSeconds"] == 3600.0
        assert "positionSeconds" not in archive["args"]
    finally:
        client.close()


def test_play_media_distinguishes_saved_resume_from_explicit_start() -> None:
    client = make_client()
    try:
        inherited = client.play_media(
            "https://example.invalid/episode.mp3",
            item_id="episode-id", title="Odcinek", volume=35, rate=1.0,
        )
        from_start = client.play_media(
            "https://example.invalid/episode.mp3",
            item_id="episode-id", title="Odcinek", volume=35, rate=1.0,
            position_seconds=0.0,
        )
        assert "positionSeconds" not in inherited["args"]
        assert from_start["args"]["positionSeconds"] == 0.0
    finally:
        client.close()


def test_play_file_distinguishes_missing_position_from_explicit_zero() -> None:
    client = make_client()
    try:
        inherited = client.play_file(
            "C:/Muzyka/a.mp3",
            item_id="local-a",
            volume=35,
            rate=1.0,
        )
        from_start = client.play_file(
            "C:/Muzyka/a.mp3",
            item_id="local-a",
            volume=35,
            rate=1.0,
            position_seconds=0.0,
        )
        assert inherited["args"] == {
            "sessionId": "files",
            "path": "C:/Muzyka/a.mp3",
            "id": "local-a",
            "volume": 35,
            "rate": 1.0,
        }
        assert from_start["args"]["positionSeconds"] == 0.0
    finally:
        client.close()


def test_local_resume_uses_named_configuration_and_checkpoint_operations() -> None:
    client = make_client()
    try:
        configured = client.configure_local_resume(
            False, local_resume_mode=1, podcast_resume_mode=2
        )
        checkpoint = client.checkpoint_local()
        assert configured == {
            "op": "local.resumeConfigure",
            "args": {
                "remember": False,
                "localResumeMode": 1,
                "podcastResumeMode": 2,
            },
        }
        assert checkpoint == {"op": "local.checkpoint", "args": {}}
    finally:
        client.close()


def test_local_transport_commands_name_the_session_explicitly() -> None:
    client = make_client()
    try:
        pause = client.pause_resume("radio")
        mute = client.toggle_mute("radio")
        seek = client.seek_by(-15.0, "files")
        volume = client.set_volume(48, "podcasts")
        status = client.status("radio")
        assert pause["args"] == {"sessionId": "radio"}
        assert mute["args"] == {"sessionId": "radio"}
        assert seek["args"] == {"deltaSeconds": -15.0, "sessionId": "files"}
        assert volume["args"] == {"volume": 48, "sessionId": "podcasts"}
        assert status["args"] == {"sessionId": "radio"}
    finally:
        client.close()


def test_nvda_bridge_uses_only_named_registration_and_correlated_reply_operations() -> None:
    calls: list[tuple[str, dict | None, dict]] = []
    client = object.__new__(LiteHostClient)
    client.call = lambda op, args=None, **kwargs: calls.append((op, args, kwargs))  # type: ignore[method-assign]
    client.configure_nvda_bridge(123456)
    client.reply_to_nvda(
        "żądanie-7", ok=False, message="Nie można wykonać polecenia"
    )
    assert calls == [
        ("nvda.configure", {"windowHandle": 123456}, {}),
        (
            "nvda.reply",
            {
                "requestId": "żądanie-7",
                "ok": False,
                "message": "Nie można wykonać polecenia",
            },
            {"timeout": 2.0},
        ),
    ]


def test_play_station_forwards_only_known_cached_audio_fields() -> None:
    calls: list[tuple[str, dict | None, dict]] = []
    client = object.__new__(LiteHostClient)
    client.call = lambda op, args=None, **kwargs: calls.append((op, args, kwargs))  # type: ignore[method-assign]

    client.play_station(
        "https://example.invalid/poznan_aac", volume=35,
        item_id="poznan", title="Poznań",
        audio={"bitrateKbps": 128, "codec": "AAC", "sampleRateHz": 48_000,
               "technicalId": "nie przekazuj"},
    )

    assert calls == [(
        "radio.play",
        {"url": "https://example.invalid/poznan_aac", "volume": 35,
         "id": "poznan", "title": "Poznań", "bitrateKbps": 128,
         "sampleRateHz": 48_000, "codec": "AAC"},
        {"timeout": 90.0},
    )]


def test_podcast_checkpoint_is_a_narrow_host_operation() -> None:
    client = make_client()
    try:
        result = client.checkpoint_podcast()
        assert result["op"] == "podcast.checkpoint"
        assert result["args"] == {}
    finally:
        client.close()


def test_podcast_refresh_uses_one_narrow_host_operation() -> None:
    client = make_client()
    try:
        current = client.refresh_podcasts("podcast-stable-id")
        all_sources = client.refresh_podcasts()
        assert current["op"] == "podcast.refresh"
        assert current["args"] == {"subscriptionId": "podcast-stable-id"}
        assert all_sources["op"] == "podcast.refresh"
        assert all_sources["args"] == {}
    finally:
        client.close()


def test_podcast_automatic_refresh_and_global_settings_use_named_operations() -> None:
    client = make_client()
    try:
        legacy_automatic = client.refresh_podcasts_automatically()
        automatic = client.refresh_podcasts_automatically(5)
        loaded = client.podcast_global_settings()
        saved = client.configure_podcast_global_settings(
            downloads_folder="D:/Podcasty",
            rss_refresh_interval_minutes=45,
            youtube_refresh_interval_minutes=180,
            automatic_refresh_batch_size=7,
        )
        assert legacy_automatic["op"] == "podcast.refreshAutomatic"
        assert legacy_automatic["args"] == {}
        assert automatic["op"] == "podcast.refreshAutomatic"
        assert automatic["args"] == {"cadenceSeconds": 300}
        assert loaded["op"] == "podcast.settingsGet"
        assert loaded["args"] == {}
        assert saved["op"] == "podcast.settingsSet"
        assert saved["args"] == {
            "downloadsFolder": "D:/Podcasty",
            "rssRefreshIntervalMinutes": 45,
            "youTubeRefreshIntervalMinutes": 180,
            "automaticRefreshBatchSize": 7,
        }
    finally:
        client.close()


def test_podcast_download_uses_one_narrow_host_operation_and_deduplicates_ids() -> None:
    client = make_client()
    try:
        result = client.download_podcast_episodes(["episode-1", "episode-1", "episode-2"])
        assert result["op"] == "podcast.download"
        assert result["args"] == {
            "episodeIds": ["episode-1", "episode-2"],
            "separateSourceFolders": False,
        }
        separated = client.download_podcast_episodes(
            ["episode-1"], separate_source_folders=True
        )
        assert separated["args"]["separateSourceFolders"] is True
    finally:
        client.close()


def test_podcast_favorite_uses_one_narrow_operation_and_separates_item_kinds() -> None:
    client = make_client()
    try:
        result = client.toggle_podcast_favorites(
            ["podcast-1", "podcast-1", "podcast-2"],
            ["episode-1", "episode-1"],
        )
        assert result["op"] == "podcast.toggleFavorite"
        assert result["args"] == {
            "subscriptionIds": ["podcast-1", "podcast-2"],
            "episodeIds": ["episode-1"],
        }
    finally:
        client.close()


def test_podcast_library_and_queue_use_separate_narrow_operations() -> None:
    client = make_client()
    try:
        library = client.toggle_podcast_library(
            ["podcast-1", "podcast-1", "podcast-2"]
        )
        queue = client.toggle_podcast_queue(
            ["episode-1", "episode-1", "episode-2"],
            play_next=True,
        )
        assert library["op"] == "podcast.toggleLibrary"
        assert library["args"] == {
            "subscriptionIds": ["podcast-1", "podcast-2"]
        }
        assert queue["op"] == "podcast.toggleQueue"
        assert queue["args"] == {
            "addOnly": False,
            "episodeIds": ["episode-1", "episode-2"],
            "playNext": True,
        }
    finally:
        client.close()


def test_podcast_playback_options_use_named_read_and_write_operations() -> None:
    client = make_client()
    try:
        read = client.podcast_playback_options("episode-1", "episode")
        saved = client.set_podcast_playback_options(
            "episode-1",
            "episode",
            {
                "resumePositionMode": 1,
                "playbackRate": 1.0,
                "loudnessNormalization": None,
                "smoothTrackTransitions": True,
                "interTrackSilenceMs": 0,
                "tempoAlgorithm": 1,
            },
        )
        assert read["op"] == "podcast.playbackOptions"
        assert read["args"] == {"itemId": "episode-1", "target": "episode"}
        assert saved["op"] == "podcast.playbackOptions.set"
        assert saved["args"] == {
            "itemId": "episode-1",
            "target": "episode",
            "resumePositionMode": 1,
            "playbackRate": 1.0,
            "loudnessNormalization": None,
            "smoothTrackTransitions": True,
            "interTrackSilenceMs": 0,
            "tempoAlgorithm": 1,
        }
    finally:
        client.close()


def test_podcast_save_as_uses_separate_info_and_copy_operations() -> None:
    client = make_client()
    try:
        info = client.podcast_save_as_info("episode-1")
        saved = client.save_podcast_episode_as(
            "episode-1", "D:/wymiana/Wybrany odcinek.mp3"
        )
        assert info["op"] == "podcast.downloadSaveAsInfo"
        assert info["args"] == {"episodeId": "episode-1"}
        assert saved["op"] == "podcast.downloadSaveAs"
        assert saved["args"] == {
            "episodeId": "episode-1",
            "path": "D:/wymiana/Wybrany odcinek.mp3",
        }
    finally:
        client.close()


def test_podcast_add_uses_one_narrow_host_operation() -> None:
    client = make_client()
    try:
        result = client.add_podcast_source(
            "https://example.invalid/feed.xml", "Moja nazwa"
        )
        assert result["op"] == "podcast.add"
        assert result["args"] == {
            "address": "https://example.invalid/feed.xml",
            "title": "Moja nazwa",
        }
    finally:
        client.close()


def test_podcast_directory_search_uses_one_narrow_host_operation() -> None:
    client = make_client()
    try:
        result = client.search_podcast_directories("nocne radio")
        assert result["op"] == "podcast.searchDirectories"
        assert result["args"] == {"query": "nocne radio"}
    finally:
        client.close()


def test_radio_directory_search_uses_one_narrow_host_operation() -> None:
    client = make_client()
    try:
        result = client.search_radio_directory("radio poznan")
        assert result["op"] == "radio.searchDirectory"
        assert result["args"] == {"query": "radio poznan"}
    finally:
        client.close()


def test_radio_browser_navigation_uses_bounded_read_only_operations() -> None:
    client = make_client()
    try:
        countries = client.browse_radio_countries()
        stations = client.browse_radio_stations("PL", "name", 100)
        assert countries["op"] == "radio.browseCountries"
        assert countries["args"] == {}
        assert stations["op"] == "radio.browseStations"
        assert stations["args"] == {
            "countryCode": "PL", "order": "name", "offset": 100,
        }
    finally:
        client.close()


def test_podcast_opml_uses_named_narrow_host_operations() -> None:
    client = make_client()
    try:
        inspected = client.inspect_podcast_opml("D:/wymiana/podcasty.opml")
        imported = client.import_podcast_opml(
            "D:/wymiana/podcasty.opml",
            ["https://example.invalid/a.xml", "https://example.invalid/a.xml"],
        )
        exported = client.export_podcast_opml("D:/wymiana/eksport.opml")
        youtube = client.export_youtube_subscriptions("D:/wymiana/youtube.csv")
        assert inspected["op"] == "podcast.opml.inspect"
        assert inspected["args"] == {"path": "D:/wymiana/podcasty.opml"}
        assert imported["op"] == "podcast.opml.import"
        assert imported["args"] == {
            "path": "D:/wymiana/podcasty.opml",
            "feedUrls": ["https://example.invalid/a.xml"],
        }
        assert exported["op"] == "podcast.opml.export"
        assert exported["args"] == {"path": "D:/wymiana/eksport.opml"}
        assert youtube["op"] == "podcast.youtube.export"
        assert youtube["args"] == {"path": "D:/wymiana/youtube.csv"}
    finally:
        client.close()


def test_profile_mutations_use_narrow_named_operations() -> None:
    client = make_client()
    try:
        calls = [
            client.rename_library_item("local-1", "Nowa nazwa"),
            client.rename_local_file(
                "local-1", "nowy plik", path="D:/nagrania/stary.mp3"
            ),
            client.relink_podcast_download(
                "D:/nagrania/stary.mp3", "D:/nagrania/nowy.mp3"
            ),
            client.rename_podcast_subscription("podcast-1", "Nowy podcast"),
            client.edit_radio_station(
                "radio-1", "Nowe radio", "https://example.invalid/radio"
            ),
            client.add_radio_station("Nowa stacja", "https://example.invalid/new"),
            client.import_playlist_to_library("D:/wymiana/stacje.m3u"),
            client.export_radio_favorites("D:/wymiana/ulubione.m3u"),
            client.toggle_radio_library(["radio-1"]),
            client.set_radio_collection_sort("library", "Alphabetical"),
            client.toggle_profile_favorites(
                "files",
                ["file:D:/muzyka/utwor.mp3"],
                paths=["D:/muzyka/utwor.mp3"],
            ),
            client.remove_profile_items("files", "favorites", ["local-1"]),
            client.recycle_local_files(["local-1"]),
        ]
        assert [call["op"] for call in calls] == [
            "library.renameTitle",
            "library.renameFile",
            "podcast.relinkDownload",
            "podcast.renameSubscription",
            "radio.editStation",
            "radio.addStation",
            "radio.importPlaylistToLibrary",
            "radio.exportFavorites",
            "radio.toggleLibrary",
            "radio.collectionSort",
            "library.toggleFavorite",
            "library.remove",
            "library.recycle",
        ]
        assert calls[2]["args"] == {
            "oldPath": "D:/nagrania/stary.mp3",
            "newPath": "D:/nagrania/nowy.mp3",
        }
        assert calls[5]["args"] == {
            "name": "Nowa stacja",
            "url": "https://example.invalid/new",
        }
        assert calls[1]["args"] == {
            "itemId": "local-1",
            "name": "nowy plik",
            "path": "D:/nagrania/stary.mp3",
        }
        assert calls[6]["args"] == {"path": "D:/wymiana/stacje.m3u"}
        assert calls[7]["args"] == {"path": "D:/wymiana/ulubione.m3u"}
        assert calls[8]["args"] == {"itemIds": ["radio-1"]}
        assert calls[9]["args"] == {
            "view": "library",
            "mode": "Alphabetical",
        }
        assert calls[10]["args"] == {
            "sessionId": "files",
            "itemIds": ["file:D:/muzyka/utwor.mp3"],
            "paths": ["D:/muzyka/utwor.mp3"],
        }
    finally:
        client.close()


def test_removing_from_podcast_playlist_names_the_playlist_explicitly() -> None:
    client = make_client()
    try:
        result = client.remove_profile_items(
            "podcasts",
            "podcastPlaylistContents",
            ["episode-1"],
            playlist_id="playlist-1",
        )
        assert result == {
            "op": "library.remove",
            "args": {
                "sessionId": "podcasts",
                "view": "podcastPlaylistContents",
                "itemIds": ["episode-1"],
                "playlistId": "playlist-1",
            },
        }
    finally:
        client.close()


def test_profile_playlists_use_one_read_and_one_atomic_replace_operation() -> None:
    client = make_client()
    try:
        loaded = client.profile_playlists("local")
        saved = client.replace_profile_playlists(
            "local",
            [
                {
                    "playlistId": "p1",
                    "name": "Poranek",
                    "createdUtcTicks": 638000000000000000,
                    "itemIds": ["a", "b"],
                }
            ],
        )
        moved = client.move_profile_playlist_items(
            "local", "p1", ["b", "c"], ["a", "b", "c"], -1
        )
        placed = client.place_profile_playlist_items_before(
            "local", "p1", ["a", "c"], "b"
        )
        assert loaded["op"] == "library.playlists"
        assert loaded["args"] == {"sessionId": "local"}
        assert saved["op"] == "library.playlists.replace"
        assert saved["args"]["sessionId"] == "local"
        assert saved["args"]["playlists"][0]["name"] == "Poranek"
        assert saved["args"]["playlists"][0]["itemIds"] == ["a", "b"]
        assert moved == {
            "op": "library.playlist.move",
            "args": {
                "sessionId": "local",
                "playlistId": "p1",
                "selectedItemIds": ["b", "c"],
                "visibleItemIds": ["a", "b", "c"],
                "direction": -1,
            },
        }
        assert placed == {
            "op": "library.playlist.placeBefore",
            "args": {
                "sessionId": "local",
                "playlistId": "p1",
                "selectedItemIds": ["a", "c"],
                "targetItemId": "b",
            },
        }
    finally:
        client.close()


def test_radio_manual_order_uses_narrow_named_operations() -> None:
    client = make_client()
    try:
        moved = client.move_radio_collection_items(
            "library", ["radio-2"], ["radio-1", "radio-2", "radio-3"], -1
        )
        placed = client.place_radio_collection_items_before(
            "favorites",
            ["radio-3"],
            ["radio-1", "radio-2", "radio-3"],
            "radio-1",
        )
        assert moved == {
            "op": "radio.collectionMove",
            "args": {
                "view": "library",
                "selectedItemIds": ["radio-2"],
                "visibleItemIds": ["radio-1", "radio-2", "radio-3"],
                "direction": -1,
            },
        }
        assert placed == {
            "op": "radio.collectionPlaceBefore",
            "args": {
                "view": "favorites",
                "selectedItemIds": ["radio-3"],
                "visibleItemIds": ["radio-1", "radio-2", "radio-3"],
                "targetItemId": "radio-1",
            },
        }
    finally:
        client.close()


def test_current_radio_information_uses_a_narrow_read_only_operation() -> None:
    client = make_client()
    try:
        result = client.current_radio_broadcast_information()
        assert result["op"] == "radio.currentBroadcastInformation"
        assert result["args"] == {}
    finally:
        client.close()


def test_state_json_path_is_passed_explicitly_to_the_host() -> None:
    client = LiteHostClient(
        "host.exe",
        library_db="library.db",
        podcasts_db="podcasts.db",
        state_json="state.json",
    )
    assert client._command()[-6:] == [
        "--library-db", "library.db",
        "--podcasts-db", "podcasts.db",
        "--state-json", "state.json",
    ]


def test_soloist_settings_are_separate_from_profile_state() -> None:
    client = LiteHostClient(
        "host.exe", state_json="profile/state.json",
        soloist_settings="private/spotify-soloist.json",
        soloist_data_dir="private/soloist-data",
    )
    assert client._command()[-6:] == [
        "--state-json", "profile/state.json",
        "--soloist-settings", "private/spotify-soloist.json",
        "--soloist-data-dir", "private/soloist-data",
    ]


def test_release_profile_and_common_snapshot_are_passed_explicitly_to_host() -> None:
    client = LiteHostClient(
        "host.exe",
        release_profile="public",
        common_data_snapshot="common-data.json",
    )
    assert client._command()[-4:] == [
        "--release-profile", "public",
        "--common-data-snapshot", "common-data.json",
    ]


def test_common_data_snapshot_client_uses_narrow_operations() -> None:
    client = make_client()
    try:
        assert client.export_common_data_snapshot({"global": ["radio"]}) == {
            "op": "profile.commonDataExport",
            "args": {"searchHistory": {"global": ["radio"]}},
        }
        assert client.common_data_snapshot_status() == {
            "op": "profile.commonDataStatus",
            "args": {},
        }
        assert client.import_common_data_snapshot(accept_test_data=True) == {
            "op": "profile.commonDataImport",
            "args": {"acceptTestData": True},
        }
        assert client.export_backup(
            "C:/kopie/radio.amcradio.json", ["radio"]
        ) == {
            "op": "profile.backupExport",
            "args": {
                "path": "C:/kopie/radio.amcradio.json",
                "sections": ["radio"],
            },
        }
        assert client.inspect_backup("C:/kopie/radio.amcradio.json") == {
            "op": "profile.backupInspect",
            "args": {"path": "C:/kopie/radio.amcradio.json"},
        }
        assert client.import_backup(
            "C:/kopie/radio.amcradio.json", ["radio"]
        ) == {
            "op": "profile.backupImport",
            "args": {
                "path": "C:/kopie/radio.amcradio.json",
                "sections": ["radio"],
            },
        }
    finally:
        client.close()


def test_host_error_is_raised_as_host_error_not_crash() -> None:
    client = make_client()
    try:
        try:
            client.call("boom")
        except HostError as error:
            assert "nie znalazlem pliku" in str(error)
        else:
            raise AssertionError("ZALOZENIE NIESPELNIONE: blad hosta mial podniesc HostError")
        # Po bledzie polaczenie DZIALA dalej.
        assert client.call("ping")["op"] == "ping"
    finally:
        client.close()


def test_garbage_and_stderr_do_not_break_the_stream() -> None:
    # Atrapa wypisuje smiec na stdout i diagnostyke na stderr ZANIM odpowie.
    diagnostics: list[str] = []
    client = make_client(on_stderr=diagnostics.append)
    try:
        assert client.call("ping")["op"] == "ping"
        time.sleep(0.2)
        assert any("diagnostyka" in line for line in diagnostics), "stderr trafia do logu"
    finally:
        client.close()


def test_events_reach_the_handler() -> None:
    events: list[tuple[str, dict]] = []
    client = make_client(on_event=lambda name, data: events.append((name, data)))
    try:
        client.call("withEvent")
        deadline = time.time() + 3
        while time.time() < deadline and not any(n == "playback.started" for n, _ in events):
            time.sleep(0.05)
        assert any(n == "playback.started" for n, _ in events)
    finally:
        client.close()


def test_responses_match_their_own_requests() -> None:
    client = make_client()
    try:
        for index in range(20):
            result = client.call("op", {"n": index})
            assert result["args"]["n"] == index, "odpowiedz nalezy do wlasnego zadania"
    finally:
        client.close()


def test_timeout_does_not_wedge_the_client() -> None:
    client = make_client()
    try:
        try:
            client.call("slow", timeout=0.3)
        except HostUnavailable as error:
            assert "nie odpowiedzial" in str(error)
        else:
            raise AssertionError("ZALOZENIE NIESPELNIONE: mial byc limit czasu")
        # Spozniona odpowiedz nie moze zostac wzieta za odpowiedz nastepnego zadania.
        time.sleep(3)
        assert client.call("ping")["op"] == "ping"
    finally:
        client.close()


def test_closing_stdin_ends_the_host() -> None:
    client = make_client()
    client.call("ping")
    client.close()
    assert not client.alive, "host konczy sie na EOF, bez zabijania procesu"


def test_calls_after_close_fail_clearly() -> None:
    client = make_client()
    client.close()
    try:
        client.call("ping")
    except HostUnavailable:
        return
    raise AssertionError("ZALOZENIE NIESPELNIONE: po zamknieciu mial byc jasny blad")


def test_missing_executable_is_reported_before_spawning() -> None:
    client = LiteHostClient("/nie/ma/takiego/amc_lite_host.exe")
    try:
        client.start()
    except HostUnavailable as error:
        assert "Nie znaleziono silnika" in str(error)
        return
    raise AssertionError("ZALOZENIE NIESPELNIONE: brak pliku mial byc zgloszony")


def test_dying_host_unblocks_waiting_callers() -> None:
    client = make_client()
    try:
        client.call("quit", timeout=1.0)
    except (HostUnavailable, HostError):
        pass
    deadline = time.time() + 3
    while time.time() < deadline and client.alive:
        time.sleep(0.05)
    try:
        client.call("ping", timeout=1.0)
    except HostUnavailable:
        return
    finally:
        client.close()
    raise AssertionError("ZALOZENIE NIESPELNIONE: wywolanie do martwego hosta mialo zawiesc")
