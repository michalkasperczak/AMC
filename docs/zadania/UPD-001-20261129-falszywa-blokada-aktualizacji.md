# UPD-001 — fałszywa blokada aktualizacji po nagraniu

Data: 29.11.2026. Dotyczy bieżącego AMC wxPython w profilach Test i Public. Stan: poprawka źródłowa, testy, build i publikacja alpha.543 potwierdzone; lokalna instalacja oraz odbiór NVDA jeszcze otwarte.

## Zgłoszenie i dowody

Użytkownik zgłosił, że AMC czasem odmawia aktualizacji z powodu nagrywania, choć nagranie już się zakończyło. To koryguje wcześniejsze założenie z zadań RADIO-MONITOR i PLIKI z 29.11.2026, według którego każda późniejsza odmowa w chronionym oknie oznacza jeszcze trwające nagranie lub potrzebną ochronę harmonogramu.

Zainstalowany AMC Test alpha.539 nadal działał. Jego prywatny dziennik wskazał odmowy o 19:38 i 19:55 czasu polskiego: `ApplicationUpdateRecordingError: Trwa okno zaplanowanego nagrywania`. To błąd bramki w interfejsie przed uruchomieniem instalatora, a nie dowód aktywnego nagrania. Odczyt historii pokazał niedawne zakończenia nagrań; nie ujawniono nazw stacji ani ścieżek. Nie zamykano działających profili AMC ani nie zmieniano harmonogramów.

## Przyczyna i zmiana

Host ustawiał `updateProtectedUntilUtcTicks` na planowany koniec zaplanowanego nagrania plus dwie minuty. Po wcześniejszym zakończeniu zadania usuwał je z listy aktywnych, ale nadal raportował dawny czas ochrony. Python traktował samo przyszłe `updateProtectedUntilUtcTicks` jako blokadę, więc wielogodzinny plan mógł blokować aktualizację przez resztę pierwotnego okna.

`LiteRadioRecordingCoordinator.Schedules.cs` raportuje czas ochrony tylko, gdy istnieje aktywne zaplanowane zadanie. `application_update.py` opiera decyzję na świeżej liście aktywnych zadań i rzeczywistych terminach harmonogramu, nie na starym czasie po zakończeniu. Ochrona pozostaje podczas aktywnego nagrywania, przerw między segmentami oraz w pięciu minutach przed następnym terminem i do dwóch minut po planowym końcu. Zamknięcie AMC i aktualizator nadal sprawdzają żywy stan nagrywania i procesów przed podmianą plików.

Nie zmieniono skrótów ani nazw poleceń. Istniejące komunikaty o nagrywaniu, harmonogramie, odmowie zamknięcia i błędzie aktualizacji pozostają; po zakończeniu nagrania nie powinny być wywoływane przez przestarzały czas ochrony. Nie potrzeba migracji danych.

## Testy i ograniczenia

- `python -m pytest -q -p no:cacheprovider -o pythonpath=wxlite wxlite/tests/test_application_updates.py wxlite/tests/test_radio_schedules.py` — 35 zaliczonych, 0 pominiętych. Regresja obejmuje przyszły, przestarzały `updateProtectedUntilUtcTicks` bez aktywnego zadania oraz nadal czynne zadanie i bieżące okno harmonogramu.
- `dotnet run --project tests/AccessibleMediaController.LiteHost.HandlerTests/AccessibleMediaController.LiteHost.HandlerTests.csproj -c Release -p:NuGetAudit=false` — zaliczony. Nowy test odtwarza dawny czas ochrony bez aktywnego zadania i sprawdza stan raportowany przez host.
- Build GitHub Actions [46299926162](https://github.com/michalkasperczak/AMC/actions/runs/46299926162) zaliczony w Test i Public. Sprawdzono wersję, runtime, profile, poprawkę AirPlay z alpha.542, uruchomienie paczek i instalatory.
https://github.com/michalkasperczak/AMC/actions/runs/46299926162
- Publikacja [46300621914](https://github.com/michalkasperczak/AMC/actions/runs/46300621914) zaliczona w obu profilach. Niezależny odczyt GitHub potwierdził po cztery zasoby `uploaded`, tagi wskazujące źródłowy commit `8116bbfbf7efd6809819c67f5f1d01c6462bd05e`, zgodne rozmiary i SHA-256, Test jako prerelease i Public jako `releases/latest`.
https://github.com/michalkasperczak/AMC/actions/runs/46300621914
- Pełne wydania pobrano do `D:\Projekty Codex\AMC - aktualizacja alpha.543\Test` i `D:\Projekty Codex\AMC - aktualizacja alpha.543\Public`. Lokalne pliki mają po cztery zasoby, zgodne SHA-256 i manifesty aktualizatora z właściwym tagiem, profilem, kanałem i commitem. Instrukcja użycia pełnego instalatora znajduje się w `D:\Projekty Codex\AMC - aktualizacja alpha.543\INSTRUKCJA-aktualizacji.txt`.
- Nie wykonano jeszcze instalacji ani próby aktualizacji z widocznego AMC i NVDA. Bieżąca instalacja alpha.539 ma starą bramkę i może nadal odmówić automatycznej aktualizacji. Ręczne, zwykłe zamknięcie AMC sprawdza faktyczny licznik nagrań, ale nie było wykonywane podczas tego zadania.

## Wersja i dalszy odbiór

Źródło przed poprawką: commit `cdf24e84f1323c6ef98d9bf28a480c0d20da78d9`, wersja alpha.542. Źródła alpha.543: `8116bbfbf7efd6809819c67f5f1d01c6462bd05e`; workflow publikacji: `2f7b7519`. Test: `test-2026.11.29.2018`, instalator 214665328 bajtów, SHA-256 `885aedfd2e217c91bdf7842988f1eae51ac2ebdb4b3b04d983a6e4c45d241c6b`. Public: `public-2026.11.29.2017`, instalator 134106895 bajtów, SHA-256 `2757d545acdcff3b0e092f00e891c9b7a1ff1022dfb7a6b83d4dad29a597ab0c`. Build i wydania wykonane; instalacja niewykonana. Odbiór po bezpiecznej aktualizacji: zakończyć nagranie przed planowanym końcem, sprawdzić brak aktywnego nagrania, ponowić aktualizację i potwierdzić działanie obu profili. Osobno sprawdzić odmowę w czasie naprawdę trwającego nagrania oraz na krótko przed terminem z harmonogramu, łącznie z komunikatem NVDA i powrotem fokusu.
