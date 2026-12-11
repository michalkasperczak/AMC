from __future__ import annotations

import math
from pathlib import Path

from amc_wx_lite.audio_clip import (
    AudioEditSettingsReadError,
    AudioClipSelection,
    AudioClipContext,
    AudioClipTrackEndIntent,
    append_clip_confirmation_text,
    clip_context_from_status,
    describe_backup_outcome,
    format_choices_from_payload,
    format_clip_time,
    load_keep_audio_edit_backups,
    resolve_keep_audio_edit_backups,
    read_clip_selections,
    remove_clip_confirmation_text,
    resolve_clip_end_position,
    restore_clip_selection,
    suggested_clip_file_name,
    update_clip_selections,
)
from amc_wx_lite.host_client import LiteHostClient
from amc_wx_lite.menu_model import build_menus
from amc_wx_lite.shortcuts import Action, Chord, resolve


def test_selection_matches_csharp_order_and_clamping_rules() -> None:
    selection = AudioClipSelection()
    assert selection.set_end("file:a", r"C:\A.mp3", 30.0, 100.0)
    assert not selection.set_start("file:a", r"c:\a.MP3", 30.0, 100.0)
    assert selection.set_start("file:a", r"c:\a.MP3", -5.0, 100.0)
    assert selection.start_seconds == 0.0
    assert selection.set_end("file:a", r"c:\a.MP3", 120.0, 100.0)
    assert selection.end_seconds == 100.0
    assert selection.is_complete

    # Nowy material zeruje granice, dokladnie jak BeginItem w Core.
    assert selection.set_start("file:b", r"C:\B.wav", 10.0, 60.0)
    assert selection.end_seconds is None


def test_relative_boundaries_are_strict_and_directional() -> None:
    selection = AudioClipSelection("id", "a.wav", 10.0, 20.0)
    assert selection.find_relative_boundary(10.0, -1) is None
    assert selection.find_relative_boundary(10.0, 1) == 20.0
    assert selection.find_relative_boundary(15.0, -1) == 10.0
    assert selection.find_relative_boundary(15.0, 1) == 20.0
    assert selection.find_relative_boundary(20.0, 1) is None


def test_end_then_o_marks_the_real_end_but_manual_tail_boundary_stays_exact() -> None:
    context = AudioClipContext(
        item_id="file:lisak",
        source_path=r"C:\Nagrania\Lisak.mp3",
        title="Lisak",
        position_seconds=615.25,
        duration_seconds=617.232,
    )
    intent = AudioClipTrackEndIntent(
        item_id=context.item_id,
        source_path=context.source_path,
        duration_seconds=context.duration_seconds,
        preview_start_seconds=607.232,
        expires_at=200.0,
    )
    assert resolve_clip_end_position(context, intent, now=100.0) == (
        context.duration_seconds,
        True,
    )
    assert resolve_clip_end_position(context, None, now=100.0) == (
        context.position_seconds,
        False,
    )
    assert resolve_clip_end_position(context, intent, now=201.0) == (
        context.position_seconds,
        False,
    )


def test_time_format_is_the_full_amc_millisecond_format() -> None:
    assert format_clip_time(65.432) == "1:05.432"
    assert format_clip_time(65.4329) == "1:05.432"
    assert format_clip_time(3_661.007) == "1:01:01.007"


def test_context_uses_authoritative_source_and_never_repr(tmp_path: Path) -> None:
    source = tmp_path / "Żółć.wav"
    source.write_bytes(b"RIFF")
    context, error = clip_context_from_status(
        {
            "engine": "files",
            "id": "file:żółć",
            "source": str(source),
            "title": "Żółć",
            "positionSeconds": 7.0,
            "durationSeconds": 60.0,
        },
        files_session_active=True,
        player_view_active=True,
    )
    assert error is None
    assert context is not None
    assert context.source_path == str(source)
    assert context.title == "Żółć"


def test_context_reports_unknown_duration_before_touching_missing_file() -> None:
    context, error = clip_context_from_status(
        {
            "engine": "files",
            "id": "file:a",
            "source": r"Z:\brak.mp3",
            "durationSeconds": 0,
        },
        files_session_active=True,
        player_view_active=True,
    )
    assert context is None
    assert error == "Nie można zaznaczyć fragmentu, ponieważ czas trwania pliku jest nieznany"


def test_saved_selections_reject_nan_reverse_duplicates_and_unknown_fields() -> None:
    raw = [
        {
            "itemId": "a",
            "sourcePath": r"C:\A.wav",
            "startSeconds": 1.0,
            "endSeconds": 2.0,
            "technicalObject": "must not survive",
        },
        {"itemId": "a", "sourcePath": r"c:\a.WAV", "startSeconds": 3.0},
        {"itemId": "b", "sourcePath": "b.wav", "startSeconds": math.nan},
        {"itemId": "c", "sourcePath": "c.wav", "startSeconds": 4.0, "endSeconds": 3.0},
    ]
    assert read_clip_selections(raw) == [{
        "itemId": "a",
        "sourcePath": r"C:\A.wav",
        "startSeconds": 1.0,
        "endSeconds": 2.0,
    }]


