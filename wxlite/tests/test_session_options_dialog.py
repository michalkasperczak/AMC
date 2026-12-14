"""Dialog Opcji sesji WYKONANY na atrapach -- nie czytany jako tekst.

Testy czytajace zrodlo (``"wx.Choice(" in build``) przechodza takze wtedy,
gdy kod nigdy sie nie uruchamia. Tu dialog jest NAPRAWDE konstruowany, a
atrapy zapisuja, jakie kontrolki powstaly i z jakimi wariantami. Dzieki temu
"martwa kontrolka" (utworzona dla sesji, ktora jej nie wykona) wychodzi jako
czerwony test.

GRANICA: to nadal nie jest wxWidgets ani czytnik ekranu. Dowodzi doboru
kontrolek i odczytu wyborow, NIE tego, ze NVDA je przeczyta.
"""

from __future__ import annotations

import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from test_gui_logic import install_wx_stub

install_wx_stub()

import wx  # noqa: E402  (zastepnik wx musi byc pierwszy)

from amc_wx_lite import session_options  # noqa: E402
from amc_wx_lite.navigation import SessionId  # noqa: E402
from amc_wx_lite.state_store import Options  # noqa: E402


# --------------------------------------------------------------- atrapy wx


class FakeChoice:
    """Atrapa ``wx.Choice``: pamieta warianty, nazwe i wybor."""

    def __init__(self, parent, choices=None, **kwargs) -> None:
        self.choices = list(choices or [])
        self.name = ""
        self._selection = -1
        self.focused = False

    def SetName(self, name: str) -> None:  # noqa: N802 - API wx
        self.name = name

    def Bind(self, event, handler) -> None:  # noqa: N802 - API wx
        # Atrapa zachowuje zwykle powiazania list wyboru.
        self.handler = handler

    def GetName(self) -> str:  # noqa: N802 - API wx
        return self.name

    def SetSelection(self, index: int) -> None:  # noqa: N802 - API wx
        self._selection = index

    def GetSelection(self) -> int:  # noqa: N802 - API wx
        return self._selection

    def SetFocus(self) -> None:  # noqa: N802 - API wx
        self.focused = True


class FakeStaticText:
    def __init__(self, parent, label: str = "", **kwargs) -> None:
        self.label = label

    def SetName(self, name: str) -> None:  # noqa: N802 - API wx
        self.name = name


class FakeCheckBox:
    def __init__(self, parent, label: str = "", **kwargs) -> None:
        self.label = label
        self.value = False

    def SetName(self, name: str) -> None:  # noqa: N802 - API wx
        self.name = name

    def SetValue(self, value: bool) -> None:  # noqa: N802 - API wx
        self.value = value

    def GetValue(self) -> bool:  # noqa: N802 - API wx
        return self.value

    def Enable(self, enabled: bool) -> None:  # noqa: N802 - API wx
        self.enabled = enabled


class FakeCheckListBox:
    def __init__(self, parent, choices=None, **kwargs) -> None:
        self.choices = list(choices or [])
        self.checked = [False] * len(self.choices)
        self.selection = -1
        self.enabled = True

    def SetName(self, name):
        self.name = name

    def SetHelpText(self, help_text):
        self.help_text = help_text

    def SetMinSize(self, size):
        self.minimum_size = size

    def Bind(self, event, handler):
        self.key_handler = handler

    def Check(self, index, checked=True):
        self.checked[index] = checked

    def IsChecked(self, index):
        return self.checked[index]

    def GetSelection(self):
        return self.selection

    def SetSelection(self, index):
        self.selection = index

    def GetString(self, index):
        return self.choices[index]

    def SetString(self, index, value):
        self.choices[index] = value

    def Enable(self, enabled):
        self.enabled = enabled


