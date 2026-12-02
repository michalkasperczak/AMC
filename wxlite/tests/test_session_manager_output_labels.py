from amc_wx_lite.navigation import SessionId

def test_manager_uses_device_names_without_exposing_endpoint_ids() -> None:
    from amc_wx_lite.audio_output import AudioOutputChoice, manager_output_label

    choices = (AudioOutputChoice(None, "Urządzenie domyślne Windows"),
               AudioOutputChoice("opaque-denon-id", "Denon USB"))
    label = manager_output_label(
        SessionId.TIDAL, {"tidal": "opaque-denon-id"}, {}, choices,
        native_tidal=True,
    )
    assert label == "Denon USB"
    assert "opaque" not in label
    assert manager_output_label(
        SessionId.PODCASTS, {"podcasts": "missing-id"}, {}, choices,
    ) == "wybrane urządzenie niedostępne"
    assert manager_output_label(
        SessionId.PODCASTS, {}, {}, choices,
    ) == "domyślne urządzenie Windows"

    current = choices + (AudioOutputChoice("speakers-id", "Głośniki komputera — obecnie domyślne w Windows"),)
    assert manager_output_label(SessionId.PODCASTS, {}, {}, current) == (
        "Głośniki komputera — obecnie domyślne w Windows"
    )
