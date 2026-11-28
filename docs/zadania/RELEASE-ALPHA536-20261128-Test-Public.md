# AMC Test i Public alpha.536 — wydanie i instalacja / release and installation

Data: 28.11.2026. Wersja `0.1.0-alpha.536`. Dokładny commit źródłowy obu instalatorów: `d9e11b7426b6ce2d09f680417d6f145429d311a0` na gałęzi `codex/heos-next-test-20261123`. Późniejszy commit workflow publikacji `eae005755f581d95aea2b6b681fdb382d194c495` nie zmienia źródeł instalatorów.

## Zachowanie / User-visible behavior

- Odsłuch aktywnego nagrania: `Alt+R`, `Enter` według wyboru Ustawienia → Radio („Na żywo” albo „Od początku dostępnego fragmentu”), `Ctrl+Enter` w przeciwnym trybie. Suwak i klawisze odtwarzacza pozostały wspólne w Test i Public. Przy szybkim zamknięciu i ponownym otwarciu spóźnione polecenie ze starego okna nie zatrzymuje nowego odsłuchu. `Escape` kończy tylko odsłuch, `Ctrl+R` zatrzymuje wskazane nagranie. Komunikat startu: „Odsłuch nagrania”. Wpis z 28.11.2026 uzupełnia wcześniejszy opis `RADIO-REC-MONITOR-20261125.md`, który nie rozstrzygał własności przy asynchronicznym ponownym otwarciu.
- Radio Archiwista: `Ctrl+Alt+Shift+1–0` lub `Ctrl+Alt+Shift+P` zapisuje także pojedyncze nagranie, a `Ctrl+Shift+1–0` uruchamia je po świeżym odczycie katalogu. Preset stacji i listy „Najnowsze nagrania” nadal otwiera listę. Niedostępne nagranie jest wypowiadane jako „Nagranie z presetu [miejsce] nie jest już dostępne w katalogu”; błąd odczytu ma osobny komunikat. Menu, paleta `Ctrl+Shift+K`, pomoc kontekstowa i pełna używają istniejącego modelu celu presetu. Migracja zapisanych presetów nie jest potrzebna.
- TIDAL i filmy YouTube w Podcastach: potwierdzenia pauzy/wznowienia po `Spacji` stosują ogólną politykę mowy i nadpisanie sesji w `Ctrl+Alt+Enter`. Wyłączenie rutynowego komunikatu zachowuje tekst statusu bez głosu; błędy pozostają słyszalne. TIDAL bez odtwarzania mówi „Wybierz utwór z listy, aby rozpocząć odtwarzanie”. Tekst jakości, bitrate i tytułu należy do paska odczytywanego przez `NVDA+End`, a nie do potwierdzenia Spacji. Kod pomiaru bitrate z alpha.534 nie był tu zmieniany.
- Biblioteka Podcastów: przy `Ctrl+Shift+L` asynchroniczne odświeżenie zachowuje później wybrany istniejący wiersz, a po usunięciu zaznaczonego podcastu wybiera sąsiada. `Ctrl+D` zostało skontrolowane źródłowo i w testach bez nowej zmiany. Skróty, menu i pomoc pozostają zgodne.
- Public i Test używają tego samego kodu GUI i wspólnej zdolności `recording`. Test zachowuje Apple Music i HEOS; Public ich nie zawiera. Historyczny znacznik `recording.monitor` w manifeście Test nie ogranicza funkcji odsłuchu w Public.

English: Both profiles share the recording monitor and its session-ownership fix, single-recording Radio Archiwista presets, session-aware Space confirmations for TIDAL and YouTube, and the Podcasts Library focus fix. Test alone includes Apple Music and HEOS. The recording monitor defaults to the configured live or buffer-start mode; Ctrl+Enter uses the opposite mode. Missing archive recordings are announced instead of using a stale URL. No preset migration is needed.

## Dowody / Evidence by milestone

