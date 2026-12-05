# AMC-MSG — szybkie wyciszenie zapowiedzi następnego utworu

## Decyzja i korekta stanu źródeł — 5 grudnia 2026

Użytkownik polecił rozszerzyć `Ctrl+Shift+G` i wydać aktualizacje Test i Public.
Wcześniejsza ocena z 5 grudnia, że 185 pozycji `git status` w głównym katalogu
oznacza 185 nowych zmian do wspólnego wydania, była błędna. Główny katalog
`D:\Projekty Codex\AMC - integracja wxPython` pozostał na rozbieżnym commicie
z 23 listopada. Audyt z 3 grudnia opisał to przed tą pracą. Część plików
widocznych tam jako nieśledzone jest już w wydanej alpha.550. Nie ma dowodu,
że stan ten spowodowała praca nad BlindPilotem. Główny katalog zachowano.

## Zachowanie i lokalizacja

`Ctrl+Shift+G` przełącza **Automatyczne komunikaty odtwarzacza**. Po wyłączeniu
nie słychać samoczynnego tytułu następnego utworu w Plikach, Odsłuchu,
Podcastach i YouTube, Spotify, TIDAL-u oraz Radiu Archiwiście, ani metadanych
nowego utworu w Radiu. Dotychczasowe wyciszenie komunikatów przewijania,
głośności i odtwarzania pozostaje częścią tego skrótu. Potwierdzenie gestu:
„Automatyczne komunikaty odtwarzacza wyłączone” albo „… włączone”.
Odczyt na żądanie, błędy, stan transportu i sam dźwięk pozostają dostępne.
Skrót nie zmienia fokusu ani kolejności odtwarzania.

Ustawienie jest w Ustawieniach programu → Komunikaty dostępności. Osobny wybór
automatycznych zapowiedzi globalnie i w danej sesji zachowuje wartość; po
ponownym włączeniu skrótu obowiązuje ponownie. Polecenie jest dostępne w menu
Odtwarzanie, pomocy klawiatury `Ctrl+F1` i palecie `Ctrl+Shift+K` zgodnie z
możliwościami sesji. W profilu Public nie pokazuje sesji dostępnych tylko w
Test. Nie trzeba migrować ustawień.

## Źródła i uzasadnienie

W aktualnej bazie wydania alpha.551 istniała już wspólna decyzja o
automatycznej mowie z opcjami „zawsze”, „bieżąca sesja” i „nigdy”. Skrót
`Ctrl+Shift+G` jej nie uwzględniał. Wspólna bramka w `gui.py` sprawdza teraz
stan skrótu przed wyborem sesji. Odsłuch filtruje tytuł naturalnego następcy,
tak jak Pliki i Podcasty. Menu uwzględnia Radio Archiwistę, a opis polecenia
i pomoc przy ustawieniu objaśniają nowy zakres.

## Sprawdzenia i stan wydania

- 16 celowanych testów automatycznych przeszło, w tym przełączanie skrótu,
  wszystkie źródła, naturalny następca Odsłuchu, menu Radia Archiwisty.
- W szerszym przebiegu 236 testów przeszło, 6 nie przeszło w niezmienionych
  obszarach: `Shift+F6`, menu nagrań oraz atrapy Spotify. Te wyniki nie są
  dowodem niepowodzenia nowej bramki ani pełnej gotowości wydania.
- Wcześniejszy chroniony przebieg alpha.551 w GitHub Actions zakończył się
  błędem w kroku budowania obu profili; dziennik zadań jest niedostępny.
- Wersja źródeł kandydata: `0.1.0-alpha.552`, na bazie alpha.551 i
  opublikowanej alpha.550. Zmiana funkcji jest w commicie `690f3cc0`.
  Build, instalatory, publikacja, lokalna instalacja i odbiór NVDA wymagają
  osobnego potwierdzenia po wykonaniu.
- Działającej instalacji `D:\Projekty Codex\AMC Python\AMC.exe` nie zamknięto
  ani nie podmieniono. Użytkownik może ją zaktualizować w bezpiecznym momencie.

## Szkic instrukcji i listy zmian do korekty użytkownika

Gdy zapowiedzi przeszkadzają na chwilę, naciśnij `Ctrl+Shift+G`. AMC potwierdzi
ich wyłączenie. Muzyka przejdzie do kolejnego utworu bez automatycznego
odczytania jego tytułu. Naciśnij skrót ponownie, by przywrócić komunikaty.
Dokładniejsze reguły dla sesji ustawisz w Komunikatach dostępności.

Lista zmian: rozszerzono `Ctrl+Shift+G` o automatyczne tytuły kolejnych
utworów i ujednolicono działanie w Odsłuchu oraz Radiu Archiwiście.
Ten tekst jest szkicem i nie jest opublikowaną instrukcją użytkownika.
