# PRESET-20261128 — pojedyncze nagranie Radia Archiwisty / one Radio Archiwista recording

## Polski

- Data decyzji: 28.11.2026. Uzupełnia wcześniejszy kontrakt presetów Radia Archiwisty, który obsługiwał tylko stację oraz listę „Najnowsze nagrania”.
- Zaznaczone pojedyncze nagranie, także z widoku Ulubione, jest celem presetu. `Ctrl+Alt+Shift+1–0` zapisuje wprost, `Ctrl+Alt+Shift+P` wybiera miejsce, a `Ctrl+Shift+1–0` uruchamia zapisany cel. Stacja i „Najnowsze nagrania” nadal otwierają listę; nagranie ma rozpocząć odsłuch w AMC.
- Miejsce zapamiętuje trwały identyfikator, tytuł stacji i datę/godzinę do odczytania. Adres MP3 nie jest celem presetu. Przy uruchomieniu odczytywany jest ponownie shard katalogu dnia, a następnie adres, czas i zapisana pozycja. Katalog używa daty lokalnej; dla nagrań blisko północy sprawdzane są maksymalnie dwa sąsiednie dni.
- Przy braku materiału komunikat: „Nagranie z presetu {miejsce} nie jest już dostępne w katalogu”. Przy błędzie odczytu: „Nie udało się odczytać nagrania z presetu {miejsce}”. Nie następuje odtworzenie zapamiętanego, potencjalnie nieaktualnego adresu.
- Model `needs_preset_target` zasila menu i paletę; istniejące opisy skrótów w pomocy pozostają wspólne. Osobna akcja folderowa Radia Archiwisty nadal działa tylko na stacji i „Najnowszych nagraniach”.
- Testy źródeł, nawigacji, presetów i skrótów: 77 zaliczonych (`test_radioarchiwista_recording_presets.py`, `test_radioarchiwista_source.py`, `test_profile_presets.py`, `test_podcast_presets.py`). W tym test granicy północy, świeżego URL, braku celu, pozycji odtwarzania oraz parytetu skrót/menu/paleta/pomoc.
- Stan: zmiany modelu, źródła, nawigacji i tłumaczeń są gotowe. Integracja gałęzi `_activate_preset` w GUI, build, instalacja, publikacja i ręczny odbiór NVDA są osobnymi etapami raportowanymi przez koordynatora. Zachowanie identyczne w Public i Test; Apple Music i HEOS poza tym zakresem.
- Wersja docelowa: po alpha.535. Migracja danych: niepotrzebna; starsze presety stacji i listy pozostają bez zmian. Commit źródeł i testu: `3d03e759`. Osobny audyt istniejącego Ctrl+Z Ulubionych w Podcastach/YouTube oraz presetów profilu: 43 testy zaliczone, bez nowych zmian w mechanizmie cofania.

## English

- Decision date: 28 November 2026. This extends the earlier Radio Archiwista preset contract, which supported only stations and the Latest recordings list.
- A selected single recording, including a favorite, can be saved with `Ctrl+Alt+Shift+1–0` or the `Ctrl+Alt+Shift+P` slot chooser and launched with `Ctrl+Shift+1–0`. A station or Latest recordings opens a list; a recording starts playback inside AMC.
- The preset stores a stable ID and a readable station/date/time title, not the MP3 URL. Activation reads the day shard again, then uses its current URL, duration and saved position. At a UTC midnight boundary, at most two adjacent local-day shards are checked.
- A missing recording is announced as “The recording in preset {slot} is no longer available in the archive”; a read failure has a separate message. No cached MP3 URL is played.
- The existing command model supplies menu, palette and help parity. The separate archive folder command still applies only to a station or Latest recordings.
- Targeted source, navigation, preset and shortcut tests: 77 passed, including midnight, fresh URL, missing target, position and command parity. GUI integration, build, install, release and a manual NVDA check remain distinct milestones.
- Target version: after alpha.535. No data migration is required. Public and Test share this behavior; Apple Music and HEOS are outside this task. Source/test commit: `3d03e759`. A separate audit of existing Podcasts/YouTube Favorites Ctrl+Z and profile presets passed 43 tests; no undo code was changed.


### Integracja GUI, 28.11.2026

- Po dodaniu przez koordynatora gałęzi `_activate_preset` do roboczego GUI dopisano dwa testy: ponowny odczyt nagrania i odtwarzanie jego bieżącego URL, oraz brak nagrania zakończony komunikatem bez odtwarzania. Sam plik GUI jest w tym momencie zmianą roboczą koordynatora, nie częścią tego commitu.
- Testy własnego modułu: 9 zaliczonych. Połączony zestaw źródła, presetów Podcastów, profilu i GUI: 85 zaliczonych. Ręczny NVDA, build, instalacja i wydanie nadal wymagają osobnych wyników.

### GUI integration, 28 November 2026

- After the coordinator added the `_activate_preset` branch to the working GUI, two tests now cover fresh recording lookup/playback and a missing recording announced without playback. The GUI source is the coordinator's working change, outside this commit.
- The local test module passed 9 tests; the combined source, profile, Podcasts preset and GUI set passed 85. Manual NVDA, build, install and release require separate verification.


## Wynik wydania / Release outcome, 28.11.2026
Gałąź GUI aktywacji presetu weszła do alpha.536 (`d9e11b74`); 9/9 testów modułu oraz 85/85 połączonych testów źródła, profilu, Podcastów i GUI przeszło. Test i Public zbudowano, opublikowano i zainstalowano. Odbiór presetu z NVDA i rzeczywistym katalogiem pozostaje otwarty. English: GUI activation is in alpha.536; source and GUI tests passed, and both profiles were released and installed. Live NVDA and archive playback remain to be checked.
