# ACCESS-MESSAGES — ustawienia mowy prędkości i sesji

Data: 30.11.2026. Bieżące źródła AMC wxPython: `bb27a76a` (kod wydania `decf9476e4a7e9e93408493d0103e8c89aa585f5`). Lokalna instalacja AMC Test: `0.1.0-alpha.544`, potwierdzona manifestem po nocnej aktualizacji o 02:16. Audyt odczytowy, bez odtwarzania i bez otwierania widocznego interfejsu.

## Zgłoszenie i ustalenia

Użytkownik słyszy wartość prędkości po Shift+przecinek i Shift+kropka mimo wyłączonych komunikatów odtwarzania. Chce móc zdecydować globalnie i dla każdej sesji, które rutynowe komunikaty są mówione, w szczególności potwierdzenie sesji po Ctrl+cyfra. To rozwija wcześniejszy zapis `ACCESS-MESSAGES-20261128-dziedziczenie-sesji.md`: tamte ustawienia odtwarzania istnieją, ale nie obejmują wszystkich źródeł mowy. Wcześniejszy zapis nie jest dowodem odbioru całego interfejsu z NVDA.

### Potwierdzone w źródłach

| Zdarzenie | Bieżąca ścieżka | Usterka lub ograniczenie |
| --- | --- | --- |
| Shift+przecinek, Shift+kropka, Ctrl+kropka w głównym oknie | `gui.py::_set_rate` wywołuje zawsze `announcer.say(format_playback_rate(value))` | Omija `MessagePolicy` i nadpisanie sesji. Istniejący tekst `Prędkość normalna` wyjaśnia wartość neutralną. W odsłuchu nagrania osobna ścieżka `_announce_action("rate")` już czyta politykę. |
| Ctrl+cyfra, także ponowne wejście do tej samej sesji | `navigation.py::switch_session` zwraca `Announce`, a `gui.py::_run` wypowiada każdy taki zamiar bez kategorii | Brak przełącznika potwierdzenia sesji. Nazwa, widok i zaznaczony wiersz mogą powtarzać natywny odczyt fokusu NVDA. |
| Stare ustawienie `sessionMessages` i szablon `session.changed` | `transport_parity.py::load_message_policy` czyta tylko część pól `settings.messages`; `session.changed` jest w słowniku szablonów, ale nie na liście edytowalnych zdarzeń | Sesyjne potwierdzenie ma w profilu poprzednią decyzję, lecz nowy interfejs jej nie respektuje. Nie należy mylić szablonu tekstu z przełącznikiem mowy. |
| Spacja, strzałki, cyfry przewijania, głośność | `MessagePolicy`, `_session_messages` oraz część ścieżek transportu | Dziedziczenie ogólne/sesja działa dla tych rodzin, ale kilka podobnych potwierdzeń ma własne bezpośrednie `announcer.say`. |
| Samoczynne nowe utwory i odczyt listy | Osobne ustawienia globalne i sesyjne | Zachować ich niezależność od potwierdzeń poleceń. Odczyt fokusu natywnej listy pochodzi również z NVDA, nie tylko z komunikatu aplikacji. |

W ustawieniach globalnych istnieją: ogólna bramka rutynowej mowy, automatyczne utwory, wspólna bramka odtwarzacza, przewijanie, skoki cyframi, głośność, odtwarzanie/pauza, zakładki, treść skoku i wybrane szablony. Dialog sesji ma dziedziczenie dla obsługiwanych opcji transportu. Nie ma jawnego wyboru dla prędkości ani dla potwierdzenia przełączenia sesji. `Announce` przenosi tylko tekst, bez rodzaju i ważności zdarzenia; dlatego nie da się bezpiecznie zastosować jednej reguły do wszystkich jego wywołań. Bezpośrednie `announcer.say` obejmuje zarówno potwierdzenia, jak i błędy.

## Proponowany kontrakt mowy

