# AMC Public i Test alpha.548 — odtworzenie brakującego pliku ustawień

Data: 1.12.2026. Korekta po wydaniu alpha.547: instalacja Public i kontrola manifestu zakończyły się kodem 0, ale przy uruchomieniu host zgłosił brak kompletnego profilu. W `C:\Users\micha\AppData\Roaming\AMC\profile` brakowało `state.json`, podczas gdy istniejące `library.db` i `podcasts.db` były obecne. Nie usuwano ani nie nadpisywano danych użytkownika.

## Zachowanie

Gdy plik ustawień nie istnieje, a obie bazy SQLite już istnieją, `ConfigurationStore.LoadOrCreate()` odtwarza tylko JSON ustawień z odczytanego stanu i domyślnych wartości. Zachowuje rekordy istniejących baz. Normalny start po aktualizacji może wtedy przygotować kompletny profil Public. Zmiana dotyczy wspólnego hosta Test i Public; nie wprowadza skrótu, nowej kontrolki ani migracji danych.

## Źródła i test

- Baza: opublikowany commit alpha.547 `bd3e342d3784e89766a48117b1910074a6cbf437`. Gałąź: `codex/amc-public-profile-repair-alpha548-20261201`, osobna jednorazowa budowa GitHub.
- Test celowany usuwa wyłącznie tymczasowy `state.json` przy zachowanych bazach, uruchamia inicjalizator i sprawdza zachowanie danych kontrolnych w obu bazach.
- Wyniki kompilacji, publikacji, instalacji, procesu i odbioru z NVDA uzupełnić po każdym osobnym etapie. Nagrywanie ręczne „Gra Wrocław” rozpoczęte o 14:10 w AMC Test blokuje jego zamknięcie; nie wolno go przerywać.

## Szkic instrukcji i listy zmian do odbioru

Jeżeli wcześniejszy profil Public miał bazy biblioteki i podcastów, ale utracił plik ustawień, start AMC sam odtworzy brakujący plik bez kasowania zbiorów. Alpha.548 zawiera też poprawkę restartu po aktualizacji i wyboru bieżącego FFmpeg z alpha.547. Po instalacji sprawdź start Public, dostępność biblioteki i zwykłe odtwarzanie; Test pozostaw uruchomiony po zakończeniu bieżącego nagrania i aktualizacji. To szkic do korekty użytkownika, nie opublikowana instrukcja.

## Kontrole przed GitHub

- Celowany test brakującego `state.json` przeszedł. Początkowa próba porównania całych plików SQLite bajt po bajcie była zbyt ścisła i nie powiodła się; zastąpiono ją sprawdzeniem zachowania znaczników danych w obu bazach. Nie był to dowód utraty danych.
- Pełny zestaw protokołu hosta: 41 zestawów zaliczonych (jedna opcjonalna próba payloadów sesji pominięta bez wejścia Python). `dotnet build` hosta: sukces, 0 ostrzeżeń i błędów. Kontrakt workflow: 12 testów zaliczonych.
- Kod alpha.547 aktualizatora i FFmpeg pozostaje w bazie źródeł. Stan wydania alpha.548 i instalacji trzeba dopisać po wykonaniu.