- Źródła: zmiany kodu, testów i dwujęzyjnych rekordów zapisano w commitach od `01e16054` do `d9e11b74`. `git diff --check` oraz `py_compile gui.py` zakończyły się bez błędów.
- Testy: 203/203 celowanych testów Python dla presetów, fokusu, kolejki, profili i ustawień komunikatów; 67/67 osobnych testów nagrywania i historii plików; 49/49 po uzupełnieniu testów aktywacji presetu GUI i Spacji. Liczby częściowo obejmują te same testy, nie są sumą unikalnych przypadków. Testy wyścigu tokenu i blokady hosta C# przeszły (`Windows.SmokeTests --recording-monitor-only`, exit 0). LiteHost Release skompilował się z 0 ostrzeżeń i 0 błędów. Dwie stare atrapy startu oraz jedna atrapa zmiany nazwy pliku wymagały uzupełnienia; po poprawce wszystkie wskazane zestawy przeszły.
- Kompilacja GitHub: workflow `amc-test-public-alpha536-build.yml`, run `46142159187`, oba zadania `success` z dokładnego commitu `d9e11b74`. Weryfikator lokalny sprawdził profil, wersję, commit, wynik skanowania sekretów, kod wyjścia kompilatora, nazwę, rozmiar i SHA-256 obu instalatorów oraz uruchomił walidator manifestu aktualizacji AMC.
- Publikacja GitHub: workflow `amc-alpha536-finish-release.yml`, run `46142956238`, oba zadania `success`. Test jest opublikowany jako prerelease, Public jako stabilne `releases/latest`. Każde wydanie ma cztery zasoby w stanie `uploaded`; rozmiar i SHA-256 wszystkich ośmiu odpowiadają plikom lokalnym. Oba tagi wskazują źródło `d9e11b74`.
- Instalacja: projektowy aktualizator zakończył się kodem 0 osobno dla Public i Test. Oba lokalne `AMC.exe` mają `ProductVersion 0.1.0-alpha.536`; manifesty mają właściwy profil, identyfikator instalacji, `sourceRevision=d9e11b74` i `sourceDirty=false`. W obu instalacjach ponownie działają po trzy procesy: launcher, Python i host. Zainstalowany plik `app/amc_wx_lite/gui.py` ma w obu profilach identyczny SHA-256. Przed Test odczytano prywatne plany: brak chronionego okna o 13:08; najbliższy włączony plan wskazywał 15:06. Aktualizator ma dodatkową odmowę przy aktywnym nagrywaniu lub działającym chronionym procesie.

## Pliki / Assets

- Test: `test-2026.11.28.1257`, `AMC-Test-2026-11-28-1257.exe`, 214662656 bajtów, SHA-256 `a20355c009cba2dd73e66807258dff98de7e3a82070268e926af8dde478cc190`.
- Public: `public-2026.11.28.1257`, `AMC-Public-2026-11-28-1257.exe`, 134074610 bajtów, SHA-256 `ee934ea13f212764e9670c295e3547d2cdd887d4fd7edadda405194e17cab647`.
- Lokalnie: `D:\Projekty Codex\AMC - integracja wxPython\work\release-alpha536-20261128` (oba instalatory, pliki integralności, manifesty i dowody kompilacji). Katalog pozostaje do odbioru; nie usuwano jedynych lokalnych kopii.
- Test: https://github.com/michalkasperczak/AMC/releases/tag/test-2026.11.28.1257
- Public: https://github.com/michalkasperczak/AMC/releases/tag/public-2026.11.28.1257

## Odbiór i ograniczenia / Acceptance and limits

Nie wykonano żywego testu NVDA na nowej instalacji, rzeczywistego odtwarzania TIDAL ani sprzętowego AirPlay. Użytkownik przerwał sterowanie oknem przez narzędzie Computer Use klawiszem Escape; dalszej automatyzacji GUI nie wykonywano. Próba Sonosa „Biuro” została zgodnie z decyzją użytkownika z 28.11.2026 odłożona na popołudnie. Szkic instrukcji PL/EN `ALPHA536-instrukcja-i-lista-zmian-szkic.md` jest do korekty użytkownika i nie został automatycznie opublikowany jako zatwierdzony podręcznik.

English: Source tests, build, publication and local installation are distinct verified milestones. Live NVDA, real TIDAL and Sonos Biuro AirPlay acceptance remain open. The user stopped Computer Use with Escape; no further GUI automation was performed. The bilingual user guide remains a draft for review.
