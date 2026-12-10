"""Records MOONWICK's score with ElevenLabs Music (composition plans) and cuts each track into a seamless loop.

  ELEVENLABS_API_KEY=... uv run --with numpy --with librosa --with soundfile --with scipy python art/audio/music.py record [names]   (SEED=2 for a second take)
  uv run ... python art/audio/music.py loop [names or takes like z03_2]   cut loops from the chosen takes (TAKES), or the named ones
  uv run ... python art/audio/music.py check [names]                      length, loudness and the seam

Takes are kept in build/audio/music. Finished tracks go to game/Assets/Score/Resources/Music/<name>.ogg (stereo OGG Vorbis,
quality 6, 44.1 kHz), a folder that is deliberately not in the repository: ElevenLabs music may ship inside the game but not
as loose files for others to reuse.

One score, rising with the climb: every track carries the same little music-box "Wick motif", and the instruments change
with altitude and time of day. Everything is calm and spacious, because it plays under long tense climbing.

Each track is three sections: the theme, a contrasting middle, and the theme again exactly as at the start. The loop is cut
from somewhere early in the first section to the matching moment in the third, 60 to 90 seconds later."""
import glob, os, sys
from concurrent.futures import ThreadPoolExecutor

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from eleven import BUILD, ROOT, SR, USED, post, write_ogg

RAW = os.path.join(BUILD, 'music')
OUT = os.path.join(ROOT, 'game', 'Assets', 'Score', 'Resources', 'Music')
MOTIF = 'the Wick motif'
STYLE = ['instrumental video game background music', 'calm, spacious and gentle', 'leaves plenty of room for sound effects',
         'whimsical storybook orchestral score', 'warm hopeful wonder', 'steady tempo throughout', 'high quality studio recording, natural reverb',
         'recurring simple hopeful five-note music box motif: rising step by step then a gentle leap up and a soft settle back down']
AVOID = ['vocals', 'lyrics', 'singing', 'spoken word', 'fade out', 'tempo changes', 'busy', 'loud', 'aggressive', 'drum kit', 'EDM',
         'distorted', 'lo-fi', 'tape hiss', 'dramatic build', 'epic trailer']
CHOIR_AVOID = [a for a in AVOID if a != 'singing'] + ['solo singer', 'words']

