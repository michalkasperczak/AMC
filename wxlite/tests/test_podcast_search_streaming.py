"""The SQL projection preserves search semantics without hydrating the catalogue."""

import json
import sqlite3

from amc_wx_lite.podcast_source import PodcastSource, _episode_row
from amc_wx_lite.profile_layout import private_sandbox
from amc_wx_lite.search_catalog import SearchEntry, matches, query_words
from amc_wx_lite.navigation import SessionId


def _source(tmp_path):
    layout = private_sandbox(tmp_path)
    with sqlite3.connect(layout.podcasts_db) as connection:
        connection.executescript("""
            CREATE TABLE podcast_subscriptions(
                id TEXT PRIMARY KEY, title TEXT, payload_json TEXT,
                is_in_library INTEGER
            );
            CREATE TABLE podcast_episodes(
                id TEXT PRIMARY KEY, subscription_id TEXT, title TEXT,
                published_utc_ticks INTEGER, is_new INTEGER, is_started INTEGER,
                is_played INTEGER, download_path TEXT, payload_json TEXT,
                ordinal INTEGER
            );
        """)
        connection.execute(
            "INSERT INTO podcast_subscriptions VALUES (?,?,?,?)",
            ("source", "Program muzyczny",
             json.dumps({"SourceKind": "youtubechannel"}), 1),
        )
        for ordinal, (item_id, title, author, started) in enumerate((
            ("one", "Łódź nocą", "Autorka", 0),
            ("two", "Drugi odcinek", "Muzyka", 1),
            ("three", "Podcasty", "Autor", 0),
        )):
            connection.execute(
                "INSERT INTO podcast_episodes VALUES (?,?,?,?,?,?,?,?,?,?)",
                (item_id, "source", title, 0, 0, started, 0, "",
                 json.dumps({"Author": author, "MediaUrl": "https://example.test/a",
                             "DurationTicks": 600000000}), ordinal),
            )
    return PodcastSource(layout)


def test_streamed_matches_equal_full_catalogue_for_spoken_fields(tmp_path):
    source = _source(tmp_path)
    full = [_episode_row(record, aggregate=True)
            for record in source._aggregate_records("1 = 1")]
    for query in ("łódź", "muzyka", "w trakcie", "materiał youtube",
                  "czas", "program muzyczny"):
        expected = {
            row.item_id for row in full
            if matches(SearchEntry(SessionId.PODCASTS, row), query_words(query))
        }
        got = {row.item_id for row in source.search_rows_matching(query)}
        assert got == expected, query


def test_broad_query_is_bounded_and_exact_titles_win(tmp_path):
    source = _source(tmp_path)
    with sqlite3.connect(source.database_path) as connection:
        connection.executemany(
            "INSERT INTO podcast_episodes VALUES (?,?,?,?,?,?,?,?,?,?)",
            ((f"extra-{number}", "source", f"Materiał {number}", 0, 0, 0, 0,
              "", "{}", number + 3) for number in range(2_100)),
        )
    rows = source.search_rows_matching("podcasty")
    assert len(rows) == 2_000
    assert rows[0].item_id == "three"


def test_projection_respects_payload_precedence_and_invalid_json(tmp_path):
    source = _source(tmp_path)
    with sqlite3.connect(source.database_path) as connection:
        connection.execute(
            "UPDATE podcast_episodes SET payload_json=? WHERE id='one'",
            (json.dumps({"Author": None, "author": "Ukryta autorka",
                         "MediaUrl": "https://example.test/a"}),),
        )
        connection.execute(
            "UPDATE podcast_episodes SET payload_json=? WHERE id='two'",
            ("{invalid-json",),
        )
    assert not source.search_rows_matching("ukryta autorka")
    assert [row.item_id for row in source.search_rows_matching("drugi")] == ["two"]