class FakeSizer:
    def __init__(self, *args, **kwargs) -> None:
        self.items: list = []

    def Add(self, item, *args, **kwargs) -> None:  # noqa: N802 - API wx
        self.items.append(item)

    def AddMany(self, entries) -> None:  # noqa: N802 - API wx
        for entry in entries:
            self.items.append(entry[0])

    def AddGrowableCol(self, *args, **kwargs) -> None:  # noqa: N802 - API wx
        pass

    def AddSpacer(self, *args, **kwargs) -> None:  # noqa: N802 - API wx
        pass

    def Clear(self, delete_windows=False) -> None:  # noqa: N802 - API wx
        self.items.clear()


class FakePanel:
    def __init__(self, parent, **kwargs) -> None:
        pass

    def SetSizer(self, sizer) -> None:  # noqa: N802 - API wx
        pass

    def SetScrollRate(self, x, y) -> None:  # noqa: N802 - API wx
        pass

    def FitInside(self) -> None:  # noqa: N802 - API wx
        pass


def _build(session: SessionId, options: Options, overrides, *, exercise=None) -> object:
    """Zbuduj dialog na atrapach i zwroc gotowy obiekt."""
    saved = {name: getattr(wx, name, None) for name in
             ("Choice", "CheckBox", "StaticText", "FlexGridSizer", "BoxSizer", "Panel",
             "ScrolledWindow", "Dialog", "EVT_CHOICE", "CheckListBox", "EVT_KEY_DOWN")}
    wx.Choice = FakeChoice
    wx.CheckBox = FakeCheckBox
    wx.CheckListBox = FakeCheckListBox
    wx.ScrolledWindow = FakePanel
    wx.EVT_CHOICE = "evt-choice"
    wx.EVT_KEY_DOWN = "evt-key-down"
    wx.StaticText = FakeStaticText
    wx.FlexGridSizer = FakeSizer
    wx.BoxSizer = FakeSizer
    wx.Panel = FakePanel

    class FakeDialog:
        """Baza ``wx.Dialog``: przechwytuje tytul i uklad, nie tworzy okna."""

        def __init__(self, parent=None, title: str = "", **kwargs) -> None:
            self.title = title

        def CreateStdDialogButtonSizer(self, flags):  # noqa: N802 - API wx
            # Zapisujemy flagi: dialog MUSI miec oba przyciski, bo inaczej
            # nie da sie ani zapisac, ani wycofac zmian.
            self.button_flags = flags
            return FakeSizer()

        def SetSizer(self, sizer) -> None:  # noqa: N802 - API wx
            pass

        def Fit(self) -> None:  # noqa: N802 - API wx
            pass

        def Layout(self) -> None:  # noqa: N802 - API wx
            # Budowa pol przelicza uklad dialogu.
            pass

        def GetSize(self):  # noqa: N802 - API wx
            return type("Size", (), {"height": 600, "width": 620})()

        def SetSize(self, size) -> None:  # noqa: N802 - API wx
            self.size = size

    wx.Dialog = FakeDialog
    # Import PO podstawieniu atrap: klasa dziedziczy po FakeDialog.
    import importlib

    from amc_wx_lite import gui

    importlib.reload(gui)
    try:
        dialog = gui.SessionOptionsDialog(None, session, options, overrides)
        if exercise is not None:
            exercise(dialog)
        return dialog
    finally:
        for name, value in saved.items():
            if value is not None:
                setattr(wx, name, value)


def _controls(dialog) -> dict:
    return {
        "resume": dialog.resume,
        "rate": dialog.rate,
        "loudness": dialog.loudness,
        "transitions": dialog.transitions,
        "silence": dialog.silence,
        "pause": dialog.pause,
        "enter": dialog.enter_behavior,
        "preset": dialog.preset_behavior,
        "focus": dialog.return_focus,
        "automatic_tracks": dialog.automatic_track_announcements,
        **dialog.message_controls,
    }


# ------------------------------------------------- dobor kontrolek per sesja


def test_pliki_lokalne_dostaja_wszystkie_wykonalne_kontrolki():
    dialog = _build(
        SessionId.FILES, Options(), session_options.SessionPlaybackOverrides()
    )
    controls = _controls(dialog)
    for name in (
        "resume", "rate", "loudness", "transitions", "silence", "pause",
        "enter", "preset",
        "automatic_tracks",
    ):
        assert controls[name] is not None, f"Pliki lokalne wykonuja {name}"


