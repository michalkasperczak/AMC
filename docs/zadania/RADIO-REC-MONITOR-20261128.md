# Odsłuch nagrania: odporność na szybkie ponowne otwarcie / Recording monitor session ownership

Data / Date: 28.11.2026. Kod / Code: `b1413e79`.
Wersja bazowa / Base version: alpha.535; wydanie z poprawką oczekuje na pipeline wydania.

## PL

Korekta użytkownika z 28.11.2026 potwierdza, że odsłuch i odtwarzacz nagrania mają działać jednakowo w profilach Test i Public. Zastępuje to wcześniejsze domniemanie, że odsłuch może być tylko w Test. W obu profilach dostępność opiera się na wspólnej funkcji `recording`. Historyczny znacznik manifestu `recording.monitor` pozostaje w Test dla zgodności ze starszym aktualizatorem; nie steruje dostępnością poleceń.

Zachowanie użytkownika pozostaje zgodne z [kontraktem z 25.11](RADIO-REC-MONITOR-20261125.md): Radio → Alt+R → Enter otwiera odsłuch od miejsca wybranego w Ustawieniach → Radio (domyślnie na żywo), Ctrl+Enter uruchamia przeciwny początek. W oknie są suwak, Home/End, strzałki i głośność, Shift+, / Shift+. do tempa, Ctrl+. do normalnego tempa, Ctrl+Shift+E/R/T do czasu bufora, spacja do pauzy, Enter na osi czasu mówi „Odsłuch nagrania”, Escape tylko zamyka odsłuch, Ctrl+R zatrzymuje wskazane nagranie. F2 na liście zmienia nazwę pliku. Menu, paleta i pomoc pokazują Enter, Ctrl+Enter i F2 dla aktywnego nagrania w obu profilach. W tej korekcie nie zmieniono skrótów ani komunikatów NVDA.

Przyczyna naprawionego błędu: zamknięcie pierwszego okna wysyłało asynchroniczne `stop`; po ponownym Enter dla tego samego nagrania mogło dotrzeć już po nowym `start` i wyłączyć nowy odsłuch. Nowe okno nadaje własny identyfikator sesji, przesyła go do hosta przy każdym poleceniu, a host odsyła go przy starcie i sprawdza przy stop. Host wykonuje całe polecenia odsłuchu w kolejności, łącznie z fizycznym startem/stopem wyjścia audio. Stary klient bez identyfikatora pozostaje obsługiwany. Identyfikator nie jest etykietą dostępną dla NVDA.

Testy: przed zmianą test C# spóźnionego stop był czerwony z komunikatem o wyłączeniu ponownie otwartego odsłuchu; po zmianie `LiteHost.HandlerTests` jest zielony. Testy Python: 72 zaliczone (`test_radio_recording.py`, `test_release_profile.py`), w tym zamknięcie GUI przed odpowiedzią na start i zgodność Ctrl+Enter Test/Public. Test C# sprawdza też serializację równoległego polecenia przez blokadę. Nie uruchamiano odtwarzania na urządzeniu użytkownika ani ręcznego testu NVDA. Kompilacja pełnego instalatora i publikacja nie należą do tego commita; obsługuje je wspólny etap wydania.

Szkic instrukcji i listy zmian do odbioru użytkownika: „Po otwarciu aktywnego nagrania możesz szybko zamknąć i ponownie otworzyć odsłuch. Spóźnione zamknięcie starego okna nie zatrzyma nowego odsłuchu.” Nie publikować automatycznie.

## EN

The user's correction of 28 November 2026 confirms that recording monitoring and its player belong in both Test and Public. This supersedes the earlier assumption that the monitor might be Test-only. Both profiles expose the shared `recording` capability. The historical `recording.monitor` manifest marker remains Test-only for older updater compatibility; it does not gate the commands.

The user-facing contract remains as recorded on 25 November: Radio → Alt+R → Enter uses the saved start position (live by default); Ctrl+Enter uses the opposite position. The player provides a timeline, Home/End, arrows, volume, speed controls, Ctrl+Shift+E/R/T buffer reports, pause, Escape to close the listener, and Ctrl+R to stop the selected recording. Enter on the timeline says “Odsłuch nagrania” (“Recording monitor”); F2 on the list renames the active file. Menu, palette, and help expose Enter, Ctrl+Enter, and F2 for an active recording in both profiles. This fix changes no shortcut or screen-reader message.

Cause: an asynchronous stop from a closed dialog could arrive after a new start for the same recording and detach the new listener. Each dialog now sends its own session token; the host returns it on start and checks it on stop. A separate gate orders complete monitor commands, including audio output side effects. Legacy clients without a token remain accepted. The token is never used as an accessible label.

Verification: the C# stale-stop regression failed before the fix and passes afterward. `LiteHost.HandlerTests` passes; 72 Python recording/profile tests pass, including close-before-start-response and Test/Public Ctrl+Enter parity. The C# suite also checks serialization of parallel monitor commands. Live audio and manual NVDA acceptance remain pending. A full installer build and publication are separate release steps.

Draft guide/changelog text for user review: “You can close and quickly reopen a running recording monitor. A late close from the old window will not stop the new listener.” Do not publish this draft automatically.
