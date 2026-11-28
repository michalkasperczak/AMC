# Podcasty: kursor wraca po zakończeniu pobierania Ctrl+D

Stan: zgłoszone 25.11.2026; przyczyna wskazana w kodzie; poprawka, testy i wydanie jeszcze niepowstałe.

**Aktualizacja 25.11.2026:** poprawka jest w źródłach gałęzi AMC Test.
Po Ctrl+D wynik pobierania zachowuje pozycję listy aktualną przy zakończeniu
pobierania, a druga asynchroniczna faza odświeżenia odczytuje ją ponownie tuż
przed podmianą danych. Dodano test przejścia z odcinka A na B w trakcie
pobierania. Skupione testy Pythona: 62/62. Ręczny odbiór NVDA na
zainstalowanej aplikacji nadal oczekuje. Ta aktualizacja zastępuje poniższy
stan „tylko diagnoza”; starszy tekst pozostaje jako historia zgłoszenia.

**Wydanie 25.11.2026:** poprawka należy do opublikowanych Test i Public alpha.531, commit `bc49032e`; 295 testów Pythona w łącznym zestawie przeszło. Odbiór kursora z NVDA w zainstalowanej aplikacji pozostaje otwarty. [Pełny rekord wydania](RELEASE-ALPHA531-20261125-Test-Public.md).

## Zgłoszenie i zachowanie użytkowe

W sesji Podcasty i YouTube użytkownik naciska `Ctrl+D` na odcinku, a podczas pobierania idzie dalej po liście. Gdy pobieranie się kończy, kursor wraca na odcinek, na którym rozpoczęto pobieranie. To przerywa czytanie i nawigację.

Oczekiwane zachowanie: wynik pobierania ma być ogłoszony bez odbierania bieżącego zaznaczenia. Jeśli użytkownik przeszedł do innej sesji, odtwarzacza lub widoku, ukończenie zadania nie może przywrócić starej listy ani fokusu. Gdy lista wymaga odświeżenia, powinna zachować element wskazywany *w chwili zakończenia* lub najbliższego widocznego sąsiada, jeśli ten element zniknął.

## Diagnoza ze źródeł

W `wxlite/amc_wx_lite/gui.py`, `_download_podcast_episodes`, `preferred_id = rows[0].item_id` jest ustalany przed rozpoczęciem pracy w tle. Po zakończeniu `done` wywołuje `_reload_podcast_list_after_download(preferred_id, message)`. Ten drugi kod przekazuje stare ID do ponownie otwartej listy odcinków lub widoku zbiorczego. Jest to bezpośrednie wyjaśnienie cofnięcia zaznaczenia zgłoszonego przez użytkownika; rzeczywisty przebieg NVDA nie był w tym zadaniu testowany.

## Uzasadnienie i decyzje

Zgłoszenie dotyczy asynchronicznej zmiany danych, więc wybór użytkownika może się zmienić podczas pobierania. W przyszłej poprawce należy odróżnić pozycję pobieranego odcinka od aktualnego zaznaczenia i użyć aktualnego stanu listy przy odświeżeniu. Potwierdzenie pobrania powinno nastąpić po odświeżeniu, bez powtórnej mowy nazwy starego wiersza.

## Testy i wynik

Wykonano tylko odczyt kodu; nie zmieniono działania, nie uruchomiono testów ani AMC. Do poprawki dodać test z odroczonym zakończeniem pobierania: rozpocząć `Ctrl+D` na A, przejść na B, zakończyć zadanie i potwierdzić, że B pozostaje wybrane. Osobno sprawdzić zmianę widoku/sesji, pojedynczy i wielokrotny wybór, filtrowanie oraz komunikat NVDA po odświeżeniu.

## Znane ograniczenia

Nie ustalono jeszcze, czy problem występuje również w innych komendach pobierania. Nie wykonano próby na zainstalowanym AMC.

## Materiał do dokumentacji użytkownika

Do szkicu po wykonaniu poprawki: „Po uruchomieniu pobierania odcinka przez `Ctrl+D` możesz dalej przeglądać listę. Po zakończeniu pobierania AMC poda wynik i pozostawi kursor tam, gdzie aktualnie czytasz”. Ten opis nie jest jeszcze obowiązującym zachowaniem wydanej wersji.

