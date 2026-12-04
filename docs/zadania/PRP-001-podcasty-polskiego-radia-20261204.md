# PRP-001 — Podcasty Polskiego Radia w AMC Test

## Decyzja z 4 grudnia 2026

Katalog w sesji „Podcasty i YouTube” zastępuje niezainstalowany prototyp osobnej sesji. Zgodnie z korektą użytkownika Ctrl+B pozostaje skrótem zbiorczych zakładek. Alt+Shift+B było wolne w mapie AMC. Alt+B otwiera Bibliotekę. Ctrl+Shift+B, Ctrl+Alt+B i Ctrl+Alt+Shift+B obsługują nazwane zakładki oraz rozdziały.

Tego samego dnia użytkownik wskazał dopisek „(9)” czytany przy właściwościach. Menu podaje teraz „Właściwości i informacje…” z Alt+Enter oraz „Szybkie informacje o elemencie” z Alt+T, bez numerów.

## Materiał do dokumentacji użytkownika

- Na liście „Podcasty i YouTube” naciśnij Alt+Shift+B lub wybierz „Podcasty Polskiego Radia” w menu Biblioteka albo palecie Ctrl+Shift+K. Nie trzeba włączać dodatkowej sesji.
- W katalogu strzałki wybierają pozycję. Enter otwiera dział, antenę, kategorię albo serię. Enter na odcinku zamyka katalog i uruchamia odtwarzacz podcastów AMC. Escape zamyka okno i zwraca fokus na poprzednią listę. Backspace wraca poziom wyżej, z poprzednim zaznaczeniem. Katalog pamięta ostatnie miejsce do zamknięcia AMC.
- Najczęściej słuchane, anteny i kategorie korzystają z publicznych stron Polskiego Radia. F5 pobiera bieżącą listę ponownie. Ponowne wejście do listy pobiera dane po upływie 15 minut. Otwarte okno nie odpytuje serwisu w tle. „Nie można pobrać listy Polskiego Radia. Spróbuj ponownie” oznacza, że ostatnie pobranie się nie udało.
- Ctrl+C kopiuje nazwę, Ctrl+Shift+C link do strony. Alt+Enter pokazuje opis i dostępne parametry. F1 i Ctrl+F1 otwierają pomoc katalogu. W odtwarzaczu działają standardowe polecenia AMC, w tym B, Ctrl+Shift+B i Ctrl+B.
- Katalog jest dostępny w profilu Test. Sesje, ich kolejność i skróty pozycji pozostają bez zmian.

## Uzasadnienie i ograniczenia

Dane katalogu pochodzą z HTML publicznych stron, w tym z serii, które nie mają publicznego RSS. Zmiana formatu strony może wymagać poprawki adaptera. Pilot pokazuje pozycje udostępnione na pierwszej stronie danego poziomu. Katalog nie dopisuje serii do subskrypcji RSS. Odcinek jest przekazywany do transportu podcastów. Pozycja wznowienia i historia biblioteczna wymagają rekordu w bazie podcastów, którego katalog nie tworzy.

## Zmienione miejsca i weryfikacja

Adapter katalogu i natywny dialog w `wxlite/amc_wx_lite`. Wspólne polecenie katalogu zasila routing, menu, menu kontekstowe, paletę, Ctrl+F1 i pełną pomoc. Nawigator przekazuje odcinek istniejącemu odtwarzaczowi. Testy obejmują profil oraz widok, zachowanie Ctrl+B, ładowanie odcinka bez RSS, fokus listy w nawigatorze i odświeżanie.

## Wersja i commit

Kandydat `0.1.0-alpha.551` na bazie commitu ostatniego opublikowanego AMC Test `8017c4bd`. Stan kompilacji, publikacji, instalacji i rzeczywistego odbioru NVDA jest dokumentowany po każdej z tych czynności.

## Szkic listy zmian

W AMC Test dodano katalog Podcasty Polskiego Radia. Na liście Podcasty i YouTube otwiera go Alt+Shift+B. Katalog pokazuje najczęściej słuchane podcasty, anteny i kategorie, w tym serie bez publicznego RSS.
