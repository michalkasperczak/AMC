# CAST-006 — słyszalne AirPlay 2 na Sonos Roam 2

Data: 29.11.2026. Zakres: bieżące AMC wxPython, jeden sprawdzony odbiornik Sonos Roam 2 „Biuro”. Stan: poprawka źródłowa, fizyczny odsłuch z kodu źródłowego, build Test/Public i publikacja potwierdzone; lokalna instalacja oraz odbiór interfejsu i NVDA otwarte.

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
- `git diff --check` — bez błędów. Fizyczna próba ominęła widoczne okno AMC i NVDA, więc nie jest odbiorem skrótów ani fokusu.
- GitHub Actions build [46292332145](https://github.com/michalkasperczak/AMC/actions/runs/46292332145): Test i Public zakończone sukcesem. Sprawdzono wersję źródeł, przypięte pyatv 0.18.0, obecność modułu ALAC w obu manifestach paczek, uruchomienie kandydatów, profile oraz integralność instalatorów.
https://github.com/michalkasperczak/AMC/actions/runs/46292332145
- Pierwsza próba publikacji [46293093956](https://github.com/michalkasperczak/AMC/actions/runs/46293093956) zatrzymała się przed wysłaniem plików: workflow oczekiwał manifestu aktualizacji wewnątrz artefaktu buildu, choć wcześniejsze wydania tworzyły go dopiero w fazie wydania. Oba szkice pozostały niepubliczne i puste. Poprawiono workflow, użyto `Publish-AMCRelease.ps1` bez `-Publish` do wytworzenia manifestu z pliku integralności. Lokalna sucha próba dla Public potwierdziła tag, kanał `stable`, commit i SHA-256. Ponowna publikacja [46293478925](https://github.com/michalkasperczak/AMC/actions/runs/46293478925) zakończyła się sukcesem w obu profilach.
https://github.com/michalkasperczak/AMC/actions/runs/46293093956
https://github.com/michalkasperczak/AMC/actions/runs/46293478925
- Niezależny odczyt GitHub potwierdził oba wydania `draft=false`, po cztery pliki `uploaded`, zgodne z buildem nazwy, rozmiary i SHA-256 instalatorów oraz tagi wskazujące commit źródeł `5fc5aeab4128b2bbdc28aecbd9989b1a723cbc49`. Test jest prerelease, Public nie jest prerelease i endpoint `releases/latest` wskazuje Public alpha.542.
- Opublikowane manifesty aktualizatora pobrano ponownie i porównano ich SHA-256 z zasobami GitHub. Oba mają wersję alpha.542, właściwy tag i commit źródeł; Test ma kanał `test`, Public `stable`. Rozmiary i SHA-256 instalatorów w manifestach zgadzają się z instalatorami na GitHub.

## Materiał do dokumentacji użytkownika

W AMC `Shift+C` wybiera jeden główny cel: komputer, Google Cast albo AirPlay. `Shift+M` wybiera dodatkowy odsłuch obok komputera. Na sprawdzonym Sonos Roam 2 „Biuro” poprawiony tor AirPlay 2 wysyła dźwięk przez ALAC; użytkownik usłyszał sygnał z kodu źródłowego. Wybór urządzenia odbywa się strzałkami i Enterem; Escape anuluje. Nie ogłaszać tej poprawki jako zainstalowanej przed lokalną aktualizacją. Główne `Shift+C` oraz odczyt NVDA na widocznym interfejsie nadal wymagają próby po instalacji. [Szkic poradnika i listy zmian](CAST-006-20261129-szkic-poradnika-i-zmian.md) wymaga korekty i zatwierdzenia użytkownika; nie został opublikowany jako poradnik.

## Znane ograniczenia i następny krok

Potwierdzony odbiornik to tylko Sonos Roam 2; nie ogłaszać naprawy dla wszystkich Sonosów, WiiM ani Denona. ALAC używa nieskompresowanych ramek, a źródło nadal przechodzi przez FFmpeg i może mieć opóźnienie. FFmpeg jest obecnie znajdowany w PATH z instalacji BlindRSS, co pozostaje ryzykiem pakowania. Wcześniejszy problem zmiany głośności w dodatkowym torze bez jawnego poziomu jest osobny. Odbiór fizycznego materiału w widocznym AMC, głównego `Shift+C`, dodatkowego `Shift+M` oraz NVDA pozostaje otwarty.

Następny krok: lokalną instalację wykonywać tylko po odczytowej kontroli nagrywania i osobnym ustaleniu potrzeby próby w żywym AMC. Następnie sprawdzić rzeczywisty materiał w głównym `Shift+C` i dodatkowym `Shift+M`, komunikaty NVDA i powrót fokusu.

## Wersja i commit

Badana instalacja: AMC Test alpha.539, commit `77a9b814eac30afa715c8edf774e98fa0cf3ba7c`. Baza źródłowa poprawki: `codex/heos-next-test-20261123`, przed zmianą HEAD `6aa521a5d16885995cae80f9d57c824f53ccf7d6`, wersja źródeł alpha.541. Źródła alpha.542: commit `5fc5aeab4128b2bbdc28aecbd9989b1a723cbc49`. Workflow publikacji po poprawce: `96f9fe7d`. Build: 46292332145; publikacja: 46293478925. Test: `test-2026.11.29.1857`, instalator 214652261 bajtów, SHA-256 `7331daebb154eabc9d097b18775aaed1c9592f003a2170a8d99b2f0bb9affec4`. Public: `public-2026.11.29.1857`, instalator 134090293 bajty, SHA-256 `2b97c666b5f86e817b3ec6a4e8385628656621a4b3f4e53eac3f0850ca6c45d4`. Oba wydania opublikowane; lokalna instalacja **niewykonana**.

## Korekta z 29.11.2026, po godzinie 20:38

Powyższy zapis o niewykonanej instalacji opisuje stan wydania alpha.542 i zostaje zastąpiony dla bieżących profili: źródła AirPlay weszły również do kolejnego wydania alpha.543, które zainstalowano lokalnie w Test i Public. Manifesty obu instalacji wskazują commit źródeł `8116bbfbf7efd6809819c67f5f1d01c6462bd05e`. Użytkownik potwierdził, że aktualizacja się udała i odsłuch działa lepiej. Próba rzeczywistego materiału przez Sonos z widocznego AMC oraz odczyt NVDA poleceń `Shift+C` i `Shift+M` pozostają otwarte.

## Kontynuacja 30.11.2026 — składnik FFmpeg i odbiornik „Biuro”

Użytkownik ponownie przygotował Sonos Roam 2 „Biuro” w tej samej sieci Wi-Fi. Diagnostyka wykryła odbiornik RAOP jako `Biuro`, model `Roam 2`, obok Denona i WiiM. Lokalny interfejs Sonosa odpowiadał, a port AirPlay był osiągalny. Sygnał 220 Hz o małej amplitudzie wysyłany z kodu źródłowego nie rozpoczął odtwarzania: pyatv zakończył etap RTSP `SETUP` przez `TimeoutError`. Jednorazowa próba rzeczywistym routerem `MirrorAirPlayRouter` z FFmpeg również zakończyła się błędem startu. Po próbach Sonos był `STOPPED`, głośność wynosiła 25; radio nie zostało uruchomione. Fizyczna słyszalność z 29.11 pozostaje ważnym wcześniejszym wynikiem, lecz nie potwierdza działania w obecnym stanie odbiornika.

Korekta diagnozy z tego samego dnia: adres `.183` pokazany w URI RTSP jest adresem **komputera**, nie starym adresem Sonosa. Wstępną hipotezę o nieaktualnym adresie urządzenia wycofano; chwilowa zmiana skanowania po identyfikatorze została usunięta z kodu. Sonos miał adres `.112`. Brak odpowiedzi na `SETUP` pozostaje do wyjaśnienia po ponownym uruchomieniu głośnika. Nie zmieniano jego ustawień ani zapory.

Niezależna poprawka źródłowa kieruje oba tory AirPlay (`Shift+C` główny i `Shift+M` dodatkowy) do FFmpeg aktywowanego przez AMC. `airplay_ffmpeg.py` odczytuje manifest komponentu z lokalnego katalogu AMC, sprawdza, czy plik `ffmpeg.exe` pozostaje wewnątrz tego katalogu, a dla starszych instalacji zachowuje dotychczasowe wyszukiwanie w `PATH`. Usuwa to zależność bieżącej instalacji od kopii FFmpeg dostarczonej przez BlindRSS. Przy braku składnika oba wejścia używają tego samego komunikatu użytkownika: „AirPlay wymaga dostępnego składnika FFmpeg.” Nazwy odbiorników i skróty nie uległy zmianie; model nie wystawia technicznych ścieżek NVDA.

Kontrola lokalnej instalacji znalazła aktywny komponent AMC i potwierdziła dostępność kodera MP3 w jego `ffmpeg.exe`. Testy: `PYTHONPATH=wxlite python -m pytest -q -p no:cacheprovider` dla `test_airplay_ffmpeg.py`, `test_bundle_layout.py`, `test_airplay_alac_compat.py`, `test_airplay_primary.py`, `test_mirror_airplay_route.py`, `test_network_primary_selection.py` i `test_mirror_airplay.py` — **100 zaliczonych**. Test pakowania sprawdza nowy moduł w Test i Public. To potwierdza źródła i komponent, ale nie jest buildem, instalacją ani odbiorem dźwięku. Bazą zmian jest commit `1d1d74cc` w wersji źródeł alpha.545; commit i wydanie tej poprawki zostaną odnotowane osobno.

Otwarty odbiór: po ponownym uruchomieniu Sonosa sprawdzić łagodny sygnał, potem rzeczywisty materiał w widocznym AMC Test, główny `Shift+C`, dodatkowy `Shift+M`, komunikaty NVDA, anulowanie, powrót fokusu i ponowne otwarcie. Szkic poradnika wymaga aktualizacji i akceptacji po udanym teście; nie jest publikowany automatycznie.

## Korekta 30.11.2026 po 20:20 — ograniczenie sieciowe testów

Ten wynik zastępuje powyższą hipotezę o odmowie Sonosa na etapie `SETUP`: próby Sonosa i pierwsze próby WiiM działały w ograniczonym środowisku wykonawczym. Nawet przy włączonym dostępie sieciowym wykrywanie, TCP i parowanie przechodziły, lecz oba odbiorniki nie odpowiadały na RTSP `SETUP`. Odpowiedzi parowania WiiM M2 i M4 nie zawierały kodu błędu ani opóźnienia; znany błąd pyatv polegający na zignorowaniu takiego kodu nie został w tej próbie potwierdzony. Na WiiM użytkownik potwierdził ciszę w teście ograniczonym.

Ta sama pięciosekundowa próba z właściwym `MirrorAirPlayRouter` i komponentem FFmpeg AMC uruchomiona **poza ograniczeniem sieciowym** na WiiM Pro Plus zakończyła się `route-enabled` oraz `route-error None`; połączenie zostało zamknięte. Potwierdzenie słyszalności przez użytkownika jest jeszcze otwarte. Sonos nie został ponownie sprawdzony poza ograniczeniem, więc nowy wynik WiiM nie dowodzi jego bieżącej słyszalności. Nie uruchomiono radia ani nie zmieniono głośności WiiM. Źródła FFmpeg są w commicie `f61701cae5c02a0d77f9a081bed8deaae88141ad`, wysłanym na istniejącą gałąź rozwojową GitHuba; nie przygotowano ani nie opublikowano nowego instalatora.

Użytkownik potwierdził ciszę po technicznie udanej próbie WiiM w dotychczasowym formacie PCM. Jednorazowe wymuszenie ALAC dla WiiM, bez zmiany kodu produkcyjnego i bez zmiany głośności, ukończyło pięciosekundowy strumień bez błędu. Potwierdzenie słyszalności ALAC jest otwarte. Próba kontrolna w Apple Music dla Windows nie doszła do skutku, ponieważ aplikacja nie działała u użytkownika; nie diagnozowano jej w ramach zadania AMC.

## Stan ekosystemu 30.11.2026 — obserwacja

Apple dokumentuje wybór głośników AirPlay w Apple Music i iTunes dla Windows; WiiM wymienia Pro Plus wśród odbiorników AirPlay 2. To potwierdza rzeczywiste wsparcie wysyłania z Windows w aplikacjach Apple, ale nie jest gwarancją dla każdego niezależnego programu. Dokumentacja pyatv określa RAOP jako wczesne wsparcie strumieniowania i wymienia ograniczenia sterowania, stanu oraz połączeń. Projekt WinPlay deklaruje natywny nadajnik AirPlay 2 dla Windows, lecz wydanie 0.1.1 wycofało nowszą wersję 0.2.0 z powodu regresji dźwięku; nie testowano go i nie przenoszono kodu. Airfoil dla Windows jest wycofany. Wniosek dla AMC: utrzymać weryfikowalny tor pyatv/ALAC i sprawdzić na dwóch odbiornikach oraz w widocznym interfejsie, zanim rozszerzymy obietnicę kompatybilności lub wydamy zmianę dla Public.

- Apple Music Windows: [wybór głośnika AirPlay](https://support.apple.com/en-bw/guide/music-windows/musa3fedf052/windows) — https://support.apple.com/en-bw/guide/music-windows/musa3fedf052/windows
- WiiM: [lista modeli AirPlay 2](https://faq.wiimhome.com/en/support/solutions/articles/72000638845-list-of-wiim-devices-supporting-airplay-2) — https://faq.wiimhome.com/en/support/solutions/articles/72000638845-list-of-wiim-devices-supporting-airplay-2
- pyatv: [funkcje i ograniczenia RAOP](https://pyatv.dev/documentation/supported_features/) — https://pyatv.dev/documentation/supported_features/
- WinPlay: [wydanie 0.1.1 i informacja o wycofaniu 0.2.0](https://github.com/dineshdhotrad/WinPlay/releases/tag/v0.1.1) — https://github.com/dineshdhotrad/WinPlay/releases/tag/v0.1.1
- Airfoil: [wycofanie wersji Windows](https://rogueamoeba.com/airfoil/windows/) — https://rogueamoeba.com/airfoil/windows/
