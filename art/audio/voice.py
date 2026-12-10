"""Records the Keeper with ElevenLabs, picks the best take of each line and gives him his brass speaking-tube.

  ELEVENLABS_API_KEY=... uv run python art/audio/voice.py record [ids]      takes of every line that has none (or of these lines, again)
  uv run --python 3.12 --with librosa --with soundfile --with scipy --with mlx-whisper python art/audio/voice.py mix [ids]
  uv run python art/audio/voice.py check                                    lines.py vs Lines.cs vs the recordings

Takes are kept in build/audio/voice (<id>_<take>.mp3). Finished lines go to game/Assets/Resources/Voice/<id>.ogg (mono OGG
Vorbis, quality 6, 44.1 kHz), with voices.txt listing "id|seconds" for every finished line.

The voice is Captain Bramble from the ElevenLabs library: an old British man, warm, a little rough round the edges, unhurried.
He was chosen over Michael Moody, Chuck Miller and the Scottish storyteller "Adam" in an audition (build/audio/audition):
the lines are British seaside idiom and he carries dry-but-fond without sounding like anyone famous.

Each line gets three takes with eleven_v3: two at Natural stability with different seeds and one at Creative. Whisper
(large-v3-turbo) transcribes every take; the pick must say the right words, then prefers an unhurried pace, a calm pitch (never
shouting) and some life in the delivery."""
import difflib, glob, os, re, sys
from concurrent.futures import ThreadPoolExecutor

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from eleven import BUILD, ROOT, SR, USED, post, write_ogg
from lines import LINES

RAW = os.path.join(BUILD, 'voice')
OUT = os.path.join(ROOT, 'game', 'Assets', 'Resources', 'Voice')
LINES_CS = os.path.join(ROOT, 'game', 'Assets', 'Scripts', 'Audio', 'Lines.cs')
VOICE = 'CHPhef6gfFNOkEUe49Yz'   # Captain Bramble - Seasoned Scoundrel
TAKES = ((.5, 1), (.5, 2), (0.0, 3))   # stability (0.5 Natural, 0.0 Creative) and seed


def take(job):
    lid, (stability, seed) = job
    f = f'{RAW}/{lid}_{seed}.mp3'
    if os.path.exists(f): return None
    body = dict(text=LINES[lid], model_id='eleven_v3', voice_settings=dict(stability=stability, similarity_boost=.8), seed=seed)
    try:
        data = post(f'/v1/text-to-speech/{VOICE}?output_format=mp3_44100_128', body, timeout=300)
    except RuntimeError as e:
        return f'{lid}_{seed}: {e}'
    os.makedirs(RAW, exist_ok=True); open(f + '.part', 'wb').write(data); os.replace(f + '.part', f)
    return None


SAME = {'300': 'three hundred', 'meters': 'metres', 'meter': 'metre', 'mmm': 'mm', 'hmm': 'mm', 't': 'tea', 'onto': 'on to'}   # Whisper's spellings


def words(s):
    out = []
    for w in re.sub(r'[^a-z0-9 ]', '', s.lower().replace('-', ' ')).split(): out += SAME.get(w, w).split()
    return out


