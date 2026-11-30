# ACCESS-MESSAGES — audyt mowy i plan uporządkowania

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

Status: audyt i projekt, **bez zmian kodu, testów, builda, instalacji nowej wersji ani publikacji**. Migracja zapisanego profilu nie powinna być potrzebna; nowe pola mogą być opcjonalne i dziedziczące. Docelowy przewodnik i changelog pozostają szkicem do korekty użytkownika po implementacji i odbiorze.