1. Rozdzielić **komunikat aplikacji** od **odczytu kontroli pod fokusem NVDA**. Wyciszenie potwierdzenia Ctrl+cyfra usuwa dodatkowy komunikat aplikacji, ale nie ukrywa nazwy listy, roli, zaznaczenia lub komunikatu błędu, gdy fokus naprawdę się zmieni.
2. Rozróżnić zdarzenia: `odpowiedź na żądanie`, `błąd lub ostrzeżenie`, `rutynowe potwierdzenie`, `stan w tle`. Jawne pytania o czas lub parametry oraz błędy pozostają słyszalne. Wyciszone potwierdzenie aktualizuje dostępny status bez zdarzenia live region.
3. Dla rutynowych potwierdzeń przyjąć jedną kolejność: własny wybór sesji → ustawienie ogólne → zgodny z dotychczasowym zachowaniem domyślny stan. Globalna bramka rutynowej mowy pozostaje nadrzędna. Filtr należy zastosować w wspólnej bramie mowy na podstawie kategorii zdarzenia, nie osobno w kilkudziesięciu miejscach interfejsu.
4. Dodać globalne `Oznajmiaj zmianę prędkości` oraz w Ctrl+Alt+Enter `Zmiana prędkości w tej sesji: Jak ustawienie ogólne / Włączone / Wyłączone`, tylko tam, gdzie sesja rzeczywiście ma polecenie zmiany tempa. Nie utożsamiać tego z możliwością zapisania domyślnej prędkości: odsłuch bieżącego nagrania ma chwilową regulację nawet wtedy, gdy sesja Radio nie wystawia trwałej domyślnej prędkości. Brak zapisanego wyboru powinien dziedziczyć dotychczasową skuteczną politykę odtwarzania, więc już wyłączone komunikaty odtwarzania wyciszą tę usterkę. Zachować czytelny tekst `Prędkość normalna` dla wartości 1,00 i pełną etykietę w natywnej liście. NVDA może czytać zaznaczoną pozycję samoistnie; trzeba unikać jej podwójnego oznajmiania przez aplikację.
5. Dodać globalne `Oznajmiaj przełączenie sesji` oraz w ustawieniach każdej dostępnej sesji `Po przełączeniu na tę sesję: Jak ustawienie ogólne / Włączone / Wyłączone`. Dla istniejącego profilu globalny domyślny stan można odczytać z `settings.messages.sessionMessages`, bez zapisywania tam danych. Przy wyłączeniu zwykłe Ctrl+cyfra i ponowne wejście do tej samej sesji nie wywołują dodatkowej mowy. Niedostępna sesja nadal podaje przyczynę.
6. Później skatalogować potwierdzenia kolejki, ulubionych, ładowania, historii i automatycznego rozpoznawania, które nie pasują do obecnych rodzin. Pokazać zwięzłe grupy dopiero po sprawdzeniu ich rzeczywistych wywołań; nie dodawać przełącznika „wszystko wyłącz” dla błędów, próśb o zgodę, utraty nagrania ani wyników jawnych poleceń.

## Interfejs, testy i zakres

Nazwy opcji mają mówić o wyniku i efektywnym dziedziczeniu. Wartości modelu, identyfikatory sesji i obiekty nie mogą wejść do nazwy dostępnej. Ustawienia powinny stosować się bez restartu, także po Anuluj i ponownym otwarciu. Przy zmianie należy zaktualizować opis poleceń Shift+przecinek/Shift+kropka/Ctrl+kropka, Ctrl+cyfry oraz ustawień sesji w menu, Ctrl+F1, pełnej pomocy, palecie i instrukcji; skróty pozostają te same.

