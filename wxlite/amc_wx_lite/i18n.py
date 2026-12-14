"""Wspólna warstwa językowa interfejsu AMC wxPython.

Klucze katalogu są trwałym API interfejsu.  Tekst polski nie pełni roli
identyfikatora i może być poprawiany bez zmiany ustawień, poleceń ani danych
zapisywanych przez użytkownika.  Brak tłumaczenia nigdy nie wystawia klucza
technicznego czytnikowi ekranu: bezpiecznym zapasem jest tekst polski podany
przez wywołującego.
"""

from __future__ import annotations

import json
import locale
import re
import sys
from collections.abc import Mapping
from pathlib import Path


SYSTEM = "system"
POLISH = "pl"
ENGLISH = "en"
LANGUAGE_PREFERENCES = (SYSTEM, POLISH, ENGLISH)
SUPPORTED_LANGUAGES = (POLISH, ENGLISH)


_CATALOGS: dict[str, dict[str, str]] = {
    POLISH: {
        "tidal.login.open": "Otwórz przeglądarkę z kodem",
        "tidal.login.hint": "Katalog TIDAL jest połączony osobno. Teraz zatwierdź pełne odtwarzanie na tym samym koncie. Otwórz przeglądarkę z kodem albo skopiuj adres i kod. Możesz wrócić do AMC podczas oczekiwania.",
        "tidal.login.pending": "Dokończ logowanie odtwarzacza TIDAL w przeglądarce. Możesz ponownie otworzyć stronę tym samym przyciskiem.",
        "tidal.login.openFailed": "Nie udało się otworzyć przeglądarki. Skopiuj adres logowania i otwórz go samodzielnie.",
        "tidal.play.preparing": "Trwa przygotowywanie tego utworu TIDAL",
        "presets.choice": "{slot}, {title}, Ctrl+Shift+{shortcut}",
        "presets.dialog.assignTitle": "Przypisz preset — {session}",
        "presets.dialog.cancel": "Anuluj przypisanie presetu",
        "presets.list.for": "Presety, {session}. Zaznaczony element: {title}",
        "presets.assign.slotsFor": "Miejsca presetów dla: {title}",
        "presets.assign.unsupported": "Element {title} nie może być zapisany jako preset. Zaznacz {types}.",
        "presets.assign.missingCatalog": "Element {title} nie ma danych katalogowych TIDAL potrzebnych do zapisania presetu",
        "presets.empty": "pusty",
        "presets.key.minus": "minus",
        "presets.key.equal": "znak równości",
        "presets.assign.directOccupied": "Przypisz preset: {target}. Preset {slot} zajęty przez {old}. Naciśnij dwa razy {key}, następnie Enter, aby zastąpić. Escape anuluje.",
        "presets.assign.missing": "Zaznacz {types} na liście i ponów przypisanie presetu",
        "presets.assign.same": "Preset {slot} już zawiera {target}",
        "presets.assign.types.tidal": "utwór, album, playlistę lub wykonawcę TIDAL",
        "presets.assign.types.spotify": "utwór, album, playlistę lub wykonawcę Spotify",
        "presets.assign.types.radio": "stację radiową",
        "presets.assign.types.archive": "stację, Najnowsze nagrania lub pojedyncze nagranie",
        "presets.assign.types.files": "plik, folder lub playlistę",
        "presets.assign.types.podcasts": "podcast, kanał YouTube, playlistę lub odtwarzalny odcinek albo film",
        "presets.activate.archiveMissing": "Nagranie z presetu {slot} nie jest już dostępne w katalogu",
        "presets.activate.archiveFailed": "Nie udało się odczytać nagrania z presetu {slot}",
        "presets.activate.archiveUnsupported": "Preset {slot} nie wskazuje elementu Radio Archiwisty",
        "presets.activate.podcastMissing": "Odcinek lub film z presetu {slot} nie jest już dostępny w bibliotece",
        "presets.activate.podcastUnplayable": "Odcinek lub film z presetu {slot} nie ma adresu do odtworzenia",
        "presets.activate.podcastReadFailed": "Nie udało się odczytać odcinka lub filmu z presetu {slot}",
        "presets.assign.types.other": "element możliwy do zapisania",
        "presets.activate.tidalMissing": "Preset {slot} nie ma danych TIDAL potrzebnych do uruchomienia",
        "presets.activate.tidalEmpty": "Ten album lub playlista TIDAL nie zawiera dostępnych utworów do odtworzenia",
        "tidal.playlists.openFailed": "Nie udało się otworzyć okna playlist TIDAL. Spróbuj ponownie.",
        "playlists.add.hint": "Dodaj do playlist {provider}: {target}. Enter dodaje do wskazanej playlisty. Spacja zaznacza kilka playlist, a Enter zatwierdza zaznaczenie. Litery przechodzą po nazwach.",
        "playlists.add.navigation": "Strzałki i litery wybierają playlistę. Enter dodaje do wskazanej playlisty. Spacja pozwala zaznaczyć kilka playlist.",
        "playlists.add.list": "Playlisty {provider}",
        "language.system": "Zgodny z systemem",
        "mirror.title": "Dodatkowe wyjścia — {session}",
        "mirror.devices": "Dodatkowe wyjścia dźwięku AMC",
        "mirror.off": "Wyłącz dublowanie",
        "mirror.choose": "Zastosuj",
        "mirror.hint": "Dublowany jest tylko dźwięk AMC. Dwa wyjścia lokalne, Google Cast i AirPlay mogą grać z różnym opóźnieniem.",
        "mirror.loading": "Wyszukuję odbiorniki do dublowania dźwięku",
        "mirror.started": "Dublowanie włączone: ten komputer i {name}. Możliwe opóźnienie między urządzeniami",
        "mirror.stopped": "Dodatkowe wyjście wyłączone",
        "mirror.failed": "Nie zmieniono dublowania: {error}",
        "mirror.unavailable": "Dodatkowe wyjście wymaga źródła dźwięku w AMC: Pliki, Radio, Podcasty, Radio Archiwista lub natywny TIDAL",
        "mirror.lost": "Utracono dublowanie dźwięku; odtwarzanie lokalne trwa dalej",
        "mirror.localUnavailable": "Nie udało się odczytać lokalnych wyjść audio.",
        "mirror.tidalCastUnavailable": "Cast nie jest dostępny dla aktualnego strumienia TIDAL.",
        "mirror.airplayNotInstalled": "Ta kopia AMC nie ma składników AirPlay.",
        "mirror.airplayNoEncoder": "AirPlay wymaga dostępnego składnika FFmpeg.",
        "mirror.airplayNotFound": "Nie znaleziono AirPlay. Włącz odbiornik w tej samej sieci i odśwież listę.",
        "mirror.airplayDiscoveryFailed": "Nie udało się wyszukać AirPlay. Sprawdź sieć i odśwież listę.",
        "mirror.airplayPlaybackFailed": "Nie udało się uruchomić AirPlay na {name}. Sprawdź odbiornik i spróbuj ponownie.",
        "airplay.primary.session": "Ta sesja nie obsługuje AirPlay",
        "airplay.primary.deviceMissing": "Wybrany odbiornik AirPlay jest niedostępny",
        "airplay.primary.inUse": "Odbiornik AirPlay jest już używany przez inną sesję AMC",
        "airplay.primary.tidalFirst": "Najpierw uruchom utwór TIDAL w AMC",
        "airplay.primary.startFailed": "Nie udało się uruchomić AirPlay na {name}. Przywrócono poprzednie wyjście",
        "airplay.primary.lost": "Utracono połączenie z głośnikiem. Przywrócono wyjście komputera",
        "airplay.primary.lostMuted": "Utracono połączenie z głośnikiem. Wyjście komputera pozostaje wyciszone",
        "airplay.primary.mirrored": "Ten odbiornik AirPlay jest już dodatkowym wyjściem AMC",
        "airplay.primary.alreadyMain": "Ten odbiornik AirPlay jest już głównym wyjściem AMC",
        "networkOutput.invalid": "Nieprawidłowe wyjście bezprzewodowe",
        "cast.title": "Wyjście bezprzewodowe — {session}",
        "cast.devices": "Komputer, Google Cast, AirPlay i UPnP",
        "cast.local": "Ten komputer",
        "cast.refresh": "Odśwież urządzenia",
        "cast.choose": "Wybierz",
        "cast.loading": "Wyszukuję wyjścia bezprzewodowe",
        "cast.discoveryFailed": "Nie udało się wyszukać odbiorników Google Cast.",
        "cast.connecting": "Przełączam wyjście sesji: {name}",
        "cast.error.source": 'Tego źródła nie można przekazać bezpośrednio do Google Cast',
        "cast.error.format": 'Google Cast nie obsługuje bezpośrednio tego formatu. Wybierz MP3, AAC, M4A, WAV, FLAC lub Ogg',
        "cast.error.fileMissing": 'Nie znaleziono pliku do przesłania',
        "cast.error.session": 'Ta sesja nie obsługuje bezpośredniego przesyłania Google Cast',
        "cast.error.deviceMissing": 'Urządzenie nie jest dostępne. Odśwież listę urządzeń',
        "cast.error.inUse": 'To urządzenie jest już używane przez inną sesję AMC',
        "cast.error.reconnect": 'Wybierz ponownie urządzenie Google Cast przez Shift+C',
        "cast.error.lostControl": 'Utracono sterowanie Google Cast. Wybierz ponownie urządzenie albo Ten komputer przez Shift+C',
        "cast.error.stopUnconfirmed": 'Nie można potwierdzić zatrzymania odbiornika. Sprawdź głośnik',
        "cast.error.history": 'Nie udało się zapisać odtwarzania Google Cast w historii',
        "cast.error.queue": 'Odtwarzanie kolejki wymaga powrotu do komputera przez Shift+C',
        "cast.error.noMaterial": 'Najpierw wybierz plik, stację lub odcinek do odtworzenia',
        "cast.error.live": 'Google Cast odtwarza radio na żywo, bez bufora Time Shift AMC',
        "cast.error.rate": 'Bezpośrednie odtwarzanie Google Cast używa normalnej prędkości',
        "cast.error.lost": 'Utracono połączenie z urządzeniem Google Cast',
        "cast.error.timeout": 'Urządzenie Google Cast nie odpowiedziało',
        "cast.error.transport": 'Odbiornik nie udostępnił sterowania odtwarzaniem',
        "cast.error.unplayable": 'Urządzenie nie może odtworzyć tego materiału',
        "cast.error.notStarted": 'Urządzenie nie rozpoczęło odtwarzania materiału',
        "cast.error.noPlayback": 'Brak odtwarzania na urządzeniu Google Cast',
        "cast.error.connect": 'Nie można połączyć z {name}',
        "cast.unavailableDevice": '{name}, niedostępne',
        "cast.empty": "Nie znaleziono dostępnych odbiorników Google Cast ani AirPlay. Sprawdź urządzenia w tej samej sieci i odśwież listę.",
        "cast.hint": "Wybór dotyczy głównego wyjścia bieżącej sesji. AirPlay może mieć opóźnienie. Dodatkowe wyjście wybierz przez Shift+M.",
        "cast.selected": "Wyjście sesji: {name}",
        "cast.selectedItem": "{name}, wybrane",
        "mirror.selectedItem": "{name}, wybrane",
        "cast.failed": "Nie zmieniono wyjścia bezprzewodowego: {error}",
        "cast.cycleFailed": "Nie udało się przełączyć wyjścia bezprzewodowego: {error}",
        "cast.cycleSelected": "Wyjście bieżącej sesji: {name}",
        "cast.noOther": "Brak innego dostępnego wyjścia bezprzewodowego",
        "networkOutput.busy": "Trwa przełączanie wyjścia",
        "cast.unsupported": "Ta funkcja wymaga powrotu do komputera przez Shift+C",
        "cast.unavailable": "Ta sesja lub bieżący materiał nie obsługuje wyjścia bezprzewodowego",
        "language.polish": "Polski",
        "language.english": "Angielski",
        "list.column.name": "Nazwa",
        "list.column.kind": "Rodzaj",
        "list.column.details": "Szczegoly",
        "session.files": "Pliki lokalne",
        "session.radio": "Radio",
        "radio.youtube.selectStation": "Wybierz stację radiową YouTube",
        "radio.youtube.connectAccount": "Najpierw połącz konto YouTube w sesji Podcasty i YouTube",
        "radio.youtube.checking": "Sprawdzam transmisje kanału YouTube",
        "radio.youtube.none": "Kanał nie ma teraz trwającej ani przyszłej transmisji",
        "radio.youtube.planSaveFailed": "Stację zaktualizowano, lecz nie udało się zapisać powiązanych planów",
        "radio.youtube.updatedLive": "Zapisano trwającą transmisję: {title}",
        "radio.youtube.updatedUpcoming": "Zapisano najbliższą zaplanowaną transmisję: {title}",
        "radio.youtube.failed": "Nie udało się sprawdzić transmisji YouTube",
        "radio.stream.checking": "Sprawdzam nowy adres stacji {title}",
        "radio.stream.updated": "Zaktualizowano strumień stacji {title}",
        "radio.stream.temporary": "Tymczasowo używam zapasowego strumienia stacji {title}",
        "audio.output.restored": "Ponownie używam wybranego urządzenia audio",
        "radio.stream.unavailable": "Nie znaleziono nowego działającego strumienia stacji {title}",
        "radio.stream.unchanged": "Adres stacji {title} nie został zmieniony",
        "session.podcasts": "Podcasty i YouTube",
        "session.tidal": "TIDAL",
        "session.spotify": "Spotify",
        "session.wiim": "WiiM",
        "session.sonos": "Sonos",
        "session.frontierSmart": "Frontier Smart",
        "session.radioarchiwista": "Radio Archiwista",
        # Radio Archiwista: komunikaty sesji (stabilne klucze, odmiana przez
        # rarch.recordings.one/few/many i rarch.items.one/few/many).
        "rarch.session.unavailable":
            "Sesja Radio Archiwista nie jest dostępna w tym profilu",
        "rarch.command.unavailable": "To polecenie nie jest dostępne w sesji Radio Archiwista",
        "rarch.catalog.loading": "Wczytuję stacje Radio Archiwisty",
        "rarch.catalog.refreshing": "Odświeżam katalog Radio Archiwisty",
        "rarch.catalog.addressTitle": "Adres katalogu Radio Archiwisty",
        "rarch.catalog.addressPrompt": "Adres katalogu nagrań (HTTPS):",
        "rarch.catalog.addressSaved": "Zapisano adres katalogu Radio Archiwisty",
        "rarch.catalog.addressFailed": "Nie zapisano adresu katalogu: {error}",
        "rarch.latest.loading": "Wczytuję najnowsze nagrania",
        "rarch.latest.menu": "Najnowsze nagrania",
        "rarch.latest.announcement":
            "Najnowsze nagrania, {label}, {phrase}",
        "rarch.error": "Radio Archiwista: {error}",
        "rarch.selectForFavorite": "Zaznacz stację lub nagranie, aby zmienić ulubione",
        "rarch.favorite.added": "Dodano do ulubionych: {title}",
        "rarch.favorite.removed": "Usunięto z ulubionych: {title}",
        "rarch.alias.select": "Zaznacz stację lub nagranie, aby zmienić nazwę w AMC",
        "rarch.alias.saved": "Zapisano nazwę w AMC: {title}",
        "rarch.alias.restored": "Przywrócono nazwę z katalogu",
        "rarch.alias.unchanged": "Nazwa nie została zmieniona",
        "rarch.alias.failed": "Nie zapisano nazwy: {error}",
        "rarch.selectForDownload": "Zaznacz nagranie, aby je pobrać",
        "rarch.download.busy": "Trwa już pobieranie nagrania",
        "rarch.download.title": "Pobieranie nagrania Radio Archiwisty",
        "rarch.download.progress": "Pobrano {percent} procent. Anuluj, aby przerwać pobieranie.",
        "rarch.download.waiting": "Pobieram nagranie. Rozmiar pliku jeszcze nieznany.",
        "rarch.download.cancel.waiting": "Anuluj pobieranie, rozmiar pliku nieznany",
        "rarch.download.cancel.progress": "Anuluj pobieranie, pobrano {percent} procent",
        "rarch.download.cancelling": "Anulowanie pobierania…",
        "rarch.download.cancelled": "Anulowano pobieranie nagrania",
        "rarch.download.started": (
            "Rozpoczęto pobieranie nagrania w tle. Możesz dalej korzystać z AMC"
        ),
        "rarch.fragment.startedBackground": (
            "Rozpoczęto pobieranie fragmentu Radio Archiwisty w tle. "
            "Możesz dalej korzystać z AMC"
        ),
        "rarch.fragment.queued": "Dodano do kolejki pobierania: {name}. Pozycja {position}",
        "rarch.fragment.queueFull": "Kolejka pobierania fragmentów jest pełna (50 pozycji)",
        "rarch.download.done": "Pobrano nagranie do: {path}",
        "rarch.download.failed": "Nie udało się pobrać nagrania: {error}",
        "rarch.recording.noAudio": "To nagranie nie ma dostępnego pliku audio",
        "rarch.open.failed": "Nie można otworzyć tego elementu Radio Archiwisty",
        "rarch.loadMore.unknown": "Nie wiadomo, dla którego widoku wczytać więcej",
        "rarch.loadMore.row": "Wczytaj więcej (pokazane {shown} z {total})",
        "rarch.view.count": "{heading}, {phrase}",
        "rarch.view.empty": "{heading}, pusto",
        "rarch.heading.stations": "Radio Archiwista, stacje",
        "rarch.heading.years": "Lata",
        "rarch.heading.months": "Miesiące",
        "rarch.heading.days": "Dni",
        "rarch.heading.hours": "Nagrania",
        "rarch.heading.favorites": "Ulubione nagrania",
        "rarch.recordings.one": "{count} nagranie",
        "rarch.recordings.few": "{count} nagrania",
        "rarch.recordings.many": "{count} nagrań",
        "rarch.items.one": "{count} pozycja",
        "rarch.items.few": "{count} pozycje",
        "rarch.items.many": "{count} pozycji",
        "rarch.detail.incomplete": "nagranie niepełne",
        "rarch.detail.status": "status: {status}",
        "rarch.detail.remaining": "pozostało {minutes} min",
        "rarch.month.1": "styczeń",
        "rarch.month.2": "luty",
        "rarch.month.3": "marzec",
        "rarch.month.4": "kwiecień",
        "rarch.month.5": "maj",
        "rarch.month.6": "czerwiec",
        "rarch.month.7": "lipiec",
        "rarch.month.8": "sierpień",
        "rarch.month.9": "wrzesień",
        "rarch.month.10": "październik",
        "rarch.month.11": "listopad",
        "rarch.month.12": "grudzień",
        "rarch.weekday.1": "poniedziałek",
        "rarch.weekday.2": "wtorek",
        "rarch.weekday.3": "środa",
        "rarch.weekday.4": "czwartek",
        "rarch.weekday.5": "piątek",
        "rarch.weekday.6": "sobota",
        "rarch.weekday.7": "niedziela",
        "view.allFiles": "Wszystkie pliki",
        "view.favorites": "Ulubione",
        "view.playlists": "Playlisty",
        "view.playlist": "Playlista",
        "view.playbackHistory": "Historia odtwarzania",
        "view.savedQueue": "Zapisana kolejka",
        "view.playbackQueue": "Kolejka odtwarzania",
        "view.bookmarks": "Zakładki",
        "view.activeRecordings": "Nagrywane",
        "view.recordingHistory": "Historia nagrywania",
        "view.recordingSchedules": "Harmonogramy nagrywania",
        "view.sonosLibrary": "Biblioteka Sonos",
        "view.sonosFavorites": "Ulubione Sonos",
        "view.sonosPlaylists": "Playlisty Sonos",
        "view.sonosOwnStreams": "Moje stacje Sonos",
        "view.spotifyLibrary": "Biblioteka Spotify",
        "view.spotifyHistory": "Spotify — Historia odtwarzania",
        "view.youtubeBroadcasts": "Transmisje YouTube na żywo i zaplanowane",
        "view.youtubeAggregateBroadcasts": (
            "Transmisje wybranych kanałów YouTube"
        ),
        "settings.title": "Ustawienia",
        "settings.categories.accessibleName": "Kategorie ustawień",
        "settings.interfaceLanguage.label": "Język interfejsu:",
        "settings.interfaceLanguage.accessibleName": "Język interfejsu",
        "settings.interfaceLanguage.help": (
            "Zmiana języka zostanie zastosowana po zapisaniu ustawień."
        ),
        "settings.tab.general": "Ogólne",
        "settings.tab.radio": "Radio i nagrywanie",
        "settings.tab.podcasts": "Podcasty i YouTube",
        "settings.tab.accessibility": "Dostępność i komunikaty",
        "settings.tab.keyboard": "Klawiatura",
        "settings.tab.updates": "Aktualizacje",
        "settings.tab.windows": "Integracja z Windows",
        "settings.save.label": "&Zapisz",
        "settings.save.accessibleName": "Zapisz ustawienia",
        "settings.cancel.label": "&Anuluj",
        "settings.cancel.accessibleName": "Anuluj ustawienia",
        "settings.messageLanguage.label": "Język własnych tekstów komunikatów:",
        "settings.messageLanguage.accessibleName": (
            "Język własnych tekstów komunikatów"
        ),
        "settings.messageLanguage.help": (
            "Każdy język ma osobne teksty. Zmiana tego wyboru nie zmienia "
            "języka interfejsu."
        ),
        "settings.messageTemplates.heading": "Własne teksty komunikatów",
        "settings.messageTemplates.heading.accessibleName": (
            "Sekcja własne teksty komunikatów"
        ),
        "settings.messageTemplates.explanation": (
            "Wybierz język i zdarzenie, a następnie zmień jego tekst. "
            "Pusty tekst wyłącza dany komunikat tylko w wybranym języku."
        ),
        "settings.messageTemplates.event.label": "Zdarzenie:",
        "settings.messageTemplates.event.accessibleName": "Zdarzenia komunikatów",
        "settings.messageTemplates.event.help": (
            "Strzałkami wybierz zdarzenie, a następnie naciśnij Tab, "
            "aby przejść do jego tekstu."
        ),
        "settings.messageTemplates.text.label": "Tekst wybranego komunikatu:",
        "settings.messageTemplates.text.accessibleName": (
            "Tekst szablonu wybranego komunikatu"
        ),
        "settings.messageTemplates.text.help": (
            "Zmień tekst komunikatu albo pozostaw pole puste, aby wyłączyć "
            "tylko wybrane zdarzenie w wybranym języku."
        ),
        "palette.count.none": "Brak pasujących poleceń",
        "palette.count.one": "1 polecenie",
        "palette.count.few": "{count} polecenia",
        "palette.count.many": "{count} poleceń",
        "keyboardHelp.noCommand": (
            "{shortcut}. Brak polecenia w sesji {session}"
        ),
        "keyboardHelp.unavailable": (
            "{shortcut}. {command}. Niedostępne w sesji {session}"
        ),
        "keyboardHelp.available": "{shortcut}. {command}. {session}",
        "shortcut.space": "Spacja",
        "shortcut.left": "strzałka w lewo",
        "shortcut.right": "strzałka w prawo",
        "shortcut.up": "strzałka w górę",
        "shortcut.down": "strzałka w dół",
    },
    ENGLISH: {
        "tidal.login.open": "Open browser with code",
        "tidal.login.hint": "The TIDAL catalogue connects separately. Now approve full playback with the same account. Open the browser with the code, or copy the address and code. You can return to AMC while waiting.",
        "tidal.login.pending": "Complete TIDAL player sign-in in your browser. Use the same button to open the page again.",
        "tidal.login.openFailed": "Could not open the browser. Copy the sign-in address and open it yourself.",
        "tidal.play.preparing": "This TIDAL track is being prepared",
        "presets.choice": "{slot}, {title}, Ctrl+Shift+{shortcut}",
        "presets.dialog.assignTitle": "Assign preset — {session}",
        "presets.dialog.cancel": "Cancel preset assignment",
        "presets.list.for": "Presets, {session}. Selected item: {title}",
        "presets.assign.slotsFor": "Preset slots for: {title}",
        "presets.assign.unsupported": "{title} cannot be saved as a preset. Select {types}.",
        "presets.assign.missingCatalog": "{title} lacks the TIDAL catalog details needed to save a preset",
        "presets.empty": "empty",
        "presets.key.minus": "minus",
        "presets.key.equal": "equals sign",
        "presets.assign.directOccupied": "Assign preset: {target}. Preset {slot} contains {old}. Press {key} twice, then Enter to replace it. Escape cancels.",
        "presets.assign.missing": "Select {types} in the list and try assigning the preset again",
        "presets.assign.same": "Preset {slot} already contains {target}",
        "presets.assign.types.tidal": "a TIDAL track, album, playlist, or artist",
        "presets.assign.types.spotify": "a Spotify track, album, playlist, or artist",
        "presets.assign.types.radio": "a radio station",
        "presets.assign.types.archive": "a station, Latest recordings, or one recording",
        "presets.assign.types.files": "a file, folder, or playlist",
        "presets.assign.types.podcasts": "a podcast, YouTube channel, playlist, or playable episode or video",
        "presets.activate.archiveMissing": "The recording in preset {slot} is no longer available in the archive",
        "presets.activate.archiveFailed": "Could not load the recording in preset {slot}",
        "presets.activate.archiveUnsupported": "Preset {slot} does not point to a Radio Archiwista item",
        "presets.activate.podcastMissing": "The episode or video in preset {slot} is no longer in the library",
        "presets.activate.podcastUnplayable": "The episode or video in preset {slot} has no playback address",
        "presets.activate.podcastReadFailed": "Could not read the episode or video in preset {slot}",
        "presets.assign.types.other": "an item that can be saved",
        "presets.activate.tidalMissing": "Preset {slot} lacks the TIDAL details needed to start it",
        "presets.activate.tidalEmpty": "This TIDAL album or playlist has no playable tracks",
        "tidal.playlists.openFailed": "Could not open the TIDAL playlist window. Try again.",
        "playlists.add.hint": "Add to {provider} playlists: {target}. Enter adds to the focused playlist. Space selects several playlists, then Enter confirms the selection. Type letters to find a name.",
        "playlists.add.navigation": "Arrows and letters choose a playlist. Enter adds to the focused playlist. Space selects several playlists.",
        "playlists.add.list": "{provider} playlists",
        "language.system": "Use system language",
        "mirror.title": "Additional audio outputs — {session}",
        "mirror.devices": "Additional AMC audio outputs",
        "mirror.off": "Turn off mirroring",
        "mirror.choose": "Apply",
        "mirror.hint": "Only AMC audio is mirrored. Two local outputs, Google Cast and AirPlay may play with different delays.",
        "mirror.loading": "Searching for audio mirroring receivers",
        "mirror.started": "Mirroring on: this computer and {name}. The devices may have different delays",
        "mirror.stopped": "Additional output off",
        "mirror.failed": "Audio mirroring was not changed: {error}",
        "mirror.unavailable": "An additional output requires an audio source in AMC: Files, Radio, Podcasts, Radio Archiwista or native TIDAL",
        "mirror.lost": "Audio mirroring was lost; local playback continues",
        "mirror.localUnavailable": "Local audio outputs could not be read.",
        "mirror.tidalCastUnavailable": "Cast is unavailable for the current TIDAL stream.",
        "mirror.airplayNotInstalled": "This AMC copy does not include AirPlay components.",
        "mirror.airplayNoEncoder": "AirPlay requires an available FFmpeg component.",
        "mirror.airplayNotFound": "No AirPlay receiver was found. Turn it on in the same network and refresh the list.",
        "mirror.airplayDiscoveryFailed": "AirPlay discovery failed. Check the network and refresh the list.",
        "mirror.airplayPlaybackFailed": "AirPlay could not start on {name}. Check the receiver and try again.",
        "airplay.primary.session": "This session does not support AirPlay",
        "airplay.primary.deviceMissing": "The selected AirPlay receiver is unavailable",
        "airplay.primary.inUse": "Another AMC session is already using this AirPlay receiver",
        "airplay.primary.tidalFirst": "Start a TIDAL track in AMC first",
        "airplay.primary.startFailed": "AirPlay could not start on {name}. The previous output was restored",
        "airplay.primary.lost": "The receiver was disconnected. This computer was restored as the output",
        "airplay.primary.lostMuted": "The receiver was disconnected. This computer remains muted",
        "airplay.primary.mirrored": "This AirPlay receiver is already a second AMC output",
        "airplay.primary.alreadyMain": "This AirPlay receiver is already AMC's main output",
        "networkOutput.invalid": "Invalid wireless output",
        "cast.title": "Wireless output — {session}",
        "cast.devices": "This computer, Google Cast, AirPlay and UPnP",
        "cast.local": "This computer",
        "cast.refresh": "Refresh devices",
        "cast.choose": "Select",
        "cast.loading": "Searching for wireless outputs",
        "cast.discoveryFailed": "Google Cast receiver discovery failed.",
        "cast.connecting": "Switching session output: {name}",
        "cast.error.source": 'This source cannot be sent directly to Google Cast',
        "cast.error.format": 'Google Cast cannot play this format directly. Select MP3, AAC, M4A, WAV, FLAC or Ogg',
        "cast.error.fileMissing": 'The media file was not found',
        "cast.error.session": 'This session does not support direct Google Cast playback',
        "cast.error.deviceMissing": 'The device is unavailable. Refresh the device list',
        "cast.error.inUse": 'Another AMC session is already using this device',
        "cast.error.reconnect": 'Select the Google Cast device again with Shift+C',
        "cast.error.lostControl": 'Google Cast control was lost. Select the device again or This computer with Shift+C',
        "cast.error.stopUnconfirmed": 'Stopping the receiver could not be confirmed. Check the speaker',
        "cast.error.history": 'Google Cast playback could not be saved to history',
        "cast.error.queue": 'Return to this computer with Shift+C to play the queue',
        "cast.error.noMaterial": 'First select a file, station or episode to play',
        "cast.error.live": 'Google Cast plays live radio without the AMC Time Shift buffer',
        "cast.error.rate": 'Direct Google Cast playback uses normal speed',
        "cast.error.lost": 'The connection to the Google Cast device was lost',
        "cast.error.timeout": 'The Google Cast device did not respond',
        "cast.error.transport": 'The receiver did not provide playback controls',
        "cast.error.unplayable": 'The device cannot play this media',
        "cast.error.notStarted": 'The device did not start playback',
        "cast.error.noPlayback": 'There is no playback on the Google Cast device',
        "cast.error.connect": 'Cannot connect to {name}',
        "cast.unavailableDevice": '{name}, unavailable',
        "cast.empty": "No available Google Cast or AirPlay receivers were found. Check devices on the same network and refresh the list.",
        "cast.hint": "This selects the current session's main output. AirPlay may have a delay. Use Shift+M for a second output.",
        "cast.selected": "Session output: {name}",
        "cast.selectedItem": "{name}, selected",
        "mirror.selectedItem": "{name}, selected",
        "cast.failed": "Wireless output was not changed: {error}",
        "cast.cycleFailed": "Could not switch the wireless output: {error}",
        "cast.cycleSelected": "Current session output: {name}",
        "cast.noOther": "No other wireless output is available",
        "networkOutput.busy": "An output switch is in progress",
        "cast.unsupported": "Return to this computer with Shift+C to use this feature",
        "cast.unavailable": "This session or current media does not support a wireless output",
        "language.polish": "Polish",
        "language.english": "English",
        "list.column.name": "Name",
        "list.column.kind": "Type",
        "list.column.details": "Details",
        "session.files": "Local files",
        "session.radio": "Radio",
        "radio.youtube.selectStation": "Select a YouTube radio station",
        "radio.youtube.connectAccount": "Connect your YouTube account in Podcasts and YouTube first",
        "radio.youtube.checking": "Checking the YouTube channel broadcasts",
        "radio.youtube.none": "The channel has no live or upcoming broadcasts",
        "radio.youtube.planSaveFailed": "The station was updated, but its recording schedules could not be saved",
        "radio.youtube.updatedLive": "Saved the live broadcast: {title}",
        "radio.youtube.updatedUpcoming": "Saved the next scheduled broadcast: {title}",
        "radio.youtube.failed": "Could not check YouTube broadcasts",
        "radio.stream.checking": "Checking for a new stream for {title}",
        "radio.stream.updated": "Updated the radio stream for {title}",
        "radio.stream.temporary": "Temporarily using a backup stream for {title}",
        "audio.output.restored": "Using the selected audio device again",
        "radio.stream.unavailable": "No new playable stream was found for {title}",
        "radio.stream.unchanged": "The stream for {title} was not changed",
        "session.podcasts": "Podcasts and YouTube",
        "session.tidal": "TIDAL",
        "session.spotify": "Spotify",
        "session.wiim": "WiiM",
        "session.sonos": "Sonos",
        "session.frontierSmart": "Frontier Smart",
        "session.radioarchiwista": "Radio Archiwista",
        # Radio Archiwista: sesja komunikatow (stabilne klucze).
        "rarch.session.unavailable":
            "The Radio Archiwista session is not available in this profile",
        "rarch.command.unavailable": "This command is not available in Radio Archiwista",
        "rarch.catalog.loading": "Loading Radio Archiwista stations",
        "rarch.catalog.refreshing": "Refreshing the Radio Archiwista catalog",
        "rarch.catalog.addressTitle": "Radio Archiwista catalog address",
        "rarch.catalog.addressPrompt": "Recording catalog address (HTTPS):",
        "rarch.catalog.addressSaved": "Radio Archiwista catalog address saved",
        "rarch.catalog.addressFailed": "Could not save catalog address: {error}",
        "rarch.latest.loading": "Loading the latest recordings",
        "rarch.latest.menu": "Latest recordings",
        "rarch.latest.announcement":
            "Latest recordings, {label}, {phrase}",
        "rarch.error": "Radio Archiwista: {error}",
        "rarch.selectForFavorite": "Select a station or recording to change favorites",
        "rarch.favorite.added": "Added to favorites: {title}",
        "rarch.favorite.removed": "Removed from favorites: {title}",
        "rarch.alias.select": "Select a station or recording to rename in AMC",
        "rarch.alias.saved": "Saved the name in AMC: {title}",
        "rarch.alias.restored": "Restored the catalog name",
        "rarch.alias.unchanged": "The name was not changed",
        "rarch.alias.failed": "Could not save the name: {error}",
        "rarch.selectForDownload": "Select a recording to download it",
        "rarch.download.busy": "A recording download is already in progress",
        "rarch.download.title": "Downloading Radio Archiwista recording",
        "rarch.download.progress": "Downloaded {percent} percent. Cancel to stop downloading.",
        "rarch.download.waiting": "Downloading recording. File size is not yet known.",
        "rarch.download.cancel.waiting": "Cancel download, file size unknown",
        "rarch.download.cancel.progress": "Cancel download, {percent} percent downloaded",
        "rarch.download.cancelling": "Cancelling download…",
        "rarch.download.cancelled": "Recording download cancelled",
        "rarch.download.started": (
            "Started downloading the recording in the background. "
            "You can continue using AMC"
        ),
        "rarch.fragment.startedBackground": (
            "Started downloading the Radio Archiwista fragment in the background. "
            "You can continue using AMC"
        ),
        "rarch.fragment.queued": "Added to the download queue: {name}. Position {position}",
        "rarch.fragment.queueFull": "The fragment download queue is full (50 items)",
        "rarch.download.done": "Recording downloaded to: {path}",
        "rarch.download.failed": "Could not download the recording: {error}",
        "rarch.recording.noAudio": "This recording has no audio file available",
        "rarch.open.failed": "Cannot open this Radio Archiwista item",
        "rarch.loadMore.unknown": "Unknown view for loading more",
        "rarch.loadMore.row": "Load more ({shown} of {total} shown)",
        "rarch.view.count": "{heading}, {phrase}",
        "rarch.view.empty": "{heading}, empty",
        "rarch.heading.stations": "Radio Archiwista, stations",
        "rarch.heading.years": "Years",
        "rarch.heading.months": "Months",
        "rarch.heading.days": "Days",
        "rarch.heading.hours": "Recordings",
        "rarch.heading.favorites": "Favorite recordings",
        "rarch.recordings.one": "{count} recording",
        "rarch.recordings.few": "{count} recordings",
        "rarch.recordings.many": "{count} recordings",
        "rarch.items.one": "{count} item",
        "rarch.items.few": "{count} items",
        "rarch.items.many": "{count} items",
        "rarch.detail.incomplete": "incomplete recording",
        "rarch.detail.status": "status: {status}",
        "rarch.detail.remaining": "{minutes} min remaining",
        "rarch.month.1": "January",
        "rarch.month.2": "February",
        "rarch.month.3": "March",
        "rarch.month.4": "April",
        "rarch.month.5": "May",
        "rarch.month.6": "June",
        "rarch.month.7": "July",
        "rarch.month.8": "August",
        "rarch.month.9": "September",
        "rarch.month.10": "October",
        "rarch.month.11": "November",
        "rarch.month.12": "December",
        "rarch.weekday.1": "Monday",
        "rarch.weekday.2": "Tuesday",
        "rarch.weekday.3": "Wednesday",
        "rarch.weekday.4": "Thursday",
        "rarch.weekday.5": "Friday",
        "rarch.weekday.6": "Saturday",
        "rarch.weekday.7": "Sunday",
        "view.allFiles": "All files",
        "view.favorites": "Favorites",
        "view.playlists": "Playlists",
        "view.playlist": "Playlist",
        "view.playbackHistory": "Playback history",
        "view.savedQueue": "Saved queue",
        "view.playbackQueue": "Playback queue",
        "view.bookmarks": "Bookmarks",
        "view.activeRecordings": "Active recordings",
        "view.recordingHistory": "Recording history",
        "view.recordingSchedules": "Recording schedules",
        "view.sonosLibrary": "Sonos library",
        "view.sonosFavorites": "Sonos favorites",
        "view.sonosPlaylists": "Sonos playlists",
        "view.sonosOwnStreams": "My Sonos stations",
        "view.spotifyLibrary": "Spotify library",
        "view.spotifyHistory": "Spotify — Playback history",
        "view.youtubeBroadcasts": "YouTube live and scheduled broadcasts",
        "view.youtubeAggregateBroadcasts": (
            "Broadcasts from selected YouTube channels"
        ),
        "settings.title": "Settings",
        "settings.categories.accessibleName": "Settings categories",
        "settings.interfaceLanguage.label": "Interface &language:",
        "settings.interfaceLanguage.accessibleName": "Interface language",
        "settings.interfaceLanguage.help": (
            "The language change is applied after you save the settings."
        ),
        "settings.tab.general": "General",
        "settings.tab.radio": "Radio and recording",
        "settings.tab.podcasts": "Podcasts and YouTube",
        "settings.tab.accessibility": "Accessibility and messages",
        "settings.tab.keyboard": "Keyboard",
        "settings.tab.updates": "Updates",
        "settings.tab.windows": "Windows integration",
        "settings.save.label": "&Save",
        "settings.save.accessibleName": "Save settings",
        "settings.cancel.label": "&Cancel",
        "settings.cancel.accessibleName": "Cancel settings",
        "settings.messageLanguage.label": "Custom message text &language:",
        "settings.messageLanguage.accessibleName": (
            "Custom message text language"
        ),
        "settings.messageLanguage.help": (
            "Each language has separate texts. This choice does not change "
            "the interface language."
        ),
        "settings.messageTemplates.heading": "Custom message texts",
        "settings.messageTemplates.heading.accessibleName": (
            "Custom message texts section"
        ),
        "settings.messageTemplates.explanation": (
            "Choose a language and an event, then edit its text. An empty "
            "text disables that message only in the selected language."
        ),
        "settings.messageTemplates.event.label": "&Event:",
        "settings.messageTemplates.event.accessibleName": "Message events",
        "settings.messageTemplates.event.help": (
            "Use the arrow keys to choose an event, then press Tab to move "
            "to its text."
        ),
        "settings.messageTemplates.text.label": "Selected message &text:",
        "settings.messageTemplates.text.accessibleName": (
            "Selected message template text"
        ),
        "settings.messageTemplates.text.help": (
            "Edit the message text or leave it empty to disable only the "
            "selected event in the selected language."
        ),
        "palette.count.none": "No matching commands",
        "palette.count.one": "1 command",
        "palette.count.few": "{count} commands",
        "palette.count.many": "{count} commands",
        "keyboardHelp.noCommand": (
            "{shortcut}. No command in the {session} session"
        ),
        "keyboardHelp.unavailable": (
            "{shortcut}. {command}. Unavailable in the {session} session"
        ),
        "keyboardHelp.available": "{shortcut}. {command}. {session}",
        "shortcut.space": "Space",
        "shortcut.left": "left arrow",
        "shortcut.right": "right arrow",
        "shortcut.up": "up arrow",
        "shortcut.down": "down arrow",
    },
}


