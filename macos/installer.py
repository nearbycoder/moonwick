# /// script
# requires-python = ">=3.10"
# dependencies = ["dmgbuild==1.6.7", "Pillow>=11,<13", "numpy>=2"]
# ///
"""Builds the installer window: the night sky over the sea, with the moon over the Applications folder. You install the
game by carrying Wick's lantern up to the moon.

  uv run macos/installer.py Builds/Moonwick.app out.dmg      or a .png, to see only the picture"""
import argparse, plistlib, tempfile
from pathlib import Path

import dmgbuild
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[1]
FONTS = ROOT / 'game/Assets/Resources/Fonts'
WINDOW = (820, 520)
GAME, MOON = (190, 300), (630, 300)
CREAM, NIGHT = '#f4ead2', '#0a1030'


def font(name, size): return ImageFont.truetype(str(FONTS / name), size * 2)


def plate(d, x, y, w, h=24):
    """A pale holder behind the name under an icon. Finder draws those names in dark text whatever the background."""
    d.rounded_rectangle([2 * (x - w / 2), 2 * (y - h / 2), 2 * (x + w / 2), 2 * (y + h / 2)], h, fill=(236, 230, 214, 235))


def picture():
    w, h = WINDOW[0] * 2, WINDOW[1] * 2
    y, x = np.mgrid[0:h, 0:w] / np.array([h, w]).reshape(2, 1, 1)
    t = (y ** 1.3)[..., None]
    im = np.array([6, 10, 34.]) * (1 - t) + np.array([22, 46, 100.]) * t
    rng = np.random.default_rng(1210)
    for sx, sy, a in zip(rng.random(70), rng.random(70) * .7, rng.random(70)):
        d = np.hypot((x - sx) * w, (y - sy) * h) / (1.4 + 1.6 * a)
        im += (np.exp(-d * d) * (70 + 150 * a))[..., None] * np.array([.85, .9, 1])
    # the moon, behind where the Applications folder sits
    mx, my, mr = MOON[0] * 2, MOON[1] * 2 - 10, 150
    d = np.hypot(x * w - mx, y * h - my)
    halo = (np.exp(-np.maximum(d - mr, 0) / 70) * .45)[..., None]
    disc = np.clip((mr - d) / 2.5, 0, 1)[..., None]
    moon = np.array([226, 222, 206.])
    im = im * (1 - halo) + moon * halo
    im = im * (1 - disc) + moon * disc
    # the warm glow of the lantern behind the game's icon
    d = np.hypot(x * w - GAME[0] * 2, y * h - GAME[1] * 2)
    im += np.array([255, 128, 30.]) * (np.exp(-(d / 150) ** 2) * .38)[..., None]
    img = Image.fromarray(np.clip(im, 0, 255).astype(np.uint8), 'RGB').convert('RGBA')
    # a dotted arc of embers from the lantern up to the moon
    d = ImageDraw.Draw(img)
    for i in range(1, 12):
        u = i / 12
        px = (GAME[0] + (MOON[0] - GAME[0]) * u) * 2
        py = (GAME[1] - 120 * 4 * u * (1 - u)) * 2
        r = 5 + 3 * u
        glow = Image.new('RGBA', img.size, (0, 0, 0, 0))
        ImageDraw.Draw(glow).ellipse([px - r * 3, py - r * 3, px + r * 3, py + r * 3], fill=(255, 140, 50, 90))
        img = Image.alpha_composite(img, glow.filter(ImageFilter.GaussianBlur(8)))
        d = ImageDraw.Draw(img)
        d.ellipse([px - r, py - r, px + r, py + r], fill=(255, 196, 110, 255))
    plate(d, GAME[0], GAME[1] + 72, 118)
    plate(d, MOON[0], MOON[1] + 72, 112)
    d.text((w // 2, 82), 'Moonwick', font=font('YoungSerif-Regular.ttf', 44), anchor='mm', fill=CREAM)
    d.text((w // 2, 150), 'Carry the flame up to the moon to install', font=font('Nunito.ttf', 17), anchor='mm', fill='#c9d3ee')
    return img.convert('RGB')


def build(app, output):
    with (app / 'Contents/Info.plist').open('rb') as file: icon = plistlib.load(file)['CFBundleIconFile']
    if not icon.endswith('.icns'): icon += '.icns'
    with tempfile.TemporaryDirectory() as tmp:
        im = picture()
        im.resize(WINDOW, Image.LANCZOS).save(f'{tmp}/night.png', dpi=(72, 72))
        im.save(f'{tmp}/night@2x.png', dpi=(144, 144))
        dmgbuild.build_dmg(str(output), 'Moonwick', settings={
            'format': 'UDZO', 'filesystem': 'HFS+', 'files': [str(app)], 'symlinks': {'Applications': '/Applications'},
            'icon': str(app / 'Contents/Resources' / icon), 'icon_locations': {app.name: GAME, 'Applications': MOON},
            'window_rect': ((180, 120), WINDOW), 'background': f'{tmp}/night.png', 'default_view': 'icon-view', 'icon_size': 104,
            'text_size': 13, 'show_toolbar': False, 'show_sidebar': False})


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('app', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    if args.output.suffix == '.png': picture().save(args.output)
    else: build(args.app.resolve(), args.output.resolve())
