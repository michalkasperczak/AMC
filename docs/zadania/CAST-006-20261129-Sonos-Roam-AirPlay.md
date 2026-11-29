# CAST-006 — słyszalne AirPlay 2 na Sonos Roam 2

Data: 29.11.2026. Zakres: bieżące AMC wxPython, jeden sprawdzony odbiornik Sonos Roam 2 „Biuro”. Stan: poprawka źródłowa i fizyczny odsłuch z kodu źródłowego potwierdzone; build, instalacja, publikacja oraz odbiór interfejsu i NVDA otwarte.

## Decyzja i korekta użytkownika

Użytkownik wznowił pracę nad AirPlay po przygotowaniu Sonosa. Dwie próby z dotychczasowym PCM z zainstalowanego AMC Test alpha.539 były **niesłyszalne**, mimo że Sonos wskazywał AirPlay i odtwarzanie. To zastępuje wcześniejszy zapis „potwierdzenie słyszalności oczekuje” z pierwszego rekordu tej próby. Trzecia próba, z formatem ALAC w odizolowanym procesie, była słyszalna; użytkownik opisał jej tony jako ostre. Następnie użytkownik potwierdził słyszalność łagodnego tonu wysłanego **z poprawionego kodu źródłowego AMC**. Pierwsze dwa techniczne sukcesy PCM nie są więc dowodem naprawy; słyszalny ALAC jest nowym wynikiem nadrzędnym.

## Uzasadnienie i decyzje

- Obie próby PCM użyły rzeczywistego routera `MirrorAirPlayRouter` z zainstalowanego alpha.539. W drugim teście Sonos wskazywał źródło `AIRPLAY`, a proces pyatv odczytał niezerowe PCM i wysłał 1663 pakiety UDP. Tor nie zgłosił błędu. Użytkownik potwierdził ciszę.
- Sygnał WAV i MP3 z dokładnego polecenia FFmpeg sprawdzono lokalnie: 352480 niezerowych próbek źródła, 706282 niezerowe próbki po ponownym dekodowaniu MP3; FFmpeg zakończył kodem 0 i pustym stderr. Brak dźwięku nie wynikał z pustego pliku ani braku enkodera.
- Zgłoszenie pyatv #2915 opisuje ten sam objaw na Sonos Roam 2 i pyatv 0.18.0. Wskazuje, że Sonos akceptuje konfigurację AirPlay 2 z surowym PCM, lecz gra po negocjacji ALAC 44,1 kHz, stereo, 16 bitów i wysłaniu ramek ALAC. Jest to zgodne z lokalnymi wynikami, lecz samo zgłoszenie nie zastępuje własnego odsłuchu. [Zgłoszenie pyatv](https://github.com/postlund/pyatv/issues/2915)
https://github.com/postlund/pyatv/issues/2915
- Odizolowana próba przełączyła tylko testowy proces na ALAC (`ct=2`, `audioFormat=0x40000`), opakowała każdy blok 352 klatek stereo PCM w nieskompresowaną ramkę ALAC i wykonała kontrolę poprawności 1411-bajtowej ramki. Sonos przeszedł na `AIRPLAY`, otrzymał 1671 pakietów, a użytkownik usłyszał sygnał.
- Poprawka AMC działa tylko dla modelu `Roam 2`, rozpoznanego z jawnej informacji urządzenia pyatv. Wspólna klasa pyatv jest poprawiana raz w procesie, ale `ContextVar` ogranicza ALAC do zadania konkretnego strumienia; pozostałe odbiorniki zachowują dotychczasowe PCM. Kod wymaga przypiętego pyatv 0.18.0; inna wersja dla tego modelu daje czytelny błąd zamiast pozornego powodzenia. Poprawka dotyczy zarówno głównego, jak i dodatkowego AirPlay, bo oba używają tego samego routera strumienia.
- Głośność w pierwszej próbie spadła z 37 do domyślnej wartości pyatv 33 i została przywrócona do 37. Trzy następne próby użyły jawnie odczytanej bieżącej głośności 39 i jej nie zmieniły. Nie zmieniono ustawień Sonosa, Zapory Windows ani zainstalowanego AMC.

## Zmienione źródła i miejsca działania