# name: (styles, [(section, what happens (<=200 chars with the wrapper), seconds)], negative styles)
TRACKS = {
    'title': (['D major', '72 bpm', 'music box and celesta', 'soft string orchestra', 'harp', 'gentle french horn', 'faint sea waves at dawn', 'a lighthouse by the sea'], [
        ('Theme', f'a lone music box plays {MOTIF} softly, harp and hushed strings gather underneath, faint waves', 36),
        ('Rise', 'strings and a warm french horn carry the motif gently upward, hopeful, a long way to go', 34),
        ('Theme Return', f'the lone music box {MOTIF} with harp and hushed strings returns exactly as at the start', 36)], AVOID),
    'z01': (['G major', '84 bpm', 'seaside folk', 'concertina', 'plucked nylon guitar and mandolin', 'upright bass', 'celesta', 'soft sea waves', 'cool fresh morning'], [
        ('Theme', f'cool morning harbor, plucked guitar and mandolin rock gently like boats, the concertina plays {MOTIF}', 36),
        ('Middle', 'celesta answers the concertina, upright bass sways, soft sea waves, unhurried', 32),
        ('Theme Return', f'the plucked guitar, mandolin and concertina {MOTIF} return exactly as at the start', 36)], AVOID),
    'z02': (['C major', '96 bpm', 'light bright pizzicato strings', 'tin whistle', 'glockenspiel', 'soft shaker and finger snaps', 'clarinet', 'sunny noon breeze'], [
        ('Theme', f'bright noon over rooftops, light pizzicato strings skip along, a tin whistle plays {MOTIF}', 36),
        ('Middle', 'clarinet and glockenspiel trade little phrases, soft shaker, laundry in the breeze, light and airy', 32),
        ('Theme Return', f'the skipping pizzicato and tin whistle {MOTIF} return exactly as at the start', 36)], AVOID),
    'z03': (['F major', '84 bpm', 'baroque chamber music', 'string quartet', 'harpsichord', 'celesta', 'warm golden afternoon', 'polite and cosy'], [
        ('Theme', f'warm afternoon tea, harpsichord arpeggios under a string quartet, the first violin plays {MOTIF} politely', 36),
        ('Middle', 'cello takes the melody, celesta twinkles like a spoon on china, gentle and cosy', 32),
        ('Theme Return', f'the harpsichord arpeggios and the violin {MOTIF} return exactly as at the start', 36)], AVOID),
    'z04': (['D mixolydian', '6/8 time', '92 bpm', 'gentle celtic folk', 'folk fiddle', 'breezy wooden flute', 'acoustic guitar', 'soft bodhran', 'windy golden light'], [
        ('Theme', f'breezy golden orchard, acoustic guitar lilts in 6/8, a wooden flute plays {MOTIF} like a kite on the wind', 36),
        ('Middle', 'folk fiddle takes the tune, soft bodhran, gusts of wind lift and fall, open and free', 32),
        ('Theme Return', f'the lilting guitar and wooden flute {MOTIF} return exactly as at the start', 36)], AVOID),
    'z05': (['A minor', '80 bpm', 'clockwork chamber music', 'ticking woodblock and clock percussion', 'tubular bells', 'bassoon', 'pizzicato cello', 'celesta', 'amber light, mechanical'], [
        ('Theme', f'inside a great clock, steady ticking woodblock and pizzicato cello, a bassoon plays {MOTIF} wryly', 36),
        ('Middle', 'tubular bells chime softly, celesta and bassoon interlock like gears, patient and precise', 32),
        ('Theme Return', f'the ticking woodblock, pizzicato cello and bassoon {MOTIF} return exactly as at the start', 36)], AVOID),
    'z06': (['E minor', '68 bpm', 'hushed felt piano', 'solo cello', 'soft string pads', 'celesta', 'teal dusk', 'quiet library, drifting pages'], [
        ('Theme', f'a hushed drowned library at dusk, soft felt piano, a solo cello sings {MOTIF} slowly', 36),
        ('Middle', 'piano alone, then quiet string pads, a celesta drip here and there, still and thoughtful', 32),
        ('Theme Return', f'the felt piano and solo cello {MOTIF} return exactly as at the start', 36)], AVOID),
    'z07': (['B-flat major', '3/4 waltz', '88 bpm', 'gentle carnival waltz', 'calliope organ', 'soft brass band', 'accordion', 'glockenspiel', 'sunset, a little bittersweet'], [
        ('Theme', f'drifting carnival at sunset, a gentle oom-pah-pah waltz, a calliope organ plays {MOTIF}', 36),
        ('Middle', 'soft brass and accordion sway together, a merry-go-round slowly turning, bittersweet', 32),
        ('Theme Return', f'the gentle waltz and calliope {MOTIF} return exactly as at the start', 36)], AVOID),
    'z08': (['E-flat major', '66 bpm', 'dreamy fairy forest', 'harp', 'wordless soft choir pads', 'alto flute', 'celesta', 'violet twilight', 'floating seeds'], [
        ('Theme', f'violet twilight in a mushroom forest, rippling harp and soft wordless choir pads, alto flute plays {MOTIF}', 36),
        ('Middle', 'celesta and harp drift like dandelion seeds, the choir breathes slowly, dreamy and weightless', 32),
        ('Theme Return', f'the rippling harp, choir pads and alto flute {MOTIF} return exactly as at the start', 36)], CHOIR_AVOID),
    'z09': (['C minor', '88 bpm', 'restrained tense industrial orchestral', 'low brass', 'anvil hits', 'soft taiko', 'low string ostinato', 'distant thunder', 'storm clouds'], [
        ('Theme', f'a storm foundry, low string ostinato, soft taiko and a distant anvil, low horns play {MOTIF} in minor', 36),
        ('Middle', 'tension holds without rising, brass chords swell and recede, anvils ring far off, thunder rolls', 32),
        ('Theme Return', f'the low string ostinato, taiko and horns {MOTIF} in minor return exactly as at the start', 36)], AVOID),
    'z10': (['A major', '70 bpm', 'glassy ambient orchestral', 'glassy synth pads', 'shimmering high strings', 'glass harmonica', 'celesta', 'aurora night', 'icy and clear'], [
        ('Theme', f'aurora over ice, shimmering high strings and glassy pads, a glass harmonica plays {MOTIF}', 36),
        ('Middle', 'celesta sparkles like frost, strings glide slowly, cold, clear and beautiful', 32),
        ('Theme Return', f'the shimmering strings, glassy pads and glass harmonica {MOTIF} return exactly as at the start', 36)], AVOID),
    'z11': (['D minor', '60 bpm', 'sparse minimal', 'solo piano', 'deep low drone', 'very quiet', 'lots of silence', 'near darkness', 'a small flame in the dark'], [
        ('Theme', f'near darkness, a deep low drone, a solo piano plays {MOTIF} slowly with long silences', 36),
        ('Middle', 'only the low drone and single soft piano notes, very sparse, a small light in a big dark', 32),
        ('Theme Return', f'the low drone and the slow solo piano {MOTIF} return exactly as at the start', 36)], AVOID),
    'z12': (['E major', '76 bpm', 'soaring orchestral wonder', 'soaring strings', 'celesta', 'harp', 'warm french horns', 'deep space', 'the moon close above'], [
        ('Theme', f'among the stars, harp and celesta glitter, the strings soar with {MOTIF}, wonder and calm', 36),
        ('Middle', 'warm horns join the strings, wide and weightless, the moon close above, awe without hurry', 32),
        ('Theme Return', f'the glittering harp, celesta and soaring strings {MOTIF} return exactly as at the start', 36)], AVOID),
    'ending': (['D major', '72 bpm', 'triumphant and tender finale', 'full orchestra', 'music box and celesta', 'soaring strings', 'french horns', 'harp', 'the moon relit'], [
        ('Alone', f'a single music box plays {MOTIF} softly and alone', 10),
        ('Swell', 'harp and strings join, the motif grows warmer and fuller, rising', 16),
        ('Triumph', f'the full orchestra plays {MOTIF} with horns high, triumphant and tender, the moon is lit', 16),
        ('Close', 'it settles back to the music box and strings, a final warm resolving chord rings out', 12)],
        [a for a in AVOID if a not in ('fade out', 'loud', 'dramatic build')]),
}
LOOP_MIN, LOOP_MAX = 60, 90
TAKES = {n: 1 for n in TRACKS} | {'z03': 2, 'z04': 2, 'z06': 2, 'z09': 2}   # the take (seed) of each track that is in the game


