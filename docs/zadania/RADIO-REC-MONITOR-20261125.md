# Odsłuch nagrania — korekta 25.11.2026

Stan: źródła zmienione w gałęzi `codex/heos-next-test-20261123`.
Poprzednia decyzja z 23.11 o starcie od początku bufora i oknie z osobnymi
przyciskami jest zastąpiona korektą użytkownika z 25.11. Zmiana nazwy
aktywnego pliku F2 działa według odbioru użytkownika.

**Kolejna korekta użytkownika 25.11.2026:** Enter na liście Nagrywane
otwiera odsłuch według zapisanego wyboru, a Ctrl+Enter natychmiast
otwiera go w przeciwnym trybie. Przy domyślnym „Na żywo” Ctrl+Enter
zaczyna od początku dostępnego fragmentu. Jeśli użytkownik wybierze
„Od początku dostępnego fragmentu”, Ctrl+Enter zacznie na żywo.
Oba polecenia są widoczne w menu, palecie, pomocy i menu kontekstowym
tylko przy wybranym aktywnym nagraniu. To uzupełnia poniższe
doprecyzowanie ustawienia początku. Użytkownik ponownie potwierdził,
że F2 zmiany nazwy pliku działa w praktyce.

**Doprecyzowanie użytkownika 25.11.2026:** w Ustawieniach, karta Radio,
wybiera się początek odsłuchu: „Na żywo” albo „Od początku dostępnego
fragmentu”. Domyślnie „Na żywo”. To zastępuje bezwarunkowy start na
żywo opisany niżej; pozostałe klawisze i niezależność nagrania zostają.
Wybór jest zapisywany w prywatnym profilu AMC wxPython. Host dostaje
go jako `startPosition` tylko przy uruchamianiu odsłuchu.

## Zachowanie

- Radio, Alt+R, Enter na aktywnym nagraniu: osobny odsłuch od bieżącego
  momentu. Dźwięk trafia na domyślne lokalne wyjście Windows; tor radia
  na Denonie lub innym urządzeniu i zapis nagrania działają niezależnie.
- Oś czasu pokazuje bieżącą pozycję i dostępne granice bufora. Home cofa do
  pierwszej dostępnej próbki, End wraca na żywo. Strzałki lewo/prawo przesuwają
  o 10 sekund, z Shift o 30 sekund, z Ctrl o minutę.
- Góra/dół reguluje głośność o 5 punktów, Shift+góra/dół o 1 punkt.
  Shift+przecinek/kropka zmienia tempo o stopień, Ctrl+kropka przywraca
  normalną prędkość. Na żywo tempo może pozostać normalne; przyspieszenie
  ma sens po cofnięciu odsłuchu. Nazwy wyboru tempa wyjaśniają 1,00 razy
  jako normalną prędkość.
- Ctrl+Shift+E czyta czas od początku dostępnego fragmentu, Ctrl+Shift+R
  czas do końca bufora, Ctrl+Shift+T długość dostępnego fragmentu. Enter
  na osi czasu mówi „Odsłuch nagrania”. Spacja wstrzymuje tylko odsłuch.
  F1 w oknie wymienia klawisze; Escape zamyka odsłuch i wraca na listę.
- Ctrl+R w oknie zamyka odsłuch i wysyła żądanie zatrzymania nagrania
  wskazanego jego identyfikatorem. Nie zatrzymuje innych nagrań.

Funkcja nadal jest wspólna dla Test i Public; Apple Music i HEOS pozostają
wyłącznie w Test. Menu, paleta i pomoc na liście Nagrywane pokazują wejście
Enter; pełna pomoc na tej liście wylicza również klawisze okna. Lokalne F1
i wykonanie tych klawiszy korzystają z tej samej tablicy poleceń.

## Technika i ograniczenia

Host `radio.recordingMonitor` obsługuje głośność i tempo oraz odsyła faktyczne
wartości i granice bufora. `StartRecordingMonitor` przeskakuje do końca bufora
przed podłączeniem lokalnego wyjścia. Zamknięcie okna odłącza tylko wyjście.
W formacie oryginalnego strumienia źródło dekodowanego odsłuchu może być
osobnym połączeniem z radiem, więc jego treść może się nieznacznie różnić
od zapisywanych bajtów. Początek bufora może się przesuwać, gdy jego
pojemność zostanie osiągnięta. Dźwięk z laptopa wymaga wybrania jego
głośników jako domyślnego wyjścia Windows.

## Weryfikacja

- 25.11.2026: 62/62 skupionych testów Pythona (nagrywanie i podcasty).
- 25.11.2026: kompilacja LiteHost `--no-restore`, 0 ostrzeżeń, 0 błędów.
- Test C# `--recording-monitor-only` przeszedł: po cofnięciu powrót
  na żywo mieści się w bezpiecznym opóźnieniu 0,25 s.
- Dodatkowo 51 testów profili, HEOS, Apple Music, Radio Archiwisty
  i skrótu Shift+Enter przeszło; poprawiono dwie stare asercje
  wycofanego Ctrl+Shift+Enter i atrapę listy HEOS.
- Brak testu rzeczywistego dźwięku, NVDA, instalacji i publikacji w chwili
  sporządzenia tego rekordu. Te etapy raportować oddzielnie po wykonaniu.

## Szkic instrukcji i listy zmian

Tekst dla użytkownika do korekty: „Podczas nagrywania naciśnij Alt+R i Enter,
aby słuchać od momentu wybranego w Ustawieniach → Radio. Ctrl+Enter uruchamia tryb przeciwny. Możesz
cofnąć odsłuch suwakiem lub strzałkami. End wraca na żywo, Escape zamyka
odsłuch bez zatrzymywania nagrania, a Ctrl+R zatrzymuje wskazane nagranie.”

Lista zmian: odsłuch ma wybór początku, Enter/Ctrl+Enter i zwykłą oś czasu,
klawisze transportu, głośności, tempa i informacji o buforze. Ctrl+R
zatrzymuje tylko odsłuchiwane nagranie. Nie publikować szkicu instrukcji
automatycznie bez odbioru użytkownika.

Wersja: `0.1.0-alpha.531`, commit `bc49032eb5ddf792403a0ca31cba4a9cdb176363`. Test i Public opublikowane 25.11.2026; szczegóły w `RELEASE-ALPHA531-20261125-Test-Public.md`. Instalacja i odbiór NVDA otwarte.


## Korekta sesji odsłuchu i wydanie / Monitor ownership and release, 28.11.2026
Szybkie zamknięcie i ponowne otwarcie odsłuchu mogło przekazać spóźniony Stop ze starego okna do nowego. Token sesji i blokada hosta usuwają ten wyścig; testy Python nagrywania 67/67 i test hosta C# `--recording-monitor-only` przeszły. Oba profile alpha.536 (`d9e11b74`) opublikowano i zainstalowano. Odsłuch i NVDA na żywym nagraniu pozostają do odbioru. English: A stale monitor window can no longer stop the new session. Both profiles include the fix; live audio and NVDA acceptance remain open.
