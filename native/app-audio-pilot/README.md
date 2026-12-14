# Dźwięk aplikacji w AMC

Aktualizacja z 14 grudnia 2026 – od alpha.569 moduł trafia do profili Public i Test. Zastępuje wcześniejszy status samodzielnego prototypu. Wymaga Windows z procesowym przechwytywaniem WASAPI oraz kompilatora Rust z obsługą wydania 2024 i zależności Cargo.lock przy budowie. Instalator zawiera gotowy amc_app_audio.exe, licencję AirTandem i teksty licencji pozostałych zależności. Budowę uruchamia wxlite/tools/Build-AMCBundle.ps1. Wbudowane moduły airtandem-audio, airtandem-airplay, airtandem-cast i airtandem-upnp pochodzą z https://github.com/kieranlittle667/airtandem, rewizja 46eeb769dba34477e87b4c01240c094c2d539d24, MIT.

Ctrl+Alt+F5 – otwórz osobne okno sesji. Ctrl+Shift+S – przycisk Przesyłanie dźwięku aplikacji. Polecenie jest dostępne w menu i palecie. Instrukcja w wxlite/JAK_TESTOWAC.md.

Przekazywany jest dźwięk wybranego procesu i procesów potomnych, również wielu kart jednej przeglądarki. Użytkownik potwierdza aplikację i odbiorniki przed uruchomieniem. Bez domyślnego przejścia na dźwięk systemu lub mikrofon, zapisu źródła i automatycznego łączenia. Wybranie kilku wyjść nie zapewnia synchronizacji. Odbiornik może odtwarzać wcześniej zbuforowane dane. W razie braku połączenia, braku aplikacji lub błędu odświeżenia należy użyć F5 i wybrać ponownie. Zależności i kod przechwytywania nie są dzielone ze stanem ustawień osobnej aplikacji AirTandem.
