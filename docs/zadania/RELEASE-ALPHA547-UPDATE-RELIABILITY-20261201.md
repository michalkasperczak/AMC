# AMC Test i Public alpha.547 — niezawodne wznowienie po aktualizacji

Data: 1.12.2026. Korekta decyzji z wydania Test alpha.546: ówczesne uruchomienie instalatora i poprawny manifest nie potwierdziły ponownego startu AMC. Użytkownik zgłosił brak dzisiejszych nagrań i polecił wydanie oraz instalację obu profili.

## Zachowanie i uzasadnienie

- Po instalacji starszy aktualizator nadal sprawdza dokładną tożsamość profilu i sumy SHA-256 wszystkich plików. Akceptuje dodatkową sesję lub funkcję w nowszym pakiecie, jeżeli wszystkie wcześniej wymagane pozostają. Pozwala to uruchomić AMC po rozszerzeniu profilu.
- Poprzedni aktualizator sprawdzał pełną równość list funkcji po instalacji. Dodanie `youtube.comments` do Test alpha.546 najprawdopodobniej zatrzymało automatyczny restart, mimo że instalator zakończył pracę. Jest to wniosek z porównania kodu i manifestu; nie zachował się tekst komunikatu z okna starego aktualizatora.
- Wspólny menedżer FFmpeg wybiera najnowszy stabilny wariant win64 LGPL shared z oficjalnej listy sum pakietu BtbN. Nadal wymaga poprawnej sumy SHA-256, dokładnej nazwy archiwum, źródła HTTPS i bezpiecznego rozpakowania. Poprzednia stała nazwa n9.0 wywoływała błąd po przejściu dostawcy na n9.1.
- Profil Public korzysta z tego samego kodu aktualizatora i FFmpeg, zatem otrzymuje poprawkę. Test zachowuje polecenie anonimowych komentarzy YouTube `Alt+C`; Public go nie udostępnia. Brak nowych skrótów, kont lub migracji danych.

## Źródła i bramy

- Baza źródeł: `b82c59922054ed5915f961556cd96f0dc8ed218a`, osobny worktree i gałąź `codex/amc-update-reliability-alpha547-20261201`; główna rozbieżna gałąź na D: pozostaje nietknięta.
- Wersja źródeł: `0.1.0-alpha.547`. Chroniony workflow działa tylko przy pierwszym utworzeniu tej gałęzi na GitHub-hosted Windows 2025, z aktywnym Defenderem i sprawdzonymi wejściami. Wejście Test alpha.546: `AMC-Test-2026-11-30-2335.exe`, 214672343 bajty, SHA-256 `6e5cb70ec340c2a68eebcb6ca3e7b2ed745670bf056eb055a6823ce7b6969e09`.
- Testy przed wydaniem: 51 testów launchera i aktualizatora, 12 testów bram workflow, celowany test bezpieczeństwa FFmpeg; wszystkie przeszły. `dotnet build` aktualizatora: sukces, 0 ostrzeżeń i błędów.
- Stan kompilacji GitHub, weryfikacji artefaktów, publikacji, instalacji, uruchomienia obu profili i aktualnego pobierania AMC należy zapisać osobno po wykonaniu tych etapów.

## Ochrona pracy użytkownika

Instalację Test wykonać dopiero po zakończeniu bieżącego pobierania i upływie 15 minut, zgodnie z poleceniem użytkownika. Tuż przed zamknięciem sprawdzić aktywne nagrywania oraz harmonogram. Poprzednia izolowana próba nagrywania z harmonogramu na zainstalowanym Test alpha.546 zakończyła się prawidłowym plikiem MP3 (52973 bajty), lecz nie zastępuje kontroli rzeczywistej pracy użytkownika.

## Szkic instrukcji i listy zmian do odbioru

Po aktualizacji uruchom AMC Test i AMC Public z ich zwykłych skrótów. Sprawdź w menu/pomocy numer wersji oraz zwykłe odtwarzanie i zaplanowane nagranie. W Test `Alt+C` w Podcastach i YouTube otwiera anonimowe komentarze; w Public ta funkcja pozostaje niedostępna. Po instalacji aplikacja powinna sama ponownie się uruchomić. Poprawiono też pobieranie aktualnego pakietu FFmpeg.

To szkic dla użytkownika, nie opublikowana instrukcja ani lista zmian.
