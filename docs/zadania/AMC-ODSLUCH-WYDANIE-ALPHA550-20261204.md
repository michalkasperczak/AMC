# AMC — Odsłuch i kolejka, przygotowanie wydania alpha.550

Stan na 4.12.2026: zmiana źródłowa przygotowana w osobnym worktree `D:\Projekty Codex\AMC build worktrees\amc-listen-release-20261204`, od commitu wydania alpha.549 `55642c0a580228165c29a5ffea1ef815f223aefb`. Commit z kodem i testami: `2c5278ed`. Nie przeniesiono innych niezapisanych zmian z bieżącego katalogu roboczego AMC. Publikacja i instalacja wymagają osobnego potwierdzenia wynikami zdalnymi i lokalnymi; sam ten rekord ich nie dowodzi.

## Przebieg GitHub

Pierwszy przebieg `47379909582` dla commitu `55c4857f` zakończył się przed pobieraniem wejść i przed budową. Skrypt ochrony prawidłowo odmówił pracy, ponieważ nowa gałąź nie była wpisana do jego zamkniętej listy autoryzowanych zadań GitHub. Nie powstały instalatory ani wydanie. Pierwszą gałąź pozostawiono jako dowód nieudanego przebiegu; nie jest ponawiana. Minimalna korekta `r2` dopisuje wyłącznie nową jednorazową gałąź do autoryzacji oraz kieruje na nią wyzwalacz workflow.

## Zachowanie widoczne dla użytkownika

- W Ustawieniach ogólnych jest checkbox „Usuwaj z kolejki po odsłuchaniu”, domyślnie zaznaczony. `Ctrl+Alt+Enter` w sesjach z kolejką pozwala wybrać „Tak, usuń”, „Nie, zachowaj” lub odziedziczyć ustawienie ogólne.
- Usunięcie następuje po naturalnym zakończeniu utworu. Ręczne przejście dalej zachowuje pominiętą pozycję. Przy zachowaniu odsłuchany utwór nie zapętla się w tym samym przejściu kolejki. Plik na dysku pozostaje bez zmian.
- Sesja „Odsłuch” ma osobną, tymczasową listę. `Ctrl+O` i pliki otwarte z Windows trafiają do niej bez wczytywania całego folderu; muzyka w „Plikach lokalnych” zachowuje swój widok i wybór.
- Gotowe nagranie uruchomione z historii nagrań trafia do Odsłuchu. Trwające nagranie otwiera okno bezpiecznego monitora rosnącego pliku; zamknięcie odsłuchu nie zatrzymuje nagrywania.
- `Ctrl+Q` w Odsłuchu pokazuje jego listę. Sesję można wybierać z menu Widok, Menedżera sesji `Ctrl+Shift+S`, palety `Ctrl+Shift+K` i przełączania sesji. Na istniejącym profilu trafia na koniec aktywnych sesji, więc dotychczasowe skróty pozycji nie zmieniają znaczenia.

## Wykonanie i migracja

Kontrakt sesji i komend obsługują wspólnie menu, paleta, pomoc oraz dispatcher. Lista Odsłuchu nie oferuje działań na bibliotece muzycznej, przenoszenia ani usuwania plików z dysku. Etykieta listy oraz etykiety ustawień są użytkowe dla NVDA. Zapis `state.json` otrzymuje `listen_session_version=1` i pole `remove_from_queue_after_playback`; starsze profile zachowują kolejność istniejących sesji. Pełna kopia przyjmuje nowy marker i pole. Poprawiono także walidację starszego pola `playback_before_update` w kopii — pochodziło już z bazy alpha.549.

Lokalną kolejkę obsługuje host C#. Kolejki Podcastów, Spotify, TIDALa i Radia Archiwisty zachowują własne źródła danych i dostają politykę zakończenia swojej sesji. Polecenie usunięcia odcinka Podcastu jest idempotentne i działa transakcyjnie w SQLite.

## Potwierdzona weryfikacja źródeł

- 410 testów Pythona zaliczono, 1 pominięto w 18 plikach dotyczących nawigacji, ustawień, kopii, menu, skrótów, nagrań, profili i migracji. Dodany test potwierdza zgodność menu i palety Odsłuchu oraz ukrycie działań na plikach źródłowych.
- 41 zestawów testów protokołu C# zaliczono; dodano scenariusze zachowania kolejki po naturalnym końcu i po ręcznym przeskoku.
- Testy HandlerTests hosta C# zaliczono, w tym idempotentne zdjęcie zakończonego odcinka Podcastu z flag i trzech tabel kolejności.
- `dotnet build src/AccessibleMediaController.LiteHost/AccessibleMediaController.LiteHost.csproj -c Release -v quiet`: 0 ostrzeżeń i 0 błędów.
- Szeroki zestaw `AccessibleMediaController.Core.SmokeTests` przeszedł po uaktualnieniu starej asercji skryptu instalatora: baza alpha.549 publikuje cztery samowystarczalne procesy .NET w profilu Test, a test nadal wymagał dokładnie trzech.
- `python -m compileall -q wxlite/amc_wx_lite`: zaliczono. Odbiór klawiaturą i NVDA w gotowym instalatorze pozostaje do sprawdzenia po bezpiecznej instalacji.

