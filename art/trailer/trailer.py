# /// script
# requires-python = ">=3.11"
# dependencies = ["pillow", "numpy"]
# ///
"""Cuts the trailer from the marketing captures (tools/marketing.sh): gameplay clips, the slow drifts past the spire,
a few stills, title cards in the game's own serif, the Keeper's voice and the recorded title theme.

  uv run art/trailer/trailer.py

Writes build/trailer/trailer.mp4 (1080p, for the "trailer" release that the website downloads), plus
site/media/trailer.jpg (the poster) and site/media/trailer.vtt (captions). The music comes from game/Assets/Score,
which isn't in the repository; without it the trailer has only the Keeper and the game's sounds."""
import os, subprocess, sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CAP, OUT, SITE = f'{ROOT}/build/marketing', f'{ROOT}/build/trailer', f'{ROOT}/site'
SERIF = f'{ROOT}/game/Assets/Resources/Fonts/YoungSerif-Regular.ttf'
SANS = f'{ROOT}/game/Assets/Resources/Fonts/Nunito.ttf'
VOICE = f'{ROOT}/game/Assets/Resources/Voice'
MUSIC = f'{ROOT}/game/Assets/Score/Resources/Music/title.ogg'
W, H, FPS, XF = 1920, 1080, 30, .45   # XF: the dissolve between shots

sys.path.insert(0, f'{ROOT}/art/site')
from media import best_run, frames  # noqa: E402

# (kind, source, seconds, card text or None, Keeper line or None)
#   clip: a zone's gameplay frames   reel: a drift past the spire   still: a picture
EDIT = [
    ('reel', '02', 4.2, 'The night the Updraft came,', None),
    ('reel', '01', 4.0, 'the moon went dark.', None),
    ('still', '01_z01_harbor_face', 3.6, None, 'intro_1'),
    ('clip', '01_z01_harbor', 3.0, None, None),
    ('clip', '02_z02_rooftops', 3.0, 'One small lamp.', None),
    ('clip', '03_z03_teatime', 3.0, 'One very tall pile of junk.', None),
    ('reel', '04', 3.0, None, None),
    ('clip', '05_z05_belfry', 3.2, None, 'fall_m_4'),
    ('clip', '06_z06_library', 3.0, None, None),
    ('clip', '07_z07_carnival', 3.2, 'Twelve zones.', None),
    ('reel', '08', 3.0, 'Every one a new way to fall.', None),
    ('clip', '09_z09_foundry', 3.4, None, 'zone_09'),
    ('clip', '10_z10_aurora', 3.4, None, None),
    ('clip', '11_z11_mothglass', 3.2, None, None),
    ('clip', '12_z12_starwell', 3.2, None, None),
    ('still', 'moon', 4.6, None, 'idle_3'),
    ('logo', None, 5.5, None, None),
]


def ff(*a): subprocess.run(['ffmpeg', '-v', 'error', '-y', *map(str, a)], check=True)


def dur(p):
    return float(subprocess.run(['ffprobe', '-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', p], capture_output=True, text=True).stdout or 0)


def lines():
    import re
    src = open(f'{ROOT}/game/Assets/Scripts/Audio/Lines.cs', encoding='utf-8').read()
    return dict(re.findall(r'\{ "([a-z0-9_]+)", "((?:[^"\\]|\\.)*)" \}', src))


def card_png(text, path, size=64):
    """A line of text, low in the frame, with a soft shadow, on a transparent picture."""
    im = Image.new('RGBA', (W, H)); d = ImageDraw.Draw(im)
    f = ImageFont.truetype(SERIF, size)
    w = d.textlength(text, font=f); x, y = (W - w) / 2, H * .78
    sh = Image.new('RGBA', (W, H)); ImageDraw.Draw(sh).text((x, y + 3), text, font=f, fill=(8, 6, 22, 230))
    im.alpha_composite(sh.filter(ImageFilter.GaussianBlur(10)))
    d.text((x, y), text, font=f, fill=(246, 237, 216, 255))
    im.save(path)