def tube(y):
    """The Keeper's brass speaking-tube, kept subtle: a voice band-pass, the tube's own resonances (a faint comb from a short
    reflection), a slightly pushed upper-mid, and a very short bright metallic room. Clear first, colour second."""
    import numpy as np
    from scipy.signal import butter, fftconvolve, sosfilt
    sos = lambda *a, **k: butter(*a, fs=SR, output='sos', **k)
    dry = sosfilt(sos(2, [130, 10000], 'band'), y)
    # tube: a 0.95 ms reflection (resonances every ~1 kHz) and a second faint one, mixed low
    comb = dry.copy()
    for ms, g in ((.95, .28), (1.9, .12)):
        k = int(SR * ms / 1000); comb[k:] += dry[:-k] * g
    # a gentle presence bump around 1.2-3 kHz, like a horn's mouth
    mid = sosfilt(sos(2, [1100, 3200], 'band'), comb)
    out = comb + mid * .35
    # small metallic room: 0.22 s of decaying noise plus a few ringing partials
    n = int(SR * .22); t = np.arange(n) / SR; rng = np.random.default_rng(7)
    ir = rng.standard_normal(n) * np.exp(-t * 26)
    for f, a, d in ((1370, .5, 30), (2290, .4, 34), (3480, .3, 40), (5120, .2, 46)): ir += np.sin(2 * np.pi * f * t) * a * np.exp(-t * d)
    ir = sosfilt(sos(2, [500, 6500], 'band'), ir); ir /= np.sqrt((ir ** 2).sum())
    wet = fftconvolve(out, ir)[:len(out)]
    return out + wet * .11


def finish(y):
    """Level the active speech to about -19 dBFS RMS, keep peaks under -1 dBFS with a soft knee, short fades both ends."""
    import numpy as np
    w = int(SR * .05); env = np.sqrt(np.convolve(y ** 2, np.ones(w) / w, 'same'))
    rms = np.sqrt((y[env > env.max() * .15] ** 2).mean())
    y = y * (.112 / rms)
    knee = .7; y = np.where(np.abs(y) > knee, np.sign(y) * (knee + .19 * np.tanh((np.abs(y) - knee) / .19)), y)
    y = y * min(1, .89 / np.abs(y).max())
    k = int(SR * .01); y[:k] *= np.linspace(0, 1, k); k = int(SR * .04); y[-k:] *= np.linspace(1, 0, k)
    return np.concatenate([np.zeros(int(SR * .03)), y])


def judge(f, text):
    """Score one take: right words above all, then pace, calm and some life."""
    import librosa, mlx_whisper, numpy as np
    y = librosa.load(f, sr=SR)[0]; _, (a, b) = librosa.effects.trim(y, top_db=45)
    y = y[max(0, a - int(SR * .02)):b + int(SR * .15)]   # keep a soft final consonant (the p of 'Up.')
    heard = mlx_whisper.transcribe(f, path_or_hf_repo='mlx-community/whisper-large-v3-turbo', language='en')['text'].strip()
    match = difflib.SequenceMatcher(None, words(text), words(heard)).ratio()
    y16 = librosa.resample(y, orig_sr=SR, target_sr=16000)
    f0, v, _ = librosa.pyin(y16, fmin=55, fmax=420, sr=16000); f0 = f0[v]
    if len(f0) < 5: return dict(score=-99, match=match, heard=heard, y=y)
    st = 12 * np.log2(f0)
    move = float(np.subtract(*np.percentile(st, [90, 10])))   # life in the delivery
    high = float(np.percentile(f0, 97))                        # raised voice
    secs = len(y) / SR; pace = len(text) / secs                # characters a second; he is slow and conversational
    # longest pause inside the line
    w = int(SR * .03); e = np.sqrt(np.convolve(y ** 2, np.ones(w) / w, 'same')); quiet = e < e.max() * .02
    gap, run = 0, 0
    for q in quiet[::w]: run = run + 1 if q else 0; gap = max(gap, run)
    gap *= w / SR
    score = (min(match, .95) * 20 - max(0, pace - 15) * .6 - max(0, 8 - pace) * .4 + min(move, 10) * .15
             - max(0, high - 230) * .03 - max(0, gap - 1.2) * 2)
    return dict(score=score, match=match, heard=heard, y=y, move=move, high=high, pace=pace, secs=secs, gap=gap)


def heard_match(f, text):
    import mlx_whisper
    heard = mlx_whisper.transcribe(f, path_or_hf_repo='mlx-community/whisper-large-v3-turbo', language='en')['text']
    return difflib.SequenceMatcher(None, words(text), words(heard)).ratio()