def record(name, seed):
    styles, parts, avoid = TRACKS[name]
    chunks = []
    for n, p, s in parts:
        text = '[%s] {instrumental, %s}' % (n, p)
        assert len(text) <= 200, (name, n, len(text))
        chunks.append(dict(text=text, duration_ms=int(s * 1000), positive_styles=STYLE + styles, negative_styles=avoid))
    f = f'{RAW}/{name}_{seed}.mp3'
    try:
        data = post('/v1/music?output_format=mp3_44100_192', dict(model_id='music_v2_5', seed=seed, composition_plan=dict(chunks=chunks)), timeout=900)
    except RuntimeError as e:
        return f'{name} {seed}: {e}'
    os.makedirs(RAW, exist_ok=True); open(f + '.part', 'wb').write(data); os.replace(f + '.part', f)
    return f'{name} {seed}: {len(data) // 1024} KB'


def level(out):
    """About -21 dBFS RMS with peaks under -0.5 dBFS; a quiet sparse track is not pushed up by more than 4 dB over that."""
    import numpy as np
    r = np.sqrt((out ** 2).mean())
    return out * min(.089 / r, .94 / np.abs(out).max())


def loop(path):
    """Find two moments 60-90 s apart that sound the same for a few seconds either side, and join the second to the first."""
    import librosa, numpy as np
    name = os.path.basename(path)[:-4].rsplit('_', 1)[0]
    y = librosa.load(path, sr=SR, mono=False)[0]
    if name == 'ending':   # plays once: trim, keep its natural ending, just make sure the very end is silent
        y = librosa.effects.trim(y, top_db=50)[0]; out = level(y); k = int(1.5 * SR); out[:, -k:] *= np.linspace(1, 0, k) ** 2
        write_ogg(f'{OUT}/{name}.ogg', out.T); return f'{name}: plays once, {out.shape[1] / SR:.1f}s'
    m = y.mean(0); hop = 512; fps = SR / hop
    f = np.vstack([librosa.util.normalize(librosa.feature.chroma_cqt(y=m, sr=SR, hop_length=hop), axis=0) * 1.5,
                   librosa.util.normalize(librosa.power_to_db(librosa.feature.melspectrogram(y=m, sr=SR, hop_length=hop, n_mels=40)) + 80, axis=0)])
    f = f - f.mean(1, keepdims=True); f /= np.linalg.norm(f, axis=0) + 1e-9
    tempo, beats = librosa.beat.beat_track(y=m, sr=SR, hop_length=hop); n = f.shape[1]
    grid = np.arange(0, n, int(fps / 4))
    cands = np.unique(np.concatenate([beats, grid])) if len(beats) < 40 else beats   # slow, rubato tracks also get a quarter-second grid
    back, fwd = int(2.5 * fps), int(5 * fps); best = []
    for a in cands[(cands > back + int(1.5 * fps)) & (cands < n * .35)]:
        for b in cands[(cands > a + LOOP_MIN * fps) & (cands < a + LOOP_MAX * fps) & (cands < n - fwd)]:
            s = (f[:, a - back:a + fwd] * f[:, b - back:b + fwd]).sum(0).mean()
            best.append((s + .002 * (b - a) / fps, s, a, b))   # among equally good seams, a longer loop repeats less
    if not best: return f'{name}: too short to loop ({n / fps:.0f}s)'
    _, s, a, b = max(best); a, b = int(a * hop), int(b * hop)
    w = int(.4 * SR); k = int(.04 * SR); ref = m[a - w:a + w]   # line the two moments up to the sample
    c = [np.dot(ref, m[b + d - w:b + d + w]) / (np.linalg.norm(ref) * np.linalg.norm(m[b + d - w:b + d + w]) + 1e-9) for d in range(-k, k, 2)]
    b += int(np.argmax(c)) * 2 - k
    fade = int(1.2 * SR); out = y[:, a:b].copy(); t = np.linspace(0, 1, fade)
    out[:, -fade:] = out[:, -fade:] * np.cos(t * np.pi / 2) + y[:, a - fade:a] * np.sin(t * np.pi / 2)
    out = level(out)
    write_ogg(f'{OUT}/{name}.ogg', out.T)
    return f'{name}: {float(np.atleast_1d(tempo)[0]):.0f} bpm, take {n / fps:.0f}s, loops {a / SR:.1f}s to {b / SR:.1f}s ({(b - a) / SR:.0f}s), match {s:.2f}, wave {max(c):.2f}'