def logo_card(path):
    key = Image.open(f'{ROOT}/art/brand/keyart.png').convert('RGB')
    k = max(W / key.width, H / key.height); key = key.resize((round(key.width * k), round(key.height * k)), Image.LANCZOS)
    key = key.crop(((key.width - W) // 2, (key.height - H) // 2, (key.width - W) // 2 + W, (key.height - H) // 2 + H)).filter(ImageFilter.GaussianBlur(3))
    a = np.asarray(key).astype(float) * .38 + np.array([11, 10, 28]) * .62
    im = Image.fromarray(a.astype(np.uint8)).convert('RGBA')
    logo = Image.open(f'{ROOT}/art/brand/logo.png').convert('RGBA'); logo = logo.crop(logo.getchannel('A').point(lambda v: 255 if v > 8 else 0).getbbox())
    lw = 1100; logo = logo.resize((lw, round(logo.height * lw / logo.width)), Image.LANCZOS)
    im.alpha_composite(logo, ((W - lw) // 2, 330))
    d = ImageDraw.Draw(im)
    for txt, font, y, col in [('Free on Mac, Windows, Linux, Android and iPhone', ImageFont.truetype(SANS, 40), 330 + logo.height + 60, (246, 237, 216)),
                              ('nearbycoder.github.io/moonwick', ImageFont.truetype(SANS, 32), 330 + logo.height + 130, (243, 207, 134))]:
        w = d.textlength(txt, font=font); d.text(((W - w) / 2, y), txt, font=font, fill=col)
    im.convert('RGB').save(path, quality=95)


def segment(i, kind, src, secs, card, out):
    """Renders one shot to its own file, with its card faded in and out over it."""
    n = round((secs + XF) * FPS)
    if kind == 'clip':
        d = f'{CAP}/clips/{src}'; fs, cuts = frames(d); a, b = best_run(len(fs), cuts, n + 20)
        a = max(a, min(b - n, a + 15))   # skip the first half second of standing still when there's room
        inp = ['-framerate', FPS, '-start_number', a, '-i', f'{d}/f%05d.jpg']
        v = f'[0]trim=end_frame={n},setpts=PTS-STARTPTS,scale={W}:{H}:flags=lanczos'
    elif kind in ('reel', 'ascent'):
        d = f'{CAP}/clips/reel/{src}' if kind == 'reel' else f'{CAP}/clips/ascent'
        start = 0 if kind == 'reel' else 330
        inp = ['-framerate', FPS, '-start_number', start, '-i', f'{d}/f%05d.jpg']
        v = f'[0]tpad=stop_mode=clone:stop=60,trim=end_frame={n},setpts=PTS-STARTPTS,scale={W}:{H}:flags=lanczos'
    elif kind == 'still':
        inp = ['-loop', 1, '-framerate', FPS, '-t', n / FPS, '-i', f'{CAP}/{src}.png']
        v = f"[0]scale=3840:2160:flags=lanczos,zoompan=z='1+0.07*on/{n}':x='iw/2-(iw/zoom/2)':y='ih/2-(ih/zoom/2)':d=1:s={W}x{H}:fps={FPS}"
    else:
        png = f'{OUT}/logo_card.jpg'; logo_card(png)
        inp = ['-loop', 1, '-framerate', FPS, '-t', n / FPS, '-i', png]
        v = f"[0]scale={W}:{H},fade=in:st=0:d=0.8"
    g = v + ',fps=30,format=yuv420p[v]'
    if card:
        png = f'{OUT}/card{i:02}.png'; card_png(card, png)
        inp += ['-loop', 1, '-framerate', FPS, '-t', n / FPS, '-i', png]
        g = v + f',fps=30[b];[1]format=rgba,fade=in:st=0.25:d=0.5:alpha=1,fade=out:st={max(.8, secs - .55):.2f}:d=0.5:alpha=1[t];[b][t]overlay,format=yuv420p[v]'
    ff(*inp, '-filter_complex', g, '-map', '[v]', '-frames:v', n, '-c:v', 'libx264', '-preset', 'fast', '-crf', 12, '-pix_fmt', 'yuv420p', out)


def main():
    os.makedirs(OUT, exist_ok=True)
    text = lines()
    segs, t, starts = [], 0.0, []
    for i, (kind, src, secs, card, vo) in enumerate(EDIT):
        p = f'{OUT}/seg{i:02}.mp4'
        segment(i, kind, src, secs, card, p)
        segs.append(p); starts.append(t); t += secs
        print('shot', i, kind, src)
    total = t + XF
    # join with dissolves
    ins, g, last, off = [], [], '[0]', 0.0
    for p in segs: ins += ['-i', p]
    for i in range(1, len(segs)):
        off += EDIT[i - 1][2]
        g.append(f'{last}[{i}]xfade=duration={XF}:offset={off:.3f}[x{i}]'); last = f'[x{i}]'
    g.append(f'{last}fade=out:st={total - 1.2:.2f}:d=1.2[v]')
    # the Keeper over the title theme, which ducks under him
    a_in, a_g, vos = [], [], []
    k = len(segs)
    for i, (kind, src, secs, card, vo) in enumerate(EDIT):
        if vo and os.path.exists(f'{VOICE}/{vo}.ogg'):
            a_in += ['-i', f'{VOICE}/{vo}.ogg']; ms = int((starts[i] + .5) * 1000)
            a_g.append(f'[{k}]aresample=48000,adelay={ms}|{ms},volume=1.6[vo{len(vos)}]'); vos.append((starts[i] + .5, vo)); k += 1
    have_music = os.path.exists(MUSIC)
    if have_music:
        a_in += ['-i', MUSIC]; a_g.append(f'[{k}]aresample=48000,atrim=0:{total:.2f},afade=in:d=1,afade=out:st={total - 3:.2f}:d=3,volume=.8[mus]'); k += 1
    if vos:
        a_g.append(''.join(f'[vo{j}]' for j in range(len(vos))) + f'amix=inputs={len(vos)}:normalize=0,apad=whole_dur={total:.2f}[voc]')
    if have_music and vos:
        a_g += ['[voc]asplit[vk][vm]', '[mus][vk]sidechaincompress=threshold=0.03:ratio=8:attack=30:release=600[duck]', '[duck][vm]amix=inputs=2:normalize=0,alimiter=limit=.95[a]']
    elif vos: a_g.append('[voc]anull[a]')
    elif have_music: a_g.append('[mus]anull[a]')
    else: a_g.append(f'anullsrc=r=48000:cl=stereo,atrim=0:{total:.2f}[a]')
    X = ['-c:v', 'libx264', '-preset', 'slow', '-profile:v', 'high', '-pix_fmt', 'yuv420p', '-g', 60, '-tune', 'film', '-crf', 20, '-maxrate', '6M', '-bufsize', '12M']
    ff(*ins, *a_in, '-filter_complex', ';'.join(g + a_g), '-map', '[v]', '-map', '[a]', *X, '-c:a', 'aac', '-b:a', '256k', '-ar', 48000, '-movflags', '+faststart', '-t', f'{total:.2f}', f'{OUT}/trailer.mp4')
    # the poster: the carnival from afar, with the logo
    poster = Image.open(f'{CAP}/07_z07_carnival_wide.png').convert('RGB').resize((W, H), Image.LANCZOS).convert('RGBA')
    sh = np.zeros((H, W, 4), np.uint8); sh[..., :3] = (11, 10, 28); sh[..., 3] = (np.linspace(150, 0, H) ** 1.0).astype(np.uint8)[:, None]
    poster.alpha_composite(Image.fromarray(sh, 'RGBA'))
    logo = Image.open(f'{ROOT}/art/brand/logo.png').convert('RGBA'); logo = logo.crop(logo.getchannel('A').point(lambda v: 255 if v > 8 else 0).getbbox())
    lw = 900; logo = logo.resize((lw, round(logo.height * lw / logo.width)), Image.LANCZOS)
    poster.alpha_composite(logo, ((W - lw) // 2, 70))
    poster.convert('RGB').save(f'{SITE}/media/trailer.jpg', quality=86)
    # captions: the cards and the Keeper
    def ts(s): return f'{int(s // 3600):02}:{int(s % 3600 // 60):02}:{s % 60:06.3f}'
    cues = [(starts[i] + .25, starts[i] + EDIT[i][2], EDIT[i][3]) for i in range(len(EDIT)) if EDIT[i][3]]
    cues += [(s, s + max(2.2, dur(f'{VOICE}/{vo}.ogg')), f'THE KEEPER: {text.get(vo, "")}') for s, vo in vos]
    cues.sort()
    with open(f'{SITE}/media/trailer.vtt', 'w', encoding='utf-8') as f:
        f.write('WEBVTT\n\n')
        for a, b, s in cues: f.write(f'{ts(a)} --> {ts(b)}\n{s.replace(chr(39), "’")}\n\n')
    for p in segs: os.remove(p)
    print('trailer', f'{OUT}/trailer.mp4', f'{total:.1f}s', 'music' if have_music else 'no music')


if __name__ == '__main__':
    main()
