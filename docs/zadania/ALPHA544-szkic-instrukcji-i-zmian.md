# Alpha.544 — szkic instrukcji i listy zmian do korekty użytkownika

Data: 29.11.2026. Status: szkic; nie publikować jako gotowej instrukcji bez odbioru w NVDA.

## Szkic instrukcji

W sesji Radio można otworzyć odsłuch trwającego nagrania Enterem albo Ctrl+Enterem, zgodnie z ustawionym domyślnym punktem startu. Po otwarciu fokus trafia na przycisk „Wstrzymaj odsłuch”. Spacja na nim wstrzymuje lub wznawia. Shift+przecinek zwalnia, Shift+kropka przyspiesza, a Ctrl+kropka przywraca normalną prędkość. Strzałki i cyfry pozwalają przeskakiwać po dostępnym fragmencie. Ctrl+Shift+E/R/T podaje czas na żądanie. Potwierdzenia pauzy, prędkości, głośności i skoków zależą od dotychczasowych ustawień komunikatów Radia. Stan pozostaje dostępny po przejściu do pola statusu, nawet jeśli mowa automatyczna jest wyłączona.

W sesji Radio Ctrl+Shift+0 uruchamia zapisany preset 10. W sesji Podcasty Ctrl+Shift+6 uruchamia przypisany odcinek także wtedy, gdy preset został zapisany przez starszą wersję AMC. Presety można przejrzeć przez Ctrl+Alt+P. Skróty i ustawienia nie wymagają ponownego przypisywania.

## Szkic listy zmian

- Okno odsłuchu nagrywanego Radia respektuje ustawienia komunikatów odtwarzania, głośności, skoków strzałkami i skoków procentowych.
- Aktualizacja pozycji suwaka co sekundę nie powoduje już nieproszonej wypowiedzi, gdy suwak ma fokus; otwarcie okna ustawia fokus na przycisku pauzy.
- Preset 10 w Radiu ma lokalną zapasową drogę klawiatury dla Windows, gdy system nie dostarcza kombinacji Ctrl+Shift+0 do AMC.
- Historyczne presety odcinków Podcastów działają bez zmiany zapisanych danych.

Testy źródłowe i build nie zastępują próby fizycznej klawiatury oraz NVDA. Stan publikacji i instalacji opisują osobne karty zadania.