def test_radio_nie_dostaje_kontrolek_ktorych_nie_wykona():
    """Brak kontrolki, nie kontrolka ukryta.

    Ukryta kontrolka nadal siedzi w kolejnosci Tab i czytnik o niej mowi --
    uzytkownik dostalby opcje, ktora nic nie robi.
    """
    dialog = _build(
        SessionId.RADIO, Options(), session_options.SessionPlaybackOverrides()
    )
    controls = _controls(dialog)
    assert controls["loudness"] is None, "Radio nie ma normalizacji"
    assert controls["transitions"] is None, "Radio nie ma przejsc miedzy utworami"
    assert controls["silence"] is None, "Radio nie ma ciszy miedzy utworami"
    assert controls["resume"] is None, "Radio na żywo nie wznawia materiału"
    assert controls["rate"] is None, "Radio startuje na żywo z normalnym tempem"
    assert controls["pause"] is not None, "wyjscie z odtwarzacza dotyczy obu sesji"
    assert controls["enter"] is not None, "Radio może pozostać na liście"
    assert controls["preset"] is not None, "Presety Radia wykonują ten wybór"
    assert controls["automatic_tracks"] is not None


def test_podcasty_dostaja_kontrolki_dsp_ktore_maja_wykonawce():
    dialog = _build(
        SessionId.PODCASTS, Options(), session_options.SessionPlaybackOverrides()
    )
    controls = _controls(dialog)
    for name in (
        "resume", "rate", "loudness", "transitions", "silence", "pause", "enter"
    ):
        assert controls[name] is not None, f"Podcasty wykonuja {name}"
    assert controls["preset"] is not None
    assert controls["automatic_tracks"] is not None


def test_liczba_kontrolek_zgadza_sie_ze_zdolnosciami():
    for session in SessionId:
        dialog = _build(
            session, Options(), session_options.SessionPlaybackOverrides()
        )
        caps = session_options.capabilities_for(session)
        created = sum(1 for value in _controls(dialog).values() if value is not None)
        expected = (3 if caps.supports_audio_processing else 0) + (
            1 if caps.supports_player_exit_pause else 0
        ) + (1 if caps.supports_resume_position else 0) + (
            1 if caps.supports_playback_rate else 0
        ) + (2 if caps.supports_player_entry_behavior else 0) + (
            1 if caps.supports_preset_entry_behavior else 0
        ) + (1 if caps.supports_automatic_track_announcements else 0)
        expected += len(caps.message_option_ids)
        assert created == expected, f"{session.value}: {created} != {expected}"


# ------------------------------------------------------- warianty i wybory


def test_kazde_pole_pozwala_wrocic_do_ustawienia_ogolnego():
    """Bez wariantu dziedziczonego wybor bylby nieodwracalny."""
    dialog = _build(
        SessionId.FILES, Options(), session_options.SessionPlaybackOverrides()
    )
    for name, control in _controls(dialog).items():
        if control is None:
            continue
        assert control.choices, f"{name} ma warianty"
        assert (
            "ogólne" in control.choices[0]
            or (name == "message_rate_messages"
                and "komunikaty odtwarzania" in control.choices[0])
        ), (
            f"{name}: pierwszy wariant wraca do ustawienia ogólnego"
        )
        assert control._amc_values[0] is None


def test_cisza_oferuje_tylko_dlugosci_przyjmowane_przez_silnik():
    dialog = _build(
        SessionId.FILES, Options(), session_options.SessionPlaybackOverrides()
    )
    values = [v for v in dialog.silence._amc_values if v is not None]
    assert tuple(values) == session_options.INTER_TRACK_SILENCE_CHOICES
    labels = dialog.silence.choices[1:]
    assert labels == [
        session_options.inter_track_silence_label(v)
        for v in session_options.INTER_TRACK_SILENCE_CHOICES
    ], "etykiety ciszy brzmia jak w oryginale"


