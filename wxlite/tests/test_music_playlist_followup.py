from __future__ import annotations

from types import SimpleNamespace

import pytest

from amc_wx_lite import gui
from amc_wx_lite.apple_music_library import AppleMusicLibraryClient
from amc_wx_lite.apple_music_source import records_from_resources
from amc_wx_lite.command_palette import entries_for_session
from amc_wx_lite.list_model import Row
from amc_wx_lite.music_playlist_import import (
    TrackProposal, TrackRequest, parse_track_list, proposal_for, propose_track,
)
from amc_wx_lite.music_playlist_write import append_streaming_playlists
from amc_wx_lite.navigation import SessionId
from amc_wx_lite.recognition_actions import save_track_action, quick_actions
from amc_wx_lite.shortcuts import Action, describe_action


def track(identity, title="Lights", artist="Zoë Kowalska", album="December"):
    return Row(
        identity, title, "track", service_id=identity, artist_name=artist,
        related_album_title=album, related_album_service_id="album-id",
        duration_ticks=2_000_000_000,
    )


def test_plain_text_and_separated_input_match_both_music_fields():
    plain, separate = parse_track_list(
        "# lista\nZoe Kowalska Lights\nZoë Kowalska Lights\nKowalska — Drugi utwór\n"
    )
    assert (separate.artist, separate.title) == ("Kowalska", "Drugi utwór")
    right, cover = track("right"), track("cover", artist="Someone")
    assert propose_track(plain, (cover, right)).exact is right
    assert propose_track(plain, (right, right)).exact is right
    assert propose_track(plain, (right, track("other"))).exact is None
    assert propose_track(TrackRequest("Lights"), (right,)).exact is None


def test_recognized_album_disambiguates_and_spotify_can_retry_structured_lookup():
    request = TrackRequest.recognized({
        "title": "Lights", "artist": "Zoë Kowalska", "album": "December",
    })
    right, other = track("right"), track("other", album="Not the album")
    queries = []

    def lookup(query):
        queries.append(query)
        return (right, other) if len(queries) == 2 else (other,)

    assert proposal_for(request, lookup, spotify=True).exact is right
    assert queries == ['Zoë Kowalska Lights', 'artist:"Zoë Kowalska" track:"Lights"']


@pytest.mark.parametrize("service", ["spotify", "tidal"])
def test_batch_writer_skips_retries_and_checks_destination(service):
    written = []
    tracks = []

    def save(ids, items):
        assert ids == ["p"]
        tracks.extend(items)
        written.append([item["externalId"] for item in items])
        return {"added": len(items)}

    def browse(**arguments):
        if arguments["kind"] == "album":
            return {"items": [{
                "id": "catalogue-two", "externalId": "two", "kind": "track",
                "title": "Different title", "artist": "Someone",
            }]}
        return {"items": tracks}

    client = SimpleNamespace(
        spotify_playlist_targets=lambda: {"playlists": [{"id": "p", "name": "Wybór"}]},
        tidal_collection_view=lambda _: {"items": [{"externalId": "p", "title": "Wybór"}]},
        spotify_container_items=browse, tidal_container_items=browse,
        spotify_playlist_add_items=save, tidal_playlist_add_items=save,
    )
    rows = (track("one"), Row("album", "Album", "album", service_id="album-id"))
    assert append_streaming_playlists(client, service, ["p"], rows)[0][1].added == 2
    assert append_streaming_playlists(client, service, ["p"], rows)[0][1].existing == 2
    assert append_streaming_playlists(client, service, ["other"], rows)[0][1].missing == 2
    assert written == [["one", "two"]]


def test_batch_writer_rereads_after_timeout_without_a_second_post():
    writes = []
    shown_tracks = []

    def save(_ids, items):
        writes.append(items)
        shown_tracks.extend(items)
        raise TimeoutError()

    client = SimpleNamespace(
        spotify_playlist_targets=lambda: {"playlists": [{"id": "p", "name": "Wybór"}]},
        spotify_container_items=lambda **_args: {"items": shown_tracks},
        spotify_playlist_add_items=save,
    )
    result = append_streaming_playlists(client, "spotify", ["p"], (track("one"),))[0][1]
    assert result.added == 1 and result.missing == 0
    assert len(writes) == 1


