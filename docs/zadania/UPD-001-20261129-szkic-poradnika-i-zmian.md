# UPD-001 — szkic poradnika i listy zmian

Szkic do korekty i zatwierdzenia przez użytkownika. Nie publikować jako gotowej instrukcji przed odbiorem na zainstalowanym AMC.

## Poradnik

AMC chroni aktywne nagrania i terminy z harmonogramu przed przerwaniem przez aktualizację. Gdy zakończysz nagrywanie wcześniej niż planowano, nowa wersja ponownie sprawdza bieżący stan. Jeśli nic nie jest nagrywane i nie zbliża się następny termin, aktualizacja może się rozpocząć. W czasie czynnego nagrania lub tuż przed zaplanowanym terminem AMC nadal odmówi i poprosi o ponowienie później.

Jeśli obecnie zainstalowana starsza wersja nadal zgłasza okno nagrywania po jego zakończeniu, nie zamykaj jej wymuszeniem. Zwykłe zamknięcie sprawdza stan nagrywania. Instalację nowszej wersji należy rozpocząć dopiero po potwierdzeniu, że nie trwa nagranie i nie ma bliskiego terminu z harmonogramu.

## Lista zmian alpha.543

- Poprawiono fałszywą odmowę aktualizacji po wcześniejszym zakończeniu zaplanowanego nagrania.
- Aktywne nagrania i bliskie terminy harmonogramu nadal są chronione.
- Bez zmian w skrótach, menu i etykietach NVDA.
- Testy źródeł: 35 testów Pythona oraz test hosta C# zaliczone. Instalatory Test i Public zostały zbudowane, zweryfikowane, opublikowane i zapisane w `D:\Projekty Codex\AMC - aktualizacja alpha.543`. Oba profile zainstalowano i uruchomiono ponownie; próbę zachowania aktualizatora i komunikatów NVDA w aplikacji trzeba jeszcze wykonać.
