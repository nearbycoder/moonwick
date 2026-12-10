"""Records MOONWICK's sound effects and ambience beds with ElevenLabs sound generation.

  ELEVENLABS_API_KEY=... uv run --with numpy --with librosa --with soundfile --with scipy python art/audio/sfx.py            whatever is missing
  ELEVENLABS_API_KEY=... uv run ... python art/audio/sfx.py puff jump                                                      new takes of these
  uv run ... python art/audio/sfx.py remake                                                                                rebuild every file from the raw takes
  uv run ... python art/audio/sfx.py check                                                                                 lengths, levels, seams

Raw takes are kept in build/audio/sfx. Finished files go to game/Assets/Resources/Audio/<name>.ogg (OGG Vorbis quality 6, 44.1 kHz,
mono; ambience beds stereo). A sound marked with variants is written as name_1, name_2, name_3.

Kinds:
  shot   one-shot: trimmed, cut to its longest length, tail faded, levelled by its loudest 50 ms
  loop   seamless mono loop: ElevenLabs loop=true take, 0.4 s cut from each end (its loops dip there), end folded into start
  amb    seamless stereo bed: two loop takes joined into one ~35 s loop
  steps  one take of several footsteps, sliced into three single steps
  piano  one take of a single piano note, slowed down (varispeed) to a giant's C3, E3 and G3
"""
import glob, io, os, sys
from concurrent.futures import ThreadPoolExecutor
import numpy as np, soundfile as sf

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from eleven import BUILD, ROOT, SR, USED, post, write_ogg

OUT = os.path.join(ROOT, 'game', 'Assets', 'Resources', 'Audio')
RAW = os.path.join(BUILD, 'sfx')
GAME = ', video game sound effect, clean, close, dry, no music, no voice'
MAGIC = ', video game sound effect, clean, no voice'
LOOPED = ', steady and constant, seamless loop, no start, no stop, no music, no voice'
ROOM = ', subtle ambient background bed, seamless loop, no music, no voices, no sudden loud events'
TIN = 'a small one metre tall tin toy robot'

