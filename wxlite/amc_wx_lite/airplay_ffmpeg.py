"""Resolve AMC's verified FFmpeg component before consulting the system PATH."""

from __future__ import annotations

import json
import os
from pathlib import Path, PureWindowsPath
import shutil


def find_airplay_ffmpeg() -> str | None:
    """Use the component activated by AMC; retain PATH for older installations."""
    local_data = os.environ.get("LOCALAPPDATA")
    if local_data:
        root = (Path(local_data) / "AccessibleMediaController" / "components" / "ffmpeg")
        state_path = root / "current.json"
        try:
            state = json.loads(state_path.read_text(encoding="utf-8-sig"))
            relative = state.get("ExecutableRelativePath")
            if isinstance(relative, str) and relative:
                windows_path = PureWindowsPath(relative)
                if not windows_path.drive and not windows_path.is_absolute():
                    component_root = root.resolve(strict=True)
                    executable = component_root.joinpath(*windows_path.parts).resolve(strict=True)
                    executable.relative_to(component_root)
                    if executable.name.casefold() == "ffmpeg.exe" and executable.is_file():
                        return str(executable)
        except (OSError, ValueError, TypeError, AttributeError, KeyError):
            # Missing or outdated component: old installations can still use PATH.
            pass
    return shutil.which("ffmpeg")