_active_language = POLISH


def normalize_preference(value: object) -> str:
    """Return a supported persistent preference without accepting aliases."""

    if isinstance(value, str):
        normalized = value.strip().casefold()
        if normalized in LANGUAGE_PREFERENCES:
            return normalized
    return SYSTEM


def _windows_ui_locale() -> str | None:
    """wx.App may reset the C locale; the user's Windows UI language is stable."""
    if sys.platform != "win32":
        return None
    try:
        import ctypes

        kernel = ctypes.WinDLL("kernel32", use_last_error=True)
        kernel.GetUserDefaultUILanguage.argtypes = []
        kernel.GetUserDefaultUILanguage.restype = ctypes.c_ushort
        return locale.windows_locale.get(kernel.GetUserDefaultUILanguage())
    except (AttributeError, OSError):
        return None


def system_language(system_locale: str | None = None) -> str:
    """Map the Windows/user locale to a complete AMC language catalog."""

    raw = system_locale
    if raw is None:
        raw = _windows_ui_locale()
    if raw is None:
        try:
            raw = locale.getlocale()[0]
        except (ValueError, TypeError):
            raw = None
    normalized = re.sub(r"[^a-z]+", "_", str(raw or "").casefold()).strip("_")
    primary_language = normalized.partition("_")[0]
    # CPython on Polish Windows returns ``Polish_Poland`` rather than
    # ``pl_PL``.  Both forms describe the same user language and must resolve
    # to the same catalog.
    return POLISH if primary_language in {"pl", "polish"} else ENGLISH


