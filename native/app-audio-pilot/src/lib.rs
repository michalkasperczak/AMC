#![cfg(windows)]
//! Experimental AMC source for one explicitly selected audio session.
//! No default device, persisted selection or system capture.
use airtandem_audio::{
    Hub, Tap,
    format::to_i16,
    windows::{AudioApp, Capture, Source, apps},
};
use std::time::{Duration, Instant};
use windows::Win32::{
    Foundation::{CloseHandle, HANDLE, WAIT_TIMEOUT},
    System::Threading::{OpenProcess, PROCESS_SYNCHRONIZE, WaitForSingleObject},
};

const UNAVAILABLE: &str = "Aplikacja niedostępna. Przesyłanie zatrzymane.";

struct LiveProcess(HANDLE);
impl LiveProcess {
    fn open(pid: u32) -> Option<Self> {
        // SAFETY: query only process termination. The successful handle belongs to Self.
        unsafe { OpenProcess(PROCESS_SYNCHRONIZE, false, pid).ok().map(Self) }
    }
    fn running(&self) -> bool {
        // SAFETY: self owns the handle. Treat any error as a lost source.
        unsafe { WaitForSingleObject(self.0, 0) == WAIT_TIMEOUT }
    }
}
impl Drop for LiveProcess {
    fn drop(&mut self) {
        unsafe {
            let _ = CloseHandle(self.0);
        }
    }
}

fn allowed(app: &AudioApp) -> bool {
    app.pid != 0
        && app.pid != std::process::id()
        && !app.name.trim().is_empty()
        && !app.name.to_ascii_lowercase().starts_with("nvda")
}

pub struct Choice {
    app: AudioApp,
    process: LiveProcess,
}
impl Choice {
    pub fn label(&self) -> &str {
        &self.app.name
    }

    pub fn start_to(self, hub: std::sync::Arc<Hub>) -> Result<Stream, &'static str> {
        if !self.process.running() || !present(&self.app, &apps().map_err(|_| UNAVAILABLE)?) {
            return Err(UNAVAILABLE);
        }

        let tap = hub.tap(0);
        let capture =
            Capture::start(Source::App { pid: self.app.pid }, hub).map_err(|_| UNAVAILABLE)?;
        if !self.process.running() {
            return Err(UNAVAILABLE);
        }
        Ok(Stream {
            choice: self,
            capture: Some(capture),
            tap,
            checked: Instant::now(),
        })
    }
}

fn present(app: &AudioApp, list: &[AudioApp]) -> bool {
    allowed(app) && list.iter().any(|x| x.pid == app.pid && x.name == app.name)
}

pub fn choices() -> Result<Vec<Choice>, &'static str> {
    let list = apps().map_err(|_| UNAVAILABLE)?;
    // A name alone is ambiguous for two instances. Don't silently choose another PID.
    let mut choices = Vec::new();
    for app in list.iter().filter(|a| allowed(a)) {
        if list
            .iter()
            .any(|x| x.pid != app.pid && x.name.eq_ignore_ascii_case(&app.name))
            || choices.iter().any(|c: &Choice| c.app.pid == app.pid)
        {
            continue;
        }
        if let Some(process) = LiveProcess::open(app.pid).filter(|p| p.running()) {
            choices.push(Choice {
                app: app.clone(),
                process,
            });
        }
    }
    Ok(choices)
}

pub struct Stream {
    choice: Choice,
    capture: Option<Capture>,
    tap: Tap,
    checked: Instant,
}

fn next_pcm(tap: &mut Tap, valid: bool) -> Result<Vec<u8>, &'static str> {
    if !valid {
        return Err(UNAVAILABLE);
    }
    let mut samples = [0f32; 882];
    let len = tap.take(&mut samples);
    Ok(samples[..len]
        .iter()
        .flat_map(|&v| to_i16(v).to_le_bytes())
        .collect())
}

impl Stream {
    /// Call on the output worker, never on the GUI thread.
    /// Empty data means a pause, an error permanently closes this source.
    pub fn valid(&mut self) -> bool {
        let mut valid = self.capture.is_some() && self.choice.process.running();
        if valid && self.checked.elapsed() >= Duration::from_millis(250) {
            valid = apps().is_ok_and(|list| present(&self.choice.app, &list));
            self.checked = Instant::now();
        }
        if !valid {
            self.capture.take();
        }
        valid
    }
    pub fn read_pcm(&mut self) -> Result<Vec<u8>, &'static str> {
        let valid = self.valid();
        next_pcm(&mut self.tap, valid)
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    fn app(pid: u32, name: &str) -> AudioApp {
        AudioApp {
            pid,
            name: name.into(),
            playing: true,
        }
    }
    #[test]
    fn refresh_requires_the_original_program() {
        let a = app(777, "Player");
        assert!(present(&a, std::slice::from_ref(&a)));
        assert!(!present(&a, &[]));
        assert!(!present(&a, &[app(778, "Player")]));
        assert!(!present(&a, &[app(777, "Another")]));
        assert!(!allowed(&app(0, "System")));
        assert!(!allowed(&app(780, "NVDA")));
    }
    #[test]
    fn lost_source_never_drains_queued_samples() {
        let hub = Hub::new();
        let mut tap = hub.tap(0);
        hub.push(&[0.25, -0.25, 0.5, -0.5]);
        assert_eq!(next_pcm(&mut tap, false), Err(UNAVAILABLE));
    }
    #[test]
    fn sends_only_stereo_pcm_from_its_own_tap() {
        let hub = Hub::new();
        let mut tap = hub.tap(0);
        let other = Hub::new();
        other.push(&[0.9, -0.9]);
        assert!(next_pcm(&mut tap, true).unwrap().is_empty());
        hub.push(&[0.25, -0.25]);
        let frame = next_pcm(&mut tap, true).unwrap();
        assert_eq!(frame.len(), 4);
        assert!(i16::from_le_bytes([frame[0], frame[1]]) > 0);
        assert!(i16::from_le_bytes([frame[2], frame[3]]) < 0);
    }
}
