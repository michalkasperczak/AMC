# Wznawianie nagranych i pobranych plików / Resuming recordings and downloads

29.11.2026. AMC Test i Public 0.1.0-alpha.541.

## Polski

„Nagrane” (Alt+Shift+R), „Pobrane pliki” (Ctrl+J) i pliki otwarte z folderów korzystają z tej samej polityki sesji **Pliki**. W opcjach tej sesji (Ctrl+Alt+Enter) wybór pamiętania lub zaczynania od początku obowiązuje przy każdym z tych wejść. Przy opcji dziedziczenia obowiązuje istniejące ustawienie programu „Pamiętaj pozycję odtwarzania lokalnych plików”. Nie ma osobnego ustawienia dla historii.

Wcześniej oba widoki już używały wspólnego odtwarzacza, ale pliki spoza Biblioteki i kolejki nie miały gdzie zapisać pozycji. Silnik zapisuje ją teraz po ścieżce w prywatnych danych profilu. Odtworzenie tej samej ścieżki z innego widoku może wznowić ten sam plik. Plik podmieniony na dysku oraz plik odsłuchany do końca zaczynają od początku. Pierwsze otwarcie po aktualizacji zaczyna od początku, jeśli starsza wersja nie miała zapisanego czasu.

## English

Recorded Files (Alt+Shift+R), Downloads (Ctrl+J), and files opened from folders use the existing **Files** playback position preference. The Files override applies to all three entry points. With inheritance selected, the existing app preference for local files applies. No separate setting is needed. Files with no library or queue entry now save a checkpoint by path within their own AMC profile. Replaced and completed files restart from the beginning.

## Szkic odbioru / Draft acceptance check

W sesji Pliki włącz pamiętanie pozycji. Otwórz dłuższe nagranie pod Alt+Shift+R, przewiń, zatrzymaj odtwarzanie i otwórz ten sam plik z historii lub jego folderu. Powtórz dla pobranego audio pod Ctrl+J. Po ponownym otwarciu pozycja ma wypaść w miejscu ostatniego zatrzymania. Wybierz w Plikach odtwarzanie od początku i powtórz próbę dla obu historii. Na koniec sprawdź „Dziedzicz” przy obu stanach ogólnego ustawienia i przywróć swój wybór.

In Files, enable resume, open and seek into each type of file, stop, and reopen it from history or its folder. Repeat with start from beginning and with inheritance. Restore the previous preference after the check.

## Testy / Tests

Regresje obejmują obie listy, wspólną pozycję pomiędzy widokami i po ponownym uruchomieniu hosta, pierwszeństwo ustawienia Plików, oba warianty dziedziczenia, jawną pozycję zakładki, naturalny koniec i podmianę pliku. Wznawianie nie tworzy wpisu w Bibliotece ani kolejce. Nie potrzeba migracji ustawień.
