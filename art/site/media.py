# /// script
# requires-python = ">=3.11"
# dependencies = ["pillow", "numpy"]
# ///
"""Makes the website's pictures, clips, press files and Keeper audio from the marketing captures and the brand art.

  tools/marketing.sh          captures build/marketing/ in the game, then runs this
  uv run art/site/media.py    only this step

Reads   build/marketing/*.png             stills (Promo.cs)
        build/marketing/clips/<zone>/     gameplay frames, with cuts.txt where the autopilot was put back on the path
        build/marketing/clips/reel/<nn>/  the hero background drifts
        art/brand/*.png                   logo, icon, key art, Wick (made with an image generator from pictures of the game)
        game/Assets/Resources/Voice/      the Keeper's lines, and Scripts/Audio/Lines.cs for their words
Writes  site/img, site/media, site/img/press, site/press/moonwick-press-kit.zip (the zip is gitignored; the website
        workflow makes it again)"""
import json, os, re, shutil, subprocess, tempfile, zipfile

import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
CAP, BRAND, SITE = f'{ROOT}/build/marketing', f'{ROOT}/art/brand', f'{ROOT}/site'
IMG, MEDIA, PRESS = f'{SITE}/img', f'{SITE}/media', f'{SITE}/img/press'
ZONES = ['01_z01_harbor', '02_z02_rooftops', '03_z03_teatime', '04_z04_kites', '05_z05_belfry', '06_z06_library',
         '07_z07_carnival', '08_z08_cloudwood', '09_z09_foundry', '10_z10_aurora', '11_z11_mothglass', '12_z12_starwell']
NAMES = ['Saltlantern Harbor', 'Washday Rooftops', 'Teatime Tumble', 'Kite Orchard', 'Clockwork Belfry', 'Drowned Library',
         'Carnival Adrift', 'Cloudwood', 'Thunderhead Foundry', 'Aurora Glasswind', 'The Moth-Glass Dark', 'Starwell']


def ff(*a): subprocess.run(['ffmpeg', '-v', 'error', '-y', *map(str, a)], check=True)
def mk(*d): [os.makedirs(x, exist_ok=True) for x in d]
def have(p): return os.path.exists(p)


def fit(im, w, h):
    """Scale to cover w×h, then centre-crop."""
    k = max(w / im.width, h / im.height)
    im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)
    x, y = (im.width - w) // 2, (im.height - h) // 2
    return im.crop((x, y, x + w, y + h))


def webp(im, path, w=None, q=84):
    if w and im.width > w: im = im.resize((w, round(im.height * w / im.width)), Image.LANCZOS)
    im.save(path, quality=q, method=6)


