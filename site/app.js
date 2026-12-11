// Moonwick website. No build step, no libraries.

// ---------------------------------------------------------------- downloads
// The release files. These names are fixed: the build workflow (.github/workflows/build.yml) and the hand-built
// releases upload exactly these, and every "latest/download" link below depends on them.
const REPO = 'nearbycoder/moonwick';
const ASSETS = {
  mac: 'Moonwick-Mac.dmg',
  macZip: 'Moonwick-Mac.zip',
  windows: 'Moonwick-Windows.zip',
  linux: 'Moonwick-Linux.tar.gz',
  appimage: 'Moonwick-x86_64.AppImage',
  android: 'Moonwick-Android.apk',
  ios: 'Moonwick-iOS.zip',          // the Xcode project, to build onto your own iPhone or iPad
};
const TESTFLIGHT = '';              // a public TestFlight link, once there is one; the iPhone buttons switch to it
const latest = name => `https://github.com/${REPO}/releases/latest/download/${name}`;

const $ = s => document.querySelector(s), $$ = s => [...document.querySelectorAll(s)];
const still = matchMedia('(prefers-reduced-motion: reduce)').matches;
const saveData = navigator.connection?.saveData;

$$('[data-asset]').forEach(a => { if (ASSETS[a.dataset.asset]) a.href = latest(ASSETS[a.dataset.asset]); });
if (TESTFLIGHT) {
  const b = $('#ios-btn'); b.href = TESTFLIGHT; b.textContent = 'Join the TestFlight';
  $('#ios-note').textContent = 'Install TestFlight from the App Store, then open the link on your iPhone or iPad. Controllers work too.';
}

const ICONS = {
  mac: '<svg viewBox="0 0 24 24"><path fill="currentColor" d="M16.4 12.7c0-2.4 2-3.6 2.1-3.7-1.2-1.7-3-1.9-3.6-1.9-1.5-.2-3 .9-3.8.9-.8 0-2-.9-3.3-.9-1.7 0-3.3 1-4.2 2.5-1.8 3.1-.5 7.7 1.3 10.2.9 1.2 1.9 2.6 3.2 2.6 1.3-.1 1.8-.8 3.3-.8s2 .8 3.3.8c1.4 0 2.3-1.3 3.1-2.5 1-1.4 1.4-2.8 1.4-2.9-.1 0-2.8-1-2.8-4.3zM14 5.4c.7-.9 1.2-2 1-3.2-1 0-2.2.7-3 1.5-.6.7-1.2 1.9-1 3.1 1.1.1 2.3-.6 3-1.4z"/></svg>',
  windows: '<svg viewBox="0 0 24 24"><path fill="currentColor" d="M3 5.5l7.4-1v7.1H3zm0 13l7.4 1v-7H3zm8.2 1.1L21 21v-8.4h-9.8zm0-15.2v7.2H21V3z"/></svg>',
  android: '<svg viewBox="0 0 24 24"><path fill="currentColor" d="M17.6 9.5l1.8-3.2a.4.4 0 0 0-.7-.4l-1.9 3.3a11 11 0 0 0-9.6 0L5.3 5.9a.4.4 0 0 0-.7.4l1.8 3.2A10 10 0 0 0 1.5 17h21a10 10 0 0 0-4.9-7.5zM7 14.4a1 1 0 1 1 0-2 1 1 0 0 1 0 2zm10 0a1 1 0 1 1 0-2 1 1 0 0 1 0 2z"/></svg>',
};

// Which platform is this? iPads report themselves as Macs, so a Mac with a touch screen is an iPad.
const ua = navigator.userAgent, touchMac = /Macintosh/.test(ua) && navigator.maxTouchPoints > 1;
const os = /iPhone|iPad|iPod/.test(ua) || touchMac ? 'ios' : /Android/i.test(ua) ? 'android' : /Windows/.test(ua) ? 'windows'
  : /Macintosh/.test(ua) ? 'mac' : /Linux|CrOS|X11/.test(ua) ? 'linux' : '';
const LABEL = { mac: 'Download for Mac', windows: 'Download for Windows', linux: 'Download for Linux', android: 'Download for Android', ios: TESTFLIGHT ? 'Get it on TestFlight' : 'Play in your browser' };
const card = os && $(`[data-os="${os}"]`);
if (card) {
  card.classList.add('mine');
  // Until there's a TestFlight, an iPhone's easiest way in is the browser version (the other is building it in Xcode)
  const href = os === 'ios' ? (TESTFLIGHT || 'play/') : card.querySelector('.btn').href;
  $$('[data-get]').forEach(a => { a.href = href; });
  $('#get-label').textContent = LABEL[os];
  $('#get-label-2').textContent = LABEL[os];
  if (ICONS[os]) $('#get .os-icon').innerHTML = ICONS[os];
  if (os === 'ios' && !TESTFLIGHT) $$('[data-play-web]').forEach(a => { a.hidden = true; });   // the main button already says it
}

