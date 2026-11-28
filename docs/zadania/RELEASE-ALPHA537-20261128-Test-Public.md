# AMC Test i Public alpha.537 — numer w oknie aktualizacji / numeric update version

Data: 28.11.2026. Wersja `0.1.0-alpha.537`. Źródło obu instalatorów: commit `63ed49f5a83a54a8eda86a3d0e85558349ee89bc`, gałąź `codex/heos-next-test-20261123`. Pomocniczy commit workflow publikacji `01c0ea5957525227d642c36485e070fa953de2b5` nie zmienia zawartości instalatorów.

## Zachowanie / Behavior

Korekta użytkownika z 28.11.2026 zastępuje wcześniejsze pokazywanie daty jako wersji w oknie aktualizacji. `F11` (również Pomoc → Sprawdź aktualizację AMC i paleta `Ctrl+Shift+K`) mówi „Bieżąca wersja: 0.1.0-alpha.537.”, gdy profil jest aktualny. Dostępne wydanie też jest opisywane numerem, a nie datą. Tytuł okna zachowuje datę i godzinę kompilacji; porównanie kolejności wydań nadal używa daty, godziny i commitu. Nowy manifest pakietu zawiera `version`. Starsza instalacja bez tego pola używa numeru z wydania GitHub wyłącznie wtedy, gdy zgadzają się źródłowy commit i etykieta czasu. Nie ma migracji ustawień. Test i Public mają identyczny kod aktualizatora; Apple Music i HEOS pozostają tylko w Test. Pozostałe funkcje alpha.536 pozostają bez zmian.

English: `F11` now reports the numeric installed or available version. The window title keeps its build timestamp, which still supports release ordering. New bundles contain `version`; an older bundle uses the matching GitHub release only when source revision and timestamp agree. Both profiles share the behavior; Test alone includes Apple Music and HEOS.

## Dowody / Evidence

- Kod i testy: 107/107 celowanych testów Python aktualizatora, manifestu, informacji o wersji i profili, z przypiętym wxPython 4.3.1 / Python 3.14. `py_compile` i `git diff --check` przeszły. Wśród przypadków: stary manifest alpha.536 bez numeru, nowy manifest z numerem, brak wydania w kanale i dostępne wydanie.
- GitHub Actions build `46147979959`: Test i Public `success` z dokładnego commitu `63ed49f5`. Lokalna weryfikacja potwierdziła profil, wersję, commit, skan sekretów, kompilator exit 0, rozmiar i SHA-256 obu instalatorów; oba manifesty przeszły walidator aktualizatora.
- GitHub Actions publish `46148545568`: oba zadania `success`. Test jest prerelease; Public jest stabilnym `releases/latest`. Każde wydanie ma cztery zasoby `uploaded`; rozmiary i SHA-256 ośmiu zasobów odpowiadają lokalnym plikom. Oba tagi wskazują commit źródłowy `63ed49f5`.
- Lokalna instalacja: aktualizator Public i Test zakończył się kodem 0. Oba `AMC.exe` i oba manifesty mają `0.1.0-alpha.537`, profil oraz commit `63ed49f5`, `sourceDirty=false`. W obu działają launcher, Python i host. Zainstalowany `application_update.py` ma w Test i Public identyczny SHA-256. Bezokienkowe wywołanie `check_for_application_update` z **każdego zainstalowanego runtime** i bieżącym GitHubem zwróciło `available=false` oraz tekst kończący się „Bieżąca wersja: 0.1.0-alpha.537.”; data 28.11.2026, 14:08 nie występuje w treści.
- Bezpieczeństwo instalacji: przed podmianą odczytano harmonogram Test; o 14:14 i 14:16 nie było chronionego okna, a najbliższy plan zaczynał się o 15:06. Aktualizator nadal ma niezależną odmowę przy aktywnym nagrywaniu lub działającym składniku, którego nie można bezpiecznie zamknąć. Nie sterowano oknem AMC przez Computer Use.

## Instalatory / Installers

- Test: `test-2026.11.28.1408`, `AMC-Test-2026-11-28-1408.exe`, 214635305 bajtów, SHA-256 `5009647aeb9d773bb3aa2d48c887ec979d71842525ac71dc8eef7647b5071dc0`.
- Public: `public-2026.11.28.1408`, `AMC-Public-2026-11-28-1408.exe`, 134089593 bajty, SHA-256 `a759ebd9879b802dae725e7b6570ef46052bf8dd985c1b02d3c5848fbacfb65b`.
- Lokalne zasoby zachowano w `D:\Projekty Codex\AMC - integracja wxPython\work\release-alpha537-20261128`.
- Test: https://github.com/michalkasperczak/AMC/releases/tag/test-2026.11.28.1408
- Public: https://github.com/michalkasperczak/AMC/releases/tag/public-2026.11.28.1408

## Odbiór / Acceptance

Rzeczywisty odczyt NVDA w oknie F11 pozostaje do odbioru użytkownika; bezokienkowy test potwierdza dokładny tekst, który okno otrzymuje. AirPlay na Sonosie „Biuro” pozostaje odłożony na późniejszą próbę zgodnie z decyzją użytkownika. Szkic instrukcji PL/EN w `VERSION-20261128-update-channel-number.md` nie jest automatycznie publikowany jako zatwierdzony podręcznik.

English: Source tests, GitHub build, publication and local installation are separately verified. The installed code returns the correct numeric text in both channels. Live NVDA reading and the postponed Sonos Biuro AirPlay trial remain open.
