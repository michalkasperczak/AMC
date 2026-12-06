# AMC alpha.553 — zapisane nagrania i monitor Radia

## Uzasadnienie i decyzje

Korekta użytkownika z 6 grudnia 2026 r. zastępuje plan dodawania wyjątków
klawiatury w sesji Odsłuch. Obie listy odzyskują zachowanie z alpha.549
(`55642c0a`). Zmiana alpha.550 (`2c5278ed`) kierowała zarówno zapisany plik,
jak i wywołanie monitora Radia do osobnej sesji Odsłuch. Blokada w tej sesji
wyjaśnia odrzucenie Escape z listy. Dokładnej wypowiedzi NVDA podczas Enter
na zapisanym pliku nie odtworzono.

## Materiał do dokumentacji użytkownika

- `Alt+Shift+R` otwiera listę „Nagrane”. Enter odtwarza zapisany plik w
  Plikach lokalnych i respektuje ustawienie tej sesji dotyczące otwierania
  odtwarzacza. F6 otwiera odtwarzacz z listy. Home i End przewijają plik.
  Escape wraca z odtwarzacza na ten sam wiersz; kolejne Escape wraca do
  miejsca, z którego otwarto podgląd.
- `Alt+R` otwiera listę „Nagrywane”. Enter i Ctrl+Enter otwierają monitor
  trwającego nagrania, korzystając z dwóch punktów startowych zapisanych
  w ustawieniach Radia. W oknie monitora End wraca do pozycji „na żywo”,
  a Enter na suwaku odczytuje „Odsłuch nagrania”. Escape przywraca fokus
  listy Radia. Ustawienia mowy pochodzą z sesji Radio.
- `Ctrl+Shift+E/R/T` odczytują w monitorze samą wartość, np. `1:10`,
  `0:30`, `1:40`. Opisy tych trzech poleceń pozostają w pomocy klawiatury,
  pełnej pomocy, menu monitora i palecie.

## Testy i wynik

- Zestaw celowany: 125 zaliczonych, trzy niepowodzenia obecne także na
  czystym alpha.552 (`4dfea399`). Dotyczą wykazu Shift+F6, skrzynki
  Podcastów w Odsłuchu i menu Historii HEOS.
- Oddzielna próba z natywnym wxPython 4.3.1 potwierdziła trzy komunikaty
  czasu przekazane do kontrolki dostępności w oknie monitora.
- Rzeczywista próba audio i mowy NVDA w zainstalowanym AMC pozostaje otwarta.

## Wersja i commit

Wspólna poprawka Test i Public ma wersję `0.1.0-alpha.553`.
Zmianę widać w historii Git tego rekordu. Dane budowy, załączników i
publikacji należą do osobnego raportu wydania.