// The latest release: its version and how big each download is. Quietly does nothing if GitHub can't be reached.
const mb = n => n > 1e9 ? `${(n / 1e9).toFixed(1)} GB` : `${Math.max(1, Math.round(n / 1e6))} MB`;
fetch(`https://api.github.com/repos/${REPO}/releases/latest`, { headers: { Accept: 'application/vnd.github+json' } })
  .then(r => r.ok ? r.json() : Promise.reject(r.status))
  .then(rel => {
    const by = Object.fromEntries((rel.assets || []).map(a => [a.name, a]));
    for (const [key, name] of Object.entries(ASSETS)) {
      const el = $(`[data-size="${key}"]`), a = by[name];
      if (el && a) el.textContent = `${name} · ${mb(a.size)}`;
    }
    if (rel.tag_name) {
      const when = rel.published_at ? new Date(rel.published_at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric' }) : '';
      const p = $('#release'); p.hidden = false;
      p.innerHTML = `Latest: <a href="${rel.html_url}">${rel.name || rel.tag_name}</a>${when ? ` · ${when}` : ''}`;
    }
  }).catch(() => {});

// One-tap copy for DroidDeck's Add → GitHub.
$$('[data-copy]').forEach(btn => {
  const label = btn.textContent;
  btn.addEventListener('click', () => {
    const text = btn.dataset.copy;
    const done = () => { btn.textContent = 'Copied'; btn.classList.add('copied'); clearTimeout(btn.t); btn.t = setTimeout(() => { btn.textContent = label; btn.classList.remove('copied'); }, 2200); };
    const old = () => { const t = Object.assign(document.createElement('textarea'), { value: text }); t.style.cssText = 'position:fixed;opacity:0'; document.body.append(t); t.select(); try { document.execCommand('copy'); } catch {} t.remove(); done(); };
    navigator.clipboard?.writeText ? navigator.clipboard.writeText(text).then(done, old) : old();
  });
});

// ---------------------------------------------------------------- video
// The hero reel starts once the key art is up, and only for people who haven't asked for less motion or data.
const reel = $('#reel');
if (reel && !still && !saveData) {
  const start = () => {
    reel.src = reel.dataset.src;
    reel.addEventListener('playing', () => reel.classList.add('on'), { once: true });
    reel.play().catch(() => {});
  };
  document.readyState === 'complete' ? setTimeout(start, 300) : addEventListener('load', () => setTimeout(start, 300), { once: true });
  new IntersectionObserver(([e]) => { if (!reel.src) return; e.isIntersecting ? reel.play().catch(() => {}) : reel.pause(); }).observe(reel);
}

// The trailer: hidden until asked for, so the page doesn't fetch 40 MB nobody watches.
const screen = $('#screen'), tv = $('#trailer-video');
function playTrailer() {
  screen.scrollIntoView({ behavior: still ? 'auto' : 'smooth', block: 'center' });
  if (screen.classList.contains('playing')) return tv.play().catch(() => {});
  screen.classList.add('playing'); tv.hidden = false;
  tv.play().catch(() => {});
}
tv.addEventListener('error', () => missing(), true);
tv.querySelector('source').addEventListener('error', () => missing());
function missing() {
  if (screen.querySelector('.note')) return;
  screen.classList.remove('playing'); tv.hidden = true;
  screen.insertAdjacentHTML('beforeend', '<p class="note">The trailer is on its way. In the meantime, the clips below are straight from the game.</p>');
}
$$('[data-play-trailer]').forEach(b => b.addEventListener('click', playTrailer));

// Each zone's clip loads and plays only while it's on screen.
const clipSeen = new IntersectionObserver(list => list.forEach(({ target: v, isIntersecting: on }) => {
  if (on && !v.src) { v.src = v.dataset.src; v.addEventListener('playing', () => v.classList.add('on'), { once: true }); }
  if (on) v.play().catch(() => {}); else v.pause();
}), { rootMargin: '80px', threshold: .35 });
if (!still && !saveData) $$('.z-media video').forEach(v => clipSeen.observe(v));

// ---------------------------------------------------------------- zone pictures
const box = $('#lightbox'), lbImg = $('#lb-img'), lbCap = $('#lb-cap');
let pics = [], at = 0;
function show(i) {
  at = (i + pics.length) % pics.length;
  lbImg.src = pics[at].src; lbImg.alt = pics[at].cap; lbCap.textContent = `${pics[at].cap}  ·  ${at + 1} of ${pics.length}`;
}
$$('.z-more').forEach(b => b.addEventListener('click', () => {
  const z = b.closest('.zone'), n = b.dataset.zone, name = z.dataset.name;
  pics = [['hero', 'on the climb'], ['face', 'Wick, up close'], ['wide', 'the spire']].map(([k, c]) => ({ src: `img/zones/${n}-${k}.webp`, cap: `${name}: ${c}` }));
  show(0); box.showModal();
}));
box.querySelector('.prev').onclick = () => show(at - 1);
box.querySelector('.next').onclick = () => show(at + 1);
box.addEventListener('click', e => { if (e.target === box) box.close(); });
box.addEventListener('keydown', e => { if (e.key === 'ArrowLeft') show(at - 1); if (e.key === 'ArrowRight') show(at + 1); });
let sx = 0;
box.addEventListener('touchstart', e => { sx = e.touches[0].clientX; }, { passive: true });
box.addEventListener('touchend', e => { const dx = e.changedTouches[0].clientX - sx; if (Math.abs(dx) > 50) show(at + (dx < 0 ? 1 : -1)); });

// ---------------------------------------------------------------- the altimeter
// Scrolling through the zones is climbing: the meter on the right reads your altitude.
const alt = $('.altimeter'), zones = $$('.zone'), altM = $('#alt-m'), altZ = $('#alt-zone'), fill = $('#alt-fill');
let ticking = false;
function altitude() {
  ticking = false;
  const mid = innerHeight * .55, first = zones[0].getBoundingClientRect(), last = zones[zones.length - 1].getBoundingClientRect();
  const on = first.top < mid && last.bottom > mid * .6;
  alt.classList.toggle('on', on);
  if (!on) return;
  let m = 0, name = zones[0].dataset.name;
  for (const z of zones) {
    const r = z.getBoundingClientRect();
    if (r.top <= mid) {
      const k = Math.min(1, Math.max(0, (mid - r.top) / r.height));
      m = +z.dataset.from + k * (z.dataset.to - z.dataset.from); name = z.dataset.name;
    }
  }
  altM.textContent = Math.round(m).toLocaleString('en-US');
  altZ.textContent = name;
  fill.style.height = `${(m / 1400) * 100}%`;
}
addEventListener('scroll', () => { if (!ticking) { ticking = true; requestAnimationFrame(altitude); } }, { passive: true });
altitude();

// ---------------------------------------------------------------- the Keeper
// Every press of the speaking tube plays the next line, in a shuffled order, with its words on the card.
const tube = $('#tube'), lineEl = $('#keeper-line'), whenEl = $('#keeper-when');
let lines = [], next = 0, voice = null;
fetch('media/keeper/lines.json').then(r => r.json()).then(l => {
  lines = l;
  for (let i = lines.length - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)); [lines[i], lines[j]] = [lines[j], lines[i]]; }
}).catch(() => {});
tube.addEventListener('click', () => {
  if (!lines.length) return;
  const l = lines[next++ % lines.length];
  if (voice) { voice.pause(); voice = null; }
  lineEl.textContent = `“${l.text}”`;
  whenEl.textContent = l.when;
  voice = new Audio(`media/keeper/${l.key}.m4a`);
  tube.classList.add('talking');
  const stop = () => tube.classList.remove('talking');
  voice.addEventListener('ended', stop); voice.addEventListener('error', stop); voice.addEventListener('pause', stop);
  voice.play().catch(stop);
});

// ---------------------------------------------------------------- numbers
// The big numbers count up the first time they're seen.
const counted = new IntersectionObserver(list => list.forEach(({ target: b, isIntersecting }) => {
  if (!isIntersecting) return;
  counted.unobserve(b);
  const to = +b.dataset.count, t0 = performance.now(), dur = 1400;
  const step = t => { const k = Math.min(1, (t - t0) / dur), e = 1 - (1 - k) ** 3; b.textContent = Math.round(to * e).toLocaleString('en-US'); if (k < 1) requestAnimationFrame(step); };
  requestAnimationFrame(step);
}), { threshold: .6 });
if (!still) $$('[data-count]').forEach(b => counted.observe(b));
