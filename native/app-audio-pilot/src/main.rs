use airtandem_airplay as air;
use airtandem_audio::{Hub, TapCloser, WavStream};
use airtandem_cast as cast;
use airtandem_upnp::{Body, Open, Relay, Renderer, TransportState};
use amc_app_audio_pilot::choices;
use serde_json::{Value, json};
use std::{
    io::{self, BufRead, Write},
    net::IpAddr,
    sync::{Arc, Mutex, mpsc},
    thread,
    time::{Duration, Instant},
};

enum Target {
    Air(air::AirPlayDevice),
    Cast(cast::CastDevice),
    Upnp(Renderer),
}
impl Target {
    fn label(&self) -> String {
        let (name, protocol) = match self {
            Self::Air(d) => (&d.name, "AirPlay"),
            Self::Cast(d) => (&d.name, "Google Cast"),
            Self::Upnp(d) => (&d.name, "UPnP"),
        };
        let clean: String = name.chars().filter(|c| !c.is_control()).take(96).collect();
        format!(
            "{}, {}",
            if clean.trim().is_empty() {
                "Głośnik"
            } else {
                clean.trim()
            },
            protocol
        )
    }
    fn address(&self) -> IpAddr {
        match self {
            Self::Air(d) => d.address.into(),
            Self::Cast(d) => d.address.into(),
            Self::Upnp(d) => d.address,
        }
    }
    fn start(self, hub: Arc<Hub>) -> Result<Link, ()> {
        let addr = self.address();
        if !airtandem_upnp::is_local(addr) {
            return Err(());
        }
        match self {
            Self::Air(d) => {
                let m = air::Metadata {
                    title: "AMC".into(),
                    ..Default::default()
                };
                Ok(Link::Air(
                    air::Session::start(&d, hub.tap(0), None, &m, None).map_err(|_| ())?,
                ))
            }
            Self::Cast(d) => {
                let relay = Feed::new(addr, hub)?;
                let m = cast::Metadata {
                    title: "AMC".into(),
                    artist: String::new(),
                    album: String::new(),
                    image_url: None,
                };
                Ok(Link::Cast(
                    cast::Session::start(&d, &relay.url, "audio/wav", &m).map_err(|_| ())?,
                    relay,
                ))
            }
            Self::Upnp(d) => {
                let relay = Feed::new(addr, hub)?;
                let m = airtandem_upnp::Metadata {
                    title: "AMC".into(),
                    content_type: "audio/wav".into(),
                    ..Default::default()
                };
                d.set_uri(&relay.url, &m.didl(&relay.url))
                    .and_then(|_| d.play())
                    .map_err(|_| ())?;
                Ok(Link::Upnp(d, relay))
            }
        }
    }
}
struct Feed {
    relay: Relay,
    url: String,
    closers: Arc<Mutex<Vec<TapCloser>>>,
}
impl Feed {
    fn new(addr: IpAddr, hub: Arc<Hub>) -> Result<Self, ()> {
        let relay = Relay::start(addr).map_err(|_| ())?;
        let closers: Arc<Mutex<Vec<TapCloser>>> = Default::default();
        let active = closers.clone();
        let open: Open = Arc::new(move || {
            let tap = hub.tap(0);
            active.lock().unwrap().push(tap.closer());
            Ok(Body {
                reader: Box::new(WavStream::new(tap)),
                length: None,
            })
        });
        let url = relay.publish("audio/wav", "wav", open).map_err(|_| ())?;
        Ok(Self {
            relay,
            url,
            closers,
        })
    }
}
impl Drop for Feed {
    fn drop(&mut self) {
        self.relay.withdraw(&self.url);
        for c in self.closers.lock().unwrap().drain(..) {
            c.close()
        }
    }
}
enum Link {
    Air(air::Session),
    Cast(cast::Session, Feed),
    Upnp(Renderer, Feed),
}
impl Link {
    fn active(&self) -> bool {
        match self {
            Self::Air(s) => s.is_playing(),
            Self::Cast(s, f) => s.is_playing() && f.relay.asked(&f.url),
            Self::Upnp(d, f) => {
                f.relay.asked(&f.url)
                    && d.position()
                        .is_ok_and(|p| p.uri.is_empty() || p.uri == f.url)
                    && d.state().is_ok_and(|s| s != TransportState::Stopped)
            }
        }
    }
    fn stop(self) {
        match self {
            Self::Air(s) => s.stop(),
            Self::Cast(s, _) => s.stop(),
            Self::Upnp(d, f) => {
                if d.position().is_ok_and(|p| p.uri == f.url) {
                    let _ = d.stop();
                }
            }
        }
    }
}

fn emit(value: Value) -> Result<(), ()> {
    let mut out = io::stdout().lock();
    writeln!(out, "{}", value)
        .and_then(|_| out.flush())
        .map_err(|_| ())
}
fn selection(line: &str, sources: usize, devices: usize) -> Option<(usize, Vec<usize>)> {
    let (app, outputs) = serde_json::from_str::<(usize, Vec<usize>)>(line).ok()?;
    if app >= sources
        || outputs.is_empty()
        || outputs.len() > 8
        || outputs.iter().any(|i| *i >= devices)
    {
        return None;
    }
    let mut idx = outputs;
    idx.sort_unstable();
    idx.dedup();
    Some((app, idx))
}
fn discover() -> Vec<Target> {
    let wait = Duration::from_secs(3);
    let a = thread::spawn(move || air::discover(wait));
    let c = thread::spawn(move || cast::discover(wait));
    let u = thread::spawn(move || airtandem_upnp::discover(wait));
    let mut targets: Vec<_> = a
        .join()
        .unwrap_or_default()
        .into_iter()
        .filter(|d| !d.needs_password)
        .map(Target::Air)
        .chain(c.join().unwrap_or_default().into_iter().map(Target::Cast))
        .chain(u.join().unwrap_or_default().into_iter().map(Target::Upnp))
        .collect();
    targets.retain(|d| airtandem_upnp::is_local(d.address()));
    targets.sort_by_key(Target::label);
    targets
}

