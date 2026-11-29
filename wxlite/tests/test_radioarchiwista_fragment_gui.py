"""Native wx contract for excerpt progress, cancellation and focus return."""

from __future__ import annotations

from pathlib import Path
from types import SimpleNamespace

import pytest

wx = pytest.importorskip("wx")
from amc_wx_lite import gui
from amc_wx_lite.list_model import Row


class Runner:
    def __init__(self) -> None:
        self.jobs = {}

    def submit(self, name, work, done, failed):
        self.jobs[name] = (work, done, failed)


def setup(monkeypatch, tmp_path: Path):
    app = wx.GetApp() or wx.App(False)
    dialogs = []

    class HiddenDialog(wx.Dialog):
        def __init__(self, *args, **kwargs):
            super().__init__(*args, **kwargs)
            dialogs.append(self)

        def Show(self, show=True):
            return True

    class RangeDialog:
        selected_range = (10, 30)

        def __init__(self, *_args):
            pass

        def ShowModal(self):
            return wx.ID_OK

        def Destroy(self):
            pass

    monkeypatch.setattr(gui.wx, "Dialog", HiddenDialog)
    monkeypatch.setattr(gui, "RadioarchiwistaFragmentDialog", RangeDialog)
    monkeypatch.setattr(
        gui.LiteFrame, "_description_target_row",
        staticmethod(lambda _frame, _session: Row(
            "rarch:rec:pr3:one", "Audycja", "recording",
            url="https://archive.org/a.mp3",
        )),
    )
    frame = wx.Frame(None)
    frame._radioarchiwista_downloads = set()
    monkeypatch.setattr(gui.LiteFrame, "_radioarchiwista_download_folder",
                        staticmethod(lambda _frame: tmp_path))
    frame._radioarchiwista_source = lambda: SimpleNamespace(recording_by_id=lambda _id: object())
    frame.layout = SimpleNamespace(lite_settings_dir=tmp_path)
    frame.status_field = wx.StaticText(frame)
    frame.status_bar = SimpleNamespace(show=lambda _message: None)
    spoken = []
    frame.announcer = SimpleNamespace(say=spoken.append)
    focused = []
    frame._restore_focus_after_dialog = lambda: focused.append(True)
    frame.runner = Runner()
    frame.saved = []
    frame._record_download = lambda path, **kwargs: frame.saved.append((path, kwargs)) or True
    return app, frame, dialogs, focused, spoken


def test_excerpt_progress_transfer_export_and_finish(monkeypatch, tmp_path: Path) -> None:
    app, frame, dialogs, focused, spoken = setup(monkeypatch, tmp_path)
    destination = tmp_path / "fragment.mp3"
    operation_ids = []
    frame.client = SimpleNamespace(
        audio_clip_capabilities=lambda _name: {
            "formats": [{"value": "original", "available": True}]
        },
        export_audio_clip=lambda **args: operation_ids.append(args["operation_id"]),
        cancel_audio_clip=lambda _id: None,
    )
    monkeypatch.setattr(gui._radioarchiwista_module, "fragment_destination", lambda *_, **__: destination)

    def download(_recording, target, _start, _end, *, export, progress, should_cancel):
        assert not should_cancel()
        progress(100)
        export("source.mp3", str(target), 10, 30)
        return target

    monkeypatch.setattr(gui._radioarchiwista_module, "download_fragment", download)
    try:
        gui.LiteFrame._download_radioarchiwista_fragment(frame)
        assert len(dialogs) == 1
        assert "rozmiar pliku nieznany" in dialogs[0].GetChildren()[0].GetChildren()[-1].GetName()
        app.Yield()
        assert focused == [True, True]
        assert any("w tle" in message for message in spoken)
        result = frame.runner.jobs["radioarchiwista.fragment"][0]()
        # Host may publish progress before the queued stage transition runs.
        frame._radioarchiwista_fragment_progress({
            "operationId": operation_ids[0], "percent": 65,
        })
        app.Yield()
        assert "65 procent" in frame.status_field.GetLabel()
        button = next(child for child in dialogs[0].GetChildren()[0].GetChildren()
                      if isinstance(child, wx.Button))
        assert "65 procent" in button.GetName()
        frame.runner.jobs["radioarchiwista.fragment"][1](result)
        assert "_radioarchiwista_fragment_progress" not in frame.__dict__
        assert frame._radioarchiwista_downloads == set()
        assert focused == [True, True]
        assert frame.saved == [(destination, {"title": "Audycja", "source": "archive"})]
    finally:
        frame.Destroy()
        app.Yield()


def test_excerpt_cancel_while_exporting_requests_host_stop(monkeypatch, tmp_path: Path) -> None:
    app, frame, dialogs, _focused, _spoken = setup(monkeypatch, tmp_path)
    destination = tmp_path / "fragment.mp3"
    export_ids = []
    frame.client = SimpleNamespace(
        audio_clip_capabilities=lambda _name: {
            "formats": [{"value": "original", "available": True}]
        },
        export_audio_clip=lambda **args: export_ids.append(args["operation_id"]),
        cancel_audio_clip=lambda operation_id: export_ids.append(f"cancel:{operation_id}"),
    )
    monkeypatch.setattr(gui._radioarchiwista_module, "fragment_destination", lambda *_, **__: destination)

    def download(_recording, target, _start, _end, *, export, progress, should_cancel):
        export("source.mp3", str(target), 10, 30)
        app.Yield()
        button = next(child for child in dialogs[0].GetChildren()[0].GetChildren()
                      if isinstance(child, wx.Button))
        button.Command(wx.CommandEvent(wx.EVT_BUTTON.typeId, button.GetId()))
        assert should_cancel()
        raise gui._radioarchiwista_module.RadioarchiwistaError("anulowane")

    monkeypatch.setattr(gui._radioarchiwista_module, "download_fragment", download)
    try:
        gui.LiteFrame._download_radioarchiwista_fragment(frame)
        with pytest.raises(gui._radioarchiwista_module.RadioarchiwistaError):
            frame.runner.jobs["radioarchiwista.fragment"][0]()
        cancel_work = frame.runner.jobs["radioarchiwista.fragment.cancel"][0]
        cancel_work()
        assert export_ids == [export_ids[0], f"cancel:{export_ids[0]}"]
        frame.runner.jobs["radioarchiwista.fragment"][2](RuntimeError("cancelled"))
        assert frame._radioarchiwista_downloads == set()
    finally:
        frame.Destroy()
        app.Yield()