def resolve_language(
    preference: object,
    *,
    system_locale: str | None = None,
) -> str:
    normalized = normalize_preference(preference)
    if normalized == SYSTEM:
        return system_language(system_locale)
    return normalized


def configure(preference: object, *, system_locale: str | None = None) -> str:
    """Select the process-wide UI catalog and return its concrete language."""

    global _active_language
    _active_language = resolve_language(preference, system_locale=system_locale)
    return _active_language


def active_language() -> str:
    return _active_language


def tr(key: str, **values: object) -> str:
    """Translate a stable key, never exposing the key as user-facing text."""

    text = _CATALOGS.get(_active_language, _CATALOGS[POLISH]).get(key)
    if text is None:
        text = _CATALOGS[POLISH].get(key)
    if text is None:
        raise KeyError(f"Unknown translation key: {key}")
    return text.format(**values) if values else text


def text_for(language: str, key: str, **values: object) -> str:
    concrete = language if language in SUPPORTED_LANGUAGES else POLISH
    text = _CATALOGS[concrete][key]
    return text.format(**values) if values else text


def plural_category(language: str, count: int) -> str:
    """Zwraca kategorię odmiany liczebnika: one, few albo many.

    Polski: 1 → one; końcówka 2-4 poza 12-14 → few; reszta → many.
    Angielski: 1 → one; reszta → many (kategoria few trafia do many).
    """

    if count == 1:
        return "one"
    if language != ENGLISH and count % 10 in (2, 3, 4) and count % 100 not in (12, 13, 14):
        return "few"
    return "many"