def test_predkosc_elementu_wyjasnia_wartosc_normalna_wolniejsza_i_szybsza():
    from amc_wx_lite import gui

    labels = [
        gui.PodcastPlaybackOptionsDialog._rate_label(value)
        for value in (0.75, 1.00, 1.25)
    ]
    assert labels == [
        "0,75 razy — wolniej",
        "1,00 razy — normalna prędkość",
        "1,25 razy — szybciej",
    ]


def test_predkosc_sesji_ma_jawne_etykiety_i_model_numeryczny():
    dialog = _build(
        SessionId.PODCASTS, Options(), session_options.SessionPlaybackOverrides()
    )
    assert dialog.rate.name == "Domyślna prędkość odtwarzania w tej sesji"
    assert dialog.rate.choices[0] == "Jak ustawienie ogólne"
    assert "1,00 razy — normalna prędkość" in dialog.rate.choices
    assert "0,75 razy — wolniej" in dialog.rate.choices
    assert "1,25 razy — szybciej" in dialog.rate.choices
    assert dialog.rate._amc_values[0] is None
    assert 1.5 in dialog.rate._amc_values


def test_otwarcie_pokazuje_ZAPISANY_wybor_a_nie_domysl():
    """Dialog otwarty po zapisie musi pokazac to, co uzytkownik wybral."""
    overrides = session_options.SessionPlaybackOverrides(
        remember_playback_position=False,
        playback_rate=1.5,
        loudness_normalization=True,
        smooth_track_transitions=False,
        inter_track_silence_ms=3000,
        pause_on_player_exit=True,
        open_player_on_enter=False,
        open_player_on_preset=True,
    )
    dialog = _build(SessionId.FILES, Options(), overrides)
    assert dialog.overrides == overrides, "wyjscie dialogu = wejscie bez zmian"


def test_wybor_uzytkownika_wraca_z_dialogu():
    dialog = _build(
        SessionId.FILES, Options(), session_options.SessionPlaybackOverrides()
    )
    dialog.loudness.SetSelection(dialog.loudness._amc_values.index(True))
    dialog.silence.SetSelection(dialog.silence._amc_values.index(2000))
    result = dialog.overrides
    assert result.loudness_normalization is True
    assert result.inter_track_silence_ms == 2000
    assert result.smooth_track_transitions is None, "nietkniete pole zostaje dziedziczone"


def test_radio_nie_zwraca_wyborow_ktorych_nie_ma():
    dialog = _build(
        SessionId.RADIO, Options(), session_options.SessionPlaybackOverrides()
    )
    result = dialog.overrides
    assert result.loudness_normalization is None
    assert result.smooth_track_transitions is None
    assert result.inter_track_silence_ms is None
    assert result.remember_playback_position is None
    assert result.playback_rate is None


# --------------------------------------------------------- mowa i obsluga


def test_tytul_mowi_ktora_sesje_konfigurujemy():
    """Uzytkownik moze otworzyc dialog nie patrzac na liste -- tytul to jedyny
    pewny sygnal, ktorej sesji dotkna zmiany."""
    files = _build(
        SessionId.FILES, Options(), session_options.SessionPlaybackOverrides()
    )
    radio = _build(
        SessionId.RADIO, Options(), session_options.SessionPlaybackOverrides()
    )
    assert files.title != radio.title
    assert "Pliki lokalne" in files.title and "Ustawienia sesji" in files.title
    assert "Radio" in radio.title


def test_kontrolki_maja_nazwy_bez_znakow_akceleratora():
    """Czytnik czyta nazwe kontrolki. ``&`` i dwukropek zostaja w etykiecie."""
    dialog = _build(
        SessionId.FILES, Options(), session_options.SessionPlaybackOverrides()
    )
    for control in _controls(dialog).values():
        if control is None:
            continue
        assert control.name, "kazda kontrolka ma nazwe dostepnosciowa"
        assert "&" not in control.name
        assert not control.name.endswith(":")


