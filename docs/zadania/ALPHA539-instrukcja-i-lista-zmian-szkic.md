# AMC alpha.539 — szkic instrukcji i listy zmian / Draft guide and changelog

Szkic do korekty i zatwierdzenia przez użytkownika; niepublikowany jako gotowa instrukcja.

## Polski

W Radio Archiwiście zaznacz nagranie i naciśnij Ctrl+Shift+D. Wpisz początek i koniec fragmentu. Opcjonalnie podaj nazwę MP3 w trzecim polu, bez katalogu; rozszerzenie `.mp3` zostanie dodane automatycznie. Zatwierdź Enterem. Gdy pobieranie trwa, możesz zaznaczyć inne nagranie lub dzień i ponownie użyć Ctrl+Shift+D. AMC ustawi nowe fragmenty w kolejce i pobierze je kolejno w tle. Jeżeli nazwa jest zajęta, AMC utworzy nowy plik z numerem, zachowując poprzedni. Można mieć do 50 oczekujących fragmentów; kolejka nie przetrwa zamknięcia AMC. Komunikaty informują o pozycji w kolejce, starcie i wyniku. Postęp nie powinien odrywać fokusu od aktualnie wybranego wiersza.

Poprawki odziedziczone z alpha.538 dotyczą odsłuchu nagrania, fokusu po Ctrl+D w Podcastach i YouTube oraz kolejności menu kontekstowego. Public ma wszystkie wspólne funkcje, lecz nie ma Apple Music ani HEOS. Test ma obie te sesje. AirPlay i HEOS wymagają późniejszej próby z odbiornikami.

## English

In Radio Archiwista, select a recording and press Ctrl+Shift+D. Set the excerpt start and end. Optionally enter an MP3 filename in the third field, without a directory; AMC adds `.mp3`. Press Enter to confirm. While a download is active, select another recording or day and press Ctrl+Shift+D again. AMC queues up to 50 pending excerpts and downloads them in order in the background. If a name exists, the new file gets a numeric suffix and the existing file stays intact. Pending jobs are not saved across app restarts. Speech announces queue position, start, and result, while background progress should preserve the current focus.

The alpha.538 recording monitor, podcast download focus, and context menu fixes are included. Public contains all shared features but omits Apple Music and HEOS; Test includes both. AirPlay and HEOS still need a later receiver trial.