def test_update_restore_and_clear_are_scoped_to_one_file() -> None:
    existing = [{
        "itemId": "other",
        "sourcePath": "other.wav",
        "startSeconds": 1.0,
        "endSeconds": None,
    }]
    current = AudioClipSelection("id", "current.wav", 2.0, 5.0)
    saved = update_clip_selections(existing, current)
    restored = restore_clip_selection(saved, "id", "CURRENT.WAV", 20.0)
    assert restored.start_seconds == 2.0
    assert restored.end_seconds == 5.0
    missing = restore_clip_selection(saved, "missing", "missing.wav", 20.0)
    assert not missing.matches("missing", "missing.wav")

    cleared = update_clip_selections(
        saved, AudioClipSelection("id", "current.wav")
    )
    assert [item["itemId"] for item in cleared] == ["other"]


def test_format_choices_keep_user_labels_separate_from_protocol_values() -> None:
    choices = format_choices_from_payload({
        "formats": [
            {
                "value": "original",
                "label": "Bez konwersji; zachowaj jakość",
                "extension": ".m4a",
                "available": True,
            },
            {
                "value": "FlacEnum",
                "label": "AudioClipExportFormat.Flac",
                "extension": ".flac",
                "available": True,
            },
            {
                "value": "wav",
                "label": "WAV; dokładny fragment",
                "extension": ".wav",
                "available": False,
            },
        ]
    })
    assert [(choice.value, choice.label) for choice in choices] == [
        ("original", "Bez konwersji; zachowaj jakość")
    ]
    assert suggested_clip_file_name('A/B: "test"', ".wav") == "A_B_ _test_ - fragment.wav"


def test_player_shortcuts_match_full_amc_clip_gestures() -> None:
    expected = {
        Chord("I"): Action.CLIP_MARK_START,
        Chord("O"): Action.CLIP_MARK_END,
        Chord("I", shift=True): Action.CLIP_JUMP_START,
        Chord("O", shift=True): Action.CLIP_JUMP_END,
        Chord("Prior", alt=True): Action.CLIP_PREVIOUS_BOUNDARY,
        Chord("Next", alt=True): Action.CLIP_NEXT_BOUNDARY,
        Chord("S", ctrl=True): Action.CLIP_EXPORT,
        Chord("D", ctrl=True): Action.CLIP_APPEND,
        Chord("X", ctrl=True): Action.CLIP_REMOVE,
        Chord("X", shift=True): Action.CLIP_CLEAR,
    }
    for chord, action in expected.items():
        assert resolve(chord, player_view=True, radio_session=False) is action
        assert resolve(chord, player_view=False, radio_session=False) is not action

    menu_actions = {
        item.action: item
        for menu in build_menus()
        for item in menu.items
        if item.action in expected.values()
    }
    assert set(menu_actions) == set(expected.values())
    assert menu_actions[Action.CLIP_REMOVE].shortcut is None
    assert "Ctrl+X w odtwarzaczu" in menu_actions[Action.CLIP_REMOVE].label
    assert menu_actions[Action.CLIP_REMOVE].accelerator is False
    assert menu_actions[Action.CLIP_APPEND].shortcut == "Ctrl+D"
    assert menu_actions[Action.CLIP_APPEND].accelerator is False


def test_host_client_sends_exact_export_payload() -> None:
    client = object.__new__(LiteHostClient)
    calls: list[tuple[str, dict, float]] = []
    client.call = lambda op, args=None, timeout=10.0: calls.append(  # type: ignore[method-assign]
        (op, args or {}, timeout)
    ) or {"ok": True}
    client.export_audio_clip(
        source_path=r"C:\źródło.wav",
        destination_path=r"C:\fragment.wav",
        start_seconds=1.25,
        end_seconds=3.5,
        format_value="wav",
    )
    assert calls == [(
        "audio.clipExport",
        {
            "sourcePath": r"C:\źródło.wav",
            "destinationPath": r"C:\fragment.wav",
            "startSeconds": 1.25,
            "endSeconds": 3.5,
            "format": "wav",
        },
        3_600.0,
    )]


def test_audio_edit_backup_setting_is_strict_and_read_only(tmp_path: Path) -> None:
    state = tmp_path / "state.json"
    assert load_keep_audio_edit_backups(state) is False

    state.write_text(
        '{"settings":{"keepAudioEditBackups":true}}',
        encoding="utf-8",
    )
    assert load_keep_audio_edit_backups(state) is True

    state.write_text(
        '{"settings":{"keepAudioEditBackups":"true"}}',
        encoding="utf-8",
    )
    assert load_keep_audio_edit_backups(state) is False

    state.write_text("nie json", encoding="utf-8")
    try:
        load_keep_audio_edit_backups(state)
    except AudioEditSettingsReadError as error:
        assert "Oryginalny plik nie został zmieniony" in str(error)
    else:
        raise AssertionError("Uszkodzony profil nie zatrzymał destrukcyjnej edycji")