Nowy `wxlite/amc_wx_lite/airplay_alac_compat.py` tworzy ramkę ALAC i ogranicza poprawkę do wybranego strumienia. `mirror_airplay.py` używa go w głównym i dodatkowym torze. `airplay_adapter.py` stosuje go także w jednorazowej próbie pliku. Nowy `wxlite/tests/test_airplay_alac_compat.py` sprawdza format, rozpoznanie modelu i izolację równoległych strumieni. Skróty, menu, paleta, pomoc i etykiety NVDA nie zmieniły się; ich dotychczasowy zakres pozostaje wspólny.

## Testy i wynik

- Sygnał testowy z zainstalowanego alpha.539, PCM: 2 próby technicznie ukończone, **obie niesłyszalne** według użytkownika.
- Odizolowany ALAC z niezmienionego runtime alpha.539: ramka 1411 bajtów i dokładne odtworzenie PCM w kontroli bitowej; 1671 pakietów, Sonos `PLAYING`/`AIRPLAY`, brak błędu, **sygnał słyszalny** według użytkownika.
- Poprawiony kod źródłowy w `work/HEOS-001-next-test`, uruchomiony z dołączonym runtime bez instalacji: 1671 pakietów, niezerowy PCM, Sonos `PLAYING`/`AIRPLAY`, moduł zgodności załadowany, brak błędu, **łagodny ton słyszalny** według użytkownika. Po obu próbach źródło Sonosa wróciło do wcześniejszego radia, głośność pozostała 39, nie pozostał proces FFmpeg ani Python.
- Celowane testy w przypiętym Pythonie wxPython 4.3.1: `python -m pytest -q -p no:cacheprovider -o pythonpath=wxlite wxlite/tests/test_airplay_alac_compat.py wxlite/tests/test_mirror_airplay_route.py wxlite/tests/test_mirror_airplay.py wxlite/tests/test_airplay_primary.py wxlite/tests/test_bundle_layout.py` — **84 zaliczone, 0 pominiętych**. Test pakietu sprawdza obecność modułu ALAC w obu profilach.
- `git diff --check` — bez błędów. Fizyczna próba ominęła widoczne okno AMC i NVDA, więc nie jest odbiorem skrótów ani fokusu. Nie uruchomiono jeszcze pełnego buildu, instalatora ani publikacji.

## Materiał do dokumentacji użytkownika

W AMC `Shift+C` wybiera jeden główny cel: komputer, Google Cast albo AirPlay. `Shift+M` wybiera dodatkowy odsłuch obok komputera. Na sprawdzonym Sonos Roam 2 „Biuro” poprawiony tor AirPlay 2 wysyła dźwięk przez ALAC; użytkownik usłyszał sygnał z kodu źródłowego. Wybór urządzenia odbywa się strzałkami i Enterem; Escape anuluje. Nie ogłaszać tej poprawki jako zainstalowanej przed wydaniem i aktualizacji. Główne `Shift+C` oraz odczyt NVDA na widocznym interfejsie nadal wymagają próby po instalacji.

## Znane ograniczenia i następny krok

Potwierdzony odbiornik to tylko Sonos Roam 2; nie ogłaszać naprawy dla wszystkich Sonosów, WiiM ani Denona. ALAC używa nieskompresowanych ramek, a źródło nadal przechodzi przez FFmpeg i może mieć opóźnienie. FFmpeg jest obecnie znajdowany w PATH z instalacji BlindRSS, co pozostaje ryzykiem pakowania. Wcześniejszy problem zmiany głośności w dodatkowym torze bez jawnego poziomu jest osobny. Odbiór fizycznego materiału w widocznym AMC, głównego `Shift+C`, dodatkowego `Shift+M` oraz NVDA pozostaje otwarty.

Następny krok: sprawdzić testy pakowania i profilów, przygotować spójne wydanie Test/Public z tej samej bazy, zweryfikować oba instalatory i opublikować zgodnie z istniejącą zgodą projektu. Lokalną instalację wykonywać tylko po odczytowej kontroli nagrywania i osobnym ustaleniu potrzeby próby w żywym AMC.

## Wersja i commit

Badana instalacja: AMC Test alpha.539, commit `77a9b814eac30afa715c8edf774e98fa0cf3ba7c`. Baza źródłowa poprawki: `codex/heos-next-test-20261123`, przed zmianą HEAD `6aa521a5d16885995cae80f9d57c824f53ccf7d6`, wersja źródeł alpha.541. Przygotowano wersję alpha.542 oraz workflow budowania Test/Public, który sprawdza pyatv 0.18.0 i obecność modułu ALAC w manifeście. Nowy commit, build, instalacja i publikacja: **jeszcze nie wykonane**.
