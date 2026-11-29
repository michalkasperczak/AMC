# Odsłuch trwającego nagrania w AMC Test i Public

29.11.2026. Wersja docelowa 0.1.0-alpha.540. Zgłoszenie z odbioru alpha.539 zastępuje wcześniejszy zapis, według którego skróty czasu wystarczało poprawić na poziomie tłumaczenia klawiszy. Okno główne wycisza komunikaty, gdy modalne okno odsłuchu przejmuje fokus. Odsłuch ma teraz własny widoczny komunikat dla NVDA, niezależny od aktualizowanej co sekundę etykiety stanu.

## Polski

- Ctrl+Shift+E mówi „Od początku dostępnego fragmentu”, Ctrl+Shift+R „Do końca bufora”, a Ctrl+Shift+T „Dostępny fragment”, za każdym razem z odpowiednim czasem.
- Cyfry 0–9 ustawiają pozycję od 0% do 90% bieżącego dostępnego bufora. Home wybiera najstarszy dostępny punkt, a End bieżącą transmisję.
- W ustawieniach programu (Ctrl+,), karta Radio -> „Początek odsłuchu nagrania”, obie opcje opisują przypisania Enter i Ctrl+Enter. Zachowany jest wcześniejszy wybór użytkownika. Na liście „Nagrywane” (Alt+R) oba klawisze są przechwytywane przed natywną obsługą listy.
- F1 otwiera pełną pomoc odsłuchu. Ctrl+F1 opisuje naciskane klawisze. Shift+F10 otwiera menu odsłuchu, a Ctrl+Shift+K paletę. Polecenia wykonują te same czynności co skróty.
- Ponowne otwarcie zainstalowanego AMC przywołuje okno tej samej wersji również z obecnym tytułem zawierającym datę i godzinę. Różna data nadal uruchamia zwykłą ścieżkę bezpiecznej podmiany.

## English

- Ctrl+Shift+E reads elapsed time from the available buffer start, Ctrl+Shift+R reads time remaining in the buffer, and Ctrl+Shift+T reads the buffer duration. The monitor dialog owns its accessible announcement control.
- Digits 0–9 seek to 0%–90% of the available buffer. Home selects its earliest available point and End jumps to live.
- The Radio tab in settings (Ctrl+,) shows both Enter and Ctrl+Enter start mappings. The existing preference carries forward. Use the two keys on the active recordings list (Alt+R).
- F1 opens the full help. Ctrl+F1 enters keyboard help. Shift+F10 opens the monitor menu and Ctrl+Shift+K opens its palette. Commands share the same behavior across those routes.
- Opening the same installed AMC version again brings its existing window forward. A different date and time still follows the safe replacement path.

## Weryfikacja / Verification

Oddzielny test z natywnym wx sprawdza trzy zdarzenia ogłoszenia z okna odsłuchu, gdy okno nadrzędne jest nieaktywne. Testy logiki obejmują skoki w buforze z przesuniętym początkiem, oba przypisania Enter, przechwycenie obu klawiszy na liście i dostępność w obu profilach. Próby launchera obejmują współczesny tytuł okna z utworem i bez utworu oraz zmianę wersji. Nagrywanie, odsłuch i mowa NVDA na żywo są osobnym odbiorem po wydaniu.

## Wydanie i stan instalacji / Release and installation status

- Commit źródeł obu profili: 98e999b7042bf4b244437ca9b5296038c1f8d927. Publikacja instalatorów: 11c658cc. Działające profile mają ten sam kod odsłuchu. Public pomija Apple Music i HEOS.
- Wyniki: 174 zaliczone testy wx z atrapą i logiki aplikacji, 1 zaliczony test natywnego wx z prawdziwym oknem dialogowym i przechwyconym zgłoszeniem WinEvent, 49 zaliczonych testów launchera i aktualizatora. Natywna próba sprawdzała zdarzenia dostępności, bez odsłuchu mowy NVDA.
- Build GitHub Actions 46282653819 i publikacja 46283331664 zakończyły się sukcesem w obu profilach. Zweryfikowano commit, profil, dowód kompilacji, rozmiar i sumę SHA-256 lokalnie i na GitHubie. Oba wydania mają po cztery zasoby. Public jest wydaniem najnowszym, Test jest prerelease.
- Test: test-2026.11.29.1714, 214655937 bajtów, SHA-256 2fb80b0589274a4f4e43feb5a956428ff2b0fa0b8df5a56b1144673995d623b5.
- Public: public-2026.11.29.1713, 134094010 bajtów, SHA-256 82a50fa6c15aa6ca431ea9ef11d7e04b363bb5a1f1d498bb1142a118fb347110.
- Zainstalowane oba profile 0.1.0-alpha.539 wykryły 0.1.0-alpha.540 na swoich kanałach. Nie uruchomiono instalacji ani zamknięcia AMC, ponieważ oba profile były w chronionych oknach harmonogramu. Test z rzeczywistym nagraniem i NVDA pozostaje do wykonania.
- Edytowalny scenariusz odbioru jest w punkcie 8 pliku D:\Projekty Codex\AMC - integracja wxPython\ODBIOR-AMC-2026-11-29.txt.

English: Both installers were built and published successfully by GitHub Actions. Both running alpha.539 profiles see alpha.540 on their own update channels. Local installation was deferred because both profiles had protected recording schedule windows. Live recording and NVDA acceptance remain open.