# name: (kind, prompt, seconds to ask for, longest in game (shots) or crossfade (loops), level dB, variants)
# Level: one-shots by their loudest 50 ms RMS, loops and beds by their overall RMS.
SOUNDS = {
    # Wick: feet, body, lantern
    'step_wood': ('steps', f'{TIN} walking slowly across old hollow wooden pier planks, single distinct footsteps with clear gaps between them, light wooden knocks with a faint tin clink' + GAME, 5, .28, -22, 3),
    'step_metal': ('steps', f'{TIN} walking slowly on a thick iron plate, single distinct footsteps with clear gaps between them, light metallic clanks' + GAME, 5, .28, -22, 3),
    'step_stone': ('steps', 'slow single footsteps of small metal feet on a hard stone floor: tap, silence, tap, silence, each step a short sharp gritty click' + GAME, 5, .28, -22, 3),
    'step_soft': ('steps', f'{TIN} walking slowly on a thick soft cotton bedsheet, single distinct footsteps with clear gaps between them, muffled padded thuds with a faint tin clink' + GAME, 5, .28, -24, 3),
    'step_porcelain': ('steps', f'{TIN} walking slowly on a huge porcelain saucer, single distinct footsteps with clear gaps between them, bright little ceramic clinks' + GAME, 5, .28, -22, 3),
    'step_ice': ('steps', f'{TIN} walking slowly on hard clear ice, single distinct footsteps with clear gaps between them, crisp icy taps with a slight crunch' + GAME, 5, .28, -22, 3),
    'jump': ('shot', f'{TIN} jumps, a quick creak of tin joints and a light springy metal hop' + GAME, 1, .45, -18, 3),
    'puff': ('shot', 'a short whoomph of hot air and flame bursting out of an old glass lantern, soft gas flame puff' + GAME, 1, .7, -16, 1),
    'float_loop': ('loop', 'a soft even hiss of hot air rising from a small lantern with a gently fluttering flame, very smooth and even, no bursts' + LOOPED, 8, .4, -27, 1),
    'clamber': ('shot', 'small tin hands scrabbling and gripping onto a ledge, quick metallic scrapes and taps, then pulling up' + GAME, 1.2, .8, -19, 1),
    'land_soft': ('shot', f'{TIN} lands lightly on its feet after a small hop, a soft tin thump with a tiny rattle' + GAME, 1, .4, -20, 3),
    'land_hard': ('shot', f'{TIN} lands heavily after a long drop, a solid tin clunk and a rattle of loose metal parts' + GAME, 1, .6, -15, 3),
    'land_huge': ('shot', f'{TIN} crashes down from a great height, a big metallic crash, clattering tin parts and a rattling glass lantern' + GAME, 2, 1.7, -11, 1),
    'fall_loop': ('loop', 'rushing wind roaring past while falling fast through the open sky' + LOOPED, 6, .3, -22, 1),
    'wind_loop': ('loop', 'a low steady wind blowing across open sky high above the ground, a deep soft airy roar, smooth and even, no gusts, no whistling, no rain' + LOOPED, 10, .4, -24, 1),   # the altitude wind layer (Music.Wind)
    'slide_loop': ('loop', 'small tin feet sliding down a slope, continuous metallic scraping' + LOOPED, 5, .25, -25, 1),
    # light, embers, travel
    'beacon_light': ('shot', 'an old lighthouse lantern ignites with a whoosh of flame, then a warm magical swelling glow with soft chimes' + MAGIC, 3, 2.6, -14, 1),
    'ember_pickup': ('shot', 'bright crystalline magical chime with a little crackle of fire, collectible pickup' + MAGIC, 1.2, 1.0, -16, 1),
    'recall': ('shot', 'warm magical whoosh, teleporting away in a swirl of embers and flame, shimmering' + MAGIC, 2, 1.7, -15, 1),
    'respawn': ('shot', 'soft magical return, a gentle warm shimmer swelling in and a soft flame puff' + MAGIC, 2, 1.7, -17, 1),
    'splash': ('shot', 'something small falling into deep water far below, a distant splash heard from high above, airy and far away' + GAME, 2, 1.8, -19, 1),
    'zone_sting': ('shot', 'short magical arrival sting, a celesta and music box rising flourish with a warm shimmer, hopeful', 3, 2.8, -16, 1),
    # zone mechanics
    'bounce_drum': ('shot', 'bouncing on a giant drum skin, a deep boomy drum boing with a springy rebound' + GAME, 1, .8, -15, 3),
    'bounce_soft': ('shot', 'bouncing on a springy stretched bedsheet trampoline, a soft rubbery boing' + GAME, 1, .7, -16, 3),
    'bell_ring': ('shot', 'a big bronze church bell struck once, a deep resonant bong with a long ringing tail' + GAME, 4, 3.8, -12, 1),
    'gear_loop': ('loop', 'giant clockwork gears turning slowly, heavy metal clanks and steady ticking, rhythmic' + LOOPED, 6, .3, -23, 1),
    'steam_loop': ('loop', 'kettle steam hissing steadily from a spout' + LOOPED, 5, .3, -25, 1),
    'crumble': ('shot', 'a big sugar cube cracking and crumbling apart, crunchy granular crumble' + GAME, 1.2, 1.0, -16, 1),
    'thunder_strike': ('shot', 'very close lightning strike, a sharp electric crack and a booming thunder clap' + GAME, 3, 2.8, -10, 1),
    'rod_hum_loop': ('loop', 'electric humming and buzzing from a charged lightning rod, crackling high voltage' + LOOPED, 5, .25, -24, 1),
    'ice_crack': ('shot', 'ice cracking under weight, a sharp crisp crackle' + GAME, 1, .8, -17, 1),
    'icicle_fall': ('shot', 'an icicle snaps off, whooshes down and shatters into glassy ice shards' + GAME, 2, 1.8, -15, 1),
    'glass_shimmer': ('shot', 'delicate glass panes appearing out of thin air, a soft shimmering glassy tinkle, magical' + MAGIC, 1.6, 1.4, -19, 1),
    'book_flap': ('shot', 'a giant old book slams shut with a heavy papery thump and a flap of pages' + GAME, 1.2, 1.0, -15, 1),
    'piano': ('piano', 'one single middle C note struck firmly once on a concert grand piano, ringing out, solo piano, one note only' + GAME, 3, 3.5, -14, 1),
    'wind_gust': ('shot', 'a strong gust of wind blowing past, a rising and falling whoosh' + GAME, 2.5, 2.3, -18, 1),
    'horn_blast': ('shot', 'a blast of air honking out of a giant brass gramophone horn, a hollow whooshing honk' + GAME, 1.5, 1.3, -15, 1),
    'creak_wood': ('shot', 'old wooden boat hull creaking, a slow wooden groan' + GAME, 1.6, 1.4, -19, 1),
    # menus
    'ui_move': ('shot', 'tiny soft wooden tick, menu cursor move' + GAME, .5, .12, -24, 1),
    'ui_select': ('shot', 'soft warm single music box chime with a tiny tin click, menu select' + GAME, .8, .5, -20, 1),
    'ui_back': ('shot', 'soft low wooden tock with a little tin click, menu back' + GAME, .6, .3, -22, 1),
    'ui_pause': ('shot', 'soft muffled click of a tin lantern lid closing, gentle and warm' + GAME, .8, .5, -21, 1),
    # ambience beds (stereo)
    'amb_harbor': ('amb', 'seagulls calling far away, ocean waves washing gently far below, open sea air' + ROOM, 20, 2.0, -33, 1),
    'amb_roofs': ('amb', 'wind blowing over town rooftops, distant wind chimes, laundry sheets flapping softly on a line' + ROOM, 20, 2.0, -33, 1),
    'amb_tea': ('amb', 'warm quiet room tone, an occasional distant teacup clink, a kettle simmering far off' + ROOM, 20, 2.0, -35, 1),
    'amb_orchard': ('amb', 'breeze rustling through tree leaves, kites fluttering and tugging on their strings' + ROOM, 20, 2.0, -33, 1),
    'amb_belfry': ('amb', 'inside a big old clock tower, a deep slow clock ticking, old wooden beams creaking' + ROOM, 20, 2.0, -33, 1),
    'amb_library': ('amb', 'hushed old library, soft paper rustling, slow water drips, quiet reverberant hush' + ROOM, 20, 2.0, -36, 1),
    'amb_carnival': ('amb', 'distant abandoned carnival in the wind, a faraway calliope slowly winding down, ghostly faint crowd murmur, subtle ambient background bed, seamless loop, no sudden loud events', 20, 2.0, -34, 1),
    'amb_cloudwood': ('amb', 'night forest, soft insect chirps and crickets, a gentle magical shimmer' + ROOM, 20, 2.0, -34, 1),
    'amb_storm': ('amb', 'steady rain and gusty wind in a storm, distant rolling thunder' + ROOM, 20, 2.0, -31, 1),
    'amb_aurora': ('amb', 'icy cold wind blowing softly, delicate crystal tinkles' + ROOM, 20, 2.0, -34, 1),
    'amb_dark': ('amb', 'a deep soft hum in a dark empty space, the papery fluttering of moth wings drifting close and away now and then' + ROOM, 20, 2.0, -35, 1),
    'amb_space': ('amb', 'vast shimmering cosmic drone, slow evolving airy tone, outer space' + ROOM, 20, 2.0, -34, 1),
}
PIANO = {'piano_c': 0, 'piano_e': 4, 'piano_g': 7}
# Beds the model would not put a detail into get it layered on top: (prompt, [(seconds into the loop, pan -1..1, gain dB)])
LAYERS = {'amb_dark': ('close papery fluttering of a large moth\'s wings, soft dry flutter, then gone' + GAME,
                       [(3.0, -.6, -6), (14.5, .5, -9), (23.0, -.2, -7), (30.5, .7, -10)])}   # semitones above the C the take is retuned to