def test_dialog_nie_ma_zbiorczego_wyboru_sesji():
    dialog = _build(
        SessionId.FILES, Options(), session_options.SessionPlaybackOverrides()
    )
    assert dialog.session is SessionId.FILES
    assert not hasattr(dialog, "session_choice"), (
        "Ctrl+Alt+Enter konfiguruje aktywna sesje bez drugiego pola wyboru"
    )


def test_dziedziczona_predkosc_nie_dopowiada_globalnej_wartosci():
    options = Options()
    options.rate = 2.0
    dialog = _build(
        SessionId.PODCASTS,
        options,
        session_options.SessionPlaybackOverrides(playback_rate=None),
    )
    assert dialog.rate.choices[0] == "Jak ustawienie ogólne"
    assert "2,00" not in dialog.rate.choices[0]


def test_dialog_ma_zapisz_i_anuluj():
    dialog = _build(
        SessionId.FILES, Options(), session_options.SessionPlaybackOverrides()
    )
    flags = dialog.button_flags
    assert flags == (wx.OK | wx.CANCEL), (
        "standardowy uklad przyciskow daje Enter=Zapisz i Escape=Anuluj"
    )


def test_fokus_startuje_na_pierwszej_kontrolce():
    dialog = _build(
        SessionId.FILES, Options(), session_options.SessionPlaybackOverrides()
    )
    focused = [c for c in _controls(dialog).values() if c is not None and c.focused]
    assert len(focused) == 1, "dokladnie jedna kontrolka dostaje fokus na start"
    assert focused[0] is dialog.enter_behavior


def test_automatic_track_choice_reads_global_inheritance_and_separate_modes():
    dialog = _build(
        SessionId.TIDAL,
        Options(automatic_track_announcements="active"),
        session_options.SessionPlaybackOverrides(),
    )
    control = dialog.automatic_track_announcements
    assert control is not None
    assert control.name == "Automatyczne zapowiedzi nowych utworów tej sesji"
    assert control.choices == [
        "Jak ustawienie ogólne: Oznajmiaj tylko w bieżącej sesji",
        "Zawsze oznajmiaj nowy utwór",
        "Oznajmiaj tylko w bieżącej sesji",
        "Nie oznajmiaj automatycznie",
    ]
    assert control._amc_values == [None, "always", "active", "never"]
    assert dialog.overrides.automatic_track_announcements is None


def test_playback_message_choices_have_spoken_labels_and_stable_values():
    dialog = _build(SessionId.TIDAL, Options(), session_options.SessionPlaybackOverrides())
    assert len(dialog.message_controls) == 8
    for name, control in dialog.message_controls.items():
        assert control.name and "&" not in control.name
        assert control.choices[0].startswith("Jak ustawienie ogólne:")
        assert control._amc_values[0] is None
        assert control.focused is False
        assert "SessionPlaybackOverrides" not in " ".join(control.choices)
    assert dialog.enter_behavior is None
    assert dialog.queue_completion.focused
    percent = dialog.message_controls["message_percent_announcement"]
    assert percent.choices[1:] == ["Tylko procent", "Tylko czas", "Procent i czas"]


def test_playback_message_choice_save_reopen_and_return_to_inheritance():
    from amc_wx_lite.transport_parity import PercentAnnouncement

    dialog = _build(SessionId.FILES, Options(), session_options.SessionPlaybackOverrides())
    playback = dialog.message_controls["message_playback_messages"]
    playback.SetSelection(playback._amc_values.index(False))
    rate = dialog.message_controls["message_rate_messages"]
    rate.SetSelection(rate._amc_values.index(False))
    session = dialog.message_controls["message_session_messages"]
    session.SetSelection(session._amc_values.index(False))
    percent = dialog.message_controls["message_percent_announcement"]
    percent.SetSelection(percent._amc_values.index(PercentAnnouncement.TIME.value))
    saved = dialog.overrides
    assert saved.message_playback_messages is False
    assert saved.message_rate_messages is False
    assert saved.message_session_messages is False
    assert saved.message_percent_announcement == PercentAnnouncement.TIME.value
    reopened = _build(SessionId.FILES, Options(), saved)
    assert reopened.overrides == saved
    own = reopened.message_controls["message_playback_messages"]
    assert own.GetSelection() == own._amc_values.index(False)
    own.SetSelection(0)
    assert reopened.overrides.message_playback_messages is None
    for name in ("message_rate_messages", "message_session_messages"):
        choice = reopened.message_controls[name]
        assert choice.GetSelection() == choice._amc_values.index(False)
        choice.SetSelection(0)
    assert reopened.overrides.message_rate_messages is None
    assert reopened.overrides.message_session_messages is None


