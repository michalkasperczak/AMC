from pathlib import Path
from unittest.mock import Mock, MagicMock
from types import SimpleNamespace
import pytest
from amc_wx_lite import audio_clip


def test_sibling_copy_avoids_existing_names(tmp_path):
    source = tmp_path / "iCloud" / "iCloudDrive" / "Audycja.mp3"
    source.parent.mkdir(parents=True)
    source.write_bytes(b"fixture")
    assert audio_clip.edited_copy_suggestion(source) == (source.parent, "Audycja - po edycji.mp3")
    other = source.with_name("Audycja - po edycji.mp3")
    other.write_bytes(b"existing")
    assert audio_clip.edited_copy_suggestion(source) == (source.parent, "Audycja - po edycji (2).mp3")
    assert source.read_bytes() == b"fixture" and other.read_bytes() == b"existing"
    assert len(list(source.parent.iterdir())) == 2


@pytest.mark.parametrize("late_failure", [True, False])
def test_unavailable_folder_suggests_downloads(tmp_path, monkeypatch, late_failure):
    source = tmp_path / "source" / "Próba.wav"
    downloads = tmp_path / "Downloads"
    downloads.mkdir()
    source.parent.mkdir()
    monkeypatch.setattr(Path, "home", lambda: tmp_path)
    monkeypatch.setattr(audio_clip, "_can_add_clip_file", lambda folder: late_failure)
    assert audio_clip.edited_copy_suggestion(source, fallback=late_failure) == (
        downloads, "Próba - po edycji.wav")
    assert not list(downloads.iterdir())


def test_cancel_copy_keeps_selection_and_returns_focus(tmp_path, monkeypatch):
    from amc_wx_lite import gui
    fake = MagicMock()
    fake.FileDialog.return_value.__enter__.return_value.ShowModal.return_value = fake.ID_CANCEL
    monkeypatch.setattr(gui, "wx", fake)
    context = SimpleNamespace(source_path=str(tmp_path / "test.mp3"))
    frame = Mock()
    selection = SimpleNamespace(is_complete=True)
    gui.LiteFrame._choose_audio_clip_copy_destination(frame, context, selection)
    assert fake.FileDialog.call_args.kwargs["defaultDir"] == str(tmp_path)
    frame._restore_focus_after_dialog.assert_called_once()
    frame._start_audio_clip_removal.assert_not_called()
    assert selection.is_complete