def takes(name):
    """How many raw takes a sound needs (a bed with a layer has its layer as take 3)."""
    kind, *_, n = SOUNDS[name]
    return (3 if name in LAYERS else 2) if kind == 'amb' else n if kind == 'shot' else 1


def raw_path(name, k): return f'{RAW}/{name}_{k}.wav'


def fetch(name, k):
    kind, text, seconds, *_ = SOUNDS[name]
    if k == 3 and name in LAYERS: kind, text, seconds = 'shot', LAYERS[name][0], 3
    f = raw_path(name, k)
    if os.path.exists(f): return None
    body = dict(text=text, duration_seconds=min(30, max(.5, seconds)), prompt_influence=.45 if kind == 'amb' else .55,
                model_id='eleven_text_to_sound_v2', loop=kind in ('loop', 'amb'))
    try:
        data = post('/v1/sound-generation?output_format=wav_44100', body, timeout=300)
    except RuntimeError as e:
        return f'{name}_{k}: {e}'
    os.makedirs(RAW, exist_ok=True); open(f + '.part', 'wb').write(data); os.replace(f + '.part', f)
    return None


def load(f, stereo=False):
    y, sr = sf.read(f, always_2d=True)
    assert sr == SR, (f, sr)
    if stereo: return y if y.shape[1] == 2 else widen(y[:, 0])
    return y.mean(1)


