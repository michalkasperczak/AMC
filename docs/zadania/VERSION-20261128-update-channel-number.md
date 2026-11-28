# VERSION-20261128 — numer wersji w kanale aktualizacji

## Decyzja i zachowanie / Decision and behavior

Korekta użytkownika z 28.11.2026 zastępuje wcześniejszą decyzję o używaniu daty i godziny jako wersji w oknie aktualizacji. Polecenie **Sprawdź aktualizację AMC** (`F11`, menu Pomoc, paleta `Ctrl+Shift+K`) przy braku nowego wydania mówi „Masz najnowszą wersję AMC Test/Public dla tego kanału. Bieżąca wersja: 0.1.0-alpha.537.” Gdy wydanie jest dostępne, pokazuje jego numer, na przykład „Dostępna wersja: AMC Test — 0.1.0-alpha.537.” Data i godzina pozostają etykietą tytułu okna i techniczną podstawą porównania kolejności wydań; nie są już przedstawiane jako numer wersji w treści okna aktualizacji.

Nowy pakiet zapisuje `version` w manifeście instalacji. Starsza instalacja bez tego pola, w tym alpha.536, bierze numer z manifestu zgodnego wydania GitHub, jeśli commit źródłowy i data odpowiadają zainstalowanej kopii. Jeśli brak takiego potwierdzenia, komunikat nie przypisuje bieżącej kopii cudzego numeru. Nie ma migracji danych użytkownika. Test i Public korzystają z tego samego kodu; kanały i rozdział Apple Music/HEOS pozostają bez zmian. Dostępność polecenia w pomocy, menu i palecie nie zmienia się.

English: The user's 28 November correction replaces date and time with the semantic version in the update dialog. `F11` reports the installed or available numeric release, while the window title retains its date and time. New bundles store `version`; an older bundle can recover it from the matching GitHub release only when the source commit and display timestamp agree. No user-data migration or profile change is needed.

## Weryfikacja / Verification

Testy celowane aktualizatora, manifestu, numeru wersji i profili: 107 zaliczonych w przypiętym wxPython 4.3.1 / Python 3.14. Obejmują starszy manifest bez numeru, nowy manifest z numerem, wydanie dostępne i brak wydania na kanale. `git diff --check` zaliczony. Wyniki builda GitHub, publikacji, lokalnej instalacji i odbioru NVDA należy zapisać oddzielnie po wykonaniu. Numer wydania i commit: do uzupełnienia.

## Szkic instrukcji i listy zmian / Draft guide and changelog

PL: Naciśnij `F11`, aby sprawdzić aktualizację. AMC pokaże numer aktualnej lub dostępnej wersji. Data i godzina w tytule okna pozwalają nadal rozpoznać konkretną kompilację. Zmiana dotyczy Test i Public.

EN: Press `F11` to check for updates. AMC shows the numeric installed or available version. The window title keeps its build date and time. The change applies to Test and Public.

Szkic wymaga odbioru użytkownika i nie jest automatycznie publikowaną instrukcją. / This draft needs user review and is not automatically published as an approved guide.


## Wynik wydania / Release outcome

Wydanie alpha.537: źródło `63ed49f5`, build GitHub `46147979959`, publikacja `46148545568`; oba profile opublikowano i zainstalowano. Bezokienkowy test uruchomiony kodem z każdej instalacji i połączony z bieżącym GitHubem potwierdził „Bieżąca wersja: 0.1.0-alpha.537.”, bez daty w treści. Szczegóły, rozmiary i SHA-256: `RELEASE-ALPHA537-20261128-Test-Public.md`. Ręczny odbiór NVDA otwarty.

English: Both profiles were built, published and installed from `63ed49f5`. A headless check using each installed runtime and the live GitHub release confirmed the exact numeric update text. Manual NVDA acceptance remains open.