# ------------------------------------------------------------------ brand
def brand():
    mk(IMG, PRESS)
    logo = Image.open(f'{BRAND}/logo.png').convert('RGBA')
    bb = logo.getchannel('A').point(lambda a: 255 if a > 8 else 0).getbbox()
    logo = logo.crop(bb)
    webp(logo, f'{IMG}/logo.webp', 1600, 90)
    logo.save(f'{PRESS}/logo.png', optimize=True)
    if have(f'{BRAND}/logo_b.png'):
        lb = Image.open(f'{BRAND}/logo_b.png').convert('RGBA'); lb = lb.crop(lb.getchannel('A').point(lambda a: 255 if a > 8 else 0).getbbox())
        lb.save(f'{PRESS}/logo-alt.png', optimize=True)
    icon = Image.open(f'{BRAND}/icon.png').convert('RGB')
    icon.save(f'{PRESS}/icon.png', optimize=True)
    for s, name in [(256, 'icon.png'), (512, 'icon-512.png'), (180, 'icon-180.png'), (64, 'icon-64.png')]:
        icon.resize((s, s), Image.LANCZOS).save(f'{IMG}/{name}', optimize=True)
    key = Image.open(f'{BRAND}/keyart.png').convert('RGB')
    webp(fit(key, 1920, 1080), f'{IMG}/keyart.webp', q=82)
    key.save(f'{PRESS}/keyart.jpg', quality=92)
    tall = Image.open(f'{BRAND}/keyart_tall.png').convert('RGB')
    webp(tall, f'{IMG}/keyart-tall.webp', q=82)
    tall.save(f'{PRESS}/keyart-tall.jpg', quality=92)
    wick = Image.open(f'{BRAND}/wick.png').convert('RGBA')
    wick = wick.crop(wick.getchannel('A').point(lambda a: 255 if a > 8 else 0).getbbox())
    webp(wick, f'{IMG}/wick.webp', 900, 88)
    wick.save(f'{PRESS}/wick.png', optimize=True)

    # the picture shown when someone shares a link: key art, darkened on the left under the logo
    card = fit(key, 1200, 630).convert('RGBA')
    shade = np.zeros((630, 1200, 4), np.uint8); shade[..., :3] = (11, 10, 28)
    x = np.linspace(1, 0, 1200); shade[..., 3] = (np.clip(x * 1.5 - .25, 0, 1) ** 1.3 * 215).astype(np.uint8)[None, :]
    card.alpha_composite(Image.fromarray(shade, 'RGBA'))
    mark = logo.resize((560, round(logo.height * 560 / logo.width)), Image.LANCZOS)
    glow = Image.new('RGBA', card.size); glow.alpha_composite(mark, (52, 315 - mark.height // 2 - 30))
    glow = glow.filter(ImageFilter.GaussianBlur(18)); a = np.asarray(glow).copy(); a[..., :3] = (10, 6, 30); a[..., 3] = (a[..., 3] * .8).astype(np.uint8)
    card.alpha_composite(Image.fromarray(a, 'RGBA'))
    card.alpha_composite(mark, (52, 315 - mark.height // 2 - 30))
    card.convert('RGB').save(f'{IMG}/card.jpg', quality=88)


# ------------------------------------------------------------------ stills
def stills():
    mk(f'{IMG}/zones', f'{PRESS}/shots')
    for i, z in enumerate(ZONES):
        n = f'{i + 1:02}'
        for kind in ('hero', 'face', 'wide'):
            src = f'{CAP}/{z}_{kind}.png'
            if not have(src): continue
            im = Image.open(src).convert('RGB')
            webp(fit(im, 1600, 900), f'{IMG}/zones/{n}-{kind}.webp', q=78)
            if kind != 'wide':   # the press kit takes the two Wick shots per zone; the wide views stay on the site
                im.resize((1920, 1080), Image.LANCZOS).save(f'{PRESS}/shots/{n}-{z.split("_", 2)[2]}-{kind}.jpg', quality=84)
    for name in ('title', 'moon'):
        src = f'{CAP}/{name}.png'
        if have(src):
            im = Image.open(src).convert('RGB')
            webp(fit(im, 1600, 900), f'{IMG}/{name.replace("_", "-")}.webp', q=80)
            im.resize((1920, 1080), Image.LANCZOS).save(f'{PRESS}/shots/{name.replace("_", "-")}.jpg', quality=86)


# ------------------------------------------------------------------ clips
def frames(d):
    fs = sorted(f for f in os.listdir(d) if f.endswith('.jpg'))
    cuts = []
    if have(f'{d}/cuts.txt'): cuts = [int(x) for x in open(f'{d}/cuts.txt').read().split()]
    return fs, cuts


def best_run(n, cuts, want):
    """The longest stretch of frames with no teleport in it, trimmed to `want` frames."""
    edges = [0] + sorted(c for c in cuts if 0 < c < n) + [n]
    a, b = max(zip(edges, edges[1:]), key=lambda r: r[1] - r[0])
    return a, min(b, a + want)


def loop_clip(d, out, w, crf, secs=7.0, fade=.6):
    """A clip whose end dissolves into its own start, so it can loop without a jump."""
    fs, cuts = frames(d)
    if not fs: return False
    a, b = best_run(len(fs), cuts, round((secs + fade) * 30))
    length = (b - a) / 30 - fade
    if length < 2: return False
    h = w * 9 // 16
    src = ['-framerate', 30, '-start_number', a, '-i', f'{d}/f%05d.jpg']
    f = (f'[0]trim=start_frame=0:end_frame={b - a},setpts=PTS-STARTPTS,scale={w}:{h}:flags=lanczos,split[s0][s1];'
         f'[s0]trim={fade}:{fade + length},setpts=PTS-STARTPTS[x];[s1]trim=0:{fade},setpts=PTS-STARTPTS[y];'
         f'[x][y]xfade=duration={fade}:offset={length - fade},format=yuv420p')
    ff(*src, '-filter_complex', f, '-an', '-c:v', 'libx264', '-preset', 'slow', '-crf', crf, '-profile:v', 'high', '-movflags', '+faststart', out)
    return True


def clips():
    mk(f'{MEDIA}/zones')
    for i, z in enumerate(ZONES):
        d = f'{CAP}/clips/{z}'
        if have(d) and loop_clip(d, f'{MEDIA}/zones/{i + 1:02}.mp4', 960, 30, secs=6):
            print('clip', z)


def reel():
    """The hero background: the reel shots joined with dissolves, looping back to the first."""
    base = f'{CAP}/clips/reel'
    if not have(base): return
    shots = sorted(x for x in os.listdir(base) if os.path.isdir(f'{base}/{x}'))
    if len(shots) < 2: return
    fade, ins, parts = 1.0, [], []
    lens = []
    for s in shots:
        n = len([f for f in os.listdir(f'{base}/{s}') if f.endswith('.jpg')])
        ins += ['-framerate', 30, '-i', f'{base}/{s}/f%05d.jpg']; lens.append(n / 30)
    # the first shot goes on the end again so the loop closes on a dissolve
    ins += ['-framerate', 30, '-i', f'{base}/{shots[0]}/f%05d.jpg']; lens.append(lens[0])
    g, t, last = [], 0, '[0]'
    for k in range(len(lens)):
        g.append(f'[{k}]scale=1440:810:flags=lanczos,setpts=PTS-STARTPTS,fps=30,settb=1/30[v{k}]')
    last, t = '[v0]', lens[0]
    for k in range(1, len(lens)):
        t -= fade
        g.append(f'{last}[v{k}]xfade=duration={fade}:offset={t:.3f}[x{k}]')
        last, t = f'[x{k}]', t + lens[k]
    total = t - lens[-1] + fade   # cut where the repeated first shot has fully faded in
    g.append(f'{last}trim=start={fade}:end={total:.3f},setpts=PTS-STARTPTS,format=yuv420p[out]')
    ff(*ins, '-filter_complex', ';'.join(g), '-map', '[out]', '-an', '-c:v', 'libx264', '-preset', 'slow', '-crf', 29, '-profile:v', 'high', '-movflags', '+faststart', f'{MEDIA}/reel.mp4')
    ff('-i', f'{MEDIA}/reel.mp4', '-frames:v', 1, '-q:v', 3, f'{MEDIA}/reel.jpg')
    print('reel', len(shots), 'shots')


# ------------------------------------------------------------------ the Keeper
KEEPER = [('intro_1', 'When you set off'), ('fall_m_4', 'After a medium fall'), ('fall_l_1', 'After a long fall'), ('fall_h_1', 'After a huge fall'),
          ('fall_h_3', 'After a huge fall'), ('fall_m_6', 'After a medium fall'), ('repeat_2', 'Same jump, third try'), ('zone_06', 'Arriving in the Drowned Library'),
          ('zone_10', 'Arriving in Aurora Glasswind'), ('zone_07', 'Halfway up'), ('beacon_2', 'Lighting a beacon'), ('sea_1', 'Falling into the sea'),
          ('recall_1', 'Spending an ember'), ('idle_3', 'Standing still too long'), ('fall_l_6', 'After a long fall'), ('fall_h_4', 'After a huge fall'),
          ('quit_2', 'When you quit'), ('end_3', 'At the very top')]


def keeper():
    src = open(f'{ROOT}/game/Assets/Scripts/Audio/Lines.cs', encoding='utf-8').read()
    text = dict(re.findall(r'\{ "([a-z0-9_]+)", "((?:[^"\\]|\\.)*)" \}', src))
    mk(f'{MEDIA}/keeper')
    out = []
    for key, when in KEEPER:
        ogg = f'{ROOT}/game/Assets/Resources/Voice/{key}.ogg'
        if key not in text or not have(ogg): continue
        ff('-i', ogg, '-ac', 1, '-c:a', 'aac', '-b:a', '64k', '-movflags', '+faststart', f'{MEDIA}/keeper/{key}.m4a')
        out.append({'key': key, 'text': text[key].replace("'", '’'), 'when': when})
    json.dump(out, open(f'{MEDIA}/keeper/lines.json', 'w'), indent=1, ensure_ascii=False)
    print('keeper', len(out), 'lines')


# ------------------------------------------------------------------ press kit zip
def press_zip():
    mk(f'{SITE}/press')
    z = f'{SITE}/press/moonwick-press-kit.zip'
    with zipfile.ZipFile(z, 'w', zipfile.ZIP_STORED) as zf:
        for dp, _, fs in os.walk(PRESS):
            for f in sorted(fs):
                p = f'{dp}/{f}'; zf.write(p, 'moonwick-press-kit/' + os.path.relpath(p, PRESS))
    print('press kit', os.path.getsize(z) // 1024 // 1024, 'MB')


if __name__ == '__main__':
    # uv run art/site/media.py [brand stills clips reel keeper zip]   (default: all of them)
    import sys
    steps = sys.argv[1:] or ['brand', 'stills', 'clips', 'reel', 'keeper', 'zip']
    for s in steps: {'brand': brand, 'stills': stills, 'clips': clips, 'reel': reel, 'keeper': keeper, 'zip': press_zip}[s]()
