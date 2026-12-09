from __future__ import annotations

import json

from amc_wx_lite.list_model import Row
from amc_wx_lite.navigation import LibraryView, SessionId
from amc_wx_lite.search_catalog import (
    SearchEntry, order_search_results, query_words, record_query, search,
)
from amc_wx_lite.search_sources import (
    SearchSources,
    apple_music_cached_entries,
    spotify_cached_entries,
)
from amc_wx_lite.spotify_source import record_history_row


def entry(
    session: SessionId,
    item_id: str,
    title: str,
    *,
    artist: str = "",
    detail: str = "",
    kind: str = "track",
) -> SearchEntry:
    return SearchEntry(
        session,
        Row(
            item_id=item_id,
            title=title,
            kind=kind,
            artist_name=artist,
            detail=detail,
        ),
        LibraryView.ALL_FILES,
    )


def test_query_is_case_and_accent_insensitive_and_requires_all_words() -> None:
    entries = [
        entry(SessionId.RADIO, "1", "Radio Poznań", detail="Polska"),
        entry(SessionId.RADIO, "2", "Radio Kraków", detail="Polska"),
    ]
    assert [item.row.item_id for item in search(entries, "POZNAN polska")] == ["1"]
    assert query_words("  ŻÓŁĆ   radio ") == ("zołc", "radio")


def test_search_uses_artist_kind_detail_and_user_facing_session_name() -> None:
    entries = [
        entry(SessionId.PODCASTS, "1", "Rozmowa", artist="Anna", kind="episode"),
        entry(SessionId.TIDAL, "2", "Album", artist="Anna", kind="album"),
    ]
    assert [item.row.item_id for item in search(entries, "anna odcinek")] == ["1"]
    assert [item.row.item_id for item in search(entries, "tidal anna")] == ["2"]


def test_accessible_result_includes_intentional_artist_not_model_data() -> None:
    result = entry(
        SessionId.PODCASTS,
        "technical-id",
        "Odcinek",
        artist="Kanał",
        kind="episode",
    )
    assert result.accessible_label == (
        "Odcinek, odcinek, Kanał, Podcasty i YouTube"
    )
    assert "technical-id" not in result.accessible_label


def test_search_result_keeps_kind_and_reads_artist_once() -> None:
    result = entry(
        SessionId.SPOTIFY, "private", "Plastelina",
        artist="Daria ze Śląska", detail="Daria ze Śląska, 3:00",
    )
    assert result.kind_label == "utwór"
    assert result.detail_parts == ("Daria ze Śląska", "3:00")
    assert result.accessible_label == (
        "Plastelina, utwór, Daria ze Śląska, 3:00, Spotify"
    )


def test_search_deduplicates_same_item_in_multiple_collection_views() -> None:
    duplicate = entry(SessionId.TIDAL, "same", "Piosenka")
    assert search([duplicate, duplicate], "piosenka") == [duplicate]


def test_search_results_group_each_service_and_put_exact_artist_first() -> None:
    entries = [
        entry(SessionId.APPLE_MUSIC, "song", "Bryan Adams", kind="track"),
        entry(SessionId.TIDAL, "tidal-song", "Bryan Adams", kind="track"),
        entry(SessionId.APPLE_MUSIC, "album", "Bryan Adams Live", kind="album"),
        entry(SessionId.APPLE_MUSIC, "other-artist", "Bryan Adams Band", kind="artist"),
        entry(SessionId.APPLE_MUSIC, "artist", "Bryan Adams", kind="artist"),
        entry(SessionId.TIDAL, "tidal-artist", "Bryan Adams", kind="artist"),
    ]

    ordered = order_search_results(
        entries, "Bryan Adams", (SessionId.TIDAL, SessionId.APPLE_MUSIC),
    )

    assert [item.row.item_id for item in ordered] == [
        "tidal-artist", "tidal-song", "artist", "other-artist", "album", "song",
    ]
    assert ordered[2] is entries[4]
    assert ordered[-1] is entries[0]


