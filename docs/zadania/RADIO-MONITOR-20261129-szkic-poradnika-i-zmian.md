# Odsłuch nagrania — szkic poradnika i listy zmian

Szkic z 29.11.2026 do korekty i zatwierdzenia przez użytkownika. Dotyczy przygotowywanego alpha.544; nie jest potwierdzeniem instalacji ani próby NVDA.

## Poradnik

Otwórz listę „Nagrywane” (`Alt+R`) i wybierz nagranie do odsłuchu. Po otwarciu okna fokus będzie na przycisku wstrzymania lub wznowienia. Spacja przełącza pauzę. Strzałki przewijają albo zmieniają głośność zgodnie z pomocą odsłuchu (`F1`), a `Ctrl+Shift+E`, `Ctrl+Shift+R` i `Ctrl+Shift+T` odczytują czas na żądanie. Shift+Tab przechodzi na suwak pozycji. Escape zamyka odsłuch i wraca do listy.

W `Ctrl+,` → „Dostępność i komunikaty” ustawienia „Włącz automatyczne komunikaty odtwarzacza”, „Oznajmiaj przewijanie strzałkami oraz klawiszami Home i End”, „Oznajmiaj skoki klawiszami cyfr”, „Oznajmiaj zmiany głośności” oraz „Oznajmiaj odtwarzanie i pauzę” obejmują teraz również okno odsłuchu nagrania. Przy wyłączonej rodzinie komunikatów pauza po Spacji nadal działa, ale nie jest wypowiadana automatycznie. Czas na suwaku pozostaje dostępny po przejściu na niego.

## Lista zmian alpha.544

- Ograniczono automatyczne zapowiedzi czasu i procentów w odsłuchu nagrania przez stabilny fokus po otwarciu.
- Odsłuch nagrania respektuje istniejące ustawienia mowy sesji Radio dla pauzy, prędkości, głośności i skoków.
- Skróty, menu i paleta zachowują wcześniejsze polecenia. Nie jest potrzebna migracja ustawień.
- Testy, build, publikację, instalację i odbiór NVDA opisać po uzyskaniu wyników; nie utożsamiać tych etapów.
