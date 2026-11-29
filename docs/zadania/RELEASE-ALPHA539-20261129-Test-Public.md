# AMC Test i Public 0.1.0-alpha.539 — zapis wydania / Release record

Data: 29.11.2026. Źródła obu profili: `77a9b814eac30afa715c8edf774e98fa0cf3ba7c`. Workflow publikacji: `fc048336cb189e4a099d9a2d768a26eba52ee044` (zmienia tylko proces wydania). Wcześniejsze wspólne poprawki alpha.538 są zawarte w tych instalatorach; lokalną instalację alpha.538 pominięto po chronionym oknie nagrywania, przechodząc od razu do alpha.539.

## Zachowanie / User-visible behavior

- Radio Archiwista: Ctrl+Shift+D otwiera zakres początku i końca oraz opcjonalną nazwę pliku. Kolejne fragmenty można dodać podczas trwającego pobierania; 50 oczekujących zleceń jest wykonywanych po kolei, także z różnych dni. NVDA otrzymuje komunikat dodania do kolejki z nazwą i pozycją; start oraz wynik są ogłaszane osobno.
- Nazwa własna jest pojedynczą nazwą, bez ścieżki; AMC dodaje `.mp3`. Zajęta nazwa nie jest nadpisywana: nowy plik otrzymuje kolejną wolną nazwę z numerem. Przy braku bezpiecznego zapisu na danym systemie plików pojawia się jawny błąd zamiast częściowego lub nadpisanego pliku.
- Postęp pobierania w tle nie odbiera fokusu bieżącej listy. Pomyślny wynik, błąd i anulowanie zwalniają miejsce dla następnego fragmentu. Kolejka jest tylko w pamięci i nie wznawia się po zamknięciu AMC.
- W obu profilach są wcześniejsze poprawki odsłuchu nagrania, fokusu Podcastów i menu kontekstowego. Test ma Apple Music i HEOS, Public ich nie ma. AirPlay i HEOS nie były sprawdzane na odbiornikach podczas tego wydania.

English: Ctrl+Shift+D queues up to 50 pending Radio Archiwista excerpts, including different days, and accepts an optional safe MP3 filename. Existing files are preserved with a numbered alternative. Background progress preserves focus. The queue is in memory only. Shared fixes from alpha.538 are present in Test and Public; Apple Music and HEOS remain Test-only.

## Dowody / Evidence

- 210/210 testów wybranych funkcji: Radio Archiwista, skróty, paleta, menu, presety Podcastów i aktualizator. 15/15 testów fragmentu i natywnych okien wx. 43/43 testów logiki `gui.py` w osobnym procesie. Oddzielne procesy są wymagane, bo stary moduł `test_gui_logic.py` celowo podstawia atrapę `wx` i nie może współdzielić procesu z natywnymi testami GUI.
- GitHub Actions build `46204903093`: Test i Public `success`, commit źródeł `77a9b814`, wersja alpha.539, skan sekretów `passed`, kompilator Inno exit 0.
- GitHub Actions publish `46205544280`: Test i Public `success`. Oba wydania mają po cztery zasoby `uploaded`; SHA-256 i rozmiar zdalnego instalatora zgadzają się z lokalną kontrolą. Test jest prerelease; Public jest najnowszym wydaniem stabilnym.
- Test: `test-2026.11.29.0109`; `AMC-Test-2026-11-29-0109.exe`; 214654829 bajtów; SHA-256 `bf0e19f80a11f8e4828ff7b5c030f1763863a60148c5b81ead41029d93a3c996`.
- Public: `public-2026.11.29.0109`; `AMC-Public-2026-11-29-0109.exe`; 134099663 bajty; SHA-256 `c0db447901650bfb0ded404e52fb16fa390ee4e4331265406cc34f6d12c86be3`.
- Harmonogram obu profili przed instalacją nie miał chronionego okna. Aktualizator wykonał instalację bez wymuszonego zamykania. Manifesty obu instalacji: alpha.539, commit `77a9b814`, `sourceDirty=false`, poprawny profil. W każdym profilu po instalacji działa jedna instancja AMC.exe, python.exe i amc_lite_host.exe. Zainstalowany klient aktualizacji w obu profilach zwraca `available=False` i `Bieżąca wersja: 0.1.0-alpha.539`.
- Lokalne artefakty i skrypt preflight zachowano w `D:\Projekty Codex\AMC - integracja wxPython\work\release-alpha539-20261129`. Lista odbioru użytkownika: `D:\Projekty Codex\AMC - integracja wxPython\ODBIOR-AMC-2026-11-29.txt`.

## Odbiór i ograniczenia / Acceptance and limits

Rzeczywiste użycie z NVDA, wielodniowe pobieranie z usługi, nadpisanie presetu 2 oraz odsłuch na AirPlay i HEOS wymagają prób użytkownika. Nie przedstawiamy testów automatycznych jako potwierdzenia tych prób. Przed skasowaniem artefaktów należy zaczekać na odbiór; dokumentacja poniżej pozostaje szkicem do korekty.
