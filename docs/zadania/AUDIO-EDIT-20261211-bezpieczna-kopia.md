# Edycja długich plików audio z folderów synchronizowanych

## Zgłoszenie i diagnoza

11.12.2026 użytkownik zgłosił powtarzającą się, nieudaną próbę usunięcia
końcówki ponad pięciogodzinnego MP3 od 3:40. Dziennik hosta o 00:54,
00:55 i 00:58 wskazuje odmowę otwarcia pliku z dostępem wyłącznym
w początkowym sprawdzeniu edytora. Nie ustalono tożsamości procesu,
który trzymał plik. Pierwotna ścieżka pozostawała dostępna do odczytu
metadanych. Nagranie użytkownika nie było materiałem testowym.
Późniejsze doprecyzowanie z 11.12 rozszerza zakres na inne chmury.
Próby wykonujemy bez odsłuchu i bez otwierania aplikacji na komputerze.

## Materiał do dokumentacji użytkownika

W odtwarzaczu lokalnego pliku audio lub pobranego odcinka ustaw
początek przez `I`, a koniec przez `O`. Przebieg do końca nagrania
to `End`, następnie `O`. Polecenie `Ctrl+X` lub „Usuń zaznaczony
fragment bez ponownego kodowania…” zachowuje materiał spoza zaznaczenia.
Przy wykrytej synchronizacji, pliku tylko do odczytu albo blokadzie
Windows AMC otwiera okno „Zapisz kopię po edycji. Oryginał zostanie
zachowany.” Wybierz lokalny katalog i nową nazwę, a potem otwórz
gotowy plik w sesji Pliki. Anulowanie zachowuje zaznaczenie do
ponowienia. Potwierdzenie „Zapisano kopię po usunięciu fragmentu”
podaje ścieżkę. Dla zwykłego lokalnego pliku nadal obowiązuje
potwierdzenie podmiany i dotychczasowe ustawienie kopii zapasowej.
Reguła jest wspólna dla AMC Test i AMC Public. Brak migracji ustawień.

## Uzasadnienie i decyzje

- Windows rozpoznaje zarejestrowane katalogi Cloud Files nawet bez
  widocznego znacznika w atrybutach pliku. AMC sprawdza też znane
  katalogi dostawców z konfiguracji środowiska, woluminy zdalne,
  metadane zastępcze i kontener iCloud z incydentu.
- Edytor czyta kopię roboczą z jednego uchwytu, pozostawia oryginał
  pod pierwotną nazwą, weryfikuje długość materiału według ramek i
  publikuje wynik zmianą nazwy w katalogu docelowym. Istniejące pliki
  docelowe są chronione także przed wyścigiem przy zapisie.
- Znana kopia niepełna wymaga uprzedniego udostępnienia pliku offline.
  Aktywny zapis, który blokuje również bezpieczny odczyt, kończy się
  polskim komunikatem i pozwala powtórzyć polecenie później.
- Dopisywanie podlega wspólnej ochronie przed podmianą pliku chmurowego.
  Nowa opcja tworzenia gotowej kopii dotyczy usuwania zakresu.

## Testy i wynik

- Bezokienkowe testy Python `test_audio_clip.py`,
  `test_transport_parity_gui_wiring.py` i `test_command_palette.py`
  przed rozszerzeniem rozpoznawania chmur: 66 zaliczonych.
- Workflow wydania uruchamia `--audio-clip-save-copy` na Windows w GitHub
  Actions. Przypadek obejmuje MP3 5:17, zakres od 3:40 do końca, blokadę
  odczytu i zapisu, zachowanie SHA-256 źródła, ochronę istniejącego celu,
  regułę skonfigurowanego OneDrive i dotychczasowe cięcie lokalne.

## Znane ograniczenia

Zapis wymaga dostępnego do odczytu źródła i miejsca na plik roboczy
oraz wynik. Potwierdzenie rzeczywistej mowy NVDA i działania na żywych
kontach chmurowych wymaga odbioru użytkownika.

## Wersja i commit

Plan wydania: alpha.562, w oparciu o opublikowane źródła alpha.561
(`2d8a0a8b5e16e29ca138938701d17d267c2e649a`). Zachowano pozostałe
prace w kanonicznym katalogu. Build, publikacja oraz lokalna instalacja
wymagają osobnego potwierdzenia po weryfikacji artefaktów.
