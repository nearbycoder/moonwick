"""Lays the rendered lantern head (from icon.py) on the night sky and writes the app icon textures.

  uv run --no-project --with pillow --with numpy python art/blender/icon_tiles.py build/icon/head.png"""
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..'))
ART = os.path.join(ROOT, 'game', 'Assets', 'Art')
PREVIEW = os.path.join(ROOT, 'build', 'icon')

TOP, BOTTOM = np.array([6, 10, 34.]), np.array([20, 44, 98.])     # deep night down to the blue near the horizon
MOON, GLOW = np.array([226, 222, 206.]), np.array([255, 150, 52.])


def sky(n, moon=True):
    """The night: a vertical gradient, a big low moon behind him, a few stars, and the warm glow of his flame."""
    y, x = np.mgrid[0:n, 0:n] / n
    t = np.clip(y ** 1.25, 0, 1)[..., None]
    im = TOP * (1 - t) + BOTTOM * t
    rng = np.random.default_rng(1210)
    for sx, sy, r, a in zip(rng.random(26), rng.random(26) * .55, rng.random(26), rng.random(26)):
        d = np.hypot(x - sx, y - sy) * n / (1.2 + r * 1.6)
        im += (np.exp(-d * d) * (90 + 140 * a))[..., None] * np.array([.85, .9, 1])
    if moon:
        mx, my, mr = .66, .34, .27
        d = np.hypot(x - mx, y - my)
        halo = np.exp(-np.maximum(d - mr, 0) / .09)[..., None] * .55
        disc = np.clip((mr - d) * n / 2.5, 0, 1)[..., None]
        # a soft terminator, so it reads as a moon rather than a sun
        shade = np.clip(.78 + .45 * ((x - mx) * .6 - (y - my) * .8) / mr, .55, 1)[..., None]
        im = im * (1 - halo * .6) + MOON * halo * .6
        im = im * (1 - disc) + MOON * shade * disc
    d = np.hypot(x - .5, y - .5)
    im += GLOW * (np.exp(-(d / .30) ** 2) * .22)[..., None]
    return np.clip(im, 0, 255)


def bloom(head):
    """A glow from the bright, warm parts of the render: the flame and what it lights."""
    a = np.asarray(head).astype(float) / 255
    lum = a[..., :3].max(-1) * a[..., 3]
    warm = np.clip((a[..., 0] - a[..., 2]) * 1.6, 0, 1) * np.clip((lum - .45) / .4, 0, 1)
    src = Image.fromarray((np.dstack([np.full_like(warm, 255), np.full_like(warm, 150), np.full_like(warm, 60), warm * 255])).astype(np.uint8), 'RGBA')
    n = head.width
    out = Image.new('RGBA', head.size, (0, 0, 0, 0))
    for r, k in ((n * .012, 1.0), (n * .04, .8), (n * .10, .6)):
        b = src.filter(ImageFilter.GaussianBlur(r))
        b.putalpha(b.getchannel('A').point(lambda v, k=k: min(255, int(v * k * 2.2))))
        out = Image.alpha_composite(out, b)
    return out


