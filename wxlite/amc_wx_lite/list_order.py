"""An internal cut is only a selection, never an OS clipboard mutation."""
from dataclasses import dataclass
from .navigation import LibraryView, SessionId, View

QUEUES = {
    LibraryView.LIVE_QUEUE: SessionId.FILES, LibraryView.SAVED_QUEUE: SessionId.FILES,
    LibraryView.PODCAST_QUEUE: SessionId.PODCASTS, LibraryView.SPOTIFY_QUEUE: SessionId.SPOTIFY,
    LibraryView.TIDAL_QUEUE: SessionId.TIDAL, LibraryView.RADIOARCHIWISTA_QUEUE: SessionId.RADIOARCHIWISTA,
}


def context(nav):
    state = nav.session
    if getattr(state, "view", View.LIST) is not View.LIST:
        return None
    view = getattr(state, "library_view", None)
    if view in QUEUES and nav.active is QUEUES[view]:
        return (view, "")
    if view is LibraryView.SPOTIFY_CONTAINER and nav.active is SessionId.SPOTIFY:
        container = getattr(state, "spotify_context", None)
    elif view is LibraryView.TIDAL_CONTAINER and nav.active is SessionId.TIDAL:
        container = getattr(state, "tidal_context", None)
    else:
        return None
    if getattr(container, "kind", None) == "playlist" and container.service_id:
        return (view, container.service_id)
    return None


def rows_for(nav):
    view = nav.session.library_view
    kinds = {LibraryView.TIDAL_CONTAINER: ("track","video"),
             LibraryView.SPOTIFY_CONTAINER: ("track","episode")}.get(view)
    return [r for r in nav.session.model.rows if r.item_id and (not kinds or r.kind in kinds)]


@dataclass(frozen=True)
class Cut:
    where: tuple
    order: tuple
    picked: tuple

    @classmethod
    def make(cls, where, rows, selected):
        order = tuple(r.item_id for r in rows)
        wanted = {r.item_id for r in selected}
        picked = tuple(k for k in order if k in wanted)
        if not picked or len(picked)!=len(wanted) or len(set(order))!=len(order):
            raise ValueError("Wybierz jednoznaczne pozycje do przeniesienia.")
        return cls(where, order, picked)

    def plan(self, where, rows, target):
        if self.where != where or self.order != tuple(r.item_id for r in rows):
            raise ValueError("Lista się zmieniła. Zaznacz pozycje ponownie przez Ctrl+X.")
        if target not in self.order or target in self.picked:
            raise ValueError("Wskaż inną pozycję, przed którą wstawić zaznaczenie.")
        picked = set(self.picked)
        rest = [k for k in self.order if k not in picked]
        i = rest.index(target)
        result = rest[:i]+list(self.picked)+rest[i:]
        if tuple(result)==self.order:
            raise ValueError("Pozycje już są w tym miejscu.")
        return result