_BITRATE_UNIT = re.compile(r"(?<![\w.,])([0-9]{1,6})[ \u00a0]*(?:kb/s|kbps)\b")


def spoken_audio_units(text: str) -> str:
    """Expand integer bitrates at the screen-reader boundary."""
    def expand(match: re.Match) -> str:
        value = match.group(1)
        if active_language() == ENGLISH:
            unit = "kilobit" if int(value) == 1 else "kilobits"
            return f"{value} {unit} per second"
        forms = {"one": "kilobit", "few": "kilobity", "many": "kilobitów"}
        return f"{value} {forms[plural_category(POLISH, int(value))]} na sekundę"

    return _BITRATE_UNIT.sub(expand, text)


def plural_phrase(key_prefix: str, count: int) -> str:
    """tr() z kluczem odmienionym przez kategorię, np. rarch.recordings.many."""

    category = plural_category(active_language(), count)
    return tr(f"{key_prefix}.{category}", count=count)


def recordings_phrase(count: int) -> str:
    """„1 nagranie", „3 nagrania", „4916 nagrań" w języku interfejsu."""

    return plural_phrase("rarch.recordings", count)


def items_phrase(count: int) -> str:
    """„1 pozycja", „3 pozycje", „5 pozycji" w języku interfejsu."""

    return plural_phrase("rarch.items", count)


def month_name(month: int) -> str:
    """Nazwa miesiąca katalogu Radio Archiwista w języku interfejsu."""

    return tr(f"rarch.month.{max(1, min(12, month))}")


def weekday_name(weekday: int) -> str:
    """Nazwa dnia tygodnia ISO (1 = poniedziałek) w języku interfejsu."""

    return tr(f"rarch.weekday.{max(1, min(7, weekday))}")


def language_choices() -> tuple[tuple[str, str], ...]:
    return (
        (SYSTEM, tr("language.system")),
        (POLISH, tr("language.polish")),
        (ENGLISH, tr("language.english")),
    )


def concrete_language_choices() -> tuple[tuple[str, str], ...]:
    return (
        (POLISH, tr("language.polish")),
        (ENGLISH, tr("language.english")),
    )


def catalogs() -> Mapping[str, Mapping[str, str]]:
    """Read-only-by-convention view used by completeness tests and tooling."""

    return _CATALOGS


_CAMEL_BOUNDARY = re.compile(r"(?<=[a-z0-9])(?=[A-Z])")


_ACTION_NAME_OVERRIDES: dict[str, str] = {
    "appleMusic.library.toggle": "Add to or remove from Apple Music Library",
    "appleMusic.original.open": "Open track in the original Apple Music app",
    "appleMusic.web.play": "Play Apple Music track in AMC",
    "appleMusic.web.show": "Show Apple Music player window",
    "session.files": "Local files",
    "session.radio": "Radio",
    "session.podcasts": "Podcasts and YouTube",
    "session.tidal": "TIDAL",
    "session.wiim": "WiiM",
    "session.sonos": "Sonos",
    "session.spotify": "Spotify",
    "session.frontierSmart": "Frontier Smart",
    "session.radioarchiwista": "Radio Archiwista",
    "session.list": "Session manager",
    "transport.playPause": "Play or pause",
    "transport.toggleMute": "Mute or unmute",
    "transport.shuffle.toggle": "Toggle shuffle",
    "view.commandPalette": "Command palette",
    "view.closePreview": "Close preview",
    "keyboard.help": "Keyboard help",
    "help": "Help",
    "help.version": "About AMC",
    "help.checkApplicationUpdate": "Check for AMC updates",
    "help.updateMediaComponents": "Update FFmpeg and yt-dlp",
    "help.reportProblem": "Report a problem or suggestion",
    "settings.general": "Settings",
    "settings.toggleSeekMessages": "Automatic player messages",
    "files.openFile": "Open file",
    "files.openFolder": "Open folder",
    "files.openContainingFolder": "Open containing folder",
    "files.playVideo": "Play video",
    "files.playAudioOnly": "Play audio only",
    "podcasts.video.openBrowser": "Open in browser",
    "action.favorite.toggle": "Add to or remove from favorites",
    "podcasts.favorite.undo": "Undo podcast favorites change",
    "action.queue.add": "Add to or remove from queue",
    "action.queue.playNextToggle": "Add or remove from Play Next",
    "action.queue.playNextOnce": "Play next",
    "action.playlists.membership": "Change playlist membership",
    "radio.currentBroadcastInformation": "Current broadcast information",
    "radio.recognition.now": "Recognize the current track",
    "radio.recognition.history": "Recognized tracks",
    "radio.recording.activeView": "Active recordings",
    "radio.recording.completedView": "Recording history",
    "radio.recording.schedules": "Recording schedule",
    "podcasts.inbox": "New episodes and media",
    "podcasts.inbox.chooseSources": "Choose podcast inbox sources",
    "podcasts.downloads": "Downloaded episodes",
    "podcasts.description": "Podcast or episode description",
    "youtube.account.manage": "YouTube account, subscriptions, and playlists",
    "view.player": "Player view",
    "view.activePlayback": "Active playback",
    "view.list": "List view",
    "view.history": "Playback history",
    "view.queue": "Queue",
    "view.library": "Library",
    "library.allFiles": "All files",
    "library.favorites": "Favorites",
    "library.playlists": "Playlists",
    "library.folders": "Library folders",
    "list.filter": "Filter the list",
    "list.quickInformation": "Selected item quick information",
    "list.itemProperties": "Item properties and full information",
    "time.elapsed": "Elapsed time",
    "time.remaining": "Remaining time",
    "time.total": "Total time",
    "rate.up": "Increase playback speed",
    "rate.down": "Decrease playback speed",
    "rate.reset": "Normal playback speed",
    "radio.jumpLive": "Return to live broadcast",
    "library.folderSources.manage": "Manage Library folders",
    "library.folderSources.refresh": "Refresh all Library folders",
    "presets.view": "Show presets",
    "presets.assign": "Create or assign a preset",
    **{f"presets.assign.{slot}": f"Assign selected item to preset {slot}"
       for slot in range(1, 11)},
    "library.itemBookmarks": "Item bookmarks",
    "library.allBookmarks": "All bookmarks",
    "clipboard.copyName": "Copy name",
    "clipboard.copyAddress": "Copy address or path",
    "clipboard.cutFile": "Cut or mark for moving",
    "clipboard.pasteOrMove": "Paste or move here",
    "library.moveItemUp": "Move item up",
    "library.moveItemDown": "Move item down",
    "library.renameItem": "Rename item",
    "library.renameFile": "Rename file on disk",
    "library.removeSelected": "Remove from this view",
    "library.recycleSelected": "Move selected files to the Recycle Bin",
    "view.search.current": "Search the current service",
    "view.search.all": "Search all services",
    "radio.add": "Add station",
    "radio.edit": "Edit station",
    "radio.delete": "Delete station",
    "radio.import": "Import stations",
    "radio.exportFavorites": "Export favorite stations",
    "radio.recording.toggle": "Start or stop recording",
    "radio.recording.pause": "Pause or resume recording",
    "radio.recording.split": "Split the current recording",
    "radio.recording.stopAll": "Stop all recordings",
    "radio.recording.outputInformation": "Recording file information",
    "radio.recording.schedule.add": "Schedule a recording",
    "radio.recognition.monitor.toggle": "Toggle automatic track recognition",
    "radio.recognition.announcements.toggle": "Toggle recognized-track announcements",
    "radio.stations.refresh": "Refresh radio stations",
    "radio.library.toggle": "Add to or remove from the Radio Library",
    "radio.collection.sort.added": "Sort Radio by date added",
    "radio.collection.sort.alphabetical": "Sort Radio alphabetically",
    "radio.collection.sort.custom": "Use custom Radio order",
    "action.bookmark.add": "Add bookmark",
    "action.bookmark.addNamed": "Add named bookmark",
    "transport.bookmark.previous": "Previous bookmark",
    "transport.bookmark.next": "Next bookmark",
    "transport.bookmark.named.previous": "Previous named bookmark",
    "transport.bookmark.named.next": "Next named bookmark",
    "view.chapters": "Show chapters",
    "action.chapter.addNamed": "Add named chapter",
    "transport.chapter.previous": "Previous chapter",
    "transport.chapter.next": "Next chapter",
    "view.history.back": "Back in view history",
    "view.history.forward": "Forward in view history",
    "transport.history.older": "Older playback-history item",
    "transport.history.newer": "Newer playback-history item",
    "audio.clip.markStart": "Mark clip start",
    "audio.clip.markEnd": "Mark clip end",
    "audio.clip.jumpStart": "Jump to clip start",
    "audio.clip.jumpEnd": "Jump to clip end",
    "audio.clip.previousBoundary": "Previous clip boundary",
    "audio.clip.nextBoundary": "Next clip boundary",
    "audio.clip.export": "Export selected clip",
    "audio.clip.appendToFile": "Append selected clip to a file",
    "editing.clip.removeFromOriginal": "Remove selected clip without re-encoding…",
    "audio.clip.clear": "Clear clip selection",
    "seek.back10": "Seek back 10 seconds",
    "seek.forward10": "Seek forward 10 seconds",
    "seek.back30": "Seek back 30 seconds",
    "seek.forward30": "Seek forward 30 seconds",
    "seek.back60": "Seek back 60 seconds",
    "seek.forward60": "Seek forward 60 seconds",
    "seek.backCustom": "Seek back by the custom interval",
    "seek.forwardCustom": "Seek forward by the custom interval",
    "session.enable": "Enable a session",
    "session.disableCurrent": "Disable the current session",
    "session.configureCurrent": "Configure the current session",
    "session.previous": "Previous session",
    "session.next": "Next session",
    "audio.selectOutput": "Select audio output",
    "cast.session": "Wireless output for the current session",
    "cast.previousOutput": "Previous wireless output",
    "cast.nextOutput": "Next wireless output",
    "audio.mirrorSession": "Audio mirroring (Mirror)",
    "spotify.album.play": "Play the entire Spotify album",
    "audio.previousOutput": "Previous audio output",
    "audio.nextOutput": "Next audio output",
    "transport.trackStart": "Go to the start of the track",
    "transport.trackEnd": "Go to the end of the track",
    "session.options": "Session settings",
    "profile.backup.export": "Export AMC data",
    "profile.backup.import": "Import AMC data",
    "profile.commonData.refresh": "Refresh shared AMC data",
    "profile.commonData.status": "Shared AMC data status",
    "podcasts.source.add": "Add a podcast, channel, Facebook Page, or online source",
    "podcasts.opml.import": "Import podcasts and YouTube channels from OPML, Google Takeout, NewPipe or FreeTube; select sources before adding",
    "podcasts.opml.export": "Export podcasts to OPML",
    "podcasts.youtube.export": "Export YouTube channels and playlists",
    "podcasts.refresh.current": "Refresh the selected podcast, channel, or Facebook Page",
    "podcasts.refresh.all": "Refresh all podcast and Facebook sources",
    "podcasts.download.selected": "Download selected episodes or video audio as MP3",
    "podcasts.download.saveAs": "Save the episode as a file",
    "podcasts.youtube.video.download": "Download selected YouTube, Facebook or Instagram videos",
    "podcasts.youtube.video.saveAs": "Save one internet video as a file",
    "podcasts.youtube.video.selectVariant": "Choose download variant…",
    "files.playVideo": "Play the selected local or online YouTube video with picture in the current AMC player",
    "files.playAudioOnly": "Play the selected local video as audio only",
    "podcasts.video.openBrowser": "Open the selected video's page in the default browser",
    "podcasts.goToRelated": "Go to the related podcast",
    "podcasts.library.toggle": "Add to or remove from the Podcast Library",
    "podcasts.playbackOptions": "Podcast playback options",
    "podcasts.library.sort.added": "Sort the Podcast Library by date added",
    "podcasts.library.sort.alphabetical": "Sort the Podcast Library alphabetically",
    "podcasts.library.sort.custom": "Use custom Podcast Library order",
    "podcasts.inbox.sort.added": "Sort new episodes by date added",
    "podcasts.inbox.sort.alphabetical": "Sort new episodes alphabetically",
    "podcasts.inbox.sort.byPodcast": "Sort new episodes by podcast",
    "youtube.broadcasts.open": "Show channel broadcasts",
    "youtube.broadcasts.refresh": "Refresh channel broadcasts",
    "youtube.broadcasts.aggregate.open": "Show broadcasts from selected channels",
    "youtube.broadcasts.aggregate.configure": "Choose channels to check for live broadcasts",
    "youtube.broadcasts.aggregate.channel.toggle": "Include the channel in the combined broadcast list",
    "youtube.broadcasts.aggregate.refresh": "Refresh broadcasts from selected channels",
    "youtube.broadcasts.aggregate.recordNow": "Start or stop recording the YouTube broadcast",
    "youtube.broadcasts.aggregate.schedule": "Schedule a YouTube broadcast recording",
    "youtube.liveStation.add": "Add a dynamic YouTube live station",
    "radio.refreshYouTubeBroadcast": "Update the station to the current or next YouTube broadcast",
    "radio.refreshStream": "Update radio station stream",
    "tidal.library.toggle": "Add to or remove from the TIDAL Library",
    "tidal.favorite.toggle": "Add to or remove from TIDAL favorites",
    "tidal.collection.sort.added": "Sort the TIDAL collection by date added",
    "tidal.collection.sort.alphabetical": "Sort the TIDAL collection alphabetically",
    "tidal.collection.sort.custom": "Use custom TIDAL collection order",
    "spotify.library.toggle": "Add to or remove from the Spotify Library",
    "spotify.favorite.toggle": "Add to or remove from Spotify favorites",
    "spotify.collection.sort.added": "Sort Spotify by date added",
    "spotify.collection.sort.alphabetical": "Sort Spotify alphabetically",
    "spotify.collection.sort.catalog": "Use Spotify catalog order",
    "spotify.view.liked": "Show liked Spotify tracks",
    "spotify.view.albums": "Show Spotify albums",
    "spotify.view.artists": "Show Spotify artists",
    "spotify.view.playlists": "Show Spotify playlists",
    "spotify.view.podcasts": "Show Spotify podcasts",
    "spotify.view.episodes": "Show Spotify episodes",
    "podcasts.favorite.toggle": "Add to or remove from Podcast favorites",
    "wiim.networkStreams.view": "Show WiiM network streams",
    "wiim.input.select": "Select a WiiM input",
    "wiim.output.select": "Select a WiiM output",
    "wiim.equalizer.select": "Select a WiiM equalizer preset",
    "wiim.repeat.select": "Select the WiiM repeat mode",
    "wiim.shuffle.toggle": "Toggle WiiM shuffle",
    "wiim.sleepTimer.set": "Set the WiiM sleep timer",
    "wiim.source.previous": "Previous WiiM source",
    "wiim.source.next": "Next WiiM source",
    "wiim.networkStreams.add": "Add a WiiM network stream",
    "wiim.networkStreams.edit": "Edit a WiiM network stream",
    "wiim.networkStreams.remove": "Remove a WiiM network stream",
    "wiim.networkStreams.import": "Import WiiM network streams",
    "wiim.networkStreams.export": "Export WiiM network streams",
    "wiim.networkStreams.sort.added": "Sort WiiM network streams by date added",
    "wiim.networkStreams.sort.alphabetical": "Sort WiiM network streams alphabetically",
    "wiim.networkStreams.sort.custom": "Use custom WiiM network stream order",
    "wiim.networkStreams.moveUp": "Move the WiiM network stream up",
    "wiim.networkStreams.moveDown": "Move the WiiM network stream down",
    "wiim.networkStreams.cut": "Cut the WiiM network stream",
    "wiim.networkStreams.paste": "Paste the WiiM network stream",
    "sonos.ownStreams.add": "Add a Sonos stream",
    "sonos.ownStreams.edit": "Edit a Sonos stream",
    "sonos.ownStreams.remove": "Remove a Sonos stream",
    "sonos.ownStreams.import": "Import Sonos streams",
    "sonos.ownStreams.export": "Export Sonos streams",
    "sonos.ownStreams.sort.added": "Sort Sonos streams by date added",
    "sonos.ownStreams.sort.alphabetical": "Sort Sonos streams alphabetically",
    "sonos.ownStreams.sort.custom": "Use custom Sonos stream order",
    "sonos.ownStreams.moveUp": "Move the Sonos stream up",
    "sonos.ownStreams.moveDown": "Move the Sonos stream down",
    "sonos.ownStreams.cut": "Cut the Sonos stream",
    "sonos.ownStreams.paste": "Paste the Sonos stream",
    "sonos.target.select": "Select a Sonos group",
    "frontierSmart.mode.select": "Select Frontier Smart mode",
    "radioarchiwista.favorite.toggle": "Toggle favorite station or recording",
    "radioarchiwista.alias.rename": "Rename station or recording in AMC",
    "radioarchiwista.download.selected": "Download the selected recording",
    "radioarchiwista.catalog.refresh": "Refresh the Radio Archiwista catalog",
}