## Wersja i commit

Zgłoszenie zapisano w commicie dokumentacji `d08b5ed813e703d94072f168aa4876e7a85797b0`, po opublikowaniu AMC Test alpha.528 (`test-2026.11.25.0200`). Użytkownik później zainstalował tę wersję; lokalny manifest wskazuje commit `4ba3ea7d`. Poprawka nie należy do alpha.528.

Następny krok: poprawić wybór po asynchronicznym zakończeniu `Ctrl+D`, dodać test odroczonego zakończenia i wykonać odbiór NVDA.

## Ponowny przegląd 28.11.2026

Użytkownik nadal podejrzewa cofanie kursora po Ctrl+D. Kod przechwytuje wybór w chwili zakończenia pobierania oraz ponownie w chwili ukończenia drugiego, asynchronicznego odświeżenia listy. Dodano test przejścia A→B podczas pobierania i B→A podczas odświeżania; w obu fazach pozostaje najnowszy wybór. Moduły testów pobierania i Biblioteki: 20 zaliczonych. Nie stwierdzono nowej przyczyny źródłowej, więc rzeczywisty fokus kontrolki i NVDA trzeba sprawdzić po instalacji; sam test modelu nie jest dowodem odbioru.

## Korekta 28.11.2026 — kotwica natywnego fokusu podczas Ctrl+D

Zgłoszenie użytkownika o możliwym przeskoku po `Ctrl+D` skłoniło do ponownego przeglądu. Poprawka z alpha.531 czytała najnowsze `model.selected_id` w obu fazach asynchronicznych. Przy wielokrotnym wyborze lista Windows może jednak mieć sfokusowany inny wiersz niż ostatni wiersz zapisany przez zdarzenie zaznaczenia w modelu. Po zakończeniu pobierania oraz po odświeżeniu AMC odczytuje teraz `item_id` rzeczywiście sfokusowanego, widocznego wiersza natywnej listy. Gdy nie ma takiego wiersza, zachowuje poprzednie zachowanie modelu. Przeliczenie przez widoczną listę obejmuje także aktywny filtr.

Materiał do dokumentacji użytkownika: podczas pobierania odcinka możesz przeglądać listę i używać wielokrotnego zaznaczenia. Po ukończeniu `Ctrl+D` AMC podaje wynik pobierania i pozostawia kursor na bieżącym wierszu. Dotyczy sesji Podcasty i YouTube w obu profilach. Komunikat pozostaje „Pobrano odcinek: [tytuł]” albo podsumowanie wielu odcinków. Nie zmienia się przebieg pobierania ani miejsce zapisania pliku.

Testy: `PYTHONPATH=wxlite python -m pytest -q wxlite/tests/test_podcast_download.py` — 11/11 zaliczonych; nowe regresje obejmują rozjazd natywnego fokusu i modelu w obu fazach asynchronicznych oraz brak sfokusowanego wiersza. `python -m compileall -q wxlite/amc_wx_lite/gui.py` i `git diff --check` — kod 0. Testy uruchomiono 28.11.2026; nie wykonano żywego odbioru NVDA. Kod nie jest jeszcze dowodem kompilacji instalatora, instalacji ani wydania. Dokładny numer wersji i commit dopisać po wspólnej publikacji.

Znane ograniczenie: testy nie obserwują zdarzeń MSAA/UIA i wypowiedzi NVDA na fizycznym oknie Windows. Odbiór na żywo nadal jest otwarty.

## Wydanie alpha.538 / Release alpha.538

Zmiana źródłowa została opublikowana w AMC Test i AMC Public `0.1.0-alpha.538` z commitu `5c91b42a8f6c0f50bb0993ff5abea72ffbf599b0`; dwa zadania GitHub Actions build `46198730011` i publish `46199572515` zakończyły się powodzeniem. Stan instalacji lokalnej i żywego odbioru opisuje [rekord wydania](RELEASE-ALPHA538-20261129-Test-Public.md). English: the source change is published in both profiles; local installation and live NVDA acceptance are separate states.