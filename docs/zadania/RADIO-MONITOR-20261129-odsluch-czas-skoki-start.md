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
