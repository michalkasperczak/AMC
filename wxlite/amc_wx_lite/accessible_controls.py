"""Natywne kontrolki z jawnym kontraktem klawiatury i czytnika ekranu."""

from __future__ import annotations

import os

import wx


def name_editor(control, name: str) -> None:
    """Name the native field without replacing its role, value or children."""
    control.SetName(name)
    if os.name != "nt" or not hasattr(control, "GetHandle"):
        return
    if getattr(control, "_native_editor_name", None) == name:
        return
    try:
        handles = getattr(control, "_native_editor_handles", ())
        if not handles:
            handles = _editor_handles(control)
            control._native_editor_handles = handles
            control.Bind(wx.EVT_WINDOW_DESTROY, _clear_editor_name)
        _annotate_editor_name(handles, name)
        control._native_editor_name = name
    except OSError:
        # SetName above still supplies the wx name on hosts without MSAA.
        return


def _editor_handles(control):
    import ctypes
    from ctypes import wintypes

    handle = control.GetHandle()
    if isinstance(control, wx.SpinCtrl):
        # The editable field is a sibling of the up/down control on Windows.
        send = ctypes.windll.user32.SendMessageW
        send.argtypes = (wintypes.HWND, wintypes.UINT, wintypes.WPARAM, wintypes.LPARAM)
        send.restype = ctypes.c_ssize_t
        buddy = send(handle, 0x0400 + 106, 0, 0)  # UDM_GETBUDDY
        if buddy:
            return handle, buddy
    return (handle,)


def _clear_editor_name(event) -> None:
    try:
        handles = getattr(event.GetEventObject(), "_native_editor_handles", ())
        if handles:
            _annotate_editor_name(handles, None)
    except OSError:
        pass
    event.Skip()


def _annotate_editor_name(handles, name: str | None) -> None:
    import ctypes as c
    from ctypes import wintypes as w
    from uuid import UUID

    class Guid(c.Structure):
        _fields_ = [("a", c.c_uint32), ("b", c.c_uint16), ("c", c.c_uint16),
                    ("d", c.c_ubyte * 8)]

    # IAccPropServices and PROPID_ACC_NAME from the Windows SDK oleacc.idl.
    clsid = Guid.from_buffer_copy(UUID("b5f8350b-0548-48b1-a6ee-88bd00b4a5e7").bytes_le)
    iid = Guid.from_buffer_copy(UUID("6e26e776-04f0-495d-80e4-3330352e3169").bytes_le)
    property_id = Guid.from_buffer_copy(UUID("608d3df8-8128-4aa7-a428-f55e49267291").bytes_le)
    ole = c.windll.ole32
    initialized = ole.CoInitialize(None) >= 0
    interface = c.c_void_p()
    try:
        hr = ole.CoCreateInstance(c.byref(clsid), None, 1, c.byref(iid), c.byref(interface))
        if hr < 0:
            raise OSError("IAccPropServices unavailable")
        table = c.cast(interface, c.POINTER(c.POINTER(c.c_void_p))).contents
        try:
            for handle in handles:
                # OBJID_CLIENT, CHILDID_SELF. Slots include IUnknown.
                if name is None:
                    clear = c.WINFUNCTYPE(c.c_long, c.c_void_p, w.HWND, w.DWORD,
                                         w.DWORD, c.POINTER(Guid), c.c_int)(table[9])
                    clear(interface, handle, 0xFFFFFFFC, 0, c.byref(property_id), 1)
                else:
                    set_name = c.WINFUNCTYPE(c.c_long, c.c_void_p, w.HWND, w.DWORD,
                                            w.DWORD, Guid, w.LPCWSTR)(table[7])
                    if set_name(interface, handle, 0xFFFFFFFC, 0, property_id, name) < 0:
                        raise OSError("MSAA name annotation failed")
        finally:
            c.WINFUNCTYPE(c.c_ulong, c.c_void_p)(table[2])(interface)
    finally:
        if initialized:
            ole.CoUninitialize()


class FocusableReadOnlyTextCtrl(wx.TextCtrl):
    """Pole tylko do odczytu, które pozostaje przystankiem nawigacji Tab.

    wxWidgets domyślnie zwraca ``False`` z ``AcceptsFocusFromKeyboard`` dla
    ``TextCtrl`` ze stylem ``TE_READONLY``.  Pole nadal można wskazać myszą,
    ale Tab je pomija, więc NVDA nie odczytuje nazwy i bieżącej wartości.
    Nadpisanie tej jednej decyzji zachowuje natywną rolę pola tekstowego oraz
    blokadę edycji, a przywraca zwykłą kolejność klawiatury.
    """

    def __init__(self, *args, style: int = 0, **kwargs) -> None:
        super().__init__(*args, style=style | wx.TE_READONLY, **kwargs)

    def AcceptsFocusFromKeyboard(self) -> bool:  # noqa: N802 - API wxWidgets
        return self.IsEnabled() and self.IsShownOnScreen() and self.CanAcceptFocus()
