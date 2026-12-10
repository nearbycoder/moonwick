"""Shared bits for sfx.py, music.py and voice.py: ElevenLabs requests and OGG output.

The account allows two requests at a time, and other projects share it. Every request first takes one of two lock files in
build/audio/slots (so sfx.py, music.py and voice.py can run side by side without tripping the limit themselves), then retries
with backoff on 429 (someone else is using the account) and on 5xx. The key is read from ELEVENLABS_API_KEY and never written
anywhere."""
import fcntl, json, os, random, time, urllib.error, urllib.request
from contextlib import contextmanager

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
BUILD = os.path.join(ROOT, 'build', 'audio')
SR = 44100
API = 'https://api.elevenlabs.io'
USED = []   # one entry per successful generation this run


@contextmanager
def slot():
    """Hold one of the two request slots shared by every script on this machine."""
    d = os.path.join(BUILD, 'slots'); os.makedirs(d, exist_ok=True)
    while True:
        for i in range(2):
            f = open(os.path.join(d, f'slot{i}'), 'w')
            try:
                fcntl.flock(f, fcntl.LOCK_EX | fcntl.LOCK_NB)
            except BlockingIOError:
                f.close(); continue
            try:
                yield
            finally:
                fcntl.flock(f, fcntl.LOCK_UN); f.close()
            return
        time.sleep(.5 + random.random())


def post(path, body, timeout=600, tries=40):
    """POST json to the API and return the response bytes. Raises RuntimeError on a real failure."""
    data = json.dumps(body).encode()
    for attempt in range(tries):
        q = urllib.request.Request(API + path, data, {'xi-api-key': os.environ['ELEVENLABS_API_KEY'], 'Content-Type': 'application/json'})
        try:
            with slot():
                with urllib.request.urlopen(q, timeout=timeout) as r:
                    out = r.read()
            USED.append(path); return out
        except urllib.error.HTTPError as e:
            msg = e.read()[:400].decode('utf8', 'replace')
            if e.code not in (429, 500, 502, 503, 504): raise RuntimeError(f'{e.code} {msg}')
            wait = min(60, 5 + 3 * attempt) + random.random() * 5
        except (urllib.error.URLError, TimeoutError, ConnectionError) as e:
            msg = str(e); wait = 10
        time.sleep(wait)
    raise RuntimeError(f'gave up: {msg}')


def write_ogg(path, y, sr=SR, q=6):
    """Float audio (n,) mono or (n, 2) stereo -> OGG Vorbis at 44.1 kHz, Vorbis quality q (0-10).
    The ffmpeg on this machine has no libvorbis (only its experimental stereo-only encoder), so this uses libsndfile's
    libvorbis through soundfile: compression_level 0.4 is Vorbis quality 0.6, the same as `-q:a 6`."""
    import numpy as np, soundfile as sf
    assert sr == SR
    y = np.clip(np.asarray(y, dtype='float32'), -1, 1)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    ch = 1 if y.ndim == 1 else y.shape[1]
    with sf.SoundFile(path + '.part.ogg', 'w', sr, ch, format='OGG', subtype='VORBIS', compression_level=1 - q / 10) as f:
        for i in range(0, len(y), 16384): f.write(y[i:i + 16384])   # one big write crashes libsndfile's Vorbis encoder
    os.replace(path + '.part.ogg', path)