# Static labels and accessibility text which do not have a command/event ID.
# Commands and messages deliberately use their stronger stable models above.
_UI_TEXT_EN: dict[str, str] = {
    "&Widok harmonogramów:": "Schedule &view:",
    "Widok harmonogramów": "Schedule view",
    "Według terminu": "By date",
    "Według stacji": "By station",
    "Wyłączone": "Disabled",
    "Archiwalne": "Archived",
    "Widok Według terminu": "View by date",
    "Widok Według stacji": "View by station",
    "Widok Wyłączone": "View disabled schedules",
    "Widok Archiwalne": "View archived schedules",
    "przełącza widok na Według terminu": "switches to the date view",
    "przełącza widok na Według stacji": "switches to the station view",
    "przełącza widok na Wyłączone": "shows disabled schedules",
    "przełącza widok na Archiwalne": "shows archived schedules",
    "Poprzedni plan tej stacji": "Previous schedule for this station",
    "Następny plan tej stacji": "Next schedule for this station",
    "wybiera wcześniejszy widoczny plan tej stacji": "selects the previous visible schedule for this station",
    "wybiera następny widoczny plan tej stacji": "selects the next visible schedule for this station",
    "Brak poprzedniego planu tej stacji w tym widoku": "No previous schedule for this station in this view",
    "Brak następnego planu tej stacji w tym widoku": "No next schedule for this station in this view",
    "Brak planów w tym widoku": "No schedules in this view",
    "Termin minął": "Scheduled time has passed",
    "Termin minął. Powiel plan, aby ustawić nowy termin":
        "The scheduled time has passed. Duplicate the schedule to choose a new time.",
    "{plan} oznacza nazwę planu. {stacja}, {data} i {czas} wstawiają stację i termin. Szablon można wpisać samodzielnie.":
        "{plan} inserts the schedule name. {stacja}, {data} and {czas} insert the station and scheduled time. You can edit the template.",
    "Aktywne odtwarzanie": "Active playback",
    "Odtwarzane i wstrzymane materiały": "Playing and paused items",
    "Enter otwiera odtwarzacz. Spacja pauzuje lub wznawia wybraną pozycję. Escape wraca bez zmiany sesji.":
        "Enter opens the player. Space pauses or resumes the selected item. Escape returns without changing the session.",
    "&Otwórz odtwarzacz": "&Open player",
    "&Wróć": "&Back",
    "Stan polecenia": "Command status",
    "Sprawdzam aktywne odtwarzanie": "Checking active playback",
    "Trwa sprawdzanie odtwarzania": "Playback check is already running",
    "Wysyłam polecenie odtwarzania": "Sending playback command",
    "Nie znaleziono aktywnego ani wstrzymanego odtwarzania":
        "No playing or paused items were found",
    "Nie udało się sprawdzić odtwarzania": "Could not check playback",
    "Nie udało się sprawdzić": "Could not check",
    "pauza": "paused",
    "odtwarzanie": "playing",
    "stan w aplikacji zewnętrznej": "state in external application",
    "Odtwarzany materiał": "Playing media",
    "Odtwarzacz filmu YouTube": "YouTube video player",
    "Odtwarzacz YouTube gotowy": "YouTube player ready",
    "Film YouTube nie pozwala na odtwarzanie w AMC": "This YouTube video cannot play in AMC",
    "Nie można połączyć się z odtwarzaczem YouTube": "Cannot connect to the YouTube player",
    "Nie można uruchomić odtwarzacza YouTube": "Cannot start the YouTube player",
    "Nie można zatrzymać poprzedniego odtwarzania": "Cannot stop the previous playback",
    "Wróć na listę i użyj polecenia Otwórz w przeglądarce":
        "Return to the list and use Open in browser",
    "YouTube: pauza": "YouTube: paused",
    "YouTube: wznowiono": "YouTube: resumed",
    "Otwórz odtwarzacz filmu, aby wznowić YouTube":
        "Open the video player to resume YouTube",
    "To polecenie nie jest dostępne podczas oglądania YouTube online":
        "This command is unavailable while watching YouTube online",
    "Obraz odtwarzanego wideo": "Playing video picture",
    "Wybierz film internetowy z poprawnym adresem": "Select an online video with a valid address",
    "Nie udało się otworzyć filmu w przeglądarce": "Could not open the video in your browser",
    "Wybierz dostępny lokalny plik wideo": "Select an available local video file",
    "Odtwarzanie tylko dźwięku": "Playing audio only",
    "Nie można wyświetlić obrazu tego pliku. Dźwięk pozostaje w AMC":
        "Cannot display this file's picture. Audio continues in AMC",
    "Wyświetlanie wideo": "Displaying video",
    "Zmień nazwę stacji lub nagrania w AMC": "Rename station or recording in AMC",
    "&Nowa nazwa w AMC:": "&New name in AMC:",
    "Nowa nazwa w AMC": "New name in AMC",
    "Nazwa zmienia się tylko w AMC. Wyczyść pole, aby przywrócić nazwę z katalogu.":
        "The name changes only in AMC. Clear the field to restore the catalog name.",
    "&Otwórz element lub pokaż sposób otwarcia utworu": "&Open item or explain how to open track",
    "Otwórz kategorię, album lub playlistę Apple Music; na utworze pokaż sposób otwarcia w oryginalnej aplikacji": "Open an Apple Music category, album or playlist; on a track, explain how to open it in the original app",
    "Otwórz utwór w oryginalnym Apple &Music": "Open track in the original Apple &Music app",
    "Otwórz utwór w oryginalnym Apple Music": "Open track in the original Apple Music app",
    "Wstrzymaj lub wznów bieżący utwór w oryginalnym Apple Music": "Pause or resume the current track in the original Apple Music app",
    "Przejdź do następnego utworu w oryginalnym Apple Music": "Skip to the next track in the original Apple Music app",
    "Przejdź do poprzedniego utworu w oryginalnym Apple Music": "Skip to the previous track in the original Apple Music app",
    "Ten utwór można otworzyć w oryginalnym Apple Music z menu kontekstowego": "You can open this track in the original Apple Music app from the context menu",
    "Odtwarzanie w AMC jest niedostępne. Otwórz utwór w oryginalnym Apple Music z menu kontekstowego": "Playback in AMC is unavailable. Open the track in the original Apple Music app from the context menu",
    "Nie można otworzyć tego utworu w oryginalnym Apple Music": "This track cannot be opened in the original Apple Music app",
    "Nie mogę sterować Apple Music": "Cannot control Apple Music",
    "Otworzono utwór w oryginalnym Apple Music. Sprawdź odtwarzanie w aplikacji Apple Music.": "Opened the track in the original Apple Music app. Check playback in the Apple Music app.",
    "Wybierz utwór Apple Music": "Select an Apple Music track",
    "Nie można odtworzyć tego elementu Apple Music": "This Apple Music item cannot be played",
    "Lista Apple Music jest pusta": "The Apple Music list is empty",
    "Nie można otworzyć tego wykonawcy Apple Music": "Cannot open this Apple Music artist",
    "Nie można otworzyć tej części wykonawcy Apple Music": "Cannot open this Apple Music artist section",
    "Nie udało się odczytać powiązań utworu Apple Music": "Could not load Apple Music song relationships",
    "Nie udało się odczytać tej listy wykonawcy": "Could not load this artist list",
    "Nie udało się ustalić powiązań tego wykonawcy Apple Music": "Could not resolve this Apple Music artist",
    "Ten element nie ma dostępnych powiązań Apple Music": "This item has no available Apple Music relationships",
    "Ten element nie ma powiązań Apple Music": "This item has no Apple Music relationships",
    "Ten utwór nie ma dostępnego albumu ani wykonawcy": "This song has no available album or artist",
    "Ten utwór nie ma powiązań w katalogu Apple Music": "This song has no Apple Music catalog relationships",
    "Ten wynik nie ma powiązań Apple Music": "This result has no Apple Music relationships",
    "Wczytywanie powiązań Apple Music": "Loading Apple Music relationships",
    "Wybierz utwór, album, playlistę lub wykonawcę Apple Music": "Select an Apple Music song, album, playlist or artist",
    "Wynik Apple Music jest nieaktualny": "This Apple Music result is out of date",
    "Dolby Atmos": "Dolby Atmos",
    "bezstratny wysokiej rozdzielczości": "high-resolution lossless",
    "dźwięk przestrzenny": "spatial audio",
    "Otwórz kategorię, wykonawcę, album lub playlistę Apple Music; na utworze pokaż sposób otwarcia w oryginalnej aplikacji": "Open an Apple Music category, artist, album or playlist; on a song, explain how to open it in the original app",
    "Szukaj w Bibliotece i katalogu Apple Music": "Search Apple Music Library and catalog",
    "Zmiana Biblioteki Apple Music już trwa": "An Apple Music Library change is already in progress",
    "Wybierz jeden utwór albo album Apple Music": "Select one Apple Music song or album",
    "Tego elementu nie można zmienić w Bibliotece Apple Music": "This item cannot be changed in Apple Music Library",
    "Usuwanie z Biblioteki Apple Music jest dostępne na liście Utwory albo Albumy": "Removal from Apple Music Library is available in the Songs or Albums list",
    "Dodano utwór do Biblioteki Apple Music": "Added the song to Apple Music Library",
    "Dodano album do Biblioteki Apple Music": "Added the album to Apple Music Library",
    "Usunięto utwór z Biblioteki Apple Music": "Removed the song from Apple Music Library",
    "Usunięto album z Biblioteki Apple Music": "Removed the album from Apple Music Library",
    "Nie udało się zmienić Biblioteki Apple Music.": "Could not change Apple Music Library.",
    "Nie udało się odświeżyć listy.": "The list could not be refreshed.",
    "Warianty pobrania": "Download variants",
    "Wybierz wariant pobrania": "Choose a download variant",
    "Strzałki wybierają wariant. Enter przechodzi do zapisu, Escape anuluje.": "Use arrow keys to choose a variant. Enter continues to Save As; Escape cancels.",
    "Zapisz wybrany wariant…": "Save selected variant…",
    "Anuluj wybór wariantu": "Cancel variant selection",
    "Zapisz wariant jako": "Save variant as",
    "Wszystkie pliki (*.*)": "All files (*.*)",
    "Pobieranie dostępnych wariantów": "Loading available variants",
    "Nie ma dostępnych wariantów. Spróbować ponownie?": "No variants are available. Try again?",
    "Brak wariantów pobrania": "No download variants",
    "Nie udało się pobrać listy wariantów": "Could not load download variants",
    "Pobieranie wybranego wariantu": "Downloading selected variant",
    "Nie udało się zapisać wariantu": "Could not save the variant",
    "Wybór wariantu jest dostępny dla jednego filmu YouTube": "Variant selection is available for one YouTube video",
    "Wybór wariantu jest dostępny w sesji Podcasty i YouTube": "Variant selection is available in Podcasts and YouTube",
    "Silnik nie działa, nie mogę pobrać listy wariantów": "The media host is unavailable; variants cannot be loaded",

    "Ta stacja nie ma adresu YouTube.": "This station does not have a YouTube address.",
    "Sprawdź składnik yt-dlp w menu Pomoc.": "Check the yt-dlp component in the Help menu.",
    "Nie udało się ustalić kanału YouTube tej stacji.": "Could not identify this station's YouTube channel.",
    "Nie udało się znaleźć transmisji kanału YouTube.": "Could not find the YouTube channel broadcasts.",
    "Tytuł odtwarzanego utworu w tytule okna:": "Playing title in the window title:",
    "Położenie tytułu odtwarzanego utworu w tytule okna": "Position of the playing title in the window title",
    "Zmienia odczyt NVDA+T. NVDA+End nadal czyta szczegóły odtwarzania.": "Changes what NVDA+T reads. NVDA+End still reads playback details.",
    "Anulowanie pobierania fragmentu": "Cancelling excerpt download",
    "Anuluj pobieranie fragmentu": "Cancel excerpt download",
    "Anuluj pobieranie fragmentu, rozmiar pliku nieznany": "Cancel excerpt download, file size unknown",
    "Pobieranie nagrania źródłowego, rozmiar pliku nieznany": "Downloading source recording, file size unknown",
    "Rozpoznane utwory. Enter otwiera utwór, Ctrl+Enter album w usłudze domyślnej, prawa strzałka pokazuje działania, lewa podaje krótką informację. Ctrl+C kopiuje opis, Ctrl+Shift+C dokładne łącze. Alt+strzałka w górę lub w dół zmienia kolejność, Delete usuwa. Tab przechodzi do filtra stacji.": "Recognized tracks. Enter opens the track, Ctrl+Enter opens the album in the default service, Right Arrow shows actions, Left Arrow gives brief information. Ctrl+C copies the description, Ctrl+Shift+C copies the exact link. Alt+Up or Down changes order, Delete removes. Tab moves to the station filter.",
    "Rozpoznane utwory. Enter wyszukuje utwór, Ctrl+Enter album na stronie usługi domyślnej, prawa strzałka pokazuje działania, lewa podaje krótką informację. Ctrl+C kopiuje opis, Ctrl+Shift+C łącze wyszukiwania. Alt+strzałka w górę lub w dół zmienia kolejność, Delete usuwa. Tab przechodzi do filtra stacji.": "Recognized tracks. Enter searches for the track, Ctrl+Enter opens the album on the default service website, Right Arrow shows actions, Left Arrow gives brief information. Ctrl+C copies the description, Ctrl+Shift+C copies the search link. Alt+Up or Down changes order, Delete removes. Tab moves to the station filter.",
    "&Wyświetlaj po uruchomieniu:": "Show at &startup:",
    # Radio Archiwista: komunikaty sesji ida przez stabilne klucze rarch.*
    # w _CATALOGS (odmiana liczebnikow), nie przez statyczne literaly.
    "Wyświetlaj po uruchomieniu": "Show at startup",
    "Ostatnia używana sesja": "Last used session",
    "Menedżer sesji": "Session manager",
    "&Wstrzymuj odtwarzanie po wyjściu z odtwarzacza": "&Pause playback after leaving the player",
    "Wstrzymuj odtwarzanie po wyjściu z odtwarzacza": "Pause playback after leaving the player",
    "Po wyjściu ustaw &fokus na aktualnie odtwarzanym elemencie": "After leaving, &focus the currently playing item",
    "Po wyjściu ustaw fokus na aktualnie odtwarzanym elemencie": "After leaving, focus the currently playing item",
    "Domyślnie po uruchomieniu presetu &otwieraj odtwarzacz": "By default, &open the player after starting a preset",
    "Domyślnie po uruchomieniu presetu otwieraj odtwarzacz": "By default, open the player after starting a preset",
    "Domyślnie pozostawaj na li&ście po uruchomieniu materiału Enterem": "By default, stay on the li&st after starting an item with Enter",
    "Domyślnie pozostawaj na liście po uruchomieniu materiału Enterem": "By default, stay on the list after starting an item with Enter",
    "Po odłączeniu wybranego urządzenia przejdź na domyślne, ale &wstrzymaj dźwięk": "Use the default device after disconnection, but &pause audio",
    "Po odłączeniu wybranego urządzenia przejdź na domyślne, ale wstrzymaj dźwięk": "Use the default device after disconnection, but pause audio",
    "Zachowuj &kopie po edycji": "Keep &backups after editing",
    "Zachowuj kopie po edycji": "Keep backups after editing",
    "Wspólne podglądy &nagrywania i nowych odcinków we wszystkich sesjach": "Show &recording and new-episode previews in every session",
    "Wspólne podglądy nagrywania i nowych odcinków we wszystkich sesjach": "Show recording and new-episode previews in every session",
    "Wspólne podglądy &nowych odcinków i transmisji we wszystkich sesjach": "Show &new-episode and live-stream previews in every session",
    "Wspólne podglądy nowych odcinków i transmisji we wszystkich sesjach": "Show new-episode and live-stream previews in every session",
    "Brak dodatkowych informacji o nagraniu": "No additional recording information",
    "Wybierz nagranie do kolejki": "Select a recording for the queue",
    "Nie zapisano części wpisów w historii pobierania": "Some download-history entries could not be saved",
    "Nie można wczytać pobranych plików": "Downloaded files could not be loaded",
    "&Historia pobrań": "&Download history",
    "Pobrane pliki": "Downloaded files",
    "Brak pobranego pliku": "No downloaded file",
    "Nie można odczytać zapisanej historii pobierania": "Saved download history could not be read",
    "Nie można odczytać pobranych odcinków": "Downloaded episodes could not be read",
    "Pamiętaj pozycję odtwarzania lokalnych &plików": "Remember local &file playback positions",
    "Pamiętaj pozycję odtwarzania lokalnych plików": "Remember local file playback positions",
    "Włączaniem i kolejnością sesji zarządza Menedżer sesji pod Ctrl+Shift+S.": "Use Ctrl+Shift+S to manage enabled sessions and their order.",
    "Włączaniem i kolejnością sesji zarządza Menedżer sesji pod Control Shift S": "Use Control Shift S to manage enabled sessions and their order",
    "Dłuższy przeskok pod Ctrl+Alt+strzałką w &lewo i w prawo:": "Long seek with Ctrl+Alt+&Left or Right:",
    "Długość przeskoku pod Ctrl+Alt+strzałką w lewo i w prawo": "Ctrl+Alt+Left or Right seek length",
    "Przetwarzanie dźwięku": "Audio processing",
    "&Normalizuj odczuwaną głośność utworów": "&Normalize perceived track loudness",
    "Normalizuj odczuwaną głośność utworów": "Normalize perceived track loudness",
    "&Łagodnie przechodź między utworami": "Use &smooth transitions between tracks",
    "Łagodnie przechodź między utworami": "Use smooth transitions between tracks",
    "Dodatkowa &cisza po naturalnym końcu utworu:": "Additional &silence after a track ends naturally:",
    "Dodatkowa cisza po naturalnym końcu utworu": "Additional silence after a track ends naturally",
    "Sposób przeliczania zmienionego &tempa:": "Changed playback &tempo method:",
    "Sposób przeliczania zmienionego tempa": "Changed playback tempo method",
    "Zapisywanie nagrań": "Saving recordings",
    "Sekcja zapisywanie nagrań radia": "Radio recording storage section",
    "&Położenie nagrań Radia:": "Radio recording &location:",
    "Położenie nagrań Radia": "Radio recording location",
    "Osobny folder nagrywania Radia": "Separate Radio recording folder",
    "Ten sam folder co pobieranie Podcastów": "Same folder as Podcast downloads",
    "Twórz osobny folder dla &każdej stacji radiowej": "Create a separate folder for each &radio station",
    "Twórz osobny folder dla każdej stacji radiowej": "Create a separate folder for each radio station",
    "Twórz osobny folder dla &każdego podcastu lub kanału": "Create a separate folder for each &podcast or channel",
    "Twórz osobny folder dla każdego podcastu lub kanału": "Create a separate folder for each podcast or channel",
    "Osobny &folder nagrywania radia:": "Separate Radio recording &folder:",
    "Domyślny folder nagrywania radia": "Default Radio recording folder",
    "&Wybierz…": "&Choose…",
    "Wybierz domyślny folder nagrywania radia": "Choose the default Radio recording folder",
    "Użyj folderu &domyślnego AMC": "Use the AMC &default folder",
    "Użyj domyślnego folderu nagrywania AMC": "Use the default AMC recording folder",
    "&Format pliku:": "File &format:",
    "Format nagrania radia": "Radio recording format",
    "&Bitrate nagrania MP3 lub AAC:": "MP3 or AAC recording &bitrate:",
    "Bitrate nagrania MP3 lub AAC": "MP3 or AAC recording bitrate",
    "Transmisja i rozpoznawanie utworów": "Broadcast and track recognition",
    "Sekcja transmisja i rozpoznawanie utworów": "Broadcast and track recognition section",
    "&Długość bufora transmisji:": "Broadcast buffer &length:",
    "Długość bufora transmisji": "Broadcast buffer length",
    "Folder bufora Time Shift:": "Time Shift buffer folder:",
    "Folder bufora Time Shift": "Time Shift buffer folder",
    "&Wybierz folder…": "&Choose folder…",
    "Wybierz folder bufora Time Shift": "Choose Time Shift buffer folder",
    "Użyj folderu tymczasowego &Windows": "Use &Windows temporary folder",
    "Użyj folderu tymczasowego Windows dla bufora Time Shift": "Use Windows temporary folder for Time Shift buffer",
    "&Obserwuj i automatycznie rozpoznawaj utwory": "&Monitor and automatically recognize tracks",
    "Obserwuj i automatycznie rozpoznawaj utwory": "Monitor and automatically recognize tracks",
    "&Zakres automatycznego rozpoznawania:": "Automatic recognition &scope:",
    "Zakres automatycznego rozpoznawania utworów": "Automatic track recognition scope",
    "Domyślna &usługa rozpoznanych utworów:": "Default recognized-track &service:",
    "Domyślna usługa dla rozpoznanych utworów": "Default service for recognized tracks",
    "Harmonogram nagrywania": "Recording schedule",
    "Sekcja harmonogram nagrywania radia": "Radio recording schedule section",
    "W nowym harmonogramie podpowiadaj &folder stacji, gdy stacja go ma": "Suggest the station &folder in a new schedule when available",
    "W nowym harmonogramie podpowiadaj folder stacji, gdy stacja go ma": "Suggest the station folder in a new schedule when available",
    "Domyślnie &wybudzaj komputer przed zaplanowanym nagraniem": "&Wake the computer before a scheduled recording by default",
    "Domyślnie wybudzaj komputer przed zaplanowanym nagraniem": "Wake the computer before a scheduled recording by default",
    "Zapisywanie pobranych materiałów": "Saving downloaded media",
    "Sekcja zapisywanie pobranych podcastów i materiałów YouTube": "Podcast and YouTube download storage section",
    "Domyślny &folder zapisu podcastów i dźwięku YouTube:": "Default folder for podcasts and YouTube &audio:",
    "Domyślny folder zapisu pobranych podcastów i dźwięku YouTube": "Default folder for downloaded podcasts and YouTube audio",
    "Wybierz domyślny folder zapisu podcastów i dźwięku YouTube": "Choose the default folder for podcasts and YouTube audio",
    "Użyj domyślnego folderu zapisu podcastów i dźwięku YouTube w AMC": "Use the default AMC folder for podcasts and YouTube audio",
    "Format pobieranego &wideo internetowego:": "Downloaded internet video &format:",
    "Format pobieranego wideo internetowego": "Downloaded internet video format",
    "Automatyczne odświeżanie": "Automatic refresh",
    "Sekcja automatyczne odświeżanie podcastów i kanałów YouTube": "Podcast and YouTube automatic refresh section",
    "Wybierz źródła skrzynki podcastów": "Choose podcast inbox sources",
    "Wybierz kanały do sprawdzania transmisji na żywo": "Choose channels to check for live broadcasts",
    "Informacja": "Information",
    "Dalsze informacje": "More information",
    "Odczyt listy: strzałki góra i dół": "List reading: Up and Down arrows",
    "Odczyt listy: strzałka w lewo": "List reading: Left arrow",
    "Strzałki góra i dół": "Up and Down arrows",
    "Strzałka w lewo": "Left arrow",
    "Rodzaj pozycji": "Item type",
    "Wykonawca": "Artist",
    "Długość": "Duration",
    "Inne szczegóły dostępne na liście": "Other details shown in the list",
    "Stan odtwarzania i nagrywania": "Playback and recording status",
    "Bitrate": "Bitrate",
    "Rozmiar pliku": "File size",
    "Format i kodek": "Format and codec",
    "Częstotliwość próbkowania": "Sample rate",
    "Kraj": "Country",
    "Język": "Language",
    "Informacja o pliku w chmurze": "Cloud file information",
    "Inne szczegóły, na przykład folder": "Other details, such as folder",
    "Spacja wybiera pole. Alt+strzałka w górę lub w dół zmienia kolejność": "Space selects a field. Alt+Up or Alt+Down changes its order",
    "Zaznacz pole i użyj Alt+strzałka w górę lub Alt+strzałka w dół, aby zmienić kolejność odczytu.": "Select a field and press Alt+Up or Alt+Down to change its reading order.",
    "Informacja o źródłach skrzynki podcastów": "Podcast inbox source information",
    "Filtruj źródła skrzynki podcastów": "Filter podcast inbox sources",
    "Źródła skrzynki podcastów": "Podcast inbox sources",
    "podcast": "podcast",
    "kanał YouTube": "YouTube channel",
    "playlista YouTube": "YouTube playlist",
    "podcast SoundCloud": "SoundCloud podcast",
    "strona Facebooka": "Facebook Page",
    "Liczba źródeł skrzynki podcastów": "Podcast inbox source count",
    "Zaznacz &widoczne": "Check &visible sources",
    "Zaznacz widoczne źródła skrzynki": "Check visible podcast inbox sources",
    "Odznacz w&idoczne": "Uncheck v&isible sources",
    "Odznacz widoczne źródła skrzynki": "Uncheck visible podcast inbox sources",
    "Zapisz źródła skrzynki podcastów": "Save podcast inbox sources",
    "Anuluj wybór źródeł skrzynki podcastów": "Cancel podcast inbox source selection",
    "Silnik nie działa, nie mogę zapisać źródeł skrzynki": "The engine is unavailable; podcast inbox sources cannot be saved",
    "Zaznaczone źródła AMC pokazuje pod Ctrl+I. Automatyczne sprawdzanie podcastów i YouTube ustawisz w Ustawieniach programu; strony Facebooka sprawdza się ręcznie. Źródła możesz też sprawdzić przez F5. Zapisane materiały pozostają w Bibliotece.": "Selected sources appear under Ctrl+I. Set automatic podcast and YouTube checks in Program Settings; Facebook Pages are checked manually. You can also check sources with F5. Saved media remain in the Library.",
    "Automatyczny przebieg co &ile minut (0 = tylko na żądanie):": "Automatic run every how many &minutes (0 = on demand only):",
    "Odstęp automatycznych przebiegów podcastów i YouTube w minutach; zero oznacza tylko ręczne odświeżanie": "Automatic podcast and YouTube run interval in minutes; zero means manual refresh only",
    "Domyślny odstęp nowego &podcastu w minutach:": "Default interval for a new &podcast in minutes:",
    "Domyślny minimalny odstęp nowego podcastu w minutach; zero wyłącza": "Default minimum interval for a new podcast in minutes; zero disables it",
    "Domyślny odstęp nowego kanału &YouTube w minutach:": "Default interval for a new &YouTube channel in minutes:",
    "Domyślny minimalny odstęp nowego kanału YouTube w minutach; zero wyłącza": "Default minimum interval for a new YouTube channel in minutes; zero disables it",
    "Liczba źródeł sprawdzanych w &jednym przebiegu:": "Sources checked in one &run:",
    "Liczba źródeł sprawdzanych w jednym przebiegu": "Sources checked in one run",
    "Pokazuj &szczegółowe podpowiedzi klawiatury przy polach i listach": "Show &detailed keyboard hints for fields and lists",
    "Pokazuj szczegółowe podpowiedzi klawiatury przy polach i listach": "Show detailed keyboard hints for fields and lists",
    "&Włącz komunikaty dostępności": "&Enable accessibility messages",
    "Włącz komunikaty dostępności": "Enable accessibility messages",
    "Automatyczne &zapowiedzi nowych utworów:": "Automatic new track &announcements:",
    "Automatyczne zapowiedzi nowych utworów": "Automatic new track announcements",
    "Automatyczne &zapowiedzi nowych utworów tej sesji:": "Automatic new track &announcements in this session:",
    "Automatyczne zapowiedzi nowych utworów tej sesji": "Automatic new track announcements in this session",
    "Zawsze oznajmiaj nowy utwór": "Always announce a new track",
    "Oznajmiaj tylko w bieżącej sesji": "Announce only in the current session",
    "Nie oznajmiaj automatycznie": "Do not announce automatically",
    "Jak ustawienie ogólne: Zawsze oznajmiaj nowy utwór": "Use general setting: always announce a new track",
    "Jak ustawienie ogólne: Oznajmiaj tylko w bieżącej sesji": "Use general setting: announce only in the current session",
    "Jak ustawienie ogólne: Nie oznajmiaj automatycznie": "Use general setting: do not announce automatically",
    "Dotyczy samoczynnej zmiany utworu i metadanych strumienia. Odczyt na żądanie i komunikaty o błędach pozostają dostępne.": "Applies to automatic track changes and stream metadata. On-demand information and error messages remain available.",
    "Włącz automatyczne komunikaty &odtwarzacza": "Enable automatic &player messages",
    "Włącz automatyczne komunikaty odtwarzacza": "Enable automatic player messages",
    "Oznajmiaj przewijanie &strzałkami oraz klawiszami Home i End": "Announce seeking with &arrow, Home, and End keys",
    "Oznajmiaj przewijanie strzałkami oraz klawiszami Home i End": "Announce seeking with arrow, Home, and End keys",
    "Oznajmiaj skoki klawiszami &cyfr": "Announce jumps with &number keys",
    "Oznajmiaj skoki klawiszami cyfr": "Announce jumps with number keys",
    "Oznajmiaj zmiany &głośności": "Announce &volume changes",
    "Oznajmiaj zmiany głośności": "Announce volume changes",
    "Oznajmiaj odtwarzanie i pau&zę": "Announce play and pau&se",
    "Oznajmiaj odtwarzanie i pauzę": "Announce play and pause",
    "Oznajmiaj zmianę prędkości": "Announce speed changes",
    "Oznajmiaj zmianę prędkości w tej sesji": "Announce speed changes in this session",
    "Oznajmiaj zmianę prędkości w tej sesji:": "Announce speed changes in this session:",
    "Oznajmiaj przełączenie &sesji": "Announce &session changes",
    "Oznajmiaj przełączenie sesji": "Announce session changes",
    "Oznajmiaj przełączenie na tę sesję": "Announce switching to this session",
    "Oznajmiaj przełączenie na tę sesję:": "Announce switching to this session:",
    "Jak odtwarzanie i pauza: włączone": "Follow play and pause: on",
    "Jak odtwarzanie i pauza: wyłączone": "Follow play and pause: off",
    "Jak komunikaty odtwarzania: włączone": "Follow playback announcements: on",
    "Jak komunikaty odtwarzania: wyłączone": "Follow playback announcements: off",
    "Jak ustawienie ogólne: włączone": "Use general setting: on",
    "Jak ustawienie ogólne: wyłączone": "Use general setting: off",
    "Włączone": "On",
    "Wyłączone": "Off",
    "Domyślnie dziedziczy ustawienie komunikatów odtwarzania i pauzy. Dotyczy skrótów zmiany prędkości i odsłuchu nagrania. Wymaga włączonych komunikatów dostępności i odtwarzacza.": "By default, follows play and pause announcements. Applies to speed shortcuts and recording monitoring. Requires accessibility and player announcements to be enabled.",
    "Dodatkowe potwierdzenie po Ctrl+cyfra. NVDA nadal czyta kontrolkę, do której przeszedł fokus.": "Additional confirmation after Ctrl+number. NVDA still reads the control that receives focus.",
    "Oznajmiaj nawigację po &zakładkach": "Announce &bookmark navigation",
    "Oznajmiaj nawigację po zakładkach": "Announce bookmark navigation",
    "Przy skoku cyfrą &podawaj:": "For number-key jumps, announce:",
    "Treść komunikatu po skoku klawiszem cyfry": "Number-key jump message content",
    "Oznajmiaj automatycznie rozpoznane utwory": "Announce automatically recognized tracks",
    "&Oznajmiaj automatycznie rozpoznane utwory": "&Announce automatically recognized tracks",
    "Komunikaty stanu stacji radiowej": "Radio station status messages",
    "Krótki &dźwięk dla odtwarzanej stacji": "Short &sound for the playing station",
    "Krótki dźwięk dla odtwarzanej stacji": "Short sound for the playing station",
    "Krótki &dźwięk dla nagrywanej stacji": "Short s&ound for the recording station",
    "Krótki dźwięk dla nagrywanej stacji": "Short sound for the recording station",
    "Stan &odtwarzania przy nazwie stacji:": "&Playback status by the station name:",
    "Stan odtwarzania przy nazwie stacji": "Playback status by the station name",
    "Stan &nagrywania przy nazwie stacji:": "&Recording status by the station name:",
    "Stan nagrywania przy nazwie stacji": "Recording status by the station name",
    "&Filtruj polecenia:": "&Filter commands:",
    "Filtruj polecenia klawiatury": "Filter keyboard commands",
    "&Polecenia i przypisane skróty:": "&Commands and assigned shortcuts:",
    "Polecenia i przypisane skróty": "Commands and assigned shortcuts",
    "&Nowy skrót dla wybranego polecenia:": "&New shortcut for the selected command:",
    "Nowy skrót dla wybranego polecenia": "New shortcut for the selected command",
    "Brak wybranego polecenia": "No command selected",
    "&Usuń skrót": "&Remove shortcut",
    "Usuń skrót wybranego polecenia": "Remove the selected command shortcut",
    "Przywróć &domyślny": "Restore &default",
    "Przywróć domyślny skrót wybranego polecenia": "Restore the selected command's default shortcut",
    "Przywróć &wszystkie domyślne": "Restore &all defaults",
    "Przywróć wszystkie domyślne skróty": "Restore all default shortcuts",
    "Zmiany skrótów oczekują na zapisanie ustawień.": "Shortcut changes are waiting for the settings to be saved.",
    "Aktualizacje": "Updates",
    "&Kanał aktualizacji programu:": "Application update &channel:",
    "Kanał aktualizacji programu": "Application update channel",
    "Automatycznie &sprawdzaj dostępność nowej wersji AMC po uruchomieniu programu": "Automatically &check for a new AMC version when the application starts",
    "Automatycznie sprawdzaj dostępność nowej wersji AMC po uruchomieniu programu": "Automatically check for a new AMC version when the application starts",
    "Automatycznie &sprawdzaj aktualizacje składników FFmpeg i yt-dlp przy uruchamianiu AMC": "Automatically &check FFmpeg and yt-dlp updates when AMC starts",
    "Automatycznie sprawdzaj aktualizacje składników FFmpeg i yt-dlp przy uruchamianiu AMC": "Automatically check FFmpeg and yt-dlp updates when AMC starts",
    "Automatycznie &pobieraj i instaluj zweryfikowane aktualizacje składników": "Automatically &download and install verified component updates",
    "Automatycznie pobieraj i instaluj zweryfikowane aktualizacje składników": "Automatically download and install verified component updates",
    "Stan składnika &FFmpeg:": "&FFmpeg component status:",
    "Stan składnika FFmpeg": "FFmpeg component status",
    "Stan składnika &yt-dlp:": "&yt-dlp component status:",
    "Stan składnika yt-dlp": "yt-dlp component status",
    "Sprawdź, &pobierz i zweryfikuj składniki FFmpeg i yt-dlp": "Check, &download, and verify FFmpeg and yt-dlp",
    "Sprawdź, pobierz i zweryfikuj składniki FFmpeg i yt-dlp": "Check, download, and verify FFmpeg and yt-dlp",
    "Integracja z Windows": "Windows integration",
    "Udostępniaj AMC dla następujących &typów plików:": "Make AMC available for these &file types:",
    "Udostępniaj AMC dla następujących typów plików": "Make AMC available for these file types",
    "Udostępniaj AMC dla następujących &typów plików (bez zmiany programu domyślnego):": "Make AMC available for these &file types (without changing the default app):",
    "Udostępniaj AMC dla następujących typów plików, bez zmiany programu domyślnego": "Make AMC available for these file types, without changing the default app",
    "Wybierz domyślne typy plików dla AMC w &Windows…": "Choose default file types for AMC in &Windows…",
    "Wybierz domyślne typy plików dla AMC w Windows": "Choose default file types for AMC in Windows",
    "Ta opcja udostępnia AMC jako wybór dla plików. Nie ustawia AMC jako programu domyślnego.": "This option makes AMC available for files. It does not set AMC as the default app.",
    "Zaznaczenie udostępnia AMC w Windows, ale nie ustawia programu domyślnego.": "Selecting this makes AMC available in Windows but does not set it as the default app.",
    "Otwiera stronę AMC w ustawieniach aplikacji domyślnych, jeśli Windows to obsługuje. Tam potwierdź wybrane formaty jako domyślne.": "Opens the AMC page in Default apps when supported by Windows. Confirm the required file types as defaults there.",
    "Otwórz ustawienia aplikacji &domyślnych Windows…": "Open Windows &default app settings…",
    "Otwórz ustawienia aplikacji domyślnych Windows": "Open Windows default app settings",
    "Nie zapisano ustawień": "Settings were not saved",
    "Nie zmieniono skrótu": "Shortcut was not changed",
    "Zapisano ustawienia": "Settings saved",
    "Polecenie niedostępne": "Command unavailable",
    "Wstrzymano": "Paused",
    "Odtwarzanie": "Playing",
    "Najlepsza czytelność mowy": "Best speech clarity",
    "Najlepsza jakość muzyki": "Best music quality",
    "Tryb zgodności": "Compatibility mode",
    "bez dodatkowej ciszy": "no additional silence",
    "pół sekundy": "half a second",
    "1 sekunda": "1 second",
    "2 sekundy": "2 seconds",
    "3 sekundy": "3 seconds",
    "5 sekund": "5 seconds",
    "Nie odczytuj": "Do not announce",
    "Przed nazwą stacji": "Before the station name",
    "Po nazwie stacji": "After the station name",
    "Tylko procent": "Percentage only",
    "Tylko czas": "Time only",
    "Procent i czas": "Percentage and time",
    "Pliki lokalne": "Local files",
    "Stacje radiowe": "Radio stations",
    "Podcasty i YouTube": "Podcasts and YouTube",
    "Urządzenia WiiM": "WiiM devices",
    "Urządzenia Frontier Smart": "Frontier Smart devices",
    "Grupy Sonos": "Sonos groups",
    "&Filtruj liste:": "&Filter the list:",
    "Filtruj liste": "Filter the list",
    "Nic nie jest odtwarzane": "Nothing is playing",
    "Teraz odtwarzane": "Now playing",
    "0 s / nieznany": "0 s / unknown",
    "Czas": "Time",
    "&Odtwórz": "&Play",
    "&Wstrzymaj": "&Pause",
    "&Anuluj": "&Cancel",
    "Głośność w procentach": "Volume in percent",
    "Prędkość odtwarzania": "Playback speed",
    "&Głośność:": "&Volume:",
    "&Prędkość:": "&Speed:",
    "Gotowe": "Ready",
    "Komunikaty": "Messages",
    "Długość przeskoku musi być podana w minutach albo sekundach, na przykład: 5 minut, 90 sekund lub 1:30. Dopuszczalny zakres to od 5 sekund do 30 minut.": "Enter the seek length in minutes or seconds, for example: 5 minutes, 90 seconds, or 1:30. The allowed range is 5 seconds to 30 minutes.",
    "Instrukcja zmiany skrótów. Zmiany działają dopiero po zapisaniu ustawień": "Shortcut editing instructions. Changes take effect after saving the settings",
    "Kanał wynika z zainstalowanej wersji AMC i nie jest zmieniany w tym oknie.": "The channel is determined by the installed AMC edition and cannot be changed here.",
    "Gdy nowa wersja jest dostępna, AMC pokaże jej opis i zaproponuje pobranie. Bez zgody niczego nie pobiera ani nie instaluje.": "When a new version is available, AMC shows its description and offers to download it. Nothing is downloaded or installed without your approval.",
    "Naciśnij nową kombinację. Tab przechodzi dalej, a Escape anuluje ustawienia.": "Press the new key combination. Tab moves on and Escape cancels the settings.",
    "Sprawdzanie odbywa się najwyżej raz na 24 godziny.": "The check runs at most once every 24 hours.",
    "Stan zmiany skrótu. Zmiany oczekują na zapisanie ustawień": "Shortcut change status. Changes are waiting to be saved",
    "Szablony komunikatów dostępności": "Accessibility message templates",
    "To samo polecenie jest dostępne w menu Narzędzia i w palecie poleceń.": "The same command is available from the Tools menu and the command palette.",
    "To ustawienie działa podczas automatycznego sprawdzania przy uruchamianiu AMC.": "This setting applies during the automatic check when AMC starts.",
    "Wybierz polecenie, przejdź do pola nowego skrótu i naciśnij kombinację. Zmiana jest widoczna od razu na tej karcie, ale zacznie działać dopiero po wybraniu Zapisz.": "Choose a command, move to the new shortcut field, and press the key combination. The change appears on this page immediately but takes effect only after you choose Save.",
    "Wyłączenie zatrzymuje rutynową mowę AMC, ale nadal pozostawia tekst w pasku stanu i nie ukrywa komunikatów o błędach.": "Turning this off stops routine AMC speech, but text remains in the status bar and error messages are still shown.",
    "0,50 razy — wolniej": "0.50x — slower",
    "0,75 razy — wolniej": "0.75x — slower",
    "1,00 razy — normalna prędkość": "1.00x — normal speed",
    "1,25 razy — szybciej": "1.25x — faster",
    "1,50 razy — szybciej": "1.50x — faster",
    "1,75 razy — szybciej": "1.75x — faster",
    "2,00 razy — szybciej": "2.00x — faster",
    "Poniedziałek": "Monday",
    "Wtorek": "Tuesday",
    "Środa": "Wednesday",
    "Czwartek": "Thursday",
    "Piątek": "Friday",
    "Sobota": "Saturday",
    "Niedziela": "Sunday",
    "Jednorazowo": "Once",
    "Codziennie": "Daily",
    "W wybrane dni tygodnia": "On selected weekdays",
    "Oryginalny strumień bez konwersji": "Original stream without conversion",
    "zaznaczona": "selected",
    "niezaznaczona": "not selected",
    "stan mieszany": "mixed state",
    "Plan nagrywania": "Recording schedule",
}