## Szkic instrukcji i listy zmian do korekty użytkownika

W Ustawieniach ogólnych wybierz „Usuwaj z kolejki po odsłuchaniu”, jeśli pozycja ma znikać dopiero po dograniu do końca. W konkretnej sesji naciśnij `Ctrl+Alt+Enter` i wybierz własne ustawienie albo dziedziczenie. Ręczne przejście dalej nie usuwa pominiętego utworu.

Pojedynczy plik otwarty na szybko oraz podgląd gotowego nagrania trafiają do sesji „Odsłuch”. `Ctrl+Q` wraca do jej tymczasowej listy. Podgląd nagrania trwającego używa osobnego okna monitora i nie zatrzymuje zapisu.

Lista zmian: oddzielono szybki Odsłuch od muzyki w Plikach lokalnych; dodano globalną oraz sesyjną politykę kolejki po naturalnym końcu; zachowano pominięte ręcznie pozycje i pliki źródłowe.

## Korekta przebiegu GitHub — 4.12.2026

Drugi przebieg `47380550791` na gałęzi `r2` zakończył się błędem bez instalatorów ani raportu końcowego. GitHub zgłosił utratę komunikacji z hostowanym runnerem w zbiorczym kroku pakowania Public i Test; nie ma logu tego kroku, więc dokładnej przyczyny nie potwierdzono. Źródła funkcji nie zmieniają się. W jednorazowym przebiegu `r3` każdy profil buduje się na osobnej maszynie z tą samą kontrolą Defendera, źródła pochodzą z jednego commitu, a artefakty mają osobne nazwy. Wyłączono ponowne użycie serwera kompilacji .NET, by zmniejszyć obciążenie. To jest plan poprawki procesu, nie potwierdzenie gotowego wydania.

## Korekta po r3 — 4.12.2026

Przebieg `47391974795` dla `ed7c2b2` zakończył się utratą łączności obu osobnych runnerów: Public po 56 minutach 12 sekundach, Test po 57 minutach 1 sekundzie. Oba przeszły ochronę, wejścia i dodatek NVDA; po wejściu w krok pakowania nie ma logu, instalatorów ani raportu końcowego. Podział profili sam nie usunął problemu. Powtarzany po raz trzeci pełny skan niezmienionego katalogu źródeł jest pierwszą operacją tego kroku i prawdopodobnym punktem zatrzymania, lecz bez logu nie jest to dowód przyczyny. W `r4` usunięto tylko ten powtórny skan: krok nadal sprawdza bieżący stan Defendera, zagrożenia i zdarzenia, a skan wejściowy oraz skany przed uruchomieniem kandydatów pozostają. Pozostałe warunki wydania i weryfikacji są bez zmian.

## Przebieg r4 i wariant r5 — 4.12.2026

Przebieg `47403530919` dla commitu `b344e534` przeszedł kontrole źródeł, wejść, kompilatora i dodatku NVDA. Kroki pakowania Test i Public pozostawały bez wyniku przez około 30 minut, ponad dwukrotnie dłużej niż poprzednia udana budowa. GitHub nie udostępniał logów w toku, więc nie potwierdzono, czy runner działał czy utracił łączność. O 20:39 czasu polskiego poproszono GitHub o anulowanie tego przebiegu, bez publikacji artefaktów. Wariant `r5` zachowuje tę samą ochronę i sprawdzenia, lecz używa obsługiwanego obrazu `windows-2022` zamiast `windows-2025`. Nie zmienia kodu funkcji Odsłuch ani kolejki.

## Przebieg r5 i ponowienie r6 — 4.12.2026

Przebieg `47411038007` dla `e4c61a49` na `windows-2022` zakończył profil Public powodzeniem, z czystym audytem i artefaktem instalatora. Profil Test zbudował kandydat, lecz bramka `test-bundle-post-build` prawidłowo odmówiła dalszej pracy po wykryciu `Trojan:Win32/Gracing.I`, ThreatID `2147912911`, w `C:\Users\RUNNER~1\AppData\Local\Temp\provjobd.exe4038026122` na maszynie GitHub. Zdarzenie 1116 i odczyt Defendera nie wskazały plików AMC; brak instalatora Test z r5. Współtwórca GitHub potwierdził, że `provjobd` należy do architektury GitHub Actions i jest klasyfikowany przez Defendera z powodu znanego ograniczenia: https://github.com/actions/runner-images/issues/15272 . Nie zmieniono ustawień AV ani nie dodano wyjątku. `r6` ponawia oba profile na świeżych maszynach, aby uzyskać dwa czyste instalatory z jednego SHA.