def test_remote_sessions_only_offer_speech_switches_with_executors():
    expected = {
        SessionId.WIIM: {"message_seek_messages", "message_volume_messages", "message_playback_messages", "message_session_messages"},
        SessionId.SONOS: {
            "message_seek_messages", "message_volume_messages",
            "message_playback_messages", "message_session_messages",
        },
        SessionId.HEOS: {"message_seek_messages", "message_volume_messages", "message_playback_messages", "message_session_messages"},
        SessionId.FRONTIER_SMART: {"message_seek_messages", "message_volume_messages", "message_playback_messages", "message_session_messages"},
        SessionId.APPLE_MUSIC: {"message_seek_messages", "message_playback_messages", "message_session_messages"},
    }
    for session, names in expected.items():
        dialog = _build(session, Options(), session_options.SessionPlaybackOverrides())
        assert set(dialog.message_controls) == names
        for control in dialog.message_controls.values():
            assert control.choices[0].startswith("Jak ustawienie ogólne:")
            assert control.name.endswith("w tej sesji") or control.name == "Oznajmiaj przełączenie na tę sesję"


def test_remote_transport_speech_respects_global_session_and_status_only():
    from types import SimpleNamespace
    from amc_wx_lite import gui
    from amc_wx_lite.state_store import LiteState
    from amc_wx_lite.transport_parity import MessagePolicy

    spoken: list[str] = []
    shown: list[str] = []
    state = LiteState()
    frame = SimpleNamespace(
        state=state,
        messages=MessagePolicy(),
        navigator=SimpleNamespace(active=SessionId.HEOS),
        announcer=SimpleNamespace(say=spoken.append, show=shown.append),
    )
    gui.LiteFrame._announce_transport_message(frame, SessionId.HEOS, "playback", "Pauza")
    assert spoken == ["Pauza"]
    state.session_overrides[SessionId.HEOS.value] = (
        session_options.SessionPlaybackOverrides(message_playback_messages=False)
    )
    gui.LiteFrame._announce_transport_message(frame, SessionId.HEOS, "playback", "Odtwarzanie")
    assert spoken == ["Pauza"] and shown == ["Odtwarzanie"]
    gui.LiteFrame._announce_transport_message(frame, SessionId.SONOS, "playback", "Odtwarzanie")
    assert spoken[-1] == "Odtwarzanie", "HEOS nie wycisza innej sesji"
    frame.messages.seek_messages = False
    gui.LiteFrame._announce_transport_message(frame, SessionId.SONOS, "playback", "Pauza")
    assert shown[-1] == "Pauza", "sesja dziedziczy zmienione ustawienie ogólne"


def test_zachowanie_entera_ma_jawne_etykiety_i_odseparowany_model():
    options = Options()
    options.stay_on_list_after_radio_enter = True
    dialog = _build(
        SessionId.FILES, options, session_options.SessionPlaybackOverrides()
    )
    assert dialog.enter_behavior.name == "Po uruchomieniu materiału Enterem"
    assert dialog.enter_behavior.choices == [
        "Jak ustawienie ogólne: pozostań na liście",
        "Otwórz odtwarzacz",
        "Pozostań na liście",
    ]
    assert dialog.enter_behavior._amc_values == [None, True, False]