_LEGACY_PLACEHOLDER = re.compile(r"\{(arg\d+)\}")


def _load_legacy_english_catalog() -> tuple[dict[str, str], dict[str, str]]:
    path = Path(__file__).with_name("locales") / "en_legacy.json"
    try:
        payload = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError, TypeError):
        # A missing optional catalog must never expose a technical key or stop
        # AMC from starting.  Polish source text remains the safe fallback.
        return {}, {}

    def clean(section: str) -> dict[str, str]:
        raw = payload.get(section, {}) if isinstance(payload, dict) else {}
        if not isinstance(raw, dict):
            return {}
        return {
            source: target
            for source, target in raw.items()
            if isinstance(source, str)
            and source
            and isinstance(target, str)
            and target
        }

    return clean("static"), clean("templates")


def _compile_legacy_templates(
    templates: Mapping[str, str],
) -> tuple[tuple[re.Pattern[str], str], ...]:
    compiled: list[tuple[int, int, re.Pattern[str], str]] = []
    for source, target in templates.items():
        parts: list[str] = []
        position = 0
        placeholders: set[str] = set()
        for match in _LEGACY_PLACEHOLDER.finditer(source):
            parts.append(re.escape(source[position:match.start()]))
            name = match.group(1)
            if name in placeholders:
                parts.append(f"(?P={name})")
            else:
                parts.append(f"(?P<{name}>.*?)")
                placeholders.add(name)
            position = match.end()
        parts.append(re.escape(source[position:]))
        if not placeholders:
            continue
        pattern = re.compile("^" + "".join(parts) + "$", re.DOTALL)
        literal_size = len(_LEGACY_PLACEHOLDER.sub("", source))
        compiled.append((literal_size, len(placeholders), pattern, target))
    compiled.sort(key=lambda item: (-item[0], item[1], item[2].pattern))
    return tuple((pattern, target) for _size, _count, pattern, target in compiled)


