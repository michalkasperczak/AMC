# Preset 0 w Radiu i historyczny preset 6 Podcastów

Data zgłoszenia: 29.11.2026, po instalacji alpha.543. Bieżące AMC wxPython, Test i Public. Stan 29.11.2026, 22:00: diagnoza, testy, build i publikacja alpha.544 potwierdzone; Public zainstalowany, Test czeka na koniec nagrań. Rzeczywisty odbiór NVDA pozostaje do potwierdzenia.

## Zgłoszenie i dowody

Użytkownik potwierdził, że w Radiu `Ctrl+Shift+0` nie daje żadnego komunikatu ani działania. Jest to nowy odbiór, który zastępuje wcześniejsze założenie z `MENU-001` z 20.10.2026, że dwie natywne drogi klawiatury wystarczają na tym komputerze. Radiowy preset 10 (wywoływany cyfrą 0) jest zapisany, a odczytowa próba `resolve_preset` znalazła jego bieżącą stację. Problem jest przed wykonaniem presetu. W krótkich próbach Windows odmówił rejestracji `Ctrl+Shift+0` kodem 1409 zarówno przy aktywnym AMC, jak i po przejściu do innego okna; `Ctrl+Shift+1` był wolny. Konto ma jeden polski układ klawiatury. Kod 1409 dowodzi zajętej kombinacji, ale nie identyfikuje programu, który ją zarejestrował. Nie zmieniano systemowych skrótów ani układu klawiatury.

W Podcastach `Ctrl+Shift+6` zgłaszał istniejący preset z „nieprzeniesionym rodzajem materiału”. Odczyt tylko wymaganych pól profilu wykazał stary `targetKind=episode` i identyfikator odcinka. Ten sam dokładny identyfikator nadal jest w bieżącej bazie podcastów. Obecny kod akceptował tylko nowsze `podcast-episode`, więc odrzucał materiał, zanim próbował go odczytać. Nie potrzeba ponownego przypisania ani zmiany danych użytkownika.

## Zmiana i zachowanie

`wxlite/amc_wx_lite/gui.py` nadal obsługuje `Ctrl+Shift+0` przez istniejący Win32 hotkey i wąski hook. Dodano zapasowy odczyt **wyłącznie** fizycznych klawiszy Ctrl, Shift i 0 co 20 ms, gdy działa GUI AMC; preset jest wywoływany tylko na przejściu ze zwolnionego do wciśniętego akordu, tylko gdy okno AMC jest aktywne, fokus nie jest w polu filtra i nie działa pomoc klawiatury. Wspólna bramka 250 ms usuwa podwójne zgłoszenie z natywnych dróg. Po zamknięciu AMC timer kończy pracę. To nie jest globalny skrót przechwytujący klawiaturę innych aplikacji. W trybie próby startowej pakietu timer nie działa.

W sesji Podcasty typ `episode` przechodzi tą samą drogą co `podcast-episode`: AMC odczytuje aktualny odcinek z bazy, uruchamia go, a gdy naprawdę go brak lub nie ma adresu, podaje istniejący, czytelny komunikat. Zapis presetu pozostaje bez zmiany. Radio, Podcasty i YouTube używają swoich sesji; stare ID techniczne i rodzaj zapisu nie są wypowiadane w zwykłym interfejsie.

Skróty pozostają `Ctrl+Shift+0` dla miejsca 10 oraz `Ctrl+Shift+6` dla miejsca 6. `Ctrl+Alt+P` otwiera listę presetów, `Ctrl+Alt+Shift+P` przypisuje zaznaczony element. Nie dodano nowych poleceń; menu, paleta i pomoc nadal wskazują te same działania i zakres sesji. Nie ma migracji danych.

## Weryfikacja i odbiór

Test źródłowy obejmuje akord fizyczny, zajęty globalny hotkey, pojedyncze wywołanie przy przytrzymaniu, nieaktywne okno, pomoc klawiatury, pole filtra i współpracę z poprzednimi drogami. Test presetu Podcastów sprawdza nowy i stary typ z aktualnym odczytem odcinka. Wspólny zestaw 139 testów logiki GUI, presetów Podcastów, odsłuchu i pobierania filmów przeszedł 29.11.2026. Rzeczywiste naciśnięcie na laptopie z NVDA i odsłuch zapisanej stacji oraz odcinka pozostają do sprawdzenia po instalacji.

Wersja alpha.544. Źródła `decf9476e4a7e9e93408493d0103e8c89aa585f5`; build `46307698056`, publikacja `46308549077`. Public zainstalowano i uruchomiono; Test pozostaje na alpha.543 podczas nagrań rozpoczętych o 22:00. Dokładny instalator i SHA-256 są w `RELEASE-ALPHA544-20261129-Test-Public.md`.
