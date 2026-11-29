# Odsłuch nagrania — niezamówione komunikaty NVDA

Data zgłoszenia: 29.11.2026, po lokalnej instalacji Test i Public alpha.543. Dotyczy bieżącego AMC wxPython. Stan: poprawka źródłowa i testy odsłuchu; build, publikacja, instalacja tej kolejnej poprawki oraz odsłuch NVDA jeszcze niepotwierdzone.

## Zachowanie i przyczyna

Użytkownik potwierdził, że alpha.543 działa i odsłuch jest lepszy, lecz w oknie odsłuchu trwającego nagrania NVDA sam czyta kolejne czasy albo procenty, a po Spacji mówi „Wstrzymano”. Jest to korekta wcześniejszego odbioru odsłuchu z 29.11.2026: działające skróty i status nie dowodzą, że okno jest ciche zgodnie z ustawieniami mowy.

Prywatne ustawienia Test mają `message_seek_messages=false`, `message_arrow_seek_messages=false`, `message_volume_messages=false` i `message_playback_messages=false`. Zwykłe odtwarzanie respektuje te przełączniki. Okno odsłuchu nagrania wysyłało jednak każde potwierdzenie przez `Announcer.say`, ignorując politykę sesji Radio. Co sekundę ustawiając wartość i nazwę suwaka, na którym pozostawał fokus, narażało też użytkownika na automatyczny odczyt zmieniającego się czasu lub procentu przez NVDA.

## Zmiana i miejsca działania

`RecordingMonitorDialog` w `wxlite/amc_wx_lite/gui.py` otrzymuje efektywną politykę komunikatów sesji Radio. Spacja na przycisku odsłuchu nadal wstrzymuje lub wznawia; jej potwierdzenie jest wypowiadane tylko wtedy, gdy włączono komunikaty odtwarzania. Tak samo działają potwierdzenia zmiany prędkości przez Shift+przecinek i Shift+kropkę, zgodnie z korektą użytkownika z tej samej daty. Skoki strzałkami i Home/End, skoki cyframi oraz głośność korzystają ze swoich oddzielnych przełączników. Wyłączone potwierdzenia pozostają w dostępnym polu statusu bez wymuszonej wypowiedzi. Błędy nadal są ogłaszane.

Po otwarciu fokus trafia na przycisk pauzy, którego etykieta zmienia się tylko przy rzeczywistej zmianie stanu. Suwak nadal pokazuje i udostępnia aktualną pozycję, ale jego zmiana co sekundę nie odbywa się pod fokusem. Strzałki, cyfry, Ctrl+Shift+E/R/T, F1, Ctrl+F1, Shift+F10 i Ctrl+Shift+K pozostają obsługiwane w tym oknie. Nie ma migracji ustawień ani zmian skrótów, menu i palety; istniejące przełączniki mowy teraz obejmują również odsłuch nagrania. Po zamknięciu fokus wraca na listę nagrań.

## Weryfikacja

- `python -m pytest -q -p no:cacheprovider -o pythonpath=wxlite wxlite/tests/test_radio_recording.py` — 70 zaliczonych, 0 pominiętych. Syntetyczny test cyfry 0 uniezależniono od rzeczywiście naciśniętych klawiszy modyfikujących na komputerze użytkownika.
- Testy sprawdzają wyciszone i włączone potwierdzenie pauzy, oddzielne przełączniki skoków strzałkami i procentami, przekazanie polityki z sesji Radio, fokus na stabilnej kontrolce i mapowanie skoku procentowego na polecenie hosta `seek`.
- Szerszy zestaw z `test_transport_parity.py` miał 117 zaliczonych i dwa starsze niepowodzenia niezwiązane z tą zmianą: oczekiwanie `Shift+F6` jako starego widoku odtwarzacza oraz brak dynamicznego `Ctrl+Enter` dla odsłuchu w statycznym zestawie skrótów testu. Wynik nie jest pełną zieloną regresją.
- Rzeczywista mowa NVDA, fokus po otwarciu, Spacja, nawigacja suwaka oraz powrót fokusu po zamknięciu wymagają próby w zainstalowanym wydaniu. Dotychczasowa alpha.543 nie zawiera tej poprawki.

## Wersja

Wydanie docelowe: alpha.544. Numer commitu źródeł, runy build/publikacji, instalator i stan lokalnej instalacji zostaną dopisane po ich wykonaniu.