def test_private_audio_edit_backup_choice_overrides_inherited_profile(
    tmp_path: Path,
) -> None:
    state = tmp_path / "state.json"
    state.write_text(
        '{"settings":{"keepAudioEditBackups":true}}',
        encoding="utf-8",
    )

    assert resolve_keep_audio_edit_backups(None, state) is True
    assert resolve_keep_audio_edit_backups(False, state) is False

    state.write_text("uszkodzony profil", encoding="utf-8")
    assert resolve_keep_audio_edit_backups(True, state) is True


def test_remove_confirmation_and_backup_result_use_user_facing_text() -> None:
    warning = remove_clip_confirmation_text(1.25, 3.5, keep_backup=False)
    assert "1:01.250" not in warning
    assert "0:01.250" in warning
    assert "0:03.500" in warning
    assert "Nie będzie można z niej cofnąć cięcia" in warning
    assert describe_backup_outcome(False, "") == (
        "Kopia poprzedniej wersji została usunięta po sprawdzeniu pliku."
    )
    assert "zachowano" in describe_backup_outcome(False, r"C:\kopia.amc-backup")
    assert describe_backup_outcome(True, r"C:\kopia.amc-backup") == (
        "Zachowano kopię poprzedniej wersji."
    )
    append_warning = append_clip_confirmation_text(keep_backup=False)
    assert "ponownej kompresji całej zawartości" in append_warning
    assert "Kopia poprzedniej wersji zostanie usunięta" in append_warning
    assert "Czy dopisać fragment?" in append_warning


def test_host_client_sends_exact_append_remove_and_cancel_payloads() -> None:
    client = object.__new__(LiteHostClient)
    calls: list[tuple[str, dict, float]] = []
    client.call = lambda op, args=None, timeout=10.0: calls.append(  # type: ignore[method-assign]
        (op, args or {}, timeout)
    ) or {"ok": True}

    client.audio_clip_append_capabilities(r"C:\źródło.wav", r"C:\cel.flac")
    client.append_audio_clip(
        source_path=r"C:\źródło.wav",
        target_path=r"C:\cel.flac",
        start_seconds=1.25,
        end_seconds=3.5,
        keep_backup=False,
        operation_id="append123",
    )
    client.audio_clip_removal_capabilities(r"C:\źródło.wav")
    client.remove_audio_clip(
        source_path=r"C:\źródło.wav",
        start_seconds=1.25,
        end_seconds=3.5,
        source_duration_seconds=10.0,
        keep_backup=True,
        operation_id="abc123",
    )
    client.cancel_audio_clip("abc123")

    assert calls == [
        (
            "audio.clipAppendCapabilities",
            {"sourcePath": r"C:\źródło.wav", "targetPath": r"C:\cel.flac"},
            15.0,
        ),
        (
            "audio.clipAppend",
            {
                "sourcePath": r"C:\źródło.wav",
                "targetPath": r"C:\cel.flac",
                "startSeconds": 1.25,
                "endSeconds": 3.5,
                "keepBackup": False,
                "operationId": "append123",
            },
            3_600.0,
        ),
        (
            "audio.clipRemoveCapabilities",
            {"sourcePath": r"C:\źródło.wav"},
            15.0,
        ),
        (
            "audio.clipRemoveOriginal",
            {
                "sourcePath": r"C:\źródło.wav",
                "startSeconds": 1.25,
                "endSeconds": 3.5,
                "sourceDurationSeconds": 10.0,
                "keepBackup": True,
                "operationId": "abc123",
            },
            3_600.0,
        ),
        (
            "audio.clipCancel",
            {"operationId": "abc123"},
            5.0,
        ),
    ]


def test_clip_copy_uses_the_same_command_and_preserves_protocol_compatibility() -> None:
    from amc_wx_lite.command_palette import entries_for_session
    from amc_wx_lite.navigation import SessionId
    from amc_wx_lite.shortcuts import command_presentation, describe_action

    action = Action.CLIP_REMOVE
    presentation = command_presentation(action)
    assert presentation is not None
    assert describe_action(action) == presentation.description
    assert "zapisz kopię po edycji" in presentation.description
    for session in (SessionId.FILES, SessionId.PODCASTS):
        palette = entries_for_session(session, player_view=True)
        entry = next(item for item in palette if item.action is action)
        assert (entry.name, entry.shortcut) == (presentation.name, "Ctrl+X")
    assert not any(item.action is action for item in entries_for_session(SessionId.RADIO))

    client = object.__new__(LiteHostClient)
    client.call = lambda op, args, timeout: (op, args, timeout)
    params = dict(
        source_path=r"D:\nagrane.mp3", start_seconds=13200, end_seconds=19020,
        source_duration_seconds=19020, keep_backup=False, operation_id="clip-edit",
    )
    op, original, timeout = client.remove_audio_clip(**params)
    assert op == "audio.clipRemoveOriginal" and timeout == 3600
    _, copy, _ = client.remove_audio_clip(**params, copy_destination=r"C:\po edycji.mp3")
    assert copy == {**original, "copyDestination": r"C:\po edycji.mp3"}
    assert "copyDestination" not in original