def check(name):
    """Listen-check a finished track by numbers: length, loudness, and whether level and beat carry on across the seam."""
    import librosa, numpy as np
    f = f'{OUT}/{name}.ogg'
    if not os.path.exists(f): return f'{name:7s} MISSING'
    y = librosa.load(f, sr=SR, mono=False)[0].T; m = y.mean(1); n = len(m); hop = 512
    loud = lambda x: 20 * np.log10(np.sqrt((x ** 2).mean()) + 1e-9)
    def steady(x):
        o = librosa.onset.onset_strength(y=x, sr=SR, hop_length=hop); _, b = librosa.beat.beat_track(onset_envelope=o, sr=SR, hop_length=hop)
        t = b * hop / SR; mid = len(x) / SR / 2; ibi = np.diff(t)
        if len(ibi) < 3: return float('nan')
        c = (t[1:] + t[:-1]) / 2; k = np.abs(c - mid) < 4
        return float(np.abs(ibi[k] / np.median(ibi) - 1).max()) if k.any() else float('nan')
    w = 10 * SR; seam = steady(np.concatenate([m[-w:], m[:w]])); inside = steady(m[n // 2 - w:n // 2 + w])
    jump = abs(m[0] - m[-1]) / (np.percentile(np.abs(np.diff(m)), 99) + 1e-9)
    quiet = np.mean([loud(m[i:i + SR]) < -50 for i in range(0, n - SR, SR)])
    return (f'{name:7s} {n / SR:6.1f}s  rms {loud(m):5.1f} dB  peak {20 * np.log10(np.abs(y).max()):5.1f} dB  near-silent seconds {quiet * 100:3.0f}%  '
            f'beat wobble at seam {seam:.2f} (inside {inside:.2f})  level end->start {loud(m[:3 * SR]) - loud(m[-3 * SR:]):+.1f} dB  sample jump {jump:.2f}x')


if __name__ == '__main__':
    os.makedirs(RAW, exist_ok=True)
    cmd, names = sys.argv[1], sys.argv[2:]
    if cmd == 'record':
        seed = int(os.environ.get('SEED', 1))
        with ThreadPoolExecutor(2) as e:
            for r in e.map(lambda n: record(n, seed), names or TRACKS): print(r, flush=True)
        print(f'{len(USED)} generations this run')
    elif cmd == 'check':
        for n in names or TRACKS: print(check(n), flush=True)
    elif cmd == 'loop':
        for n in names or [f'{k}_{v}' for k, v in TAKES.items()]:
            takes = sorted(glob.glob(f'{RAW}/{n}.mp3') or glob.glob(f'{RAW}/{n}_*.mp3'), key=os.path.getmtime)
            print(loop(takes[-1]) if takes else f'{n}: no take', flush=True)
