"""One command and capability model for the Test-only comments view."""

from __future__ import annotations

from types import SimpleNamespace
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from test_gui_logic import install_wx_stub

install_wx_stub()

from amc_wx_lite import menu_model, shortcuts
from amc_wx_lite.command_palette import entries_for_session
from amc_wx_lite.gui import LiteFrame
from amc_wx_lite.navigation import SessionId, View
from amc_wx_lite.podcast_source import youtube_comments_page_url
from amc_wx_lite.release_profile import TEST_PROFILE, PUBLIC_PROFILE, YOUTUBE_COMMENTS_CAPABILITY
from amc_wx_lite.shortcuts import Action, Chord, describe, describe_action, resolve


def actions_in_menu():
    return [item for menu in menu_model.menus_for_session(
        SessionId.PODCASTS, youtube_account_available=True,
    ) for item in menu.items if item.action is Action.SHOW_YOUTUBE_COMMENTS]


def test_test_profile_menu_palette_help_and_shortcut_agree(monkeypatch):
    monkeypatch.setattr(menu_model, "current_profile", lambda: TEST_PROFILE)
    monkeypatch.setattr(shortcuts, "current_profile", lambda: TEST_PROFILE)
    assert YOUTUBE_COMMENTS_CAPABILITY in TEST_PROFILE.capabilities
    menu = actions_in_menu()
    assert len(menu) == 1 and menu[0].shortcut == "Alt+C"
    assert menu[0].needs_youtube_comments_item
    palette = [entry for entry in entries_for_session(
        SessionId.PODCASTS, youtube_account_available=True,
    ) if entry.action is Action.SHOW_YOUTUBE_COMMENTS]
    assert len(palette) == 1 and palette[0].shortcut == "Alt+C"
    assert "Komentarze YouTube" in palette[0].name
    assert not [entry for entry in entries_for_session(
        SessionId.SPOTIFY, youtube_account_available=True,
    ) if entry.action is Action.SHOW_YOUTUBE_COMMENTS]
    assert not [item for menu in menu_model.menus_for_session(
        SessionId.SPOTIFY, youtube_account_available=True,
    ) for item in menu.items if item.action is Action.SHOW_YOUTUBE_COMMENTS]
    assert dict(describe("Podcasty i YouTube", {Action.SHOW_YOUTUBE_COMMENTS})) == {
        "Alt+C": describe_action(Action.SHOW_YOUTUBE_COMMENTS, "Podcasty i YouTube")
    }
    for player in (False, True):
        assert resolve(
            Chord("C", alt=True), player_view=player, radio_session=False,
            podcast_session=True, youtube_account_available=True,
        ) is Action.SHOW_YOUTUBE_COMMENTS


def test_public_profile_hides_but_test_without_account_shows_command(monkeypatch):
    monkeypatch.setattr(menu_model, "current_profile", lambda: PUBLIC_PROFILE)
    monkeypatch.setattr(shortcuts, "current_profile", lambda: PUBLIC_PROFILE)
    assert YOUTUBE_COMMENTS_CAPABILITY not in PUBLIC_PROFILE.capabilities
    assert not actions_in_menu()
    assert not [entry for entry in entries_for_session(
        SessionId.PODCASTS, youtube_account_available=True,
    ) if entry.action is Action.SHOW_YOUTUBE_COMMENTS]
    assert resolve(
        Chord("C", alt=True), player_view=False, radio_session=False,
        podcast_session=True, youtube_account_available=True,
    ) is None
    assert "Alt+C" not in dict(describe("Podcasty i YouTube"))
    monkeypatch.setattr(menu_model, "current_profile", lambda: TEST_PROFILE)
    monkeypatch.setattr(shortcuts, "current_profile", lambda: TEST_PROFILE)
    assert [item for menu in menu_model.menus_for_session(
        SessionId.PODCASTS, youtube_account_available=False,
    ) for item in menu.items if item.action is Action.SHOW_YOUTUBE_COMMENTS]
    assert resolve(
        Chord("C", alt=True), player_view=False, radio_session=False,
        podcast_session=True, youtube_account_available=False,
    ) is Action.SHOW_YOUTUBE_COMMENTS


def test_only_youtube_episode_has_comments_target():
    def row(url, *, kind="episode", service_kind="youtubeVideo"):
        return SimpleNamespace(url=url, kind=kind, service_kind=service_kind)

    assert youtube_comments_page_url(row("https://www.youtube.com/watch?v=abcdefghijk"))
    assert youtube_comments_page_url(row("https://youtu.be/abcdefghijk"))
    assert youtube_comments_page_url(row("https://www.youtube.com/watch?v=abcdefghijk", kind="podcast")) is None
    assert youtube_comments_page_url(row("https://www.instagram.com/reel/abcdefghijk", service_kind="instagramVideo")) is None
    assert youtube_comments_page_url(row("https://youtube.com.evil.example/watch?v=abcdefghijk")) is None


def test_invocation_submits_only_for_selected_youtube_video(monkeypatch):
    monkeypatch.setattr("amc_wx_lite.gui.current_profile", lambda: TEST_PROFILE)
    messages = []
    submitted = []
    calls = []
    row = SimpleNamespace(
        item_id="episode-1", kind="episode", service_kind="youtubeVideo",
        url="https://www.youtube.com/watch?v=abcdefghijk",
    )
    state = SimpleNamespace(view=View.LIST, model=SimpleNamespace(selected_row=row))
    frame = SimpleNamespace(
        navigator=SimpleNamespace(active=SessionId.PODCASTS, sessions={SessionId.PODCASTS: state}),
        announcer=SimpleNamespace(say=messages.append),
        client=SimpleNamespace(youtube_comments=lambda **kwargs: calls.append(kwargs)),
        runner=SimpleNamespace(submit=lambda *args: submitted.append(args)),
    )
    LiteFrame._show_youtube_comments(frame)
    assert len(submitted) == 1 and submitted[0][0] == "youtube-comments"
    submitted[0][1]()
    assert calls == [{"address": row.url}]
    state.model.selected_row = SimpleNamespace(item_id="other", kind="podcast", url="")
    LiteFrame._show_youtube_comments(frame)
    assert len(submitted) == 1
    assert "jednego filmu" in messages[-1]
