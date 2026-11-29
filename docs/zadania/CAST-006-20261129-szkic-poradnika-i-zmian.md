# CAST-006 — szkic poradnika i listy zmian

Szkic do korekty i zatwierdzenia przez użytkownika. 29.11.2026. Dotyczy opublikowanych AMC Test i Public alpha.542. Nie jest opublikowanym poradnikiem. Lokalna instalacja i odbiór NVDA pozostają otwarte.

## Poradnik: dźwięk przez Sonos Roam 2

1. Uruchom dźwięk w obsługiwanej sesji AMC. Odbiornik Sonos i komputer muszą być w tej samej sieci.
2. Naciśnij `Shift+C`, aby wybrać główne wyjście spośród komputera, Google Cast i AirPlay. Na liście wskaż Sonos Roam 2, poruszając się strzałkami, i zatwierdź Enterem. `Escape` anuluje wybór.
3. Jeśli chcesz zachować odsłuch na komputerze i dodać Sonosa jako drugie wyjście, pozostaw komputer jako wyjście główne. Użyj `Shift+M`, wybierz AirPlay i Sonosa. Dźwięk na obu urządzeniach może mieć różne opóźnienie.
4. Przy braku dźwięku sprawdź poziom głośności Sonosa, czy odtwarzanie w AMC trwa oraz czy odbiornik nadal jest w tej samej sieci. Jeśli AMC zgłosi niedostępność odbiornika, odśwież listę i wybierz go ponownie.

Wewnętrzna próba techniczna potwierdziła dźwięk na Sonos Roam 2 „Biuro” z nowego kodu AMC. Ekranowy wybór i komunikaty NVDA w zainstalowanym alpha.542 wymagają jeszcze odbioru. Pozostałe modele odbiorników nie zostały akustycznie potwierdzone.

## Lista zmian alpha.542

- Sonos Roam 2 otrzymuje dźwięk AirPlay 2 w formacie ALAC. We wcześniejszym formacie PCM odbiornik pokazywał odtwarzanie, lecz pozostawał cichy.
- Poprawka dotyczy wyboru AirPlay jako wyjścia głównego lub dodatkowego. Inne odbiorniki zachowują dotychczasowy tor.
- Nie zmieniono skrótów, list wyboru, menu ani komunikatów NVDA.
- Weryfikacja źródeł: 84 testy zaliczone; użytkownik usłyszał łagodny ton na Sonosie „Biuro”. Oba instalatory zostały zbudowane, zweryfikowane i opublikowane. Odbiór w zainstalowanej aplikacji pozostaje otwarty.