_LEGACY_UI_TEXT_EN, _LEGACY_UI_TEMPLATES_EN = _load_legacy_english_catalog()
_COMPILED_LEGACY_TEMPLATES_EN = _compile_legacy_templates(
    _LEGACY_UI_TEMPLATES_EN
)
_STABLE_UI_TEXT_EN = {
    _CATALOGS[POLISH][key]: english
    for key, english in _CATALOGS[ENGLISH].items()
}


def _english_to_polish_exact_catalog() -> dict[str, str]:
    """Build a safe reverse catalog for an already localized window."""

    reverse: dict[str, str] = {}
    for key, english in _CATALOGS[ENGLISH].items():
        reverse.setdefault(english, _CATALOGS[POLISH][key])
    for polish, english in _UI_TEXT_EN.items():
        reverse.setdefault(english, polish)
    for polish, english in _LEGACY_UI_TEXT_EN.items():
        reverse.setdefault(english, polish)
    return reverse


_UI_TEXT_PL_FROM_EN = _english_to_polish_exact_catalog()
_LEGACY_UI_TEMPLATES_PL_FROM_EN = {
    english: polish
    for polish, english in _LEGACY_UI_TEMPLATES_EN.items()
}
_COMPILED_LEGACY_TEMPLATES_PL_FROM_EN = _compile_legacy_templates(
    _LEGACY_UI_TEMPLATES_PL_FROM_EN
)


