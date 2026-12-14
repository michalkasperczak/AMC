"""Wyjscie audio per sesja bez ujawniania identyfikatorow w interfejsie.

Pelny AMC zapisuje wybor w ``settings.audio.outputDeviceIdsBySession``.
Wariant wxPython tylko go odczytuje, a wlasna decyzje zapisuje w prywatnym
stanie. Brak klucza prywatnego oznacza dziedziczenie profilu; pusty napis jest
jawna decyzja „urzadzenie domyslne”.
"""

from __future__ import annotations

import json
from dataclasses import dataclass
from pathlib import Path

from .navigation import SessionId


_SUPPORTED_OUTPUT_SESSIONS = (
    SessionId.FILES,
    SessionId.RADIO,
    SessionId.PODCASTS,
    SessionId.SPOTIFY,
    SessionId.RADIOARCHIWISTA,
)
_SESSION_KEYS = {session.value for session in _SUPPORTED_OUTPUT_SESSIONS}
_PROFILE_TO_LITE = {"local": SessionId.FILES.value}
_MAXIMUM_DEVICE_ID_LENGTH = 4_096


@dataclass(frozen=True, slots=True)
class AudioOutputChoice:
    """Model wyboru; ``label`` jest jedynym tekstem przekazywanym do wx."""

    device_id: str | None
    label: str
    available: bool = True

    def __str__(self):
        return self.label


def read_output_overrides(
    raw: object, *, include_tidal_native: bool = False
) -> dict[str, str]:
    """Przyjmij tylko znane sesje oraz bezpieczne, tekstowe identyfikatory."""

    if not isinstance(raw, dict):
        return {}
    result: dict[str, str] = {}
    for key, value in raw.items():
        if not isinstance(value, str):
            continue
        if key not in _SESSION_KEYS and not (
            include_tidal_native and key == SessionId.TIDAL.value
        ):
            continue
        normalized = value.strip()
        if len(normalized) <= _MAXIMUM_DEVICE_ID_LENGTH:
            # Pusty napis jest wazny: oznacza jawny wybor wyjscia domyslnego.
            result[key] = normalized
    return result


def read_profile_outputs(path: Path | str) -> dict[str, str]:
    """Odczytaj wybory pelnego AMC. Kazdy blad daje bezpieczne domyslne."""

    try:
        raw = json.loads(Path(path).read_text(encoding="utf-8-sig"))
    except (FileNotFoundError, OSError, UnicodeDecodeError, json.JSONDecodeError):
        return {}
    if not isinstance(raw, dict):
        return {}
    settings = raw.get("settings")
    audio = settings.get("audio") if isinstance(settings, dict) else None
    values = (
        audio.get("outputDeviceIdsBySession")
        if isinstance(audio, dict)
        else None
    )
    mapped: dict[str, str] = {}
    if isinstance(values, dict):
        for raw_key, value in values.items():
            key = _PROFILE_TO_LITE.get(raw_key, raw_key)
            if key not in _SESSION_KEYS or not isinstance(value, str):
                continue
            normalized = value.strip()
            if normalized and len(normalized) <= _MAXIMUM_DEVICE_ID_LENGTH:
                mapped[key] = normalized
    spotify_device = (
        settings.get("spotifyLibrespotDeviceName")
        if isinstance(settings, dict)
        else None
    )
    if isinstance(spotify_device, str):
        normalized = spotify_device.strip()
        if normalized and len(normalized) <= _MAXIMUM_DEVICE_ID_LENGTH:
            mapped[SessionId.SPOTIFY.value] = normalized
    return mapped


def effective_output_device_id(
    session: SessionId,
    private_overrides: object,
    profile_outputs: object,
    *,
    native_tidal: bool = False,
) -> str | None:
    """Prywatny wybor wygrywa; jego brak dziedziczy profil glownego AMC."""

    if session is SessionId.TIDAL and not native_tidal:
        return None
    private = read_output_overrides(
        private_overrides, include_tidal_native=native_tidal
    )
    if session.value in private:
        return private[session.value] or None
    profile = read_output_overrides(profile_outputs)
    return profile.get(session.value) or None