def widen(y):
    """A mono bed made stereo: the right side is the same sound through a few short allpass-like comb delays, so it is wide
    but still sums to mono cleanly."""
    from scipy.signal import lfilter
    r = y.copy()
    for d, g in ((113, .5), (241, -.4), (379, .3)):
        b = np.zeros(d + 1); b[0] = -g; b[d] = 1; a = np.zeros(d + 1); a[0] = 1; a[d] = -g
        r = lfilter(b, a, r)
    return np.stack([y, r], 1)


# --- one-shots ---------------------------------------------------------------------------------------------------------------

def peak_rms(y):
    m = y if y.ndim == 1 else y.mean(1); w = int(SR * .05)
    return np.sqrt(np.convolve(m ** 2, np.ones(w) / w, 'same').max()) + 1e-9


def rms(y): return np.sqrt((np.asarray(y) ** 2).mean()) + 1e-9


def limit(y, ceiling):
    """Brick-wall limiter with 4 ms look-ahead: the gain never lets a peak over `ceiling` and moves smoothly."""
    from scipy.ndimage import minimum_filter1d, uniform_filter1d
    a = np.abs(y) if y.ndim == 1 else np.abs(y).max(1); L = int(SR * .004)
    g = minimum_filter1d(np.minimum(1, ceiling / (a + 1e-12)), 2 * L + 1)
    g = uniform_filter1d(g, L + 1)
    return y * (g if y.ndim == 1 else g[:, None])


def level(y, db, by_peak, ceiling=.89, headroom=None):
    """Bring a sound to its loudness. Peaks that would pass the ceiling are limited, but by no more than 6 dB (one-shots keep
    their punch); a bed (headroom set) instead has any transient more than `headroom` dB over its RMS held down."""
    y = y * 10 ** (db / 20) / (peak_rms(y) if by_peak else rms(y))
    if headroom is not None:
        for _ in range(4):   # limiting lowers the RMS, so level and limit again until both hold
            y = limit(y, min(ceiling, 10 ** ((db + headroom) / 20))); y = y * 10 ** (db / 20) / rms(y)
        y = limit(y, min(ceiling, 10 ** ((db + headroom + 1) / 20)))
    else:
        y = limit(y, max(ceiling, np.abs(y).max() / 2))
        y = y * min(1, ceiling / (np.abs(y).max() + 1e-9))
    return y


