"""Przyrostowa aktualizacja zwyklych natywnych list Windows.

Plan operacji sluzy zwyklym listom AMC. Pliki lokalne uzywaja tych samych
wierszy i tekstow, lecz przy duzej bibliotece wystawiaja licznik listy
wlascicielskiej oraz odswiezaja pojedyncze zmienione indeksy.

CO TEN MODUL ROBI I CZEGO NIE ROBI

* Robi: porownuje stan POKAZANY z stanem ZADANYM i oddaje najmniejszy plan
  operacji (``DeleteRow`` / ``InsertRow`` / ``SetField``). Gdy nic sie nie
  zmienilo, plan jest PUSTY -- i to jest cel zmiany: dawniej kazde wywolanie
  ``_sync_views`` (takze po samym komunikacie, Ctrl+C czy ticku statusu)
  przestawialo licznik wirtualnej listy i odswiezalo CALY zakres wierszy.
* Nie robi: niczego z czytnikiem ekranu. Nie wycisza, nie usypia, nie udaje
  fokusu. Mniej zbednych operacji na kontrolce to mniej zbednych zdarzen
  a11y -- ale dowodem mowy jest zywy NVDA, nie ten plik.

DWIE OSOBNE RZECZY DO PORONANIA (regula z ``ui-inspiration-sara-winzapp``)

1. TOZSAMOSC i KOLEJNOSC -- ciag ``item_id``. Stad dodania, usuniecia i
   przeniesienia wierszy.
2. TRESC -- teksty kolumn wiersza. Identyczne ``item_id`` NIE pozwala pominac
   zmiany: nowa nazwa, nowa dlugosc albo swiezy znacznik "ulubione" siedza przy
   tym samym ID i musza sie odswiezyc.

Modul jest czystym Pythonem (bez ``wx``), wiec jego kontrakt mierzymy w WSL.
"""

from __future__ import annotations

import difflib
from dataclasses import dataclass, field
from typing import Sequence

from .list_model import ListModel, Row
from . import list_filter

#: Liczba kolumn listy. ZACHOWANA bez zmian: "Nazwa", "Rodzaj", "Szczegoly".
COLUMN_COUNT = 3


@dataclass(frozen=True, slots=True)
class RowText:
    """Jeden wiersz tak, jak go WIDZI kontrolka: tozsamosc + teksty kolumn.

    ``item_id`` jest tym samym trwalym identyfikatorem co w ``Row``/``ListModel``
    -- nie wprowadzamy drugiego systemu ID.
    """

    item_id: str
    texts: tuple[str, ...]
    title: str = field(default="", compare=False)


@dataclass(frozen=True, slots=True)
class DeleteRow:
    """Usun wiersz ``index``. Indeks dotyczy stanu W MOMENCIE wykonania."""

    index: int


@dataclass(frozen=True, slots=True)
class InsertRow:
    """Wstaw nowy wiersz na pozycji ``index`` z gotowymi tekstami."""

    index: int
    item_id: str
    texts: tuple[str, ...]


@dataclass(frozen=True, slots=True)
class SetField:
    """Nadpisz JEDNA komorke. Nie wiersz, nie liste -- komorke."""

    index: int
    column: int
    text: str


#: Operacje planu. Celowo trzy proste rodzaje, bez frameworka.
ListOp = DeleteRow | InsertRow | SetField


def model_row_texts(
    model: ListModel,
    query: str | None = None,
    cache: dict[int, tuple[Row, RowText]] | None = None,
    reading_fields: tuple[str, ...] | None = None,
) -> list[RowText]:
    """Zadany stan listy wyliczony z ISTNIEJACEGO modelu.

    Teksty bierzemy z ``ListModel.text_for`` -- dokladnie tej funkcji, ktora
    wczesniej obslugiwala ``OnGetItemText``. Semantyka kolumn, pomijanie
    powtorzen i slowa rodzaju zostaja bez zmian; zmienia sie tylko to, KIEDY
    tekst trafia do kontrolki (raz przy zmianie, nie przy kazdym malowaniu).

    ``query`` to FILTR LISTY (``ApplyFilter``, ``MainWindow.xaml.cs:13762``).
    Pusty albo ``None`` nie zmienia niczego -- wynik jest bit w bit taki jak
    przed dodaniem filtra, wiec istniejace widoki i kolejka nie zauwazaja
    roznicy. Przy niepustym zapytaniu odpadaja wiersze NIEDOPASOWANE, a te,
    ktore zostaja, zachowuja swoja kolejnosc i swoje ``item_id``.

    Filtrujemy TUTAJ, w wyliczaniu stanu zadanego, a nie w modelu. Powod jest
    zasadniczy: model pozostaje PELNYM zbiorem (``selected_id``, kolejka,
    trwala kolejnosc i checkpointy licza sie wzgledem calosci), a filtr jest
    wylacznie wlasciwoscia WIDOKU. Dzieki temu wyczyszczenie filtra oddaje
    cala liste bez ponownego wczytywania danych, a ``plan_row_updates`` widzi
    zwezenie jak kazda inna zmiane -- ta sama droga, bez drugiego mechanizmu.

    ``text_for`` wolamy z PRAWDZIWYM indeksem wiersza w modelu, zeby kolumny
    byly liczone dokladnie tak jak bez filtra.

    ``cache`` (opcjonalny) pamieta tekst kazdego pokazanego ``Row``. Tekst
    zalezy tylko od niezmiennego wiersza, a zmiana stanu odtwarzania podmienia
    jeden czy dwa wiersze i zostawia reszte jako te same obiekty. Bez tego
    pauza albo nastepny utwor formatowaly od nowa wszystkie 42 866 wierszy.
    Po wywolaniu ``cache`` zawiera tylko wiersze z tego wyniku.
    """
    known = cache if cache is not None else {}
    fresh: dict[int, tuple[Row, RowText]] = {}
    result: list[RowText] = []
    for index, row in enumerate(model.rows):
        if not list_filter.row_is_visible(row, query):
            continue
        hit = known.get(id(row))
        if hit is not None and hit[0] is row:
            row_text = hit[1]
        else:
            if reading_fields is None:
                texts = tuple(model.text_for(index, column) for column in range(COLUMN_COUNT))
            else:
                # Jedno złożenie trzech kolumn na wiersz. Poprzednia wersja
                # wołała row_columns trzy razy podczas otwierania widoku.
                from .list_reading import row_columns
                texts = row_columns(row, reading_fields)
            row_text = RowText(
                item_id=row.item_id,
                texts=texts,
                title=row.prefix_title or row.title,
            )
        fresh[id(row)] = (row, row_text)
        result.append(row_text)
    if cache is not None:
        cache.clear()
        cache.update(fresh)
    return result


