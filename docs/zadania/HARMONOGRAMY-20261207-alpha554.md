# AMC alpha.554 — harmonogram nagrywania Radia

## Uzasadnienie i decyzje

7.12.2026 użytkownik poprosił o oddzielenie minionych planów jednorazowych,
łatwiejsze poruszanie się po planach tej samej stacji, czytelne nazwy pól
oraz domyślną nazwę pliku z nazwą harmonogramu. Baza to opublikowana
alpha.553 z poprawką regresji „Nagrane” i „Nagrywane”. Zainstalowana kopia
Test miała tę wersję już od 6.12.2026, godz. 13:04.

Archiwum pokazuje istniejące rekordy wyłączonych planów jednorazowych, dla
których minął termin. Harmonogram nadal jest przechowywany i można usunąć
go jawnie. Etykieta „Termin minął” obejmuje zakończenie, pominięcie i brak
wykonania. Wynik zapisu sprawdza się w „Nagrane” pod Alt+Shift+R.
Wyłączone plany cykliczne pozostają dostępne do wznowienia. Zmiana widoku
pobiera aktualny stan od hosta i zachowuje zaznaczenie, jeśli wiersz nadal
jest widoczny.

## Materiał do dokumentacji użytkownika

- Ctrl+Shift+H otwiera „Harmonogram nagrywania radia”. Na liście 1 pokazuje
  układ według terminu, z włączonymi planami przed wyłączonymi. 2 grupuje tę
  samą listę według stacji. 3 pokazuje wyłączone, 4 archiwalne. Te same
  widoki są dostępne w polu „Widok harmonogramów”.
- Ctrl z górą lub dołem wybiera poprzedni albo następny widoczny plan tej
  samej stacji. Strzałki bez Ctrl wybierają sąsiedni wiersz. Polecenia są
  w F1, Ctrl+F1, menu Shift+F10 i palecie Ctrl+Shift+K na liście.
- W „Archiwalne” lewa strzałka podaje miniony termin. Ctrl+D otwiera
  wyłączoną kopię z propozycją nowej daty. Delete usuwa sam plan po
  potwierdzeniu.
- Po wpisaniu nazwy planu domyślny szablon nazwy pliku ma postać
  `{plan} - {stacja} - {data} {czas}`. Własny szablon zachowuje się po
  zmianie nazwy. Zapisany wcześniej plan przejmuje nowe ustawienie domyślne
  przy otwarciu i zapisaniu edytora. Nie jest wymagana migracja profilu.
- Pola edytora przekazują nazwę przez natywną warstwę dostępności Windows.
  Dotyczy to także właściwego pola edycyjnego wewnątrz selektora liczb.

## Testy i ograniczenia

Testy celowane dotyczą widoków, klawiatury, domyślnej i własnej nazwy,
dostępności MSAA oraz rozwijania szablonu przez C#. Odbiór głosu NVDA
na profilu użytkownika jest osobną próbą. Dotychczas usunięte plany
pozostają nieobecne w archiwum.

## Wersja i commit

Wspólna poprawka Test i Public ma wersję `0.1.0-alpha.554`. Rewizje i wynik
pakowania, publikacji oraz ewentualnej instalacji mają osobny raport wydania.