def test_apple_music_rechecks_editability_and_skips_catalogue_duplicates():
    def apple_song(identity, *, lib=False, catalog_id=None):
        return {
            "id": identity, "type": "library-songs" if lib else "songs",
            "attributes": {"name": "Utwór", "playParams": {"catalogId": catalog_id}},
        }

    def playlist(identity, name, editable):
        return {"id": identity, "type": "library-playlists",
                "attributes": {"name": name, "canEdit": editable}}

    def get(path, _params):
        if path == "/v1/me/library/playlists":
            return {"data": [playlist("editable", "Mój wybór", True),
                             playlist("locked", "Polecana", False)]}
        assert path == "/v1/me/library/playlists/editable/tracks"
        return {"data": [apple_song("library-old", lib=True, catalog_id="old")]}

    writes = []
    adapter = AppleMusicLibraryClient(SimpleNamespace(
        _get=get, playlist_add_tracks=lambda *args, **kwargs: writes.append((args, kwargs)),
    ))
    choices = adapter.editable_playlist_targets()
    assert list(choices) == ["editable"]
    assert choices["editable"].accessible_label == "Mój wybór"
    selected = records_from_resources([apple_song("old"), apple_song("new")])
    results = dict(adapter.append_playlists(["editable", "locked"], selected))
    assert writes == [(("editable", ["new"]), {"track_kind": "songs"})]
    assert results["editable"].added == results["editable"].existing == 1
    assert results["locked"].missing == 2


def test_file_command_has_matching_menu_help_and_palette():
    action = Action.ADD_PLAYLIST_TRACKS_FROM_FILE
    for session in SessionId:
        entries = [item for item in entries_for_session(session) if item.action is action]
        assert bool(entries) is (session in (SessionId.SPOTIFY, SessionId.TIDAL))
        if entries:
            assert entries[0].name == "Dodaj utwory z pliku do playlisty…"
            assert entries[0].shortcut is None
            assert "spis utworów" in describe_action(action)


def test_right_arrow_has_playable_track_and_album_options_for_both_services():
    actions = quick_actions(
        {"title": "Lights", "artist": "Zoë Kowalska"}, "spotify", include_both_albums=True,
    )
    assert {(action.service, action.entity) for action in actions if action.operation == "show_amc"} == {
        ("spotify", "track"), ("spotify", "album"), ("tidal", "track"), ("tidal", "album"),
        ("spotify", "artist"),
    }
    assert save_track_action("tidal").label == "Dodaj utwór do Ulubionych TIDAL"
    assert save_track_action("appleMusic") is None


@pytest.mark.parametrize("service", ["spotify", "tidal"])
def test_recognition_save_only_adds_the_song_to_the_service_library(service):
    written = []
    notifications = []
    frame = SimpleNamespace(
        _change_spotify_search_result_membership=lambda entries, **kwargs: written.append(
            (SessionId.SPOTIFY, entries, kwargs),
        ),
        _change_tidal_search_result_membership=lambda entries, **kwargs: written.append(
            (SessionId.TIDAL, entries, kwargs),
        ),
    )
    row = track("known")
    for _ in range(2):
        gui.LiteFrame._save_recognized_track(frame, service, row, announce=notifications.append)
    assert len(written) == 2
    for target, entries, kwargs in written:
        assert target is SessionId(service)
        assert entries[0].row is row
        assert kwargs["favorite"] is True and kwargs["add"] is True
    gui.LiteFrame._save_recognized_track(
        frame, service, Row("album", "Album", "album", service_id="album-id"),
        announce=notifications.append,
    )
    assert len(written) == 2
    assert notifications == ["Wybierz rozpoznany utwór z katalogu usługi."]


def test_ambiguous_proposal_keeps_focus_and_only_executes_an_explicit_choice():
    selected, spoken, focuses, writes = [1], [], [], []
    model = SimpleNamespace(
        GetSelection=lambda: selected[-1], SetSelection=selected.append,
        SetName=lambda label: spoken.append(label), Set=lambda _choices: None,
        SetFocus=lambda: focuses.append(True),
    )
    window = SimpleNamespace(
        _track_choice=None, _action_labels=["Utwór", "Album"],
        _set_status=spoken.append, _save_proposed_track=lambda action, row: writes.append((action, row)),
        actions=model,
    )
    action = save_track_action("spotify")
    one, two = track("one"), track("two", album="Another edition")
    proposal = TrackProposal(TrackRequest("Kowalska Lights"), (one, two), None)
    gui.RecognitionActionsWindow._choose_track_to_save(window, action, proposal)
    assert selected[-1] == 0
    assert writes == []
    gui.RecognitionActionsWindow._finish_track_choice(window, append=False)
    assert selected[-1] == 1
    assert writes == []

    gui.RecognitionActionsWindow._choose_track_to_save(window, action, proposal)
    model.SetSelection(1)
    gui.RecognitionActionsWindow._finish_track_choice(window, append=True)
    assert writes == [(action, two)]
    assert window._track_choice is None
    assert selected[-1] == 1
    assert len(focuses) == 4