def plan_row_updates(
    current: Sequence[RowText], desired: Sequence[RowText]
) -> list[ListOp]:
    """Najmniejszy plan przejscia z ``current`` do ``desired``.

    Kolejnosc wyniku jest KOLEJNOSCIA WYKONANIA:

    1. usuniecia od konca (indeksy nizszych wierszy sie nie przesuwaja),
    2. wstawienia od poczatku (prefiks listy zgadza sie wtedy z celem),
    3. aktualizacje pol na indeksach JUZ docelowych.

    Dzieki temu kazdy indeks jest poprawny w chwili uzycia -- plan, ktory
    "wyglada dobrze", a przy nakladaniu wychodzi poza zakres, byl by cichym
    bledem na liscie 2476 wierszy.

    Rozpoznawaniem wspolnych fragmentow zajmuje sie ``difflib`` ze standardowej
    biblioteki. Wlasnej macierzy LCS nie piszemy: na dwoch listach po 2476
    wierszy to miliony komorek w Pythonie, a ``SequenceMatcher`` szuka
    najdluzszych wspolnych blokow i na realnych danych (dopisany wiersz, zmiana
    nazwy, przeniesienie) konczy od razu.

    ``autojunk=False`` jest KONIECZNE: domyslna heurystyka uznaje element
    powtarzajacy sie w ponad 1% dlugiej listy za "smiec" i przestaje go
    dopasowywac. Przy tysiacach wierszy dalo by to nadmiarowe usuniecia i
    wstawienia zamiast punktowej zmiany.
    """
    current_ids = [row.item_id for row in current]
    desired_ids = [row.item_id for row in desired]

    deletes: list[DeleteRow] = []
    inserts: list[InsertRow] = []
    #: Pary (indeks w ``current``, indeks w ``desired``) wierszy, ktore ZOSTAJA.
    kept: list[tuple[int, int]] = []

    if current_ids == desired_ids:
        # Najczestszy przypadek w AMC: te same wiersze, byc moze inna tresc.
        # Omijamy dopasowywanie, zeby tick statusu nie liczyl diffa listy.
        kept = [(index, index) for index in range(len(current_ids))]
    else:
        matcher = difflib.SequenceMatcher(None, current_ids, desired_ids, autojunk=False)
        for tag, i1, i2, j1, j2 in matcher.get_opcodes():
            if tag == "equal":
                kept.extend((i1 + offset, j1 + offset) for offset in range(i2 - i1))
                continue
            if tag in ("delete", "replace"):
                deletes.extend(DeleteRow(index=index) for index in range(i1, i2))
            if tag in ("insert", "replace"):
                inserts.extend(
                    InsertRow(
                        index=index,
                        item_id=desired[index].item_id,
                        texts=tuple(desired[index].texts),
                    )
                    for index in range(j1, j2)
                )

    ops: list[ListOp] = []
    # Od konca: usuniecie wiersza 7 nie przesuwa wiersza 3.
    ops.extend(sorted(deletes, key=lambda op: op.index, reverse=True))
    # Od poczatku: po wstawieniu na pozycji 3 prefiks listy rowna sie celowi.
    ops.extend(sorted(inserts, key=lambda op: op.index))

    # Tresc porownujemy OSOBNO i tylko dla wierszy, ktore zostaly. Wiersze
    # wstawione maja juz wlasciwe teksty, wiec nie dotykamy ich drugi raz.
    for source, target in kept:
        before = current[source].texts
        after = desired[target].texts
        if before == after:
            continue
        for column in range(len(after)):
            old = before[column] if column < len(before) else ""
            if old != after[column]:
                ops.append(SetField(index=target, column=column, text=after[column]))
    return ops


def plan_cursor(*, wanted: int, selected: int, focused: int) -> int | None:
    """Gdzie przestawic kursor listy, albo ``None`` gdy nie ma co robic.

    ZAZNACZENIE i SKUPIONY WIERSZ to DWIE osobne wlasciwosci kontrolki.
    Dotychczasowy kod pytal wylacznie ``GetFirstSelected``, wiec rozjazd fokusu
    (po usunieciu wiersza kontrolka sama przesuwa fokus) zostawal nienaprawiony,
    a czytnik czytal inny wiersz niz ten z modelu. Sprawdzamy OBA.

    ``wanted < 0`` znaczy "model nie ma wyboru" -- na pustej liscie nie
    wymyslamy wiersza, zeby ukryc pustke.
    """
    if wanted < 0:
        return None
    if selected == wanted and focused == wanted:
        return None
    return wanted
