from __future__ import annotations

import json

import pytest

from amc_wx_lite import command_palette, menu_model, polskie_radio_source as source
from amc_wx_lite.item_information import item_properties_text
from amc_wx_lite.list_model import Row
from amc_wx_lite.navigation import Navigator, PlayMedia, SessionId, View
from amc_wx_lite.shortcuts import Action, Chord, describe, describe_action, resolve


@pytest.mark.parametrize("profile", ["test", "public"])
@pytest.mark.parametrize("session", [SessionId.PODCASTS, SessionId.RADIO])
@pytest.mark.parametrize("player", [False, True])
def test_catalog_command_surfaces(monkeypatch, profile, session, player):
    monkeypatch.setenv("AMC_RELEASE_PROFILE", profile)
    available = profile == "test" and session is SessionId.PODCASTS and not player
    action = Action.OPEN_POLSKIE_RADIO
    chord = Chord("B", alt=True, shift=True)
    context = dict(
        player_view=player, radio_session=session is SessionId.RADIO,
        podcast_session=session is SessionId.PODCASTS,
    )
    assert (resolve(chord, **context) is action) is available
    assert resolve(Chord("B", ctrl=True), **context) is Action.VIEW_ALL_BOOKMARKS
    menu = {item.action: item for group in menu_model.menus_for_session(
        session, player_view=player,
    ) for item in group.items}
    palette = {entry.action: entry for entry in command_palette.entries_for_session(
        session, player_view=player,
    )}
    assert (action in menu) is (action in palette) is available
    assert menu[Action.VIEW_ALL_BOOKMARKS].shortcut == "Ctrl+B"
    label = "Podcasty i YouTube" if session is SessionId.PODCASTS else "Radio"
    help_rows = dict(describe(label, player_view=player))
    assert (chord.canonical in help_rows) is available
    if available:
        assert menu[action].shortcut == palette[action].shortcut == chord.canonical
        assert palette[action].name == "Podcasty Polskiego Radia"
        assert help_rows[chord.canonical] == describe_action(action, label)


SERIES_ID = "c6b6193a-b67f-4230-9c6e-166f4567bed3"
EPISODE_ID = "5f173927-2365-4cb7-a31f-3b1dee6b1540"
PUBLIC_URL = "https://www.polskieradio.pl/podcasty/proba/pierwszy"
AUDIO_URL = "https://cdn6.polskieradio.pl/audio.mp3"


def flight(*objects):
    payload = ":".join(json.dumps(obj, separators=(",", ":")) for obj in objects)
    return "<script>self.__next_f.push(" + json.dumps([1, payload]) + ")</script>"


def series():
    return {"id": SERIES_ID, "title": "Próba", "slug": "proba", "generateRss": False}


def episode():
    return {
        "id": EPISODE_ID, "title": "Odcinek", "slug": "pierwszy",
        "podcastId": SERIES_ID, "audioContentUrl": AUDIO_URL,
        "audioDuration": 120, "description": "Opis odcinka",
    }


def test_episode_reuses_podcast_player_and_preserves_library_cursor():
    row, = source.episode_rows(flight(series(), episode()), "proba")
    navigator = Navigator()
    navigator.switch_session(SessionId.PODCASTS)
    navigator.session.model.replace([Row("library", "Biblioteka", "podcast")])
    view = navigator.session.library_view
    intents = navigator.play_polskie_radio_episode(row)
    play = next(intent for intent in intents if isinstance(intent, PlayMedia))
    assert (play.source, play.duration_seconds, play.item_id) == (AUDIO_URL, 120, row.item_id)
    assert navigator.session.view is View.PLAYER
    assert navigator.session.model.selected_id == "library"
    assert navigator.session.library_view is view
    assert navigator.session.playback_source_rows == (row,)
    assert row.address == PUBLIC_URL
    assert "Opis odcinka" in item_properties_text(row, session_label="Podcasty i YouTube")


def test_refresh_bypasses_cache_and_expiry_fetches_again(monkeypatch):
    rows = [flight(series()), flight(series(), episode()), flight(series())]
    timestamp = [0]

    class Response:
        url = "https://www.polskieradio.pl/podcasty/proba"

        def __enter__(self):
            return self

        def __exit__(self, *_args):
            return False

        def read(self, _limit):
            return rows.pop(0).encode()

    monkeypatch.setattr(source.urllib.request, "urlopen", lambda *_, **__: Response())
    monkeypatch.setattr(source.time, "time", lambda: timestamp[0])
    catalog = source.PolskieRadioSource()
    assert catalog.load("series", "proba") == []
    assert catalog.load("series", "proba") == []
    assert len(catalog.load("series", "proba", refresh=True)) == 1
    timestamp[0] = 900
    assert catalog.load("series", "proba") == []


def test_polskie_radio_episode_uses_standard_resume_and_playback_intent():
    data = episode()
    data["audioDuration"] = 4036
    row, = source.episode_rows(flight(series(), data), "proba")
    navigator = Navigator()
    navigator.switch_session(SessionId.PODCASTS)
    navigator.session.model.replace([Row("selection", "Subskrypcje", "folder")])
    intents = navigator.play_polskie_radio_episode(row)
    play = next(intent for intent in intents if isinstance(intent, PlayMedia))
    assert play.duration_seconds == 4036
    assert play.source == AUDIO_URL
    assert navigator.session.view is View.PLAYER
    assert navigator.session.model.selected_id == "selection"


def test_information_menu_labels_expose_only_the_intentional_name():
    items = {item.action: item for menu in menu_model.menus_for_session(
        SessionId.PODCASTS,
    ) for item in menu.items}
    assert items[Action.ITEM_PROPERTIES].label == "Właściwości i informacje…"
    assert items[Action.ITEM_PROPERTIES].shortcut == "Alt+Return"
    assert items[Action.QUICK_INFORMATION].label == "Szybkie informacje o elemencie"
    assert items[Action.QUICK_INFORMATION].shortcut == "Alt+T"
