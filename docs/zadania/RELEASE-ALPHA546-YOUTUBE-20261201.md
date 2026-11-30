# AMC Test alpha.546 — komentarze YouTube i ponowienie odczytu filmu

Data: 1.12.2026. Użytkownik polecił dostarczyć przygotowane zmiany przez GitHub, skompilować je tam i następnie zaktualizować instalację AMC Test. Poprzedni wariant komentarzy wymagający konta został wycofany 30.11.2026 po korekcie użytkownika. Szybkie audio VidFetch oceniono 30.11.2026 i nie włączono do tego wydania: obecny odtwarzacz działa dobrze, a pełne bezpieczne przeniesienie wymagałoby zmiany toru długiego odsłuchu.

## Zakres użytkowy

- Tylko AMC Test, sesja „Podcasty i YouTube”: wskaż jeden film i naciśnij `Alt+C`. Polecenie jest w menu Plik, menu kontekstowym, palecie `Ctrl+Shift+K`, pomocy `Ctrl+F1` i pełnej pomocy klawiaturowej. Otwiera natywne okno „Komentarze YouTube” z tekstem tylko do odczytu. Nie wymaga konta. Pokazuje maksymalnie 100 komentarzy głównych z pięciu stron; odpowiedzi i dalsze strony nie są wczytywane. `Tab` przechodzi do kopiowania i zamykania, `Escape` zamyka, a fokus wraca do listy lub odtwarzacza. Public nie pokazuje tego polecenia.
- Gdy YouTube nie zwróci komentarzy, tekst brzmi „Brak komentarzy albo komentarze są wyłączone dla tego filmu.” Gdy wybrano inny element: „Komentarze są dostępne dla jednego filmu YouTube”. Przy błędzie sieci okno nie pokazuje tokenów, adresu podpisanego strumienia ani technicznego JSON.
- Wspólny resolver audio YouTube ponawia jeden raz uruchomienie `yt-dlp`, jeśli proces zakończył się kodem 0 bez danych. Po drugim pustym wyniku mówi „YouTube nie przekazał danych źródła. Spróbuj ponownie.” Wynik ponad 8 MiB otrzymuje osobny komunikat. Log zapisuje tylko przyczynę i liczbę znaków, bez podpisanego adresu mediów. Dobór formatów, odtwarzacz i `Ctrl+N` pozostają bez zmian.

## Podstawa wydania i separacja zmian

- Czysta baza: dokładny commit `f1b664d4912e29069877e6cd1205a3225d51a8a3`, zainstalowany jako AMC Test `0.1.0-alpha.545`, wydanie `test-2026.11.30.1928`.
- Gałąź kandydata: `codex/amc-youtube-comments-release-20261201-r2`, osobny worktree. Przeniesiono tylko komentarze, poprawkę resolvera, testy, dokumentację i jednorazowy workflow CI. Rozbieżna gałąź robocza na D: zawiera wiele innych prac i pozostaje nietknięta.
- Kandydat: `0.1.0-alpha.546`. Commit źródeł i numer wydania użytkowego zostaną dopisane po zamknięciu źródeł i kompilacji.

## Kontrole przed GitHub

- `dotnet build src/AccessibleMediaController.LiteHost/AccessibleMediaController.LiteHost.csproj`: sukces, 0 ostrzeżeń i błędów.
- Klient komentarzy C#: 4 testy; kontrakt hosta: 2 testy; wszystkie zaliczone. Anonimowy odczyt na żywo z poprzedniego drzewa pobrał 100 komentarzy publicznego filmu.
- Python: 125 celowanych testów poleceń, skrótów, menu, palety i profili przeszło na kandydacie. Dwa początkowe niepowodzenia testu profilu wynikały ze starego oczekiwania, że Public zawiera każdą nową możliwość Test; oczekiwanie poprawiono dla jawnie testowych komentarzy.
- Launcher i aktualizator: 49 testów zaliczonych, w tym rozszerzenie możliwości profilu Test. Resolver: test reguł przeszedł, a rzeczywisty wskazany film dał czas `01:23:10` i kodek `mp4a.40.2` bez uruchamiania głośników.
- Wejście do budowy GitHub: instalator Test alpha.545 ma 214641534 bajtów i SHA-256 `31bc04523039c5bcd4c0ba8af48d906df0d5cbdfb6a59a2d58c6c605bd803bd0`, zgodne z zasobem wydania. Dodatek Quick App Switcher w nim ma oczekiwany SHA-256 `16dc660e6b3fece58af8ccb84ccc43824bcb7744e1f18a37ffa629685349a61f`.

## Pierwszy przebieg GitHub i korekta bramki

Pierwsza gałąź `codex/amc-youtube-comments-release-20261130` wywołała GitHub Actions dla commitu `2268118e13eaca546e3cac682cd6ead5e78bb918`, lecz run `46534743378` zatrzymał się przed kompilacją: skrypt ochrony runnera dopuszczał tylko dawną gałąź z 19.11.2026. Nie powstał instalator. W nowej gałęzi r2 zmieniono wyłącznie dokładny dopuszczony ref na nową jednorazową gałąź; wymagania GitHub-hosted Windows i kontroli Defendera zostały zachowane. Test kontraktu ochrony zaktualizowano do tej samej gałęzi i wersji.

## Bramy i ograniczenia

- Pełny pakiet ma powstać w GitHub Actions ze wskazanego SHA, z ochroną Defender i sprawdzeniem wejść, a nie z działającej instalacji. Dopiero pozytywny wynik, sprawdzenie artefaktu, publikacja Test i kontrola manifestu aktualizacji pozwolą uruchomić aktualizator. Stan tych etapów należy dopisać osobno; źródła i testy nie dowodzą wydania ani instalacji.
- Odczyt komentarzy korzysta z nieoficjalnego interfejsu YouTube i może przestać działać po zmianie odpowiedzi lub ograniczeniu dostępu. Dlatego możliwość jest tylko w Test. Nie wykonano jeszcze rzeczywistego odczytu NVDA w zainstalowanym pakiecie.
- Log starej awarii wskazanego filmu nie rozróżniał pustego wyjścia od odpowiedzi ponad 8 MiB. Nowy log rozróżni kolejne zdarzenie. Ponowienie jest celowaną ochroną przed pustą odpowiedzią, bez gwarancji naprawy każdego błędu YouTube.
- Nie zmieniano baz, nagrań, ustawień ani profilu użytkownika. Migracja danych nie jest potrzebna. Automatyczna instalacja wymaga ponownego potwierdzenia braku aktywnego nagrania i harmonogramu w bliskim oknie.

## Szkic instrukcji i listy zmian do odbioru

W AMC Test otwórz Podcasty i YouTube, wybierz film, naciśnij `Alt+C` i czytaj komentarze strzałkami. `Tab` prowadzi do przycisku kopiowania całej treści i „Zamknij”; `Escape` zamyka okno. Komentarze nie wymagają logowania. Po aktualizacji sprawdź z NVDA zaznaczony film, otwarcie, odczyt, fokus po zamknięciu i ponowne otwarcie. Sprawdź również, że `Alt+C` nie pojawia się w Spotify ani w profilu Public.

- Dodano anonimowy odczyt do 100 komentarzy YouTube pod `Alt+C` tylko w AMC Test.
- Dodano pojedynczą ponowną próbę po pustym wyniku `yt-dlp` oraz dokładniejszy komunikat i log.
- Szybkie audio VidFetch nie zostało włączone.

To szkic do korekty użytkownika, nie opublikowana jeszcze lista zmian.
