# PRESET — Podcasty i YouTube / Podcasts and YouTube

Data zgłoszenia i korekty: 28.11.2026. Dotyczy bieżącego AMC wxPython. Ta decyzja rozszerza wcześniejszy kontrakt presetów z 25.11.2026 na sesję Podcasty i YouTube. Stan: kod i testy w osobnym worktree; wynik kompilacji, instalacji, publikacji i ręcznego odbioru dopisuje integrator. Commit: zapisany w historii Git wraz z tą kartą.

## Zachowanie i skróty (PL)

- Ctrl+Alt+Shift+1…9,0 przypisuje zaznaczony element sesji do miejsca 1…10. Ctrl+Alt+Shift+P otwiera dotychczasowy wybór miejsca.
- Ctrl+Shift+1…9,0,-,= uruchamia miejsca 1…12. Działanie jest również w menu Presety i palecie poleceń; opisują je pełna pomoc i pomoc kontekstowa Ctrl+F1.
- Preset podcastu, kanału YouTube lub playlisty podcastów otwiera listę odcinków albo filmów. Preset pojedynczego odcinka lub filmu rozpoczyna jego odtwarzanie w AMC, bez przesuwania zaznaczenia listy.
- Odcinek jest zapisywany po trwałym identyfikatorze. Przy uruchomieniu program odczytuje jego bieżący adres z biblioteki. Jeśli element zniknął, mówi: „Odcinek lub film z presetu N nie jest już dostępny w bibliotece”. Brak źródła odtwarzania i błąd odczytu mają osobne komunikaty, bez identyfikatorów technicznych.
- Przypisanie niemożliwego elementu podaje rodzaje obsługiwane w tej sesji. Stara playlista podcastów zapisana jako „amcPlaylist” uruchamia listę podcastów, nie sesję Pliki.
- Presety TIDAL i Spotify oraz dotychczasowy sposób odtwarzania albumów i playlist pozostają bez zmian. Apple Music nie udostępnia tych komend. Profil Public nie zawiera Apple Music ani HEOS; profil Test obejmuje HEOS.

## Behavior and shortcuts (EN draft)

- Ctrl+Alt+Shift+1…9,0 saves the selected item in slots 1…10. Ctrl+Alt+Shift+P opens the existing slot picker.
- Ctrl+Shift+1…9,0,-,= runs slots 1…12. The Presets menu, command palette, full keyboard help, and contextual Ctrl+F1 help expose the same commands.
- A saved podcast, YouTube channel, or podcast playlist opens its item list. A saved episode or video starts playback in AMC without moving the list selection.
- Episodes are stored by stable ID and resolved again from the library when opened. Missing, unplayable, and unreadable episodes have spoken messages that do not expose internal IDs.
- Existing TIDAL and Spotify preset behavior is preserved. The Public profile excludes Apple Music and HEOS.

## Przyczyna, sprawdzenie i ograniczenia / Cause, checks, limits

Wybór celu presetu nie rozpoznawał wierszy „podcast” i „episode”; playlistę z tej sesji kierował do Plików. Uruchomienie pojedynczego odcinka musi pobrać bieżący rekord, aby nie utrwalić nieaktualnego URL. Ponadto aktywacja Ctrl+Shift+cyfra była routowana z klawiatury, ale nie miała pozycji w menu i palecie. Są to źródłowe przyczyny poprawki.

Celowane testy obejmują mapowanie celu, prawdziwy zapis SQLite filmu YouTube, otwarcie kontenerów, odtwarzanie filmu, zachowanie fokusu, komunikat brakującego celu, trasę starej playlisty, zgodność skrótów/menu/palety/pomocy oraz profile i katalogi PL/EN. Wynik: 73 testy zaliczone; git diff --check bez błędów. Test ręczny z NVDA oraz usługą YouTube/podcastów pozostaje do odbioru: pierwszy fokus, strzałki, zapis i anulowanie, powrót fokusu, ponowne otwarcie i słyszalny dźwięk. Nie ma nowej opcji ustawień dla zachowania albumów ani folderów; ta decyzja wymaga osobnego projektu.

## Audyt miejsca 2 i nadpisywania — 29.11.2026

Korekta użytkownika: jeden preset podcastowy nie uruchomił się przez `Ctrl+Shift+2`; nie jest jasne, czy wcześniejsze przypisanie miejsca 2 zostało zapisane i czy zajęte miejsce można zastąpić. Ten raport nie uznaje samych testów za odbiór konkretnego presetu użytkownika.

Przegląd bieżącego wxPython AMC potwierdził dwie osobne komendy: `Ctrl+Alt+Shift+2` przypisuje wskazany element do miejsca 2, a `Ctrl+Shift+2` uruchamia zapisany cel w aktualnej sesji. Gdy miejsce 2 jest zajęte przez inny element, okno przypisania wymaga dwukrotnego wskazania cyfry 2, a następnie Enter; pierwsze Enter nie zastępuje presetu. Po potwierdzeniu `replace_entry` usuwa stary wpis tego miejsca i zachowuje dokładnie nowy cel. W sesji Podcasty/YouTube uruchomienie pojedynczego odcinka pobiera bieżący rekord po trwałym identyfikatorze, aby nie użyć przestarzałego adresu.

W prywatnym stanie obecnych instalacji wxPython Test i Public nie ma klucza `podcasts` w `preset_overrides`. Nie rozstrzyga to, czy istnieje wpis odczytywany z innego źródła profilu ani co dokładnie użytkownik wskazał wcześniej; nie czytano prywatnych nazw, adresów ani historycznej aplikacji. Nie stwierdzono w źródłach nowego defektu wymagającego zmiany produkcji. Konkretnego nieudanego naciśnięcia nie odtworzono bez sesji NVDA użytkownika.

Dodano dwa testy izolowane: zajęty slot 2 z podcastem można zastąpić odcinkiem, zapisuje się wyłącznie nowy wpis i `Ctrl+Shift+2` uruchamia ten odcinek; pierwsze wskazanie 2 i Enter nie zastępuje wpisu, a drugie 2 i Enter go potwierdza. Moduły `test_podcast_presets.py`, `test_profile_presets.py` i `test_preset_gui_wiring.py`: **49/49 zaliczonych**; `git diff --check` bez błędów. To testy źródła, bez nowej kompilacji, instalacji lub wydania z tego audytu.

Materiał do odbioru i instrukcji: w Podcastach/YouTube wybierz odcinek lub kanał i naciśnij `Ctrl+Alt+Shift+2`. Jeżeli 2 jest zajęte, w oknie naciśnij 2 dwa razy, potem Enter; AMC powinno powiedzieć „Zapisano preset 2: [nazwa]”. Następnie `Ctrl+Shift+2` powinno otworzyć kanał albo uruchomić odcinek. Powtórz na Test i Public oddzielnie, bo profile mają osobny stan. Zapisz dokładny komunikat, jeśli krok się nie uda; bez niego nie da się przypisać objawu do źródła, klawiatury albo brakującego materiału.

English: Slot assignment (`Ctrl+Alt+Shift+2`) and activation (`Ctrl+Shift+2`) are separate commands. Replacing another item in occupied slot 2 requires pressing 2 twice in the picker, then Enter. Two isolated regressions and the related preset modules pass (49/49). No production change or new release resulted from this audit. The user's live failure remains unconfirmed until the exact message and focused item are captured in Test and Public separately.
