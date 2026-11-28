# AMC Test i Public alpha.536 — szkic instrukcji i listy zmian

Szkic do korekty i odbioru użytkownika. Nie jest zatwierdzoną instrukcją.

## Instrukcja — polski

- Podczas nagrywania otwórz listę Nagrywane przez `Alt+R`. `Enter` uruchamia odsłuch zgodnie z ustawieniem Ustawienia → Radio: na żywo albo od początku dostępnego fragmentu. `Ctrl+Enter` używa drugiego sposobu. W oknie odsłuchu `Home` przechodzi do początku dostępnego fragmentu, `End` wraca na żywo, strzałki przesuwają, a `Spacja` wstrzymuje tylko odsłuch. `Ctrl+Shift+E`, `Ctrl+Shift+R` i `Ctrl+Shift+T` czytają czasy bufora. `Escape` zamyka odsłuch, a `Ctrl+R` zatrzymuje wskazane nagranie. Szybkie ponowne otwarcie okna nie pozwala staremu oknu zatrzymać nowego odsłuchu.
- W Radiu Archiwiście zaznacz nagranie. `Ctrl+Alt+Shift+1–0` przypisuje je do miejsca presetu, `Ctrl+Alt+Shift+P` otwiera wybór miejsca, a `Ctrl+Shift+1–0` uruchamia zapisane nagranie. Preset stacji lub listy „Najnowsze nagrania” otwiera odpowiednią listę. Niedostępne już nagranie otrzymuje komunikat zamiast uruchomienia starego adresu.
- W TIDAL i w filmach YouTube sesji Podcasty `Spacja` wstrzymuje lub wznawia odtwarzanie. Potwierdzenie głosowe stosuje ustawienia komunikatów ogólnych i ustawienia sesji pod `Ctrl+Alt+Enter`. Błędy nadal są czytane. `NVDA+End` odczytuje opis bieżącego odtwarzania, w tym bitrate, jeśli źródło dostarcza dane do jego wyliczenia.
- W Bibliotece Podcastów `Ctrl+Shift+L` dodaje lub usuwa podcast. Jeśli w trakcie odświeżania przesuniesz kursor na inny nadal istniejący podcast, wybór pozostanie na nim. Przy usunięciu wskazanego podcastu AMC wybiera sąsiada.

## Draft guide — English

- During a recording, open Recorded with `Alt+R`. `Enter` starts monitoring from the position selected in Settings → Radio: live or the beginning of the available buffer. `Ctrl+Enter` uses the other position. In the monitor, `Home` goes to the buffer start, `End` returns live, arrow keys seek, and `Space` pauses monitoring only. `Ctrl+Shift+E`, `Ctrl+Shift+R`, and `Ctrl+Shift+T` read buffer times. `Escape` closes monitoring; `Ctrl+R` stops the selected recording. Quickly reopening the monitor no longer lets an old window stop the new session.
- In Radio Archiwista, select a recording. `Ctrl+Alt+Shift+1–0` assigns it directly, `Ctrl+Alt+Shift+P` chooses a preset slot, and `Ctrl+Shift+1–0` starts the saved recording. A station or Latest recordings preset opens its list. An unavailable recording produces a message instead of playing a stale URL.
- In TIDAL and YouTube videos in Podcasts, `Space` pauses or resumes playback. The spoken confirmation follows global and session message settings under `Ctrl+Alt+Enter`. Errors remain audible. `NVDA+End` reads current playback details, including bitrate when the source provides enough information to calculate it.
- In the Podcasts Library, `Ctrl+Shift+L` adds or removes a podcast. Moving the cursor during the refresh keeps the new selection if it still exists. If the selected podcast was removed, AMC chooses a neighbour.

## Lista zmian / Changelog draft

- Test i Public otrzymują te same poprawki odsłuchu nagrania, presetów Radia Archiwisty, komunikatów Spacji TIDAL/YouTube i fokusu Biblioteki Podcastów. Test zachowuje Apple Music i HEOS; Public ich nie zawiera.
- Both profiles share the recording monitor, Radio Archiwista recording presets, TIDAL/YouTube Space confirmations and Podcasts Library focus fix. Apple Music and HEOS remain Test-only.
- Próbę AirPlay na Sonosie „Biuro” odłożono na popołudnie. Odbiór z żywym NVDA, TIDAL i odbiornikiem nie wynika z testów automatycznych.
- The Sonos Biuro AirPlay test is postponed until the afternoon. Automated tests do not establish live NVDA, TIDAL or receiver acceptance.