def test_artist_and_title_lead_their_service_in_local_and_catalog_results() -> None:
    sessions = (SessionId.FILES, SessionId.SPOTIFY, SessionId.TIDAL)
    entries = [
        row
        for session in sessions
        for row in (
            entry(session, "artist", "Michael Bublé", kind="artist"),
            entry(session, "wrong", "It's Beginning to Look a Lot like Christmas", artist="Other"),
            entry(session, "right", "It's Beginning to Look a Lot like Christmas", artist="Michael Bublé"),
        )
    ]
    for query in (
        "Michael Buble It's Beginning to Look a Lot like Christmas",
        "Michael Bublé – It’s Beginning to Look a Lot like Christmas",
    ):
        ordered = order_search_results(entries, query, sessions)
        assert [row.row.item_id for row in ordered] == ["right", "artist", "wrong"] * 3
        assert [row.row.item_id for row in search(entries, query)] == ["right"] * 3


def test_every_session_inherits_the_same_result_kind_order() -> None:
    for session in SessionId:
        entries = [
            entry(session, "song", "Szukany", kind="track"),
            entry(session, "playlist", "Szukany", kind="playlist"),
            entry(session, "album", "Szukany", kind="album"),
            entry(session, "artist", "Szukany", kind="artist"),
        ]
        assert [item.row.kind for item in order_search_results(
            entries, "Szukany", (session,),
        )] == ["artist", "album", "track", "playlist"]


def test_history_is_newest_first_case_insensitive_and_bounded() -> None:
    assert record_query(["Radio", "Podcast"], "radio") == ["radio", "Podcast"]
    assert record_query([str(index) for index in range(60)], "nowe") == [
        "nowe",
        *(str(index) for index in range(49)),
    ]


def test_accessible_label_never_contains_private_identifiers_or_repr() -> None:
    result = SearchEntry(
        SessionId.PODCASTS,
        Row(
            item_id="private-123",
            title="Audycja",
            kind="episode",
            parent_id="parent-456",
            service_id="service-789",
            detail="12 minut",
        ),
    )
    assert result.accessible_label == (
        "Audycja, odcinek, 12 minut, Podcasty i YouTube"
    )
    assert "private" not in result.accessible_label
    assert "parent" not in result.accessible_label
    assert "Row(" not in result.accessible_label


class _Library:
    def load_view(self, view):
        assert view == "all_files"
        return type("Result", (), {"rows": [Row("f", "Plik", "track")]})()


class _Radio:
    def load(self, *, scope):
        assert scope == "library"
        return type(
            "Snapshot",
            (),
            {
                "load_error": None,
                "as_payload": lambda self: [
                    {"id": "r", "name": "Radio", "url": "https://radio"}
                ],
            },
        )()


class _Podcasts:
    def search_rows(self):
        return [Row("p", "Podcast", "podcast")]


class _Tidal:
    def load_view(self, view):
        return type(
            "Result",
            (),
            {"rows": (Row("t", "TIDAL", "album"),)},
        )()


def test_sources_collect_all_cached_sessions_and_deduplicate_later() -> None:
    sources = SearchSources(_Library(), _Radio(), _Podcasts(), _Tidal())
    result = sources.collect((
        SessionId.FILES,
        SessionId.RADIO,
        SessionId.PODCASTS,
        SessionId.TIDAL,
    ))
    assert not result.warnings
    assert {item.session_id for item in result.entries} == {
        SessionId.FILES,
        SessionId.RADIO,
        SessionId.PODCASTS,
        SessionId.TIDAL,
    }
    assert len([item for item in result.entries if item.row.item_id == "t"]) == 3
    assert len(search(list(result.entries), "tidal")) == 1


def test_spotify_cached_search_includes_history_and_deduplicates_loaded_row() -> None:
    track = Row(
        "spotify:track:known", "Znany utwór", "track",
        service_id="known", service_kind="track", artist_name="Wykonawca",
    )
    history = record_history_row([], track)

    assert [entry.row.title for entry in spotify_cached_entries((), history)] == [
        "Znany utwór"
    ]
    entries = spotify_cached_entries((track,), history)
    assert len(entries) == 1
    assert entries[0].kind_label == "utwór"
    assert entries[0].remote_kind == "spotifyCatalog"


