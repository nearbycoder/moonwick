#!/usr/bin/env python3
"""Iteration 12 image checks on two shot tours (tools/tour.sh output): python3 tools/vista_metrics.py BEFORE AFTER

1. Horizon structure: in the band of rows 35-55%, the luminance stddev down each column, averaged over columns (and,
   for reference, the stddev across columns of the column means). Target: +30% or more in at least 10 of 12 zones (_play).
2. Zone identity: HSV histograms of the top 30% of each AFTER _play shot, HUD masked; every pair of adjacent zones must
   differ (Hellinger distance above --min-dist, default .15).
Needs only ffmpeg (decodes the PNGs); no numpy.
"""
import colorsys, glob, math, os, subprocess, sys

def load(path, w, h):
    raw = subprocess.run(['ffmpeg', '-v', 'error', '-i', path, '-vf', f'scale={w}:{h}:flags=area', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'],
                         check=True, capture_output=True).stdout
    return raw

def band_metrics(path, w=960, h=540):
    px = load(path, w, h)
    y0, y1 = int(h * .35), int(h * .55)
    col_std, col_mean = [], []
    for x in range(w):
        vals = []
        for y in range(y0, y1):
            i = (y * w + x) * 3
            vals.append((.2126 * px[i] + .7152 * px[i + 1] + .0722 * px[i + 2]) / 255)
        m = sum(vals) / len(vals)
        col_mean.append(m)
        col_std.append(math.sqrt(sum((v - m) ** 2 for v in vals) / len(vals)))
    mm = sum(col_mean) / w
    return sum(col_std) / w, math.sqrt(sum((v - mm) ** 2 for v in col_mean) / w)

def masked(x, y, w, h):
    """The HUD in the top of a 1920x1080 frame: embers and the altitude rail (left), the timer (right), toasts (centre)."""
    X, Y = x * 1920 / w, y * 1080 / h
    return X < 340 or (X > 1500 and Y < 130) or (700 < X < 1220 and Y < 150)

def hsv_hist(path, w=480, h=270):
    px = load(path, w, h)
    bins = [0.0] * (12 * 3 * 4 + 4)
    n = 0
    for y in range(int(h * .3)):
        for x in range(w):
            if masked(x, y, w, h): continue
            i = (y * w + x) * 3
            hh, s, v = colorsys.rgb_to_hsv(px[i] / 255, px[i + 1] / 255, px[i + 2] / 255)
            if s < .12 or v < .06: b = 144 + min(3, int(v * 4))            # greys, by brightness
            else: b = (min(11, int(hh * 12)) * 3 + min(2, int(s * 3))) * 4 + min(3, int(v * 4))
            bins[b] += 1; n += 1
    return [c / max(n, 1) for c in bins]

def hellinger(p, q):
    return math.sqrt(max(0.0, 1 - sum(math.sqrt(a * b) for a, b in zip(p, q))))

def shots(d, kind):
    return {os.path.basename(f)[:2]: f for f in sorted(glob.glob(os.path.join(d, f'[01][0-9]_*_{kind}.png')))}

def main():
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    min_dist = float(next((a.split('=')[1] for a in sys.argv[1:] if a.startswith('--min-dist=')), .15))
    if len(args) != 2: print(__doc__); sys.exit(2)
    before, after = args
    ok_all = True
    for kind in ('play', 'wide'):
        b, a = shots(before, kind), shots(after, kind)
        zones = sorted(set(b) & set(a))
        print(f'== horizon band (rows 35-55%), _{kind}: column stddev before -> after (rise), across-column stddev before -> after')
        up = 0
        for z in zones:
            sb, cb = band_metrics(b[z]); sa, ca = band_metrics(a[z])
            rise = (sa / sb - 1) if sb > 1e-6 else float('inf')
            up += rise >= .3
            print(f'  z{z}  {sb:.4f} -> {sa:.4f}  ({rise:+.0%})   {cb:.4f} -> {ca:.4f}  ({(ca / cb - 1) if cb > 1e-6 else 0:+.0%})')
        need = min(10, len(zones))
        res = up >= need
        if kind == 'play': ok_all &= res
        print(f'  {up}/{len(zones)} zones rose 30% or more: {"ok" if res else "FAIL"} (need {need})' + ('' if kind == 'play' else ' [reference]'))
    a = shots(after, 'play'); zones = sorted(a)
    hists = {z: hsv_hist(a[z]) for z in zones}
    print(f'== top 30% HSV histograms, adjacent zones (after, HUD masked): Hellinger distance, must exceed {min_dist}')
    bad = 0
    for z0, z1 in zip(zones, zones[1:]):
        d = hellinger(hists[z0], hists[z1]); bad += d <= min_dist
        print(f'  z{z0}-z{z1}  {d:.3f}  {"ok" if d > min_dist else "SAME"}')
    print(f'  {len(zones) - 1 - bad}/{max(0, len(zones) - 1)} adjacent pairs differ: {"ok" if bad == 0 else "FAIL"}')
    ok_all &= bad == 0
    print('MW VISTA metrics', 'ok' if ok_all else 'FAIL')
    sys.exit(0 if ok_all else 1)

if __name__ == '__main__':
    main()
