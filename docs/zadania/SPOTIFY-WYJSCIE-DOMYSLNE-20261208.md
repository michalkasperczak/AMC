# AMC alpha.556 — domyślne wyjście Windows w Spotify

## Status

Poprawka w silniku Spotify Web Playback SDK używanym przez AMC.

## Materiał do dokumentacji użytkownika

Jeśli wybrane wyjście audio w Spotify jest niedostępne, AMC sam używa
domyślnego urządzenia audio Windows. Dotyczy to zarówno uruchamiania utworu,
jak i odłączenia urządzenia podczas odtwarzania. Po udanym przełączeniu
czytnik otrzymuje „Wybrane urządzenie Spotify jest niedostępne. Spotify
przełącza na domyślne urządzenie audio Windows”. Shift+A na liście Spotify
nadal pozwala wybrać urządzenie dla tej sesji. Zachowanie jest takie samo w AMC
Test i AMC Public, gdy Spotify używa odtwarzacza Chrome.

## Uzasadnienie i decyzje

8.12.2026 aktywna kopia Test z 6 grudnia przy czterech próbach zgłosiła
niedostępność wybranego wyjścia przed właściwą próbą odtworzenia. Windows
zgłosił brak obecności urządzenia zapamiętanego w profilu Spotify. Cofnięcie
do domyślnego wyjścia następuje teraz zarówno na etapie uruchamiania, jak i
po powiadomieniu Windows o zmianie dostępności urządzeń. Bieżące przełączenie
nie zmienia zapisanej preferencji użytkownika. Nie trzeba migrować ustawień.

## Testy i wynik

Lokalna kompilacja hosta i programu testowego dała 0 ostrzeżeń i 0 błędów.
Trzy scenariusze przeszły: brak wyjścia przy starcie, odrzucenie nazwanego
wyjścia przez Chrome i jego utrata podczas odtwarzania. Testy używają atrap
urządzeń i wyboru wyjścia. Nie uruchamiają Chrome ani konta Spotify.

```powershell
dotnet build 'tests/AccessibleMediaController.LiteHost.HandlerTests/AccessibleMediaController.LiteHost.HandlerTests.csproj' --artifacts-path 'C:/Users/micha/Documents/Codex/2026-12-08/a/work/amc-spotify-output-build' --source 'D:/Projekty Codex/AMC - zależności/nuget-offline-source' -p:NuGetAudit=false --nologo -v:minimal
dotnet 'C:/Users/micha/Documents/Codex/2026-12-08/a/work/amc-spotify-output-build/bin/AccessibleMediaController.LiteHost.HandlerTests/debug/amc_lite_host_handler_tests.dll' --spotify-output-fallback
```

27 celowanych testów Pythona przeszło bez otwierania okien, w tym odczyt
przełączenia Spotify i brak ingerencji zdarzenia w stan odtwarzania Radia.

```powershell
& 'D:/Projekty Codex/AMC - zależności/python-test-envs/wxpython-4.3.1-cp314/Scripts/python.exe' -B -m pytest -q --tb=short -p no:cacheprovider --basetemp 'C:/Users/micha/Documents/Codex/2026-12-08/a/work/amc-spotify-output-pytest-final' wxlite/tests/test_tempo_notice.py wxlite/tests/test_amc_interface_contract.py wxlite/tests/test_amc_schedule_alpha555.py
```

Wyniki pakowania i publikacji mają osobny raport wydania.

## Znane ograniczenia

Odbiór na prawdziwym urządzeniu i z NVDA pozostaje otwarty. Eksperymentalny
tryb Soloist posiada osobne wyjście. Ta zmiana dotyczy ścieżki Chrome
odpowiedzialnej za zgłoszony błąd.

## Wersja i commit

Kandydat techniczny 0.1.0-alpha.556, baza wydania alpha.555 (a6cda6f2).

## Szkic listy zmian

- Spotify używa domyślnego urządzenia audio Windows, gdy wybrane wyjście
  jest niedostępne. AMC informuje o przełączeniu.
