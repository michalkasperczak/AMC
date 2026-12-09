"""The AMC list must speak labels, never HEOS object or protocol fields."""

from amc_wx_lite.heos_rows import catalog_rows, playing_item_id, queue_rows, source_rows, target_rows
from amc_wx_lite.playback_activity import activity_rows
from amc_wx_lite.heos_source import (
    HeosSource, HeosTarget, catalog_items, playback_status, queue_items,
)
from amc_wx_lite.list_model import ListModel


def spoken(rows):
    model = ListModel()
    model.replace(rows)
    return [tuple(model.text_for(i, column) for column in range(3))
            for i in range(len(model))]


def test_targets_and_sources_have_user_facing_kind_and_no_ids():
    targets = target_rows((
        HeosTarget("internal-device", "Salon", "984237"),
        HeosTarget("internal-group", "Parter", "984237", "group-secret"),
    ))
    sources = source_rows((
        HeosSource("internal-source", "Radio", "1024", "music_service"),
    ))
    assert spoken(targets) == [("Salon", "urządzenie", ""), ("Parter", "grupa", "")]
    assert spoken(sources) == [("Radio", "źródło", "")]


def test_catalog_and_queue_keep_protocol_ids_out_of_spoken_columns():
    catalog = catalog_rows(catalog_items("101", "secret-folder", [
        {"name": "Stacja", "type": "station", "mid": "secret-media",
         "playable": "yes"},
        {"name": "Album", "type": "album", "cid": "secret-album",
         "container": "yes", "playable": "yes"},
    ]))
    queue = queue_rows(queue_items([
        {"qid": 1, "song": "Utwór", "mid": "secret-track", "artist": "Autor"},
    ]))
    assert spoken(catalog) == [("Stacja", "stacja", ""), ("Album", "album", "")]
    assert spoken(queue) == [("Utwór", "utwór", "Autor")]
    assert all("secret" not in value for row in spoken(catalog + queue)
               for value in row)


def test_playing_label_matches_device_identity_and_keeps_title():
    items = catalog_items("1028", "", [
        {"name": "Radio", "type": "station", "mid": "other", "playable": "yes"},
        {"name": "Radio", "type": "station", "mid": "saved", "playable": "yes"},
    ])
    playing = playback_status(
        {"heos": {"message": "state=play"}},
        {"payload": {"station": "Radio", "type": "station", "sid": 3, "mid": "saved"}},
        {}, {},
    )
    row_id = playing_item_id(items, playing)
    assert row_id == items[1].item_id
    rows = activity_rows(catalog_rows(items), current_item_id=row_id, playing=True,
                         paused=False, session_id="heos")
    assert [row.title for row in rows] == ["Radio", "Radio"]
    assert [row.playback_state for row in rows] == ["", "Odtwarzane"]
    assert [row.playback_activity for row in rows] == [False, True]


def test_queue_match_does_not_reuse_same_position_after_a_queue_change():
    queue = queue_items([
        {"qid": 1, "song": "Nagranie", "mid": "new"},
        {"qid": 2, "song": "Nagranie", "mid": "old"},
    ])
    paused = playback_status(
        {"heos": {"message": "state=pause"}},
        {"payload": {"song": "Nagranie", "qid": 1, "mid": "old"}},
        {}, {},
    )
    assert playing_item_id(queue, paused) is None
    from dataclasses import replace
    assert playing_item_id(queue, replace(paused, queue_id="2")) == queue[1].item_id
    assert playing_item_id(queue, replace(paused, queue_id="2", play_state="stop")) is None
