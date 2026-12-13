W stacjach radiowych HLS odtwarzanych przez FFmpeg zmniejszyliśmy ryzyko cyklicznych przerw w dźwięku. AMC pobiera w tle do pięciu sekund dźwięku i przekazuje go równomiernie do odtwarzacza oraz nagrywarki.

Odtwarzanie zaczyna się od przedostatniego dostępnego segmentu transmisji. Dźwięk może więc docierać później, zwykle o długość jednego segmentu. Skróty klawiszowe pozostają bez zmian.