def legacy_english_catalog() -> Mapping[str, Mapping[str, str]]:
    """Read-only-by-convention catalog view for completeness tests."""

    return {
        "static": _LEGACY_UI_TEXT_EN,
        "templates": _LEGACY_UI_TEMPLATES_EN,
    }


def _english_exact_text(text: str) -> str:
    return _STABLE_UI_TEXT_EN.get(
        text,
        _UI_TEXT_EN.get(text, _LEGACY_UI_TEXT_EN.get(text, text)),
    )


def _polish_exact_text(text: str) -> str:
    return _UI_TEXT_PL_FROM_EN.get(text, text)


def translate_ui_text(
    text: str,
    *,
    source_language: str,
    target_language: str,
) -> str:
    """Translate intentional UI text between complete AMC catalogs.

    This bidirectional path is used only for controls that are already open.
    Runtime list data remains outside it unless a caller explicitly opts in.
    """

    if (
        not isinstance(text, str)
        or source_language == target_language
        or source_language not in SUPPORTED_LANGUAGES
        or target_language not in SUPPORTED_LANGUAGES
    ):
        return text
    if source_language == POLISH and target_language == ENGLISH:
        exact = _english_exact_text
        templates = _COMPILED_LEGACY_TEMPLATES_EN
    elif source_language == ENGLISH and target_language == POLISH:
        exact = _polish_exact_text
        templates = _COMPILED_LEGACY_TEMPLATES_PL_FROM_EN
    else:
        return text
    translated = exact(text)
    if translated != text:
        return translated
    for pattern, template in templates:
        match = pattern.fullmatch(text)
        if match is not None:
            try:
                values = {
                    name: exact(value)
                    for name, value in match.groupdict().items()
                }
                return template.format(**values)
            except (KeyError, ValueError):
                break
    return text


def ui_text(text: str) -> str:
    """Translate an intentional Polish UI text without treating it as an ID."""

    return translate_ui_text(
        text,
        source_language=POLISH,
        target_language=_active_language,
    )


def _window_is_being_deleted(window: object) -> bool:
    """Return whether a native window is already pending destruction."""

    is_being_deleted = getattr(window, "IsBeingDeleted", None)
    if not callable(is_being_deleted):
        return False
    try:
        return bool(is_being_deleted())
    except (RuntimeError, TypeError, AttributeError, AssertionError):
        # A stale wx wrapper is no longer safe to inspect or mutate.
        return True


def _is_text_entry(window: object) -> bool:
    """Recognize wx text-entry controls without importing the GUI toolkit."""

    return callable(getattr(window, "GetValue", None)) and callable(
        getattr(window, "ChangeValue", None)
    )


def localize_window_tree(
    window: object,
    *,
    translate_items: bool = False,
    source_language: str = POLISH,
) -> None:
    """Localize native labels, accessible names, help, and list choices.

    Values of text-entry controls are deliberately untouched: they may contain
    paths, user text, addresses, or technical details explicitly requested by
    the user.
    """

    if (
        _active_language == source_language
        or window is None
        or _window_is_being_deleted(window)
    ):
        return
    text_entry = _is_text_entry(window)
    for getter_name, setter_name in (
        ("GetLabel", "SetLabel"),
        ("GetName", "SetName"),
        ("GetHelpText", "SetHelpText"),
    ):
        # wx.TextCtrl.GetLabel exposes its editable value, while SetLabel is
        # invalid for that control.  Values entered by the user are never UI
        # labels; only the explicit accessible name and help text are localised.
        if text_entry and getter_name == "GetLabel":
            continue
        getter = getattr(window, getter_name, None)
        setter = getattr(window, setter_name, None)
        if callable(getter) and callable(setter):
            try:
                current = getter()
                translated = translate_ui_text(
                    current,
                    source_language=source_language,
                    target_language=_active_language,
                )
                if translated != current:
                    setter(translated)
            except (RuntimeError, TypeError, AttributeError, AssertionError):
                pass
    # List items can be user data (a title, station, path, or remote device).
    # They are translated only for a control whose choices are known to be
    # static UI.  Labels, names, and help remain safe to translate globally.
    get_count = getattr(window, "GetCount", None)
    get_string = getattr(window, "GetString", None)
    set_string = getattr(window, "SetString", None)
    if (
        translate_items
        and callable(get_count)
        and callable(get_string)
        and callable(set_string)
    ):
        try:
            for index in range(int(get_count())):
                current = get_string(index)
                translated = translate_ui_text(
                    current,
                    source_language=source_language,
                    target_language=_active_language,
                )
                if translated != current:
                    set_string(index, translated)
        except (RuntimeError, TypeError, AttributeError, AssertionError):
            pass
    get_children = getattr(window, "GetChildren", None)
    if callable(get_children):
        try:
            children = tuple(get_children())
        except (RuntimeError, TypeError, AttributeError, AssertionError):
            children = ()
        for child in children:
            localize_window_tree(
                child,
                translate_items=translate_items,
                source_language=source_language,
            )


def reconfigure_window_tree(
    window: object,
    preference: object,
    *,
    system_locale: str | None = None,
    translate_items: bool = False,
) -> str:
    """Apply a saved language immediately to an already open window tree."""

    previous_language = active_language()
    current_language = configure(preference, system_locale=system_locale)
    if current_language != previous_language:
        localize_window_tree(
            window,
            translate_items=translate_items,
            source_language=previous_language,
        )
    return current_language


_TOKEN_WORDS = {
    "action": "",
    "activate": "Open or play",
    "add": "Add",
    "added": "date added",
    "aggregate": "combined",
    "all": "all",
    "alphabetical": "alphabetical",
    "append": "append",
    "assign": "assign",
    "audio": "audio",
    "back": "back",
    "bookmark": "bookmark",
    "broadcasts": "broadcasts",
    "chapter": "chapter",
    "check": "check",
    "clear": "clear",
    "clipboard": "clipboard",
    "close": "close",
    "collection": "collection",
    "common": "shared",
    "configure": "configure",
    "copy": "copy",
    "current": "current",
    "custom": "custom order",
    "cut": "cut",
    "delete": "delete",
    "disable": "disable",
    "down": "down",
    "download": "download",
    "edit": "edit",
    "enable": "enable",
    "episodes": "episodes",
    "export": "export",
    "favorite": "favorite",
    "files": "files",
    "folder": "folder",
    "forward": "forward",
    "history": "history",
    "import": "import",
    "information": "information",
    "input": "input",
    "jump": "jump",
    "library": "library",
    "liked": "liked tracks",
    "list": "list",
    "manage": "manage",
    "mark": "mark",
    "membership": "membership",
    "move": "move",
    "named": "named",
    "network": "network",
    "next": "next",
    "open": "open",
    "output": "output",
    "parent": "Parent folder",
    "paste": "paste",
    "pause": "pause",
    "playback": "playback",
    "playlist": "playlist",
    "playlists": "playlists",
    "podcasts": "podcasts",
    "previous": "previous",
    "queue": "queue",
    "radio": "radio",
    "recognition": "recognition",
    "recording": "recording",
    "refresh": "refresh",
    "relations": "related items",
    "remove": "remove",
    "rename": "rename",
    "repeat": "repeat",
    "report": "report",
    "save": "save",
    "schedule": "schedule",
    "search": "search",
    "seek": "seek",
    "select": "select",
    "session": "session",
    "settings": "settings",
    "shuffle": "shuffle",
    "sort": "sort",
    "source": "source",
    "start": "start",
    "station": "station",
    "status": "status",
    "stop": "stop",
    "streams": "streams",
    "tidal": "TIDAL",
    "toggle": "toggle",
    "track": "track",
    "transport": "playback",
    "up": "up",
    "update": "update",
    "view": "show",
    "volume": "volume",
    "wiim": "WiiM",
    "youtube": "YouTube",
}


def english_action_name(action_value: str) -> str:
    """Return an intentional English label for every stable Action value.

    Overrides handle idiomatic names.  The deterministic fallback is made of
    user-facing words and is covered by tests; it never returns the dotted or
    camel-cased internal identifier.
    """

    if action_value in _ACTION_NAME_OVERRIDES:
        return _ACTION_NAME_OVERRIDES[action_value]
    volume_match = re.fullmatch(r"volume\.(up|down)(\d+)", action_value)
    if volume_match:
        direction, amount = volume_match.groups()
        verb = "Increase" if direction == "up" else "Decrease"
        return f"{verb} volume by {amount} percent"
    preset_match = re.fullmatch(r"preset\.(\d+)", action_value)
    if preset_match:
        slot = int(preset_match.group(1))
        return f"Run preset {slot % 10 if slot <= 10 else slot}"
    seek_match = re.fullmatch(r"seek\.percent\.(\d+)", action_value)
    if seek_match:
        return f"Go to {seek_match.group(1)} percent"
    raw_tokens: list[str] = []
    for part in action_value.split("."):
        raw_tokens.extend(_CAMEL_BOUNDARY.sub(" ", part).split())
    words = [_TOKEN_WORDS.get(token.casefold(), token.casefold()) for token in raw_tokens]
    words = [word for word in words if word]
    if not words:
        return "AMC command"
    text = " ".join(words)
    return text[:1].upper() + text[1:]


def command_name(action_value: str, polish_text: str) -> str:
    if _active_language == POLISH:
        return polish_text
    return english_action_name(action_value)


def command_description(action_value: str, polish_text: str) -> str:
    if _active_language == POLISH:
        return polish_text
    if action_value == "radio.refreshStream":
        return "Find and verify a new address for the selected station and its recording schedules"
    if action_value == "view.activePlayback":
        return (
            "List playing and paused items on known sessions and devices; "
            "Enter opens the selected player, Space pauses or resumes it, "
            "and Escape returns without changing sessions"
        )
    if action_value == "settings.general":
        return (
            "Program Settings; choose automatic podcast and YouTube runs "
            "or manual refresh only on the Podcasts and YouTube page; "
            "choose speed and session announcements on Accessibility and messages"
        )
    if action_value == "session.options":
        return (
            "Settings for the current session, including supported playback "
            "and announcement choices for speed and switching to this session"
        )
    # A concise, stable command name is preferable to a Polish fallback or a
    # technical identifier. More detailed English descriptions can be added
    # as catalog entries without changing the Action model.
    return english_action_name(action_value)


def menu_title(polish_title: str) -> str:
    if _active_language == POLISH:
        return polish_title
    plain = polish_title.replace("&", "")
    translated = {
        "Pliki": "&File",
        "Biblioteka": "&Library",
        "Presety": "Pres&ets",
        "Szukaj": "&Search",
        "Radio": "&Radio",
        "Odtwarzanie": "&Playback",
        "Widok": "&View",
        "Dźwięk": "&Audio",
        "Ustawienia": "&Settings",
        "Pomoc": "&Help",
    }.get(plain)
    return translated or plain


def menu_action_label(action_value: str, polish_label: str) -> str:
    if _active_language == POLISH:
        return polish_label
    name = english_action_name(action_value)
    suffix = "…" if polish_label.rstrip().endswith("…") and not name.endswith("…") else ""
    if action_value.startswith("presets.assign."):
        slot = int(action_value.rsplit(".", 1)[-1])
        return f"{name} (&{slot % 10})"
    return "&" + name + suffix