def choices_from_payload(payload: object) -> tuple[AudioOutputChoice, ...]:
    """Oddziel dane protokolu od jawnych etykiet podawanych czytnikowi."""

    if not isinstance(payload, dict) or not isinstance(payload.get("devices"), list):
        return ()
    result: list[AudioOutputChoice] = []
    seen: set[str | None] = set()
    for item in payload["devices"]:
        if not isinstance(item, dict):
            continue
        raw_id = item.get("id")
        device_id = raw_id.strip() if isinstance(raw_id, str) else None
        if device_id is not None and (
            not device_id or len(device_id) > _MAXIMUM_DEVICE_ID_LENGTH
        ):
            continue
        label = item.get("name")
        if not isinstance(label, str) or not label.strip() or device_id in seen:
            continue
        seen.add(device_id)
        result.append(AudioOutputChoice(
            device_id=device_id,
            label=label.strip(),
            available=item.get("available") is not False,
        ))
    return tuple(result)


def manager_output_label(
    session: SessionId,
    private_overrides: object,
    profile_outputs: object,
    choices: tuple[AudioOutputChoice, ...],
    *,
    native_tidal: bool = False,
) -> str:
    """User-facing device name for Session Manager; endpoint IDs stay private."""

    if session is SessionId.TIDAL and not native_tidal:
        return "aplikacja TIDAL"
    if session not in (*_SUPPORTED_OUTPUT_SESSIONS, SessionId.TIDAL):
        return ""
    selected = effective_output_device_id(
        session, private_overrides, profile_outputs, native_tidal=native_tidal,
    )
    if selected is None:
        default = next((
            choice.label for choice in choices
            if choice.device_id is not None
            and choice.available
            and choice.label.endswith(" — obecnie domyślne w Windows")
        ), None)
        return default or "domyślne urządzenie Windows"
    choice = next((choice for choice in choices if choice.device_id == selected), None)
    if choice is None:
        return "wybrane urządzenie niedostępne"
    return choice.label if choice.available else f"{choice.label}, niedostępne"


def adjacent_available_choice(
    choices: tuple[AudioOutputChoice, ...] | list[AudioOutputChoice],
    selected_device_id: str | None,
    direction: int,
) -> AudioOutputChoice | None:
    """Return the previous or next usable output, wrapping at both ends.

    The catalogue may retain a disconnected selected endpoint so the user can
    identify it in the explicit Shift+A dialog.  Keyboard cycling must skip
    such entries instead of selecting another unavailable endpoint.  The
    default Windows output has ``device_id is None`` and is always usable.
    """

    if direction not in (-1, 1):
        raise ValueError("direction must be -1 or 1")
    values = tuple(choices)
    if not values:
        return None
    selected_index = next(
        (
            index
            for index, choice in enumerate(values)
            if choice.device_id == selected_device_id
        ),
        -1 if direction > 0 else 0,
    )
    for distance in range(1, len(values) + 1):
        choice = values[(selected_index + direction * distance) % len(values)]
        if choice.available or choice.device_id is None:
            return choice
    return None


def audio_output_selection_message(
    label: str,
    *,
    using_default: bool = False,
    extended: bool = False,
) -> str:
    """Krotkie potwierdzenie wyboru, wspolne dla kazdej sesji audio.

    Nazwa sesji jest juz znana z miejsca, w ktorym uzytkownik pracuje. Jej
    powtarzanie przed nazwa urzadzenia wydluza komunikat i opoznia najwazniejsza
    informacje. ``label`` jest przygotowana, uzytkowa nazwa z listy urzadzen;
    identyfikator punktu koncowego nigdy tu nie trafia.
    """

    message = f"Urządzenie audio: {label.strip()}" if extended else label.strip()
    if using_default:
        message += ". Niedostępne, używane domyślne"
    return message