def test_multiple_days_and_names_are_queued_then_downloaded_in_order(monkeypatch, tmp_path: Path) -> None:
    app, frame, dialogs, _focused, spoken = setup(monkeypatch, tmp_path)
    first = Row("rarch:rec:day-one", "Pierwszy dzień", "recording", url="https://archive.org/a.mp3")
    second = Row("rarch:rec:day-two", "Drugi dzień", "recording", url="https://archive.org/b.mp3")
    chosen = iter((first, second))
    monkeypatch.setattr(gui.LiteFrame, "_description_target_row",
                        staticmethod(lambda _frame, _session: next(chosen)))
    choices = iter(((10, 30, "Pierwszy wycinek"), (60, 90, "Drugi wycinek")))

    class RangeDialog:
        def __init__(self, *_args):
            start, end, name = next(choices)
            self.selected_range = (start, end)
            self.selected_file_name = name

        def ShowModal(self):
            return wx.ID_OK

        def Destroy(self):
            pass

    monkeypatch.setattr(gui, "RadioarchiwistaFragmentDialog", RangeDialog)
    recordings = {first.item_id: object(), second.item_id: object()}
    frame._radioarchiwista_source = lambda: SimpleNamespace(
        recording_by_id=lambda item_id: recordings[item_id]
    )
    frame.client = SimpleNamespace(audio_clip_capabilities=lambda _name: {
        "formats": [{"value": "original", "available": True}]
    }, export_audio_clip=lambda **_args: None, cancel_audio_clip=lambda _id: None)
    selected_targets = []

    def destination(_dir, _recording, start, end, *, file_name=None):
        selected_targets.append((start, end, file_name))
        return tmp_path / f"{file_name}.mp3"

    monkeypatch.setattr(gui._radioarchiwista_module, "fragment_destination", destination)
    seen = []

    def download(recording, target, start, end, **_kwargs):
        seen.append((recording, target.name, start, end))
        return target

    monkeypatch.setattr(gui._radioarchiwista_module, "download_fragment", download)
    try:
        gui.LiteFrame._download_radioarchiwista_fragment(frame)
        first_job = frame.runner.jobs["radioarchiwista.fragment"]
        gui.LiteFrame._download_radioarchiwista_fragment(frame)
        assert frame.runner.jobs["radioarchiwista.fragment"] is first_job
        assert len(frame._radioarchiwista_fragment_queue) == 1
        assert any("Pozycja 1" in message for message in spoken)
        other_field = wx.TextCtrl(frame)
        other_field.SetFocus()
        app.Yield()
        assert wx.Window.FindFocus() is other_field
        first_job[1](first_job[0]())
        app.Yield()
        assert wx.Window.FindFocus() is other_field
        second_job = frame.runner.jobs["radioarchiwista.fragment"]
        assert second_job is not first_job
        second_job[1](second_job[0]())
        app.Yield()
        assert frame._radioarchiwista_fragment_queue == []
        assert frame._radioarchiwista_downloads == set()
        assert selected_targets == [(10, 30, "Pierwszy wycinek"),
                                    (60, 90, "Drugi wycinek")]
        assert seen == [
            (recordings[first.item_id], "Pierwszy wycinek.mp3", 10, 30),
            (recordings[second.item_id], "Drugi wycinek.mp3", 60, 90),
        ]
        assert len(frame.saved) == 2
        assert any("Pierwszy wycinek.mp3" in message for message in spoken)
        assert any("Drugi wycinek.mp3" in message for message in spoken)
    finally:
        frame.Destroy()
        app.Yield()


def test_failed_fragment_starts_next_queued_fragment(monkeypatch, tmp_path: Path) -> None:
    app, frame, _dialogs, _focused, spoken = setup(monkeypatch, tmp_path)
    frame.client = SimpleNamespace(audio_clip_capabilities=lambda _name: {
        "formats": [{"value": "original", "available": True}]
    }, export_audio_clip=lambda **_args: None, cancel_audio_clip=lambda _id: None)
    monkeypatch.setattr(gui._radioarchiwista_module, "fragment_destination",
                        lambda *_args, **_kwargs: tmp_path / "clip.mp3")
    monkeypatch.setattr(gui._radioarchiwista_module, "download_fragment",
                        lambda _recording, target, *_args, **_kwargs: target)
    try:
        gui.LiteFrame._download_radioarchiwista_fragment(frame)
        first_job = frame.runner.jobs["radioarchiwista.fragment"]
        gui.LiteFrame._download_radioarchiwista_fragment(frame)
        first_job[2](RuntimeError("serwer niedostępny"))
        app.Yield()
        second_job = frame.runner.jobs["radioarchiwista.fragment"]
        assert second_job is not first_job
        second_job[1](second_job[0]())
        app.Yield()
        assert frame._radioarchiwista_fragment_queue == []
        assert frame._radioarchiwista_downloads == set()
        assert any("Nie udało się" in message for message in spoken)
        assert any("Fragment zapisany" in message for message in spoken)
    finally:
        frame.Destroy()
        app.Yield()
