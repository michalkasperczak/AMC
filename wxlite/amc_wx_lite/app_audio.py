"""An independent application-audio session. Only an explicit selection can start capture."""
import json
from pathlib import Path
import subprocess
import threading
import wx

TITLE = "Przesyłanie dźwięku aplikacji"
HELP = ("Wybierz aplikację, potem Tab przechodzi do głośników. "
        "Spacja zaznacza głośnik. Enter uruchamia przesyłanie. "
        "Przesyłany jest dźwięk aplikacji i jej procesów potomnych, także innych kart tej samej przeglądarki. "
        "Dźwięk lokalny pozostaje włączony. F5 odświeża przed rozpoczęciem. "
        "Ctrl+S zatrzymuje. Escape zamyka sesję i zatrzymuje przesyłanie.")
MESSAGES = {
    "lost": "Aplikacja niedostępna. Przesyłanie zatrzymane.",
    "device": "Utracono połączenie lub głośnik nie przyjął dźwięku. Przesyłanie zatrzymane.",
    "failed": "Nie udało się uruchomić sesji. Naciśnij F5, aby spróbować ponownie.",
    "duplicate": "Wybierz tylko jeden sposób połączenia z tym samym głośnikiem.",
    "stopped": "Przesyłanie zatrzymane.",
}

def labels(values):
    if not isinstance(values, list) or not all(isinstance(s, str) and s.strip() for s in values):
        raise ValueError()
    clean = [" ".join(s.split())[:128] for s in values]
    return [s if clean.count(s)==1 else f"{s}, numer {clean[:i+1].count(s)}" for i,s in enumerate(clean)]

def request(index, selected, sources, speakers):
    if not 0 <= index < len(sources) or not 1 <= len(selected) <= 8:
        return None
    if any(not 0 <= i < len(speakers) for i in selected):
        return None
    return json.dumps([index, list(selected)]).encode("ascii") + b"\n"

def stop_worker(proc):
    try:
        proc.stdin.close()
        proc.wait(timeout=4)
    except (OSError, ValueError, subprocess.TimeoutExpired):
        if proc.poll() is None:
            proc.kill()
            proc.wait()