def shot(y, longest, db, tail=.25):
    """Trim silence before and after, keep it under its longest length, fade the tail, level it."""
    env = np.abs(y); start = max(0, int(np.argmax(env > env.max() * .06)) - int(SR * .004))
    y = y[start:][:int(longest * SR)]
    env = np.abs(y); y = y[:max(int(SR * .03), len(y) - int(np.argmax(env[::-1] > env.max() * .005)))].copy()
    k = min(len(y) // 3, int(SR * tail)); y[-k:] *= np.linspace(1, 0, k) ** 1.6
    k = int(SR * .002); y[:k] *= np.linspace(0, 1, k)
    return level(y, db, True)


def steps(y, longest, db, n=3):
    """Slice a take of several footsteps into n single steps: the loudest, cleanest onsets, each cut before the next."""
    from scipy.signal import find_peaks
    hop = int(SR * .005); w = int(SR * .01)
    env = 20 * np.log10(np.sqrt(np.convolve(y ** 2, np.ones(w) / w, 'same'))[::hop] + 1e-9)
    peaks, _ = find_peaks(env, distance=int(.16 * SR / hop), prominence=14)
    starts = []
    for p in peaks:   # back up from the peak to where the step begins: 25 dB under the peak, or the quietest point just before
        lo = max(0, p - int(.06 * SR / hop)); seg = env[lo:p + 1]; under = np.where(seg < env[p] - 25)[0]
        starts.append(lo + (under[-1] if len(under) else int(np.argmin(seg))))
    cands = []
    for i, (p, s) in enumerate(zip(peaks, starts)):
        end = min(len(env), s + int(longest * SR / hop), starts[i + 1] if i + 1 < len(starts) else len(env))
        if (end - s) * hop < SR * .1: continue
        before = env[max(0, s - 12):s].max() if s > 0 else -90
        cands.append((env[p], env[p] - before, s * hop, end * hop))
    if not cands: return []
    top = max(c[0] for c in cands)
    keep = sorted([c for c in cands if c[0] > top - 9 and c[1] > 12], key=lambda c: -c[0])[:n]   # loud, clean, isolated steps
    keep.sort(key=lambda c: c[2])
    return [shot(y[a:b], longest, db, tail=.1) for _, _, a, b in keep]


def piano(y, longest, db):
    """Find the note's pitch and retune the take to C, E and G (around the octave it was played in)."""
    import librosa
    y = y[int(np.argmax(np.abs(y) > np.abs(y).max() * .06)):]
    f0, v, _ = librosa.pyin(y[:int(SR * 1.2)], fmin=40, fmax=800, sr=SR, frame_length=4096)
    f0 = f0[v]
    if len(f0) == 0: raise RuntimeError('no pitch found')
    m = librosa.hz_to_midi(np.median(f0))
    c = 48 if 41 <= m <= 62 else 12 * round((m - 4 - 60) / 12) + 60   # C3 (a giant's piano), unless that is a long way from the take
    out = {}
    for name, up in PIANO.items():
        # varispeed, like a tape slowed down: lower and longer, as a bigger instrument would be, with no phase-vocoder smear
        s = librosa.resample(y, orig_sr=SR, target_sr=int(round(SR * 2 ** ((m - c - up) / 12))), res_type='soxr_hq')
        out[name] = shot(s, longest, db, tail=.6)
    return out, float(m)


# --- loops -------------------------------------------------------------------------------------------------------------------

EDGE = .4   # ElevenLabs' own loops dip 2-3 dB at both ends, so that much is cut off before making the seam


def mono(y): return y if y.ndim == 1 else y.mean(1)


def fold(head, tail):
    """Crossfade tail into head. Alike (correlated) material takes an equal-gain fade, unlike an equal-power one, so the level holds."""
    hm, tm = mono(head), mono(tail)
    p = np.clip(np.dot(hm, tm) / (np.linalg.norm(hm) * np.linalg.norm(tm) + 1e-9), 0, 1)
    w = np.linspace(0, 1, len(head))
    fin, fout = (1 - p) * np.sin(w * np.pi / 2) + p * w, (1 - p) * np.cos(w * np.pi / 2) + p * (1 - w)
    if head.ndim == 2: fin, fout = fin[:, None], fout[:, None]
    return head * fin + tail * fout


def seamless(y, fade):
    """Fold the end into the start so the last sample leads straight into the first. The cut is placed where the end looks most
    like the start (so rhythmic loops stay in step)."""
    e = int(EDGE * SR); y = y[e:-e]; n = int(fade * SR); look = int(.15 * SR); m = mono(y); head = m[:n]
    score = [np.dot(head, m[b - n:b]) / (np.linalg.norm(m[b - n:b]) + 1e-9) for b in range(len(y) - look, len(y), 8)]
    b = len(y) - look + int(np.argmax(score)) * 8
    out = y[:b - n].copy(); out[:n] = fold(y[:n], y[b - n:b])
    return out


def join(a, b, fade):
    """Two takes into one longer loop: a, crossfade, b, and b's end folds into a's start."""
    e = int(EDGE * SR); a, b = a[e:-e], b[e:-e]; n = int(fade * SR)
    mid = fold(b[:n], a[-n:]); pad = np.zeros((e,) + a.shape[1:])
    return seamless(np.concatenate([pad, a[:-n], mid, b[n:], pad]), fade)


def layer(bed, y, spots):
    """Lay a one-shot into a stereo bed at a few places, panned; wraps around the loop point so the seam stays seamless."""
    y = shot(y, 3, -20); r = rms(bed); out = bed.copy(); n = len(out)
    for t, pan, db in spots:
        g = r * 10 ** (db / 20) / rms(y[np.abs(y) > np.abs(y).max() * .05]); a = int(t * SR) % n
        idx = (a + np.arange(len(y))) % n
        out[idx, 0] += y * g * np.sqrt((1 - pan) / 2); out[idx, 1] += y * g * np.sqrt((1 + pan) / 2)
    return out


# --- building ----------------------------------------------------------------------------------------------------------------

def outputs(name):
    kind, *_, n = SOUNDS[name]
    if kind == 'piano': return list(PIANO)
    if kind == 'steps' or n > 1: return [f'{name}_{i}' for i in range(1, n + 1)]
    return [name]


def build(name):
    kind, _, _, longest, db, n = SOUNDS[name]
    raws = [raw_path(name, k) for k in range(1, takes(name) + 1)]
    if not all(os.path.exists(f) for f in raws): return f'{name}: missing raw takes'
    for f in glob.glob(f'{OUT}/{name}.ogg') + glob.glob(f'{OUT}/{name}_[0-9].ogg'): os.remove(f)
    made = {}
    if kind == 'shot':
        for i, f in enumerate(raws, 1): made[name if n == 1 else f'{name}_{i}'] = shot(load(f), longest, db)
    elif kind == 'loop':
        made[name] = level(seamless(load(raws[0]), longest), db, False)
    elif kind == 'amb':
        bed = join(load(raws[0], True), load(raws[1], True), longest)
        if name in LAYERS: bed = layer(bed, load(raws[2]), LAYERS[name][1])
        made[name] = level(bed, db, False, headroom=15)
    elif kind == 'steps':
        for i, s in enumerate(steps(load(raws[0]), longest, db, n), 1): made[f'{name}_{i}'] = s
    elif kind == 'piano':
        made, m = piano(load(raws[0]), longest, db)
    for k, y in made.items(): write_ogg(f'{OUT}/{k}.ogg', y)
    note = f' (take was midi {m:.1f})' if kind == 'piano' else ''
    short = '' if len(made) >= len(outputs(name)) else f'  ONLY {len(made)} of {len(outputs(name))}'
    return f'{name}: ' + ', '.join(f'{k} {len(y) / SR:.2f}s' for k, y in made.items()) + note + short


def check():
    import librosa
    for name in SOUNDS:
        kind = SOUNDS[name][0]
        for k in outputs(name):
            f = f'{OUT}/{k}.ogg'
            if not os.path.exists(f): print(f'{k:18s} MISSING'); continue
            y, sr = librosa.load(f, sr=None, mono=False)
            y = y.T if y.ndim == 2 else y; m = mono(y); ch = 1 if y.ndim == 1 else y.shape[1]
            seam = ''
            if kind in ('loop', 'amb'):
                d = np.abs(np.diff(m)); w = int(SR * .5)
                seam = (f'seam jump {abs(m[0] - m[-1]) / (np.percentile(d, 99) + 1e-9):.2f}x p99, '
                        f'level end/start {20 * np.log10(rms(m[-w:]) / rms(m[:w])):+.1f} dB')
            print(f'{k:18s} {sr} {ch}ch {len(m) / sr:6.2f}s  peak {20 * np.log10(np.abs(y).max() + 1e-9):5.1f} dB  '
                  f'loud50ms {20 * np.log10(peak_rms(m)):6.1f}  rms {20 * np.log10(rms(m)):6.1f}  {kind} {seam}')


if __name__ == '__main__':
    a = sys.argv[1:]
    if a == ['check']: check(); sys.exit()
    if a == ['remake']:
        for name in SOUNDS: print(build(name), flush=True)
        sys.exit()
    names = a or [s for s in SOUNDS if not all(os.path.exists(f'{OUT}/{k}.ogg') for k in outputs(s))]
    for name in a:   # named sounds get new takes
        for f in glob.glob(f'{RAW}/{name}_[0-9].wav'): os.remove(f)
    jobs = [(n, k) for n in names for k in range(1, takes(n) + 1)]
    with ThreadPoolExecutor(2) as e:
        for r in e.map(lambda j: fetch(*j), jobs):
            if r: print(r, flush=True)
    for name in names: print(build(name), flush=True)
    print(f'{len(USED)} generations this run')