Testy celowane: kombinacje globalnie włączone/wyłączone i nadpisania sesji, ta sama i inna sesja, obsługiwana i nieobsługiwana zmiana prędkości, główne okno i odsłuch nagrania, status bez mowy, odpowiedzi jawne i błędy bez wyciszenia, profile Test/Public. Osobno sprawdzić z prawdziwym NVDA: początkowy fokus, wybór i strzałki w dialogach, Save/Cancel, powrót fokusu, powtórne otwarcie oraz czy natywne zdarzenia fokusu nie dublują komunikatu aplikacji. Test kodu lub dialogu na atrapach nie dowodzi rzeczywistej mowy NVDA.

Powyższy akapit był stanem audytu przed poprawką. Zastępuje go wynik prac z 30.11.2026 poniżej.

## Implementacja — 30.11.2026

- Karta **Komunikaty dostępności** w ustawieniach programu ma dwa nowe wybory: „Oznajmiaj zmianę prędkości” (dziedzicz odtwarzanie i pauzę / włączone / wyłączone) oraz „Oznajmiaj przełączenie sesji” (włączone / wyłączone). Odczytane wcześniej `sessionMessages` z profilu wspólnego jest stanem początkowym tego drugiego wyboru. Nowa wartość prywatna AMC nadpisuje go dopiero po zapisie.
- **Ctrl+Alt+Enter** otwiera ustawienia bieżącej sesji z odpowiednimi wyborami „Jak ustawienie ogólne / Włączone / Wyłączone”. Zmiana prędkości pojawia się wyłącznie w sesjach, które ją wykonują: Pliki lokalne, Podcasty, Radio Archiwista i Radio (odsłuch trwającego nagrania). Potwierdzenie przełączenia jest dostępne dla każdej znanej sesji. Wartość odziedziczona dla prędkości od razu mówi, czy skutecznie jest włączona.
- Shift+przecinek, Shift+kropka, Ctrl+kropka i regulacja prędkości w odsłuchu Radia przechodzą przez skuteczną politykę mowy. Gdy zapowiedź jest wyłączona, tekst stanu nadal jest dostępny bez wymuszania wypowiedzi. Dotychczasowy brak odrębnego wyboru dziedziczy komunikaty odtwarzania i pauzy, co usuwa zgłoszone bezwarunkowe czytanie prędkości.
- Zdarzenie przełączenia sesji ma własną kategorię. Ctrl+cyfra oraz ponowne wybranie tej samej sesji mogą pominąć dodatkową zapowiedź aplikacji, bez tłumienia natywnego odczytu fokusu NVDA, odpowiedzi na jawne pytania i błędów. Wyłączenie ogólnej mowy rutynowej nadal pozostaje nadrzędne.
- Opisy ustawień w Ctrl+F1, pełnej pomocy i Ctrl+Shift+K korzystają ze wspólnego modelu poleceń. Radio Archiwista ma teraz w menu i palecie działającą już wcześniej zmianę prędkości. Skróty się nie zmieniają. Dodano polskie etykiety dostępności i tłumaczenia angielskie nowych wyborów.

### Uzasadnienie i decyzje

Korekta użytkownika z 30.11.2026 zastępuje propozycję ograniczoną do audytu: oba wybory mają być wdrożone teraz. Domyślne dziedziczenie zachowuje dawne zachowanie tam, gdzie użytkownik nie zapisał własnego wyboru; istniejące wyłączenie komunikatów odtwarzania ucisza prędkość. Potwierdzenia sesji korzystają z istniejącego pola wspólnego profilu. Nie dodano ogólnego wyciszenia błędów ani odpowiedzi na jawne polecenia.

### Testy i wynik