class AppAudioFrame(wx.Frame):
    def __init__(self,parent):
        super().__init__(parent,title=TITLE,size=(680,490))
        self.owner=parent
        self.proc=None
        self.closed=False
        self.active=False
        self.gen=0
        panel=wx.Panel(self)
        layout=wx.BoxSizer(wx.VERTICAL)
        self.apps=wx.ListBox(panel)
        self.devices=wx.CheckListBox(panel)
        for ctrl,title in ((self.apps,"Aplikacja źródłowa"),(self.devices,"Głośniki, Spacja zaznacza")):
            ctrl.SetName(title)
            layout.Add(wx.StaticText(panel,label=title),0,wx.ALL,6)
            layout.Add(ctrl,1,wx.EXPAND|wx.LEFT|wx.RIGHT,8)
        self.status=wx.StaticText(panel,label="Wyszukiwanie aplikacji i głośników")
        layout.Add(self.status,0,wx.ALL|wx.EXPAND,8)
        bar=wx.BoxSizer(wx.HORIZONTAL)
        for key,title,handler in (("start","Przesyłaj",self.begin),("stop","Zatrzymaj",self.halt),
                                  ("refresh","Odśwież",self.scan),("help","Pomoc",self.help_text),
                                  ("close","Zamknij",lambda:self.Close())):
            button=wx.Button(panel,label=title)
            button.SetName(title)
            button.Bind(wx.EVT_BUTTON,lambda event, fn=handler:fn())
            setattr(self,key+"_button",button)
            bar.Add(button,0,wx.RIGHT,6)
        layout.Add(bar,0,wx.ALL,8)
        panel.SetSizer(layout)
        self.Bind(wx.EVT_CLOSE,self.finish)
        self.Bind(wx.EVT_CHAR_HOOK,self.key)
        self.devices.Bind(wx.EVT_CHECKLISTBOX,lambda e:self.update())
        self.apps.Bind(wx.EVT_LISTBOX,lambda e:self.update())
        self.update()
        wx.CallAfter(self.scan)

    def update(self):
        for ctrl in (self.apps,self.devices,self.refresh_button):
            ctrl.Enable(not self.active)
        self.stop_button.Enable(self.active)
        self.start_button.Enable(bool(self.proc and not self.active and self.apps.GetSelection()>=0
                                      and 1 <= len(self.devices.GetCheckedItems()) <= 8))

    def say(self,text):
        self.status.SetLabel(text)
        self.status.SetName(text)
        self.owner.announcer.say(text)

    def help_text(self):
        wx.MessageBox(HELP,TITLE,wx.OK,parent=self)

    def key(self,event):
        k=event.GetKeyCode()
        if k==wx.WXK_ESCAPE:
            self.Close()
        elif k==wx.WXK_F1:
            self.help_text()
        elif k==wx.WXK_F5:
            self.scan()
        elif k==ord("S") and event.ControlDown():
            self.halt()
        elif k in (wx.WXK_RETURN,wx.WXK_NUMPAD_ENTER) and wx.Window.FindFocus() in (self.apps,self.devices):
            self.begin()
        else:
            event.Skip()

    def retire(self):
        self.gen+=1
        proc,self.proc=self.proc,None
        if proc:
            threading.Thread(target=stop_worker,args=(proc,),daemon=True).start()
        self.active=False

    def scan(self):
        if self.closed:return
        if self.active:
            self.say("Zatrzymaj przesyłanie przed odświeżeniem.")
            return
        self.retire()
        self.ready=False
        self.apps.Clear()
        self.devices.Clear()
        self.update()
        self.apps.SetFocus()
        self.say("Wyszukiwanie aplikacji i głośników")
        path=Path(__file__).resolve().parents[2]/"host"/"amc_app_audio.exe"
        try:
            self.proc=subprocess.Popen([str(path),"--session"],stdin=subprocess.PIPE,
                stdout=subprocess.PIPE,stderr=subprocess.DEVNULL,creationflags=subprocess.CREATE_NO_WINDOW)
        except OSError:
            self.say(MESSAGES["failed"])
            return
        gen=self.gen
        threading.Thread(target=self.listen,args=(self.proc,gen),daemon=True).start()
        wx.CallLater(20000,self.timeout,gen,False)

    def timeout(self,gen,playing):
        if self.closed or gen!=self.gen or not self.proc:return
        if (playing and self.active and not self.started) or (not playing and not self.ready):
            self.on_data(gen,"failed")

    def listen(self,proc,gen):
        try:
            with proc.stdout:
                for line in proc.stdout:
                    wx.CallAfter(self.on_data,gen,json.loads(line))
        except (ValueError,OSError,RuntimeError):
            pass
        if not self.closed:
            wx.CallAfter(self.on_data,gen,"failed")

    ready=False
    started=False
    def on_data(self,gen,msg):
        if self.closed or self.gen!=gen:return
        if isinstance(msg,dict) and not self.active:
            try:
                sources=labels(msg["sources"])
                targets=labels(msg["speakers"])
                from .tandem_outputs import share_scan
                share_scan(msg)
            except (KeyError,ValueError):
                self.on_data(gen,"failed")
                return
            self.apps.Set(sources)
            self.devices.Set(targets)
            self.ready=True
            if sources:self.apps.SetSelection(0)
            if targets:self.devices.SetSelection(0)
            self.update()
            self.say(f"Aplikacje {len(sources)}, głośniki {len(targets)}. Spacja zaznacza, Enter przesyła. F1 pomoc.")
            self.apps.SetFocus()
        elif msg=="playing" and self.active:
            self.started=True
            self.say("Przesyłanie. "+self.description)
        else:
            self.retire()
            self.update()
            self.refresh_button.SetFocus()
            self.say(MESSAGES.get(msg if isinstance(msg,str) else "",MESSAGES["failed"])+" F5 odświeża listy.")

    def begin(self):
        if not self.proc or self.active:return
        index=self.apps.GetSelection()
        selected=self.devices.GetCheckedItems()
        data=request(index,selected,self.apps.GetStrings(),self.devices.GetStrings())
        if not data:
            self.say("Wybierz aplikację i zaznacz Spacją od jednego do ośmiu głośników.")
            return
        self.description=self.apps.GetString(index)+" – "+", ".join(self.devices.GetString(i) for i in selected)
        if wx.MessageBox("Przesłać dźwięk? "+self.description+
                ". Obejmuje także procesy potomne i może zastąpić bieżące odtwarzanie na głośnikach.",
                TITLE,wx.YES_NO|wx.NO_DEFAULT|wx.ICON_QUESTION,parent=self)!=wx.YES:
            self.devices.SetFocus()
            return
        if self.closed or not self.proc:return
        self.active=True
        self.started=False
        self.update()
        self.stop_button.SetFocus()
        self.say("Łączenie. "+self.description)
        try:
            self.proc.stdin.write(data)
            self.proc.stdin.flush()
        except (OSError,ValueError):
            self.on_data(self.gen,"failed")
            return
        wx.CallLater(28000,self.timeout,self.gen,True)

    def halt(self):
        if self.active:self.on_data(self.gen,"stopped")

    def finish(self,event):
        self.closed=True
        self.retire()
        self.owner._app_audio_window=None
        self.Destroy()
        if event is not None:
            wx.CallAfter(self.owner._restore_focus_after_dialog)