def test_wiim_shows_enter_and_native_preset_choices():
    dialog = _build(
        SessionId.WIIM, Options(), session_options.SessionPlaybackOverrides()
    )
    assert dialog.enter_behavior.name == "Po uruchomieniu materiału Enterem"
    assert dialog.preset_behavior.name == "Po uruchomieniu presetu"
    assert dialog.preset_behavior.choices == [
        "Jak ustawienie ogólne: pozostań na liście",
        "Otwórz odtwarzacz",
        "Pozostań na liście",
    ]
    assert dialog.preset_behavior._amc_values == [None, True, False]


def test_wariant_dziedziczony_mowi_co_z_niego_wynika():
    """Port ``PlayerExitPausePolicy.DescribeSessionMode``.

    "Jak ustawienie ogólne" bez skutku zmusza do sprawdzania ustawien
    osobnym gestem, zeby wiedziec, co sie stanie.
    """
    options = Options()
    options.pause_on_player_exit = True
    dialog = _build(
        SessionId.RADIO, options, session_options.SessionPlaybackOverrides()
    )
    assert "wstrzymuj" in dialog.pause.choices[0].lower()

    options.pause_on_player_exit = False
    dialog = _build(
        SessionId.RADIO, options, session_options.SessionPlaybackOverrides()
    )
    assert "dalej" in dialog.pause.choices[0].lower()


def test_reading_settings_inherit_and_show_only_session_capabilities() -> None:
    inherited = _build(
        SessionId.SPOTIFY, Options(), session_options.SessionPlaybackOverrides()
    )
    assert inherited.reading_override is None
    assert inherited.reading_mode.choices == [
        "Jak ustawienie ogólne", "Własne ustawienia tej sesji"
    ]
    assert "size" not in inherited._reading_lists["left"].fields
    assert "duration" in inherited._reading_lists["left"].fields
    assert all(not control.enabled for control in inherited._reading_lists.values())

    own = _build(
        SessionId.SONOS, Options(), session_options.SessionPlaybackOverrides(),
        exercise=lambda dialog: dialog.reading_mode.SetSelection(1),
    )
    own._on_reading_mode(None)
    assert "bitrate" in own._reading_lists["left"].fields
    bitrate_index = own._reading_lists["left"].fields.index("bitrate")
    own._reading_lists["left"].Check(bitrate_index, False)
    assert "bitrate" not in own.reading_override["list_left_fields"]
    assert own._reading_lists["left"].enabled


def test_reading_fields_move_with_alt_arrows_and_keep_checked_state() -> None:
    own = _build(
        SessionId.PODCASTS, Options(), session_options.SessionPlaybackOverrides(),
        exercise=lambda dialog: dialog.reading_mode.SetSelection(1),
    )
    own._on_reading_mode(None)
    fields = own._reading_lists["left"]
    start = fields.fields.index("bitrate")
    fields.SetSelection(start)
    assert fields.move_selected(-1)
    assert fields.GetSelection() == start - 1
    assert own.reading_override["list_left_fields"][:2] == ["bitrate", "duration"]
    assert fields.IsChecked(start - 1)
    assert not fields.move_selected(-1)
    assert "Alt+strzałka" in fields.name
    event = type("Key", (), {
        "AltDown": lambda self: True, "ControlDown": lambda self: False,
        "ShiftDown": lambda self: False, "GetKeyCode": lambda self: wx.WXK_DOWN,
        "Skip": lambda self: None,
    })()
    fields._on_key_down(event)
    assert own.reading_override["list_left_fields"][:2] == ["duration", "bitrate"]

def test_inherited_labels_do_not_describe_overrides():
    for value in (True, False):
        options = Options(stay_on_list_after_radio_enter=not value, open_player_when_activating_preset=value)
        dialog = _build(SessionId.PODCASTS, options, session_options.SessionPlaybackOverrides(
            open_player_on_enter=not value, open_player_on_preset=not value))
        for field in (dialog.enter_behavior, dialog.preset_behavior):
            assert ("otwieraj" in field.choices[0]) is value
