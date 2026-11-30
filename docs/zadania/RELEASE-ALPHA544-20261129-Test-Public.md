# AMC alpha.544 — Test i Public

Data: 29.11.2026. Bieżąca aplikacja wxPython. Źródła zmian: `decf9476e4a7e9e93408493d0103e8c89aa585f5`; workflow publikacji: `b4d63cc041f1992138c050f7723089dbb8cfe03b`.

## Zakres i zapobieganie regresji

Okno odsłuchu trwającego nagrania respektuje ustawienia mowy Radia i nie przepisuje co sekundę wartości suwaka pod fokusem NVDA. Pauza, prędkość, głośność i skoki mają oddzielne bramki. Preset 10 ma lokalną zapasową drogę dla Ctrl+Shift+0 zajętego w Windows; stary zapis typu odcinka Podcastów działa bez migracji. Wydanie obejmuje też wcześniejsze poprawki AirPlay Sonos Roam 2 oraz bramki aktualizacji po nagraniu z alpha.543. Przyczyny i miejsca kodu są opisane w kartach RADIO-MONITOR, PRESET, CAST-006 i UPD-001.

Regresja mowy wynikała z pominięcia ustawień w nowym dialogu oraz bezczynnego odświeżania kontrolki mającej fokus. Testy obejmują teraz wyłączone i włączone komunikaty każdego działania, skupiony suwak, początkowy fokus, skróty i mapowanie poleceń. Testy presetów obejmują historyczny typ odcinka, zajęty skrót, przytrzymanie klawiszy, pole filtra, pomoc klawiatury i nieaktywne okno.

Nie zmieniono skrótów, nazw ani dostępności poleceń w menu, pomocy i palecie; nie jest potrzebna migracja danych. Rzeczywisty odbiór klawiatury i NVDA pozostaje konieczny.

## Wyniki i odrębne etapy

- Źródła: `python -m pytest -q -p no:cacheprovider -o pythonpath=wxlite wxlite/tests/test_gui_logic.py wxlite/tests/test_podcast_presets.py wxlite/tests/test_radio_recording.py wxlite/tests/test_youtube_video_download_contract.py` — 139 zaliczonych, 0 pominiętych. `git diff --cached --check` bez błędów. Szerszy, wcześniejszy zestaw z `test_transport_parity.py` miał dwa starsze niepowodzenia opisane w karcie RADIO-MONITOR; nie ogłaszamy pełnej zielonej regresji.
- Build: GitHub Actions `46307698056` — obie kompilacje zakończone `success`, dokładnie z commita źródeł. Instalatory pobrano z artefaktów do `D:\Projekty Codex\AMC - aktualizacja alpha.544`.
- Publikacja: GitHub Actions `46308549077` — oba zadania `success`. Niezależny odczyt wydań potwierdził dokładny commit, cztery zasoby w stanie `uploaded` w każdym profilu, rozmiary i SHA-256. Test jest prerelease, Public jest najnowszym wydaniem stabilnym.
- Test: `test-2026.11.29.2141`, `AMC-Test-2026-11-29-2141.exe`, 214666673 bajtów, SHA-256 `7cddba4ef9ccf5b3949b7bd984c085189e87aa769abebcc0bb96c07ab858b211`.
- Public: `public-2026.11.29.2141`, `AMC-Public-2026-11-29-2141.exe`, 134106515 bajtów, SHA-256 `5baa5bc8e3174ece6eb3022ef1367ce14efba25c4d2c80f419965fb38e4f24de`.
- Instalacja Public: bieżąca lista nagrań była pusta; aplikację zamknięto zwykłą ścieżką, potwierdzono brak procesów tego profilu. Instalator zwrócił kod 0. Manifest w `D:\Projekty Codex\AMC Public` wskazuje profil `public`, alpha.544, commit źródeł i etykietę 29.11.2026, 21:41. Uruchomiono `AMC.exe`; jedno drzewo procesów `AMC.exe` → `runtime\python.exe` → `host\amc_lite_host.exe` i okno `AMC Public — 29.11.2026, 21:41` zostały potwierdzone.
- Instalacja Test: jeszcze niewykonana. Dziennik potwierdził start rzeczywistych nagrań o 22:00; zapisane niedzielne plany od tej godziny trwają 180 i 240 minut. Test pozostaje na alpha.543, aby nie przerwać plików. Przed instalacją ponownie sprawdzić brak aktywnych nagrań i bliskich terminów; najwcześniej po zakończeniu czterogodzinnego zadania i okresu ochrony, około 02:02 dnia 30.11.2026, jeśli nie ma następnego terminu. Odbiór NVDA po instalacji obu profili pozostaje otwarty.

## Korekta użytkownika z 29.11.2026, 22:16

Użytkownik wskazał, że obecna praca dotyczy AMC Test i nie uruchamiał samodzielnie Public. To zastępuje wcześniejszą decyzję asystenta, by po opublikowaniu alpha.544 instalować i uruchamiać oba profile. Asystent uruchomił Public o 21:53 w celu weryfikacji instalacji; było to zbędne w aktualnym zakresie. Public był cichy bezpośrednio po starcie. Później odtwarzał stację Emaus. Zapisany radiowy preset 0 wskazuje właśnie Emaus, a Public był na pierwszym planie po uruchomieniu, więc przypadkowe wywołanie tego presetu w Public jest prawdopodobnym wyjaśnieniem. Nie ma jednak dziennika fizycznego naciśnięcia klawiszy i nie wolno tego przedstawiać jako pewnika.