// A rediscovery must match the label, protocol and interface address.
// Never reuse the numeric index from an earlier scan.
fn identity(t: &Target) -> String {
    use std::hash::{DefaultHasher, Hash, Hasher};
    let mut hash = DefaultHasher::new();
    (t.address(), t.label()).hash(&mut hash);
    format!("{:016x}", hash.finish())
}

fn run(pcm: bool) -> Result<(), ()> {
    let mut targets = discover();
    let mut apps = if pcm {
        vec![]
    } else {
        choices().map_err(|_| ())?
    };
    apps.sort_by_key(|a| a.label().to_lowercase());
    emit(
        json!({"sources":apps.iter().map(|a|a.label()).collect::<Vec<_>>(),
             "keys":targets.iter().map(identity).collect::<Vec<_>>(), "speakers":targets.iter().map(Target::label).collect::<Vec<_>>() }),
    )?;
    let mut line = String::new();
    if io::stdin().read_line(&mut line).map_err(|_| ())? == 0 {
        return Ok(());
    }
    let (i, ids) = selection(&line, if pcm { 1 } else { apps.len() }, targets.len()).ok_or(())?;
    let mut addresses = std::collections::HashSet::new();
    if ids.iter().any(|i| !addresses.insert(targets[*i].address())) {
        emit(json!("duplicate"))?;
        return Ok(());
    }
    let (tx, rx) = mpsc::channel();
    let hub = Hub::new();
    let mut source = if pcm {
        let sink = hub.clone();
        thread::spawn(move || {
            use std::io::Read;
            let mut input = io::stdin().lock();
            // Twenty milliseconds of signed little-endian stereo plus a gain byte.
            let mut frame = [0u8; 3529];
            let mut floats = [0f32; 1764];
            let mut next = Instant::now();
            while input.read_exact(&mut frame).is_ok() {
                let gain = f32::from(frame[0].min(100)) / 3276800.0;
                for (pair, out) in frame[1..].chunks_exact(2).zip(floats.iter_mut()) {
                    *out = f32::from(i16::from_le_bytes([pair[0], pair[1]])) * gain;
                }
                thread::sleep(next.saturating_duration_since(Instant::now()));
                sink.push(&floats);
                next =
                    next.max(Instant::now() - Duration::from_millis(5)) + Duration::from_millis(20);
            }
            let _ = tx.send(());
        });
        None
    } else {
        thread::spawn(move || {
            let mut cmd = String::new();
            let _ = io::stdin().lock().read_line(&mut cmd);
            let _ = tx.send(());
        });
        match apps.remove(i).start_to(hub.clone()) {
            Ok(s) => Some(s),
            Err(_) => return emit(json!("lost")),
        }
    };
    let (send, recv) = mpsc::channel();
    for id in ids.iter().rev() {
        let t = targets.remove(*id);
        let send = send.clone();
        let hub = hub.clone();
        thread::spawn(move || {
            if let Err(mpsc::SendError(Ok(link))) = send.send(t.start(hub)) {
                link.stop()
            }
        });
    }
    drop(send);
    let start = Instant::now();
    let mut links = Vec::new();
    let mut announced = false;
    let mut poll = start;
    let reason = loop {
        if rx.try_recv().is_ok() {
            break "stopped";
        }
        if source.as_mut().is_some_and(|s| !s.valid()) {
            break "lost";
        }
        if links.len() != ids.len() {
            match recv.try_recv() {
                Ok(Ok(link)) => links.push(link),
                Err(mpsc::TryRecvError::Empty) if start.elapsed() < Duration::from_secs(22) => {}
                _ => break "device",
            }
        }
        if links.len() == ids.len() && poll.elapsed() >= Duration::from_secs(1) {
            poll = Instant::now();
            if links.iter().all(Link::active) {
                if !announced {
                    if emit(json!("playing")).is_err() {
                        break "stopped";
                    }
                    announced = true;
                }
            } else if announced || start.elapsed() > Duration::from_secs(20) {
                break "device";
            }
        }
        thread::sleep(Duration::from_millis(40));
    };
    drop(source);
    drop(recv);
    let _ = emit(json!(reason));
    for link in links {
        link.stop()
    }
    Ok(())
}
fn main() {
    let pcm = match std::env::args().nth(1).as_deref() {
        Some("--session") => false,
        Some("--pcm") => true,
        _ => return,
    };
    if run(pcm).is_err() {
        let _ = emit(json!("failed"));
    }
}
#[test]
fn explicit_selection_only() {
    assert_eq!(selection("[0,[1,1]]", 1, 2), Some((0, vec![1])));
    for s in ["", "[0,[]]", "[3,[0]]", "[0,[9]]", "[0,[-1]]", "null"] {
        assert!(selection(s, 1, 2).is_none())
    }
}