Celowany zestaw bez widocznego interfejsu: 313 zaliczonych, 1 pominięty. Dwa niepowodzenia były wcześniejsze i niezwiązane ze zmianą: `test_f6_and_shift_f6_both_cross_between_list_and_player` oraz `test_menu_shortcut_labels_still_tell_the_truth` (Ctrl+Enter w odsłuchu). Osobny zestaw tłumaczeń: 136 zaliczonych, 1 pominięty, 3 stare niepowodzenia dotyczące braków katalogu istniejących napisów i szablonu przyszłego języka; nowy test etykiet przeszedł. Test pliku `test_radioarchiwista_review.py` wymaga prawdziwego `wx`, którego nie ma w globalnym Pythonie użytym do celowanych testów; nie traktować tej blokady środowiska jako wyniku aplikacji. Nowe testy modelu, GUI na atrapach, zapisu i ponownego otwarcia, cichego statusu oraz menu i palety przeszły. Odbiór w prawdziwym wx i NVDA pozostaje osobnym etapem.

### Znane ograniczenia

Natywny odczyt fokusu i wybranej pozycji listy należy sprawdzić z NVDA po bezpiecznej aktualizacji AMC Test. Testy bez widocznego interfejsu nie dowodzą, że czytnik nie odczyta tej samej wartości ze skupionej kontrolki. Nie uruchamiano Radia, odtwarzania ani nagrywania.

### Wersja i commit

Wersja źródeł: `0.1.0-alpha.545`. Commit źródeł i testów: `f1b664d4912e29069877e6cd1205a3225d51a8a3`. GitHub Actions `46484315444` zbudował oba profile z tego dokładnego commita; oba zadania mają wynik `success`. Manifesty instalatorów potwierdzają właściwy profil, wersję i źródła oraz `secretScan=passed`.

Test: `test-2026.11.30.1928`, `AMC-Test-2026-11-30-1928.exe`, 214641534 bajty, SHA-256 `31bc04523039c5bcd4c0ba8af48d906df0d5cbdfb6a59a2d58c6c605bd803bd0`.

Public: `public-2026.11.30.1929`, `AMC-Public-2026-11-30-1929.exe`, 134105170 bajtów, SHA-256 `5b587594c3950b63c9bd01c120d6eff6f9fa820d71f5b937818a03889ab55326`.

Oba instalatory pobrano do `D:\Projekty Codex\AMC - aktualizacja alpha.545` i porównano rzeczywisty SHA-256 z manifestem. Skrypt przygotowania publikacji zweryfikował je bez publikowania, a następnie opublikował Test jako prerelease i Public jako zwykłe wydanie. Niezależny odczyt GitHub potwierdził `isDraft=false`, odpowiednie profile, commit docelowy oraz zdalne nazwy, rozmiary, stan `uploaded` i SHA-256 obu instalatorów. Lokalne instalacje nie były aktualizowane ani uruchamiane, nie uruchomiono Radia. Odbiór z NVDA pozostaje otwarty.

### Materiał do dokumentacji użytkownika

Szkic instrukcji: Otwórz Ustawienia programu i kartę Komunikaty dostępności. „Oznajmiaj zmianę prędkości” domyślnie podąża za komunikatami odtwarzania i pauzy. Możesz włączyć ją lub wyłączyć niezależnie. „Oznajmiaj przełączenie sesji” decyduje o dodatkowym potwierdzeniu po Ctrl+cyfra. W wybranej sesji otwórz Ctrl+Alt+Enter, aby użyć ustawienia ogólnego albo zapisać osobny wybór. Gdy wyłączysz potwierdzenie, NVDA nadal czyta kontrolkę, na którą przeniesiono fokus. Polecenia prędkości nadal działają i pozostawiają wartość w statusie. Radio pokazuje wybór prędkości dla odsłuchu bieżącego nagrania; inne sesje pokazują go tylko przy obsługiwanej zmianie tempa.

Szkic listy zmian: Poprawiono nadmiarową zapowiedź prędkości. Dodano ustawienia jej mowy oraz potwierdzenia przełączania sesji, globalne i sesyjne. Wyrównano menu oraz paletę poleceń Radio Archiwisty z działającym skrótem zmiany prędkości. Tekst wymaga korekty i zatwierdzenia użytkownika przed publikacją jako przewodnik.
