# A11Y-20261128 — TIDAL, Spacja i wspólna kolejka

Zgłoszenie 28.11.2026: NVDA+End czasem nie czyta bitrate TIDAL, a po Spacji użytkownik słyszał pełny opis AAC/PCM/bitrate i tytuł. Użytkownik doprecyzował, że ustawienia komunikatów z Ctrl+Alt+Enter mają dziedziczyć politykę ogólną albo ją nadpisywać w każdej sesji. Ten zapis rozwija wcześniejszy A11Y-20261128-TIDAL-bitrate-i-Spacja: oddzielenie tekstu paska od mowy Spacji nie wystarczało, ponieważ potwierdzenia transportu pomijały politykę sesji.

## Ustalenia źródłowe

Natywny TIDAL przechowuje pomiar bitrate do akceptacji utworu przez host i aktualizuje bieżący tekst paska stanu. Testy tego mechanizmu przechodzą. Nie ma w tych danych dowodu, że odczyt NVDA+End jest niezawodny podczas rzeczywistego odtwarzania; to wymaga odbioru w aplikacji z NVDA.

Ujawniono cztery błędy w obsłudze Spacji:
1. Natywny TIDAL zawsze wypowiada „TIDAL w AMC: pauza/wznowiono” nawet przy wyłączonych rutynowych komunikatach odtwarzania.
2. Odtwarzacz YouTube w sesji Podcasty zawsze wypowiada „YouTube: pauza/wznowiono” z pominięciem ustawień Podcastów.
3. Transport oryginalnego TIDAL wypowiada pomyślne pauza/wznowiono z pominięciem ustawień TIDAL. Błąd sterowania musi nadal być słyszalny.
4. Gdy TIDAL niczego nie odtwarza, Spacja każe uruchomić oryginalny TIDAL, choć jest to już tylko opcjonalna droga z menu kontekstowego. Właściwa wskazówka: „Wybierz utwór z listy, aby rozpocząć odtwarzanie”.

Docelowo Spacja i komunikaty z menu/sesji mają korzystać z tej samej polityki: ustawienia ogólne, opcjonalne nadpisanie w Ctrl+Alt+Enter, główne włączenie komunikatów. Wyłączony rutynowy komunikat może aktualizować status bez mowy. Błędy i potrzebne wskazówki pozostają słyszalne. Tekst jakości/bitrate należy do paska NVDA+End, nie do potwierdzenia Spacji. Profile Test i Public mają identyczny kontrakt; Apple Music i HEOS są dostępne tylko w Test.

## Kolejka i Shift+Enter

Przebieg 95 testów Python dotyczących kolejki, Shift+Enter, statusu NVDA i TIDAL zakończył się pomyślnie po inicjalizacji pola YouTube w fiksturze testowej. Pierwotny pojedynczy błąd testu końca kolejki wynikał z utworzenia okna przez __new__ bez przypisania _youtube_active_item_id; atrapa wx traktowała brakujący atrybut jak wartość prawdziwą i symulowała aktywne wideo. Nie był to defekt kolejki. Nie zmieniono zachowania kolejki. Shift+Enter pozostaje „odtwórz zaznaczony jako następny”, a Ctrl+Shift+Enter pozostaje wycofany zgodnie z QUEUE-005, który zastępuje wcześniejszy opis w QUEUE-004.

## Stan i dowody

Kod źródłowy: dodane testy regresji Spacji w wxlite/tests/test_session_options_effect.py; poprawiona fikstura w wxlite/tests/test_live_queue_activation.py. Stan testów Spacji przed naprawą gui.py: cztery oczekiwane niepowodzenia i jeden zaliczony przypadek błędu transportu. Stan 95 testów kolejki/statusu/TIDAL po poprawce fikstury: 95 zaliczonych. Nie wykonano w tym zadaniu kompilacji, instalacji, publikacji ani próby NVDA. Zmiany w gui.py są przekazane do integracji głównej; ten rekord trzeba uzupełnić wynikami GREEN, wersją i commitem po tej integracji. Podstawa źródłowa: 632ebaa9, Test alpha.535. Migracja ustawień nie jest potrzebna, ponieważ korzystamy z istniejących pól polityki sesji.

## Szkic instrukcji / Draft user guide

PL: W sesji TIDAL NVDA+End czyta bieżący opis odtwarzania, w tym bitrate, kiedy źródło poda dane pozwalające go obliczyć. Spacja wstrzymuje lub wznawia materiał. Potwierdzenie głosowe zależy od ustawień komunikatów ogólnych i TIDAL pod Ctrl+Alt+Enter; błąd pozostaje słyszalny. Gdy nic nie gra, wybierz utwór z listy. W sesji Podcasty ta sama zasada potwierdzeń obejmuje odtwarzacz YouTube. Shift+Enter ustawia zaznaczony materiał jako następny.

EN: In TIDAL, NVDA+End reads the current playback details, including bitrate when the source provides enough information to calculate it. Space pauses or resumes playback. Its spoken confirmation follows the global and TIDAL message settings under Ctrl+Alt+Enter; errors remain audible. When nothing is playing, select a track from the list. The same confirmation setting applies to YouTube playback in Podcasts. Shift+Enter schedules the selected item to play next.


## Wynik integracji i wydania / Integration and release, 28.11.2026
Po poprawce GUI 40/40 testów ustawień sesji i 49/49 połączonych testów Spacji oraz presetów przeszło. Oba profile zbudowano, opublikowano i zainstalowano jako alpha.536 ze źródła `d9e11b74`; szczegóły w `RELEASE-ALPHA536-20261128-Test-Public.md`. Nie wykonano odbioru NVDA ani rzeczywistego TIDAL. English: Session policy tests passed; both profiles were built, published and installed. Live NVDA/TIDAL acceptance remains open.