O 22:00, przy uruchomionych obu profilach, dziennik zanotował po dwa starty każdego z dwóch zaplanowanych nagrań. O 22:15 dwa nagrania zakończyły się i w folderze OneDrive pojawił się piętnastominutowy plik. O 22:16 Public nie miał już procesów; Test nadal działał, a w katalogu staging były niepuste pliki nowych nagrań. Nie zamykano Test ani nie usuwano plików. Nie uruchamiać ani nie instalować Public ponownie w tym zadaniu bez nowej prośby użytkownika. Dalsze poprawki i odbiór wykonywać w Test, po zakończeniu jego nagrań.

## Odbiór z NVDA

Sprawdzić w Test i Public: otwarcie odsłuchu trwającego nagrania, stabilny fokus na przycisku, ciszę podczas bezczynnego odświeżania, Spację, Shift+przecinek i Shift+kropkę, skoki i głośność przy obecnych ustawieniach mowy; potem jawne pytanie o czas i fokus po zamknięciu. W Radiu nacisnąć fizyczne Ctrl+Shift+0 na laptopie, a w Podcastach Ctrl+Shift+6 z historycznym presetem. Nie wykonywać testu odsłuchu przez uruchomienie sztucznego nagrania w czasie chronionego harmonogramu.

## Zlecenie nocnej aktualizacji Test — 29.11.2026, 23:44

Użytkownik zlecił automatyczną lokalną aktualizację po 02:00 i wyraźnie zakazał uruchamiania radia. To jest osobna zgoda na instalację, mimo wcześniejszej ogólnej zasady samodzielnego aktualizowania. Dotyczy wyłącznie AMC Test; Public pozostaje poza zakresem.

- Stan przed zadaniem: Test ma `0.1.0-alpha.543`, źródła `8116bbfbf7efd6809819c67f5f1d01c6462bd05e`; instalator `AMC-Test-2026-11-29-2141.exe` ma 214666673 bajtów i SHA-256 `7cddba4ef9ccf5b3949b7bd984c085189e87aa769abebcc0bb96c07ab858b211` dla `0.1.0-alpha.544`, źródeł `decf9476e4a7e9e93408493d0103e8c89aa585f5`. W katalogu staging były świeże, niepuste pliki nagrań.
- Windows Task Scheduler: jednorazowe zadanie `AMC-Test-alpha544-nocna-aktualizacja` o 30.11.2026 02:15, interaktywne konto użytkownika, wybudzenie i start po pominiętym terminie. Skrypt: `D:\Projekty Codex\AMC - aktualizacja alpha.544\Nocna\Update-AMCTest-AfterRecording.ps1`; dziennik: `D:\Projekty Codex\AMC - aktualizacja alpha.544\Nocna\wynik-aktualizacji.log`.
- Skrypt sprawdza profil, starą i nową wersję, metadane oraz SHA-256 instalatora. Świeży plik nagrania odracza próbę o 10 minut. Aktualizator z kopii poza katalogiem instalacji prosi o zwykłe zamknięcie i odstępuje, jeżeli AMC albo jego składnik nadal działa; nie wymusza przerwania nagrania. Ponawia odmowę do 05:15. Instalator i dane użytkownika zostają na dysku.
- Aktualizator jest wywołany bez `--launch` i bez usuwania instalatora. Po sukcesie skrypt weryfikuje manifest i uruchamia zwykłe `AMC.exe` z `AMC_POST_UPDATE_RESUME=0`, bez przełącznika wznawiania. Zwykły start aplikacji nie wywołuje `play_station`; wznowienie radia w kodzie wymaga `AMC_POST_UPDATE_RESUME=1`. Nie wydaje się żadnego polecenia odtwarzania ani nie uruchamia Public.
- Próba odczytowa `-DryRun` w systemowym Windows PowerShell: kod 0, prawidłowe pliki, wykryte świeże nagrania, brak zamknięcia AMC. Task Scheduler potwierdził stan Ready i następny termin 30.11.2026 02:15. To potwierdza zaplanowanie, nie instalację; wynik instalacji, działająca wersja i odbiór NVDA wymagają późniejszego sprawdzenia. Migracja danych nie jest wymagana.

## Wynik nocnej aktualizacji — 30.11.2026

Dziennik zapisał start zadania o 02:15:01, kod aktualizatora 0 o 02:16:28 i zwykły start AMC Test bez opcji przywracania radia. Odczyt manifestu po zadaniu potwierdził `0.1.0-alpha.544`, profil `test` i źródła `decf9476e4a7e9e93408493d0103e8c89aa585f5`. Proces `runtime\python.exe` wystartował o 02:16:29, host o 02:16:34, a tytuł okna brzmi `AMC Test — 29.11.2026, 21:41`. Procesy Public nie były uruchomione. Skrypt nie wydał polecenia odtwarzania; nie jest to pomiar rzeczywistego wyjścia audio. Odbiór zachowania skrótów i mowy NVDA pozostaje otwarty.