def mix(only):
    import numpy as np
    os.makedirs(OUT, exist_ok=True); bad = []
    for lid, text in LINES.items():
        if only and lid not in only: continue
        takes = sorted(glob.glob(f'{RAW}/{lid}_[0-9].mp3'))
        if not takes: print(f'{lid:10s} no takes'); continue
        js = [(judge(f, text), f) for f in takes]
        scores = ' '.join(f"{x[0]['score']:.1f}" for x in js)
        # the best take, unless it stops reading right once it is through the tube: then the next best that still does
        for j, f in sorted(js, key=lambda x: -x[0]['score']):
            y = finish(tube(j['y'])); write_ogg(f'{OUT}/{lid}.ogg', y)
            after = heard_match(f'{OUT}/{lid}.ogg', text)
            if after >= .95 or j['match'] < .95: break
        flag = '' if j['match'] >= .95 and after >= .95 else '  CHECK'
        if flag: bad.append(lid)
        print(f'{lid:10s} take {f[-5]} of {len(js)}  match {j["match"]:.2f}  after tube {after:.2f}  pace {j.get("pace", 0):4.1f}/s  range {j.get("move", 0):4.1f}st  '
              f'top {j.get("high", 0):3.0f}Hz  {len(y) / SR:4.1f}s  scores {scores}'
              f'{flag}{"  heard: " + j["heard"] if flag else ""}', flush=True)
    manifest()
    if bad: print('worth a listen:', ' '.join(bad))


def manifest():
    import soundfile as sf
    rows = [f'{lid}|{sf.info(f"{OUT}/{lid}.ogg").duration:.2f}' for lid in LINES if os.path.exists(f'{OUT}/{lid}.ogg')]
    open(f'{OUT}/voices.txt', 'w').write('\n'.join(rows) + '\n')
    print(f'voices.txt: {len(rows)} lines')


def check():
    bad = [f'not recorded: {lid}' for lid in LINES if not os.path.exists(f'{OUT}/{lid}.ogg')]
    bad += [f'no longer a line: {os.path.basename(f)}' for f in glob.glob(f'{OUT}/*.ogg') if os.path.basename(f)[:-4] not in LINES]
    if os.path.exists(LINES_CS):
        cs = open(LINES_CS).read()
        for lid, text in LINES.items():
            m = re.search(r'"' + re.escape(lid) + r'"\s*[,:=]\s*"((?:[^"\\]|\\.)*)"', cs)
            if not m: bad.append(f'missing from Lines.cs: {lid}')
            elif m.group(1).replace('\\"', '"') != text: bad.append(f'different text in Lines.cs: {lid}')
        for lid in re.findall(r'"((?:intro|resume|quit|ragequit|tut|zone|beacon|fall|repeat|sea|recall|no|ember|idle|streak|end|caught|past|best)_\w+)"', cs):
            if lid not in LINES: bad.append(f'only in Lines.cs: {lid}')
    else:
        bad.append('Lines.cs does not exist yet (game/Assets/Scripts/Audio/Lines.cs)')
    print('\n'.join(bad) or f'{len(LINES)} lines, all recorded, Lines.cs in sync')
    return not bad


if __name__ == '__main__':
    cmd, ids = sys.argv[1], sys.argv[2:]
    if cmd == 'check': sys.exit(not check())
    if cmd == 'record':
        for lid in ids:
            for f in glob.glob(f'{RAW}/{lid}_[0-9].mp3'): os.remove(f)
        jobs = [(lid, t) for lid in (ids or LINES) for t in TAKES]
        with ThreadPoolExecutor(2) as e:
            for r in e.map(take, jobs):
                if r: print(r, flush=True)
        print(f'{len(USED)} generations, {sum(len(LINES[l]) for l, _ in jobs)} characters asked for this run')
    if cmd == 'mix': mix(ids)
    if cmd == 'manifest': manifest()
