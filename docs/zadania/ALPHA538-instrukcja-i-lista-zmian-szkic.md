# AMC Test i Public alpha.538 — szkic instrukcji i listy zmian

**Szkic do korekty i zatwierdzenia przez użytkownika. Nie jest opublikowany jako gotowy podręcznik.** Wersja 0.1.0-alpha.538, zbudowana 28.11.2026 o 23:53 czasu polskiego, wydana 29.11.2026.

## Instrukcja po polsku

### Odsłuch trwającego nagrania

Na nagraniu w sesji Radio otwórz odsłuch przez Enter. Ctrl+Enter uruchamia przeciwny wariant początku niż ustawiony domyślnie: na żywo albo od początku dostępnego fragmentu. Odsłuch pozostaje oddzielny od zapisu; Ctrl+R zatrzymuje wskazane nagranie.

W odtwarzaczu odsłuchu lewa/prawa strzałka cofa lub przesuwa o 10 sekund, Shift+strzałka o 30 sekund, Ctrl+strzałka o minutę. Szybkie naciśnięcia sumują się. Home przechodzi do początku dostępnego fragmentu, End do chwili na żywo. Góra/dół zmienia głośność o 5, Shift+góra/dół o 1. Shift+przecinek zwalnia, Shift+kropka przyspiesza, Ctrl+kropka przywraca normalną prędkość. Etykieta 1,00× oznacza prędkość normalną.

Ctrl+Shift+E odczytuje czas od początku dostępnego fragmentu, Ctrl+Shift+R czas do końca bufora, Ctrl+Shift+T długość dostępnego fragmentu. W czasie uruchamiania odsłuchu usłyszysz „Odsłuch jest uruchamiany”; po starcie Enter na osi czasu mówi „Odsłuch nagrania”. Status może mówić „Na żywo” lub „Odsłuch” oraz pozycję i czas do końca bufora. F1 przypomina skróty odsłuchu. Odczyt z fizycznym NVDA jest jeszcze do potwierdzenia.

### Pobieranie Podcastów i YouTube

Po Ctrl+D możesz dalej poruszać się po liście. Gdy pobieranie się skończy, AMC podaje wynik i zachowuje wiersz, na którym aktualnie stoi kursor, także przy wielokrotnym wyborze i filtrowaniu. Nie trzeba wracać do odcinka pobieranego na początku.

### Menu kontekstowe

Shift+F10 lub klawisz menu otwiera działania dla bieżącego elementu. Na początku są odtwarzanie/otwarcie i dostępne warianty odsłuchu, dalej „Odtwarzaj jako następne” (Shift+Enter tam, gdzie jest dostępne), kolejka, Ulubione, Biblioteka, playlista i preset. Potem następują kopiowanie nazwy lub adresu/ścieżki oraz informacje i inne operacje. Opcja „Przekaż do oryginalnego TIDALa” jest tylko w menu odpowiedniego utworu TIDAL. Nie pojawia się w Podcastach ani YouTube. Pełny odsłuch menu z NVDA we wszystkich sesjach pozostaje do wykonania.

### Profile i aktualizacja

Zmiany dotyczą zarówno AMC Test, jak i AMC Public. Test zawiera Apple Music i HEOS; Public ich nie zawiera. AirPlay na Sonosie Biuro będzie sprawdzony osobno. Numer bieżącej wersji w oknie aktualizacji to 0.1.0-alpha.538; tytuł okna może nadal pokazywać czas budowy.

## English guide draft

On an active Radio recording, Enter opens the monitor using the configured live or buffer-start mode; Ctrl+Enter uses the opposite mode. The monitor is separate from capture, and Ctrl+R stops the selected recording. Left/Right seek by 10 seconds, Shift+Left/Right by 30 seconds, and Ctrl+Left/Right by one minute. Repeated quick presses accumulate. Home goes to the available beginning and End to live. Up/Down changes volume by 5; Shift+Up/Down by 1. Shift+comma slows playback, Shift+period speeds it up, and Ctrl+period restores normal speed. The 1.00× choice is labeled normal speed. Ctrl+Shift+E reports elapsed available time, Ctrl+Shift+R remaining buffer time, and Ctrl+Shift+T total available duration. F1 reads monitor help. Live NVDA confirmation is pending.

After Ctrl+D in Podcasts and YouTube, you may keep browsing. Completion reports the download result while preserving the current focused row, including filtered or multiselected lists. Shift+F10 opens a context menu ordered around the selected item: play/open, queue and library actions, copying, then information and secondary actions. “Send to original TIDAL” appears only for an eligible TIDAL track. Both profiles share these changes; Apple Music and HEOS are Test-only. AirPlay requires a later Sonos Biuro trial.

## Lista zmian / Changelog

- Naprawiono obsługę skrótów czasu i prędkości oraz szybkich skoków w odsłuchu nagrania. / Fixed monitor time and speed keys and rapid seeking.
- Zachowano natywny fokus po zakończeniu pobierania Podcastów i YouTube. / Preserved native list focus after download completion.
- Uporządkowano menu kontekstowe i ograniczono opcję oryginalnego TIDAL do TIDAL. / Reordered context menus and scoped the original TIDAL option.

Źródło: `5c91b42a8f6c0f50bb0993ff5abea72ffbf599b0`. [Dowody wydania](RELEASE-ALPHA538-20261129-Test-Public.md). Żywy odsłuch NVDA nie jest jeszcze dowodem odbioru tej wersji.