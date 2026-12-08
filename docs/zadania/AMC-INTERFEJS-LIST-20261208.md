# AMC alpha.555 — Kosz, Historia nagrywania i harmonogramy

## Status

Źródła obu profili są przygotowane na opublikowanej bazie alpha.554.

## Materiał do dokumentacji użytkownika

- Na listach plików Shift+Delete otwiera pytanie o przeniesienie zaznaczonych
  plików do Kosza Windows. Enter zatwierdza domyślne „Tak”, a Escape lub „Nie”
  przywraca fokus listy bez przenoszenia plików. W Ustawieniach programu
  (Ctrl+,), na karcie Ogólne, można zaznaczyć „Przenoś pliki do Kosza bez
  potwierdzenia”. Dotychczasowe profile domyślnie pytają.
- W Historii nagrywania (Alt+Shift+R) Ctrl z górą lub dołem wybiera poprzedni
  lub następny widoczny plik o tym samym pierwszym słowie nazwy. Wielkość liter
  jest pomijana. Brak wyniku pozostawia bieżący wybór i daje komunikat.
- Na liście harmonogramów (Ctrl+Shift+H) F2 zmienia nazwę planu. Pusta nazwa
  przywraca jako etykietę nazwę stacji. Shift+F2 edytuje samo pole „Szablon
  nazwy pliku”. Enter zapisuje, Escape anuluje. Po zapisie słychać „Nazwa
  harmonogramu” lub „Zapisano szablon nazwy pliku planu” i nazwę planu.
- Ctrl+Lewo skraca, Ctrl+Prawo wydłuża plan o dokładnie 5 minut. Po zapisie
  AMC mówi np. „Długość nagrania 45 minut. Koniec o 18:45”. Przy przejściu
  przez północ podaje również datę końca. Skrót zachowuje start, typ i dni
  powtarzania oraz podział na części. Przy ograniczeniu pojawia się wyjaśnienie.
- Na harmonogramach Ctrl+Góra/Dół nadal przechodzi między widocznymi planami
  tej samej stacji. Pomoc F1 i Ctrl+F1, menu Shift+F10 oraz paleta Ctrl+Shift+K
  korzystają z katalogu poleceń listy i bieżącej dostępności.
- Zachowanie wspólne dla AMC Test i AMC Public. Nowe ustawienie Kosza ma
  wartość domyślną zgodną ze starszymi profilami.

## Uzasadnienie i decyzje

- Korekty z 08.12.2026 ustalają „Tak” jako domyślny wybór w pytaniu Kosza.
  Regulacja długości została przeniesiona z propozycji Ctrl+Góra/Dół na
  Ctrl+Lewo/Prawo, gdyż Ctrl+Góra/Dół już nawiguje w obrębie stacji.
  Shift+F2 przyjęto do samodzielnej edycji szablonu pliku.
- Test i Public powstają z czystych źródeł alpha.554. Dołączono uzgodnione
  poprawki z głównego katalogu oraz korektę skrótów. Ustawienie nazwy
  uzupełnia domyślny szablon zgodnie z pełnym edytorem i szanuje własny szablon.
- Skróty regulacji zapisują dokładnie pięć minut albo odmawiają przy
  naruszeniu ograniczeń czasu lub podziału na części.

## Testy i wynik

Testy celowane bez otwierania okien na bazie alpha.554 po przeniesieniu zmian:
221 zaliczonych, 1 test żywego hosta odfiltrowany. Polecenie w katalogu
drzewa wydania po ustawieniu PYTHONPATH na wxlite i PYTHONDONTWRITEBYTECODE=1.

```powershell
& 'D:/Projekty Codex/AMC - zależności/python-test-envs/wxpython-4.3.1-cp314/Scripts/python.exe' -B -m pytest -q --tb=short -o faulthandler_timeout=35 -p no:cacheprovider --basetemp 'C:/Users/micha/Documents/Codex/2026-12-08/a/work/amc-alpha555-tests' wxlite/tests/test_amc_schedule_alpha555.py wxlite/tests/test_amc_interface_contract.py wxlite/tests/test_recording_history_mutations_gui.py wxlite/tests/test_radio_schedule_keyboard.py wxlite/tests/test_radio_schedule_skip.py wxlite/tests/test_radio_schedule_management.py wxlite/tests/test_general_settings_dialog.py wxlite/tests/test_state_store.py wxlite/tests/test_shortcuts.py wxlite/tests/test_shortcut_customization.py wxlite/tests/test_command_palette.py -k 'not real_host'
```

Wyniki instalatorów i publikacji mają osobny raport wydania.

## Znane ograniczenia

Szybkie zmiany harmonogramu nie są dostępne podczas nagrywania ani dla
archiwalnego planu. Głos i fokus w zainstalowanym AMC czekają na odbiór NVDA.

## Wersja i commit

Wersja techniczna 0.1.0-alpha.555 na bazie wydania alpha.554 (484ff63f).

## Szkic listy zmian

- Escape zamyka potwierdzenie Kosza. Domyślna odpowiedź to „Tak”. Pytanie
  można wyłączyć w ustawieniach.
- Historia nagrywania umożliwia przechodzenie między plikami według pierwszego
  słowa nazwy.
- Harmonogram zyskał szybką zmianę nazwy, szablonu pliku i długości nagrania.