def fit(head, n, scale):
    """The render scaled to `scale` of the tile and centred. The camera already frames the head; the body runs off the
    bottom of the render, so at scale 1 it runs off the tile too."""
    k = round(scale * n)
    h = head.resize((k, k), Image.LANCZOS)
    tile = Image.new('RGBA', (n, n), (0, 0, 0, 0))
    tile.alpha_composite(h, ((n - k) // 2, (n - k) // 2))
    return tile


def square(head, n, scale=1.0, moon=True):
    bg = Image.fromarray(sky(n, moon).astype(np.uint8), 'RGB').convert('RGBA')
    h = fit(head, n, scale)
    bg = Image.alpha_composite(bg, bloom(h))
    return Image.alpha_composite(bg, h)


def mac(sq):
    """Apple's macOS tile: an 824 px rounded square with a soft shadow on a 1024 canvas."""
    n, s, off, rad = 1024, 824, 100, 185
    mask = Image.new('L', (s * 4, s * 4)); ImageDraw.Draw(mask).rounded_rectangle([0, 0, s * 4 - 1, s * 4 - 1], rad * 4, fill=255)
    mask = mask.resize((s, s), Image.LANCZOS)
    tile = sq.resize((s, s), Image.LANCZOS); tile.putalpha(mask)
    out = Image.new('RGBA', (n, n), (0, 0, 0, 0))
    sh = Image.new('L', (n, n)); sh.paste(mask, (off, off + 12))
    sh = sh.filter(ImageFilter.GaussianBlur(14)).point(lambda v: int(v * .45))
    out.paste((0, 0, 0, 255), (0, 0), sh)
    out.alpha_composite(tile, (off, off))
    return out


def round_icon(sq):
    """The legacy round launcher icon: the square tile cut to a circle 44/48 of the canvas, antialiased."""
    n = 512; d = round(n * 44 / 48); off = (n - d) // 2
    mask = Image.new('L', (d * 4, d * 4)); ImageDraw.Draw(mask).ellipse([0, 0, d * 4 - 1, d * 4 - 1], fill=255)
    tile = sq.resize((d, d), Image.LANCZOS); tile.putalpha(mask.resize((d, d), Image.LANCZOS))
    out = Image.new('RGBA', (n, n), (0, 0, 0, 0)); out.alpha_composite(tile, (off, off))
    return out


def main(path):
    head = Image.open(path).convert('RGBA')
    os.makedirs(PREVIEW, exist_ok=True)
    sq = square(head, 1024)
    sq.convert('RGB').save(os.path.join(ART, 'AppIconSquare.png'))
    mac(sq).save(os.path.join(ART, 'AppIcon.png'))
    # Android adaptive icon: 432 px layers, 108 dp. Launchers show the middle 72 dp and may cut it to a circle, so the head
    # stays inside the 66% safe circle (285 px across). The glow lives on the back layer so it never gets clipped oddly.
    n = 432
    front = fit(head, n, .74)   # its edges fall outside the middle 288 px, all a launcher ever shows
    back = Image.fromarray(sky(n).astype(np.uint8), 'RGB').convert('RGBA')
    back = Image.alpha_composite(back, bloom(front)).convert('RGB')
    back.save(os.path.join(ART, 'AppIconAndroidBack.png')); front.save(os.path.join(ART, 'AppIconAndroidFront.png'))
    # Android 7.1 (API 25) has no adaptive icons: its round launchers take a ready-cut circle, 44 dp across in 48 dp
    round_icon(sq).save(os.path.join(ART, 'AppIconAndroidRound.png'))
    # previews: the tile at the sizes people see, and the adaptive icon cut to a circle and a squircle
    sheet = Image.new('RGBA', (1024 + 432 + 40, 1024), (40, 40, 48, 255))
    sheet.alpha_composite(mac(sq))
    full = Image.alpha_composite(back.convert('RGBA'), front)
    for i, shape in enumerate(('circle', 'squircle')):
        m = Image.new('L', (n, n)); d = ImageDraw.Draw(m); inset = n / 6
        if shape == 'circle': d.ellipse([inset, inset, n - inset, n - inset], fill=255)
        else: d.rounded_rectangle([inset, inset, n - inset, n - inset], n / 8, fill=255)
        c = full.copy(); c.putalpha(m)
        sheet.alpha_composite(c, (1024 + 20, 20 + i * 330 - round(inset) + 10))
    for k, sz in enumerate((128, 64, 32)):
        small = mac(sq).resize((sz, sz), Image.LANCZOS)
        sheet.alpha_composite(small, (1024 + 40 + k * 140, 860))
    sheet.save(os.path.join(PREVIEW, 'icon_sheet.png'))
    print('ICON tiles written to', ART)


if __name__ == '__main__':
    main(sys.argv[1])