def test_spotify_global_search_includes_saved_profile_items(tmp_path) -> None:
    state_path = tmp_path / "state.json"
    state_path.write_text(json.dumps({
        "spotify": {"cachedCollectionItems": [
            {"id": "spotify:track:known", "externalId": "known",
             "title": "Znany utwór", "kind": "Track"},
            {"id": "private-album-id", "externalId": "private-service-id",
             "title": "Nowy album", "kind": "Album", "artist": "Autorka"},
            {"id": "ignored", "title": "Bez adresu", "kind": "Track"},
        ]}
    }), encoding="utf-8")
    loaded = Row("spotify:track:known", "Znany utwór", "track",
                 service_id="known", service_kind="track")
    entries = spotify_cached_entries((loaded,), [], state_path)
    assert [entry.row.title for entry in entries] == ["Znany utwór", "Nowy album"]
    assert entries[1].kind_label == "album"
    assert "private-album-id" not in entries[1].accessible_label
    assert "private-service-id" not in entries[1].accessible_label


def test_apple_music_search_uses_only_current_sanitized_page() -> None:
    song = Row(
        "appleMusic:library-songs:private",
        "Znany utwór",
        "track",
        artist_name="Wykonawca",
    )
    load_more = Row("loadMore:apple", "Załaduj więcej", "loadMore")

    entries = apple_music_cached_entries(
        (song, load_more),
        LibraryView.APPLE_MUSIC_CONTAINER,
    )

    assert len(entries) == 1
    assert entries[0].row is song
    assert entries[0].source_view is LibraryView.APPLE_MUSIC_CONTAINER
    assert entries[0].remote_kind is None
    assert "private" not in entries[0].accessible_label


def test_one_source_failure_does_not_erase_other_global_results() -> None:
    class BrokenRadio(_Radio):
        def load(self, *, scope):
            raise OSError("technical failure")

    sources = SearchSources(_Library(), BrokenRadio(), _Podcasts(), _Tidal())
    result = sources.collect((SessionId.FILES, SessionId.RADIO))
    assert [item.row.item_id for item in result.entries] == ["f"]
    assert result.warnings == (
        "Nie udało się odczytać zapisanych danych: Radio",
    )
    assert "OSError" not in result.warnings[0]


def test_fresh_empty_profile_is_a_valid_search_catalog() -> None:
    class EmptyLibrary:
        def load_view(self, view):
            assert view == "all_files"
            return type("Result", (), {"rows": ()})()

    class EmptyRadio:
        def load(self, *, scope):
            assert scope == "library"
            return type(
                "Snapshot",
                (),
                {"load_error": None, "as_payload": lambda self: ()},
            )()

    class EmptyPodcasts:
        def search_rows(self):
            return ()

    sources = SearchSources(
        EmptyLibrary(),
        EmptyRadio(),
        EmptyPodcasts(),
        None,
    )
    result = sources.collect((
        SessionId.FILES,
        SessionId.RADIO,
        SessionId.PODCASTS,
    ))

    assert result.entries == ()
    assert result.warnings == ()


def test_radioarchiwista_doklada_stacje_i_ulubione_bez_sieci() -> None:
    class _Radioarchiwista:
        def search_rows(self):
            return [
                Row("rarch:station:pr1", "Polskie Radio Program 1", "folder"),
                Row(
                    "rarch:pr1:2026-10-29T14:00:00+00:00",
                    "Polskie Radio Program 1, 29.10.2026 15:00",
                    "recording",
                ),
            ]

    sources = SearchSources(
        _Library(),
        _Radio(),
        _Podcasts(),
        _Tidal(),
        _Radioarchiwista(),
    )
    result = sources.collect((SessionId.RADIOARCHIWISTA,))
    assert not result.warnings
    views = [entry.source_view for entry in result.entries]
    assert views == [
        LibraryView.RADIOARCHIWISTA_STATIONS,
        LibraryView.RADIOARCHIWISTA_FAVORITES,
    ]


def test_radioarchiwista_bez_zrodla_nie_psuje_wyszukiwania() -> None:
    sources = SearchSources(_Library(), _Radio(), _Podcasts(), _Tidal())
    result = sources.collect((SessionId.RADIOARCHIWISTA, SessionId.FILES))
    assert not result.warnings
    assert [entry.row.item_id for entry in result.entries] == ["f"]
