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

## Dowody wydania / Release evidence

- Źródła obu instalatorów: 79ed7746389f8f8a5bc41c6fe5423c6afc7d23a8. Commit publikacji: cc6a565a.
- 38 testów Pythona zaliczonych. Zestawy C# persistence, queue, session-options i transport zaliczone. Parser przyjął 378 wariantów ustawień wygenerowanych z Pythona.
- Build GitHub Actions 46287354000 i publikacja 46287953359 zakończone sukcesem w obu profilach. Zweryfikowano profile, źródła, wersję, dowody instalatora i sumy kontrolne. Oba wydania mają cztery zasoby i poprawny kanał.
- Test: test-2026.11.29.1804, 214647129 bajtów, SHA-256 3263f2a001c22a7e77787ce11337fc76671bc4006c9a8cc05580324c04d6d955. Public: public-2026.11.29.1804, 134072010 bajtów, SHA-256 8bc0c51cc58c4a67bd22027784446a467d0a302fa0e3a7a1bc1597788d6aba0b.
- O 18:08 oba harmonogramy miały trzy chronione okna przed nagraniami o 18:13. Lokalny Test i Public 0.1.0-alpha.539 wykrywają 0.1.0-alpha.541. Instalacji nie rozpoczęto. Odbiór na rzeczywistych plikach pozostaje do próby. Scenariusz jest w punkcie 9 pliku D:\Projekty Codex\AMC - integracja wxPython\ODBIOR-AMC-2026-11-29.txt.

English: Both editions passed the GitHub build and publishing checks. The installed alpha.539 clients see alpha.541. Local installation was deferred because both recording schedules had protected windows at 18:08. The user acceptance check remains open.