@pytest.mark.parametrize("service", ["spotify", "tidal"])
@pytest.mark.parametrize("outcome", ["closed", "changed", "cancel", "empty", "confirmed"])
def test_recognized_playlist_requires_fresh_explicit_choice(monkeypatch, service, outcome):
    import threading
    from amc_wx_lite.service_picker import ServiceDestination, ServiceDestinationCache
    calls, opened, focus = [], [], []
    target = ServiceDestination("private-id", "Na wieczór", "Na wieczór")
    origin = SimpleNamespace(IsShown=lambda: outcome != "closed")
    row = track("known")

    class Picker:
        def __init__(self, parent, *, choices, target_label, provider):
            assert parent is origin
            assert not choices[0].selected
            assert target_label == row.title
            assert provider.casefold() == service
            opened.append(True)
        def __enter__(self):
            return self
        def __exit__(self, *args):
            pass
        def ShowModal(self):
            return gui.wx.ID_CANCEL if outcome == "cancel" else gui.wx.ID_OK
        selected_playlist_ids = [] if outcome == "empty" else ["private-id"]
        new_playlists = []

    def append(client, provider, targets, rows):
        calls.append((provider, targets, rows))
        return [("private-id", SimpleNamespace(missing=0, message="Dodano"))]

    monkeypatch.setattr(gui, "SpotifyPlaylistDialog", Picker)
    monkeypatch.setattr(gui, "streaming_playlist_targets", lambda *_: {"private-id": target})
    monkeypatch.setattr(gui, "append_streaming_playlists", append)
    frame = SimpleNamespace(
        client=object(), _playlist_membership_pending=False,
        _service_destination_cache=ServiceDestinationCache(), _playlist_write_lock=threading.Lock(),
        state=SimpleNamespace(service_picker_destination_ids={service + ":playlists": ["private-id"]}),
        _save_state=lambda: None,
        runner=SimpleNamespace(submit=lambda name, work, done, failed: done(work())),
    )
    for _ in range(2):
        gui.LiteFrame._choose_matched_playlist(
            frame, service, (row,), origin=origin, announce=lambda msg: None,
            focus=lambda: focus.append(True), still_selected=lambda: outcome != "changed",
        )
        assert not frame._playlist_membership_pending
    assert len(opened) == len(focus) == (0 if outcome in ("closed","changed") else 2)
    assert calls == ([(service, ["private-id"], (row,))] * 2 if outcome == "confirmed" else [])

def test_recognition_opens_the_existing_playlist_picker_from_context():
    from amc_wx_lite.recognition_actions import RecognitionAction, write_commands
    chosen = track("known")
    calls = []
    commands = write_commands(RecognitionAction("test","TIDAL","show_amc","tidal","track"),playlist=True)
    action = next(c for c in commands if c.operation == "save_playlist")
    window = SimpleNamespace(
        _choose_playlist=lambda *args, **kwargs: calls.append((args, kwargs)),
        actions=SimpleNamespace(GetSelection=lambda:0, SetFocus=lambda: None),
        _membership_status=lambda _message: None, _closing=False, _track_choice=None,
        _write_commands=lambda: commands,
    )
    window._save_proposed_track = lambda cmd, row: gui.RecognitionActionsWindow._save_proposed_track(window, cmd, row)
    proposal = TrackProposal(TrackRequest("Kowalska Lights"), (chosen,), chosen)
    gui.RecognitionActionsWindow._choose_track_to_save(window, action, proposal)
    assert calls[0][0] == ("tidal", (chosen,))
    assert calls[0][1]["origin"] is window and calls[0][1]["still_selected"]()
    window._closing=True
    assert not calls[0][1]["still_selected"]()
