# Odsłuch nagrania — niezamówione komunikaty NVDA

Data zgłoszenia: 29.11.2026, po lokalnej instalacji Test i Public alpha.543. Dotyczy bieżącego AMC wxPython. Stan 29.11.2026, 22:00: poprawka źródłowa i testy odsłuchu, build oraz publikacja alpha.544 potwierdzone; Public zainstalowany, Test czeka na zakończenie rzeczywistych nagrań. Odsłuch NVDA jeszcze niepotwierdzony.

## Zachowanie i przyczyna

Użytkownik potwierdził, że alpha.543 działa i odsłuch jest lepszy, lecz w oknie odsłuchu trwającego nagrania NVDA sam czyta kolejne czasy albo procenty, po Spacji mówi „Wstrzymano”, a po Shift+przecinek lub Shift+kropka informuje o prędkości mimo wyciszenia. Jest to korekta wcześniejszego odbioru odsłuchu z 29.11.2026: działające skróty i status nie dowodzą, że okno jest ciche zgodnie z ustawieniami mowy. Późniejsza prośba użytkownika o pełny audyt komunikatów zastąpiła wstępny zakres obejmujący tylko pauzę i początkowy fokus.

Prywatne ustawienia Test mają `message_seek_messages=false`, `message_arrow_seek_messages=false`, `message_volume_messages=false` i `message_playback_messages=false`. Zwykłe odtwarzanie respektuje te przełączniki. Okno odsłuchu nagrania wysyłało jednak każde potwierdzenie przez `Announcer.say`, ignorując politykę sesji Radio. Co sekundę ustawiając wartość i nazwę suwaka, na którym pozostawał fokus, narażało też użytkownika na automatyczny odczyt zmieniającego się czasu lub procentu przez NVDA. Wcześniejsze testy alpha.540 sprawdziły jedynie odpowiedzi na żądanie i zdarzenie live region, bez bezczynnego odświeżania pod fokusem i bez wyłączonych przełączników mowy; dlatego nie wykryły regresji.

## Zmiana i miejsca działania

`RecordingMonitorDialog` w `wxlite/amc_wx_lite/gui.py` otrzymuje efektywną politykę komunikatów sesji Radio. Spacja na przycisku odsłuchu nadal wstrzymuje lub wznawia; jej potwierdzenie jest wypowiadane tylko wtedy, gdy włączono komunikaty odtwarzania. Tak samo działają potwierdzenia zmiany prędkości przez Shift+przecinek i Shift+kropkę, zgodnie z korektą użytkownika z tej samej daty. Skoki strzałkami i Home/End, skoki cyframi oraz głośność korzystają ze swoich oddzielnych przełączników. Wyłączone potwierdzenia pozostają w dostępnym polu statusu bez wymuszonej wypowiedzi. Błędy nadal są ogłaszane.

Po otwarciu fokus trafia na przycisk pauzy, którego etykieta zmienia się tylko przy rzeczywistej zmianie stanu. Pasywny odczyt statusu co sekundę nie zmienia wartości, zakresu ani nazwy suwaka, kiedy suwak ma fokus; po jego opuszczeniu lub po świadomym skoku suwak synchronizuje się z bieżącą pozycją. Pozostałe kontrolki otrzymują nowe wartości i etykiety tylko po rzeczywistej zmianie. Ctrl+Shift+E/R/T nadal podaje czas na żądanie. Strzałki, cyfry, F1, Ctrl+F1, Shift+F10 i Ctrl+Shift+K pozostają obsługiwane w tym oknie. Nie ma migracji ustawień ani zmian skrótów, menu i palety; istniejące przełączniki mowy teraz obejmują również odsłuch nagrania. Po zamknięciu fokus wraca na listę nagrań.

## Weryfikacja

- `python -m pytest -q -p no:cacheprovider -o pythonpath=wxlite wxlite/tests/test_gui_logic.py wxlite/tests/test_podcast_presets.py wxlite/tests/test_radio_recording.py wxlite/tests/test_youtube_video_download_contract.py` — 139 zaliczonych, 0 pominiętych. Syntetyczny test cyfry 0 uniezależniono od rzeczywiście naciśniętych klawiszy modyfikujących na komputerze użytkownika.
- Testy sprawdzają wyciszone i włączone potwierdzenie startu, pauzy i prędkości, oddzielne przełączniki skoków strzałkami i procentami, wyłącznik całej mowy rutynowej, brak wypowiedzi przy pasywnym statusie, przekazanie polityki z sesji Radio, fokus na stabilnej kontrolce, bezczynny odczyt pod fokusem suwaka i mapowanie skoku procentowego na polecenie hosta `seek`.
- Szerszy zestaw z `test_transport_parity.py` miał 117 zaliczonych i dwa starsze niepowodzenia niezwiązane z tą zmianą: oczekiwanie `Shift+F6` jako starego widoku odtwarzacza oraz brak dynamicznego `Ctrl+Enter` dla odsłuchu w statycznym zestawie skrótów testu. Wynik nie jest pełną zieloną regresją.
- Rzeczywista mowa NVDA, fokus po otwarciu, Spacja, nawigacja suwaka oraz powrót fokusu po zamknięciu wymagają próby w zainstalowanym wydaniu. Dotychczasowa alpha.543 nie zawiera tej poprawki.

## Wersja

Wydanie: alpha.544, źródła `decf9476e4a7e9e93408493d0103e8c89aa585f5`, build `46307698056`, publikacja `46308549077`. Public zainstalowano i uruchomiono z manifestem tej wersji; Test pozostaje na alpha.543 podczas nagrań z 22:00. Dokładne pliki i SHA-256 zapisano w `RELEASE-ALPHA544-20261129-Test-Public.md`.
