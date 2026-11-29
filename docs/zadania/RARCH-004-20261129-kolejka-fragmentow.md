# RARCH-004 — kolejka i nazwa fragmentów Radio Archiwisty

Data decyzji: 29.11.2026. Wersja docelowa: AMC Test i Public `0.1.0-alpha.539`. Stan tego zapisu: zmiana źródeł i testy celowane; commit, kompilacja, GitHub, instalacja i ręczny odbiór NVDA są osobnymi bramkami. Numer commitu i wynik wydania dopisze zapis wydania.

## Zachowanie / Behavior

PL: W sesji Radio Archiwista `Ctrl+Shift+D`, menu **Pliki → Pobierz fragment nagrania…** i paleta `Ctrl+Shift+K` otwierają ten sam formularz dla zaznaczonego nagrania. Pod początkiem i końcem jest trzecie, opcjonalne pole **Nazwa pliku**. Podaje się samą nazwę bez ścieżki; rozszerzenie `.mp3` AMC dodaje samo. Puste pole zachowuje nazwę automatyczną z zakresem czasowym. Enter zatwierdza, Escape anuluje. Błędna nazwa daje komunikat i fokus wraca do pola. Po zamknięciu formularza fokus wraca do listy lub odtwarzacza.

EN: In Radio Archiwista, `Ctrl+Shift+D`, **File → Download recording fragment…**, and the `Ctrl+Shift+K` palette open the same range dialog. Its optional **File name** field accepts a single name without a path; AMC supplies `.mp3`. An empty field keeps automatic range-based naming. Enter confirms; Escape cancels. An invalid name produces an explanation and returns focus to that field.

PL: Pierwszy fragment pobiera się w tle. Kolejne żądania można podać od razu, także dla innych dni. AMC zapamiętuje nagranie, zakres i nazwę z chwili zatwierdzenia, mówi „Dodano do kolejki pobierania: … Pozycja N” i przetwarza po jednym. Każdy wynik lub błąd ma własny komunikat; błąd jednego zadania nie zatrzymuje następnych. Zakończenie w tle nie zabiera fokusu z innej kontrolki. Limit kolejki to 50 oczekujących fragmentów. Kolejka jest pamięciowa na czas działania AMC; zamknięcie aplikacji nie zachowuje jeszcze niezaczętych zadań.

EN: The first fragment downloads in the background. Further requests, including other recording days, queue immediately. Each request keeps its recording, range and name from confirmation time. AMC announces its queue position and processes one download at a time. Each result or failure is announced separately; a failure does not stop later work. Background completion does not move focus away from another control. Up to 50 fragments can wait. Pending requests live only in memory and do not survive closing AMC.

PL/EN: Wspólna komenda jest widoczna w menu, pomocy kontekstowej `Ctrl+F1`, pełnej pomocy i palecie. W Podcastach i YouTube `Ctrl+Shift+D` nadal oznacza pobieranie wideo. Public i Test dostają tę samą funkcję; wyłącznie Apple Music i HEOS pozostają ograniczone do Test. Ta decyzja zastępuje historyczne zdanie z RARCH-002, że pobieranie fragmentów nie jest dostępne w Public.

## Bezpieczeństwo plików / File safety

Host przycina źródło do prywatnego katalogu tymczasowego. Dopiero po pomyślnym eksporcie AMC publikuje fragment pod wolną nazwą, atomowo tworząc twarde dowiązanie. Jeżeli system plików nie obsługuje tej operacji, AMC zgłasza błąd bez tworzenia częściowego MP3 o docelowej nazwie. Kolizja powstała podczas transferu otrzymuje numer `-2`, `-3` itd. Istniejący plik nie jest nadpisywany ani usuwany. Nazwy zawierające separator ścieżki, znaki niedozwolone przez Windows, nazwę urządzenia albo ponad 150 znaków są odrzucane.

## Sprawdzenie / Verification

- Testy modułów `test_radioarchiwista_fragment.py`, `test_radioarchiwista_fragment_gui.py`, `test_radioarchiwista_download_gui.py`: **15 zaliczonych** 29.11.2026. Obejmują kolejkę dwóch dni i dwóch nazw, kontynuację po błędzie, pełne pobranie przed fragmentem, kolizję nazwy podczas eksportu, brak częściowego pliku na nieobsługiwanym systemie plików, powrót fokusu, anulowanie, historię i parytet skrótu/menu/palety/pomocy.
- Nie wykonano tutaj pobierania z żywej usługi, ręcznego NVDA ani kompilacji. Po instalacji sprawdzić dwa kolejne fragmenty z różnych dni, nazwę własną, brak nadpisania i to, że można pracować w innym miejscu AMC podczas pobierania.

## Szkic instrukcji i listy zmian / Draft only

PL instrukcja: „W Radio Archiwiście zaznacz nagranie i naciśnij Ctrl+Shift+D. Podaj zakres, opcjonalnie nazwę pliku, i potwierdź Enterem. Możesz od razu zlecić następne fragmenty z innych dni; AMC pobierze je po kolei. Zapisane pliki pojawią się w Historii pobrań pod Ctrl+J.”

EN guide: “Select a Radio Archiwista recording and press Ctrl+Shift+D. Enter the range and, optionally, a file name, then press Enter. You can queue more fragments from other days; AMC downloads them in order. Saved files appear in Download history under Ctrl+J.”

PL zmiana: „Pobieranie fragmentów Radio Archiwisty obsługuje kolejkę i własne nazwy plików, bez nadpisywania istniejących nagrań.”

EN changelog: “Radio Archiwista fragment downloads now support a queue and custom file names without overwriting existing recordings.”
