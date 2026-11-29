# AMC Test i Public alpha.538 — odsłuch, fokus i menu

Data publikacji: 29.11.2026 (etykieta budowy 28.11.2026, 23:53 czasu polskiego). Wersja `0.1.0-alpha.538`. Źródło obu instalatorów: `5c91b42a8f6c0f50bb0993ff5abea72ffbf599b0`. Commit pomocniczego workflow publikacji: `cab4449513db7a93001d67d30e83d8397dedc748`; nie zmienia zawartości instalatorów.

## Zachowanie / Behavior

- Odsłuch nagrania: Ctrl+Shift+E/R/T odczytuje czas miniony, pozostały w buforze i całkowitą długość dostępnego fragmentu. Shift+przecinek/kropka zmienia prędkość także przy znakach tłumaczonych przez Windows. Szybkie kolejne strzałki sumują skoki 10/30/60 sekund zgodnie ze zwykłym odtwarzaczem. Po błędzie oczekujący skok jest czyszczony. Odsłuch nie zmienia toru zapisu nagrania.
- Podcasty i YouTube: po Ctrl+D końcowe odświeżenie listy zachowuje rzeczywiście sfokusowany wiersz, również przy wielokrotnym zaznaczeniu i filtrze. Komunikat wyniku pobierania pozostaje.
- Menu kontekstowe listy: najpierw odtwarzanie/otwarcie, potem kolejka, Ulubione, Biblioteka, playlista i preset, dalej kopiowanie oraz informacje. „Przekaż do oryginalnego TIDALa” występuje tylko w menu kontekstowym odpowiedniego utworu TIDAL, nie w Podcastach/YouTube ani pełnej pomocy.
- Poprawki wspólne są w obu profilach; Apple Music i HEOS pozostają tylko w Test. AirPlay odłożono do osobnej próby z użytkownikiem. Nie ma migracji profilu.

English: Recording monitor key handling and rapid seeks, native podcast download focus, and contextual menu ordering were corrected in both profiles. The original TIDAL option is limited to an eligible TIDAL track. Apple Music and HEOS remain Test-only. Live NVDA and AirPlay acceptance remain open.

## Testy i wydanie / Evidence

- Moduły celowane: pobieranie Podcastów 11/11, odsłuch nagrania 66/66, menu 7/7, presety i profile 55/55. `compileall` zmienionych modułów i `git diff --check` przeszły.
- Rozszerzona regresja komend, menu, presetów, Podcastów i odsłuchu: 302 zaliczone, 1 stary błąd testu opisów ustawień, 6 wyłączonych znanych starych błędów testów. Trzy pełne moduły menu/TIDAL/Apple: obecnie 77 zaliczonych, 6 niezaliczonych; na bazowym commicie przed zmianą było 73 zaliczone, 8 niezaliczonych. Te same 6 niepowodzeń były już w bazie; nie zostały uznane za regresję ani ukryte jako pełna zielona bramka.
- GitHub Actions build `46198730011`: dwa zadania `success`, z dokładnego commitu źródeł; manifesty profili, wersja, skan sekretów, kompilator i integralność instalatorów sprawdzone. Manifesty kanałów przeszły projektowy parser aktualizatora.
- GitHub Actions publish `46199572515`: dwa zadania `success`. Test ma `prerelease=true`, Public `prerelease=false` i jest `releases/latest`. Oba tagi wskazują commit źródłowy; każdy ma cztery zasoby w stanie `uploaded`, zgodne nazwy, rozmiary i SHA-256.

## Artefakty / Artifacts

- Test: `test-2026.11.28.2353`, `AMC-Test-2026-11-28-2353.exe`, 214661026 bajtów, SHA-256 `f8ced5b88611e21348b49c976b6ae7d7bd8b167b397e93fd63aca9157346461a`.
- Public: `public-2026.11.28.2353`, `AMC-Public-2026-11-28-2353.exe`, 134088719 bajtów, SHA-256 `d3ffdfa63a2217ffea5ee161ee6476d9a4441a97ce46ea1c43319b78f13c27e5`.
- Lokalne pliki w `D:\Projekty Codex\AMC - integracja wxPython\work\release-alpha538-20261128`. Zasobów nie usunięto.
- Test: https://github.com/michalkasperczak/AMC/releases/tag/test-2026.11.28.2353
- Public: https://github.com/michalkasperczak/AMC/releases/tag/public-2026.11.28.2353

## Instalacja i odbiór / Installation and acceptance

Kontrola 28.11.2026 o 23:55 czasu polskiego wykazała chronione okno planu rozpoczętego o 23:00, z czasem 120 minut; ochrona trwa co najmniej do 29.11 o 01:02. Dlatego lokalna instalacja obu profili jest odłożona do końca okna i ponownego odczytu stanu. Publikacja GitHub nie zamknęła procesów AMC. Żywy odbiór NVDA, fizyczne naciśnięcia w odsłuchu i AirPlay na Sonos Biuro pozostają osobnymi krokami. Szkic instrukcji PL/EN nie jest automatycznie zatwierdzonym podręcznikiem.
## Uzupełnienie po publikacji: aparatura testowa / Post-release test harness

Po opublikowaniu instalatorów skorygowano wyłącznie siedem przestarzałych testów: oczekiwanie Shift+F6/F6, atrapy TIDAL bez metod obecnej sesji YouTube i historii pobrań oraz opis ustawień rozszerzony wcześniej o Podcasty i YouTube. Nie zmieniono kodu aplikacji, wersji ani artefaktów alpha.538. Pełne 13 modułów komend, menu, presetów, Podcastów i odsłuchu: **309/309 zaliczonych** po tej korekcie. Wynik ten potwierdza spójność obecnego źródła i testów; dowodem zawartości instalatorów pozostaje wcześniejszy commit `5c91b42a` i GitHub Actions build `46198730011`.

English: Seven stale test expectations or fixtures were corrected after publication, with no product-code changes. All 309 tests in the 13 relevant modules now pass. The installers still originate from the exact earlier source commit.
## Korekta 29.11.2026 / Correction

Wcześniejszy zapis o oczekującej lokalnej instalacji alpha.538 jest już nieaktualny. Po zakończeniu chronionego okna wydano i zainstalowano bezpośrednio alpha.539 z tymi poprawkami w obu profilach. Zobacz [zapis alpha.539](RELEASE-ALPHA539-20261129-Test-Public.md).

English: The pending local alpha.538 installation was superseded by the direct alpha.539 installation after the protected recording window.
