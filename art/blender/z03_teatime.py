"""z03_teatime: Teatime Tumble props (warm afternoon, porcelain with painted patterns, gold rims, sugar, cake).
blender -b --factory-startup -P art/blender/z03_teatime.py   (ONLY=teacup,spoon to rebuild some)"""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from zkit_util import *

SUB = 'z03_teatime'
_box = box
def box(name, size, m, loc=(0, 0, 0), rot=(0, 0, 0), bv=.01, seg=2):
    return _box(name, size, m, loc, rot, bv=bv, seg=seg)


# ---------------------------------------------------------------- painted-porcelain helpers

def r_at(prof, z):
    """Interpolated radius of a monotonic-in-z outer profile."""
    for (r0, z0), (r1, z1) in zip(prof, prof[1:]):
        if z0 <= z <= z1 and z1 > z0: return r0 + (r1 - r0) * (z - z0) / (z1 - z0)
    return prof[-1][0]


def slope_at(prof, z):
    e = .02; dr = r_at(prof, z + e) - r_at(prof, z - e); return math.atan2(-dr, 2 * e)


def surf_frame(r, z, a, s):
    R = Vector((math.cos(a), math.sin(a), 0)); T = Vector((-math.sin(a), math.cos(a), 0)); U = Vector((0, 0, 1))
    N = R * math.cos(s) + U * math.sin(s); B = -R * math.sin(s) + U * math.cos(s); p = R * r + U * z
    return Matrix(((T.x, B.x, N.x, p.x), (T.y, B.y, N.y, p.y), (T.z, B.z, N.z, p.z), (0, 0, 0, 1)))


def flower(size, petal='Tea_PaintRose', centre='Tea_Gold', leaf='Tea_PaintLeaf', npet=5, leaves=2):
    P = []
    for k in range(npet):
        a = 2 * math.pi * k / npet + .3
        P.append(sphere('pet', size * .42, petal, (math.cos(a) * size * .42, math.sin(a) * size * .42, 0), (1, .62, .16), (0, 0, math.degrees(a)), u=10, v=5))
    P.append(sphere('ctr', size * .2, centre, (0, 0, size * .03), (1, 1, .4), u=8, v=5))
    for k in range(leaves):
        a = math.radians(-60 + 120 * k + 180 * (k % 2) * 0) + math.pi * (k % 2)
        P.append(sphere('lf', size * .38, leaf, (math.cos(a) * size * .95, math.sin(a) * size * .95, -size * .02), (1, .42, .14), (0, 0, math.degrees(a)), u=8, v=4))
    return P


def place(parts, M):
    for o in parts: o.data.transform(M); o.data.update()
    return parts


def floral_band(prof, z, count, size, a0=0.0, petal='Tea_PaintRose', alt=None, lift=.004):
    P = []
    for i in range(count):
        a = a0 + 2 * math.pi * i / count; zz = z + (size * .25 if i % 2 else -size * .25) * 0
        pm = alt if (alt and i % 2) else petal
        P += place(flower(size, pm), surf_frame(r_at(prof, zz) + lift, zz, a, slope_at(prof, zz)))
        # little sprig between flowers
        a2 = a + math.pi / count
        P += place([sphere('dot', size * .12, 'Tea_PaintBlue', (0, 0, 0), (1, 1, .3), u=6, v=4)], surf_frame(r_at(prof, z) + lift, z, a2, slope_at(prof, z)))
        for dz in (-1, 1):
            zz = z + dz * size * .35
            P += place([sphere('lf', size * .22, 'Tea_PaintLeaf', (0, 0, 0), (1, .4, .15), (0, 0, 35 * dz), u=6, v=4)], surf_frame(r_at(prof, zz) + lift, zz, a2, slope_at(prof, zz)))
    return P


def line_ring(prof, z, m='Tea_PaintBlue', t=.025, n=64):
    r = r_at(prof, z); return torus('line', r, t, m, (0, 0, z), n=n, k=5)


def flat_prism(name, outline, thick, m, z, bv=.02, seg=2):
    o = prism(name, outline, thick, m, bv=bv, seg=seg)
    return xform(o, (0, 0, z + thick / 2), (-90, 0, 0))


# ---------------------------------------------------------------- cup, saucer, teapot, sugar bowl

CUP_OUT = [(1.3, .32), (1.7, .6), (2.05, 1.1), (2.3, 1.8), (2.44, 2.5), (2.5, 2.9)]


def build_teacup():
    P = []
    prof = [(0, 0), (1.15, 0), (1.25, .04), (1.3, .2), (1.22, .3)] + CUP_OUT + [(2.5, 2.96), (2.44, 3.0), (2.36, 2.98), (2.3, 2.85), (2.18, 2.05), (1.9, 1.25), (1.45, .72), (.8, .55), (0, .53)]
    P.append(lathe('cup', prof, 'Tea_Porcelain', n=72, angle=30))
    P.append(torus('rim', 2.44, .055, 'Tea_Gold', (0, 0, 2.985), n=72, k=6))
    P.append(torus('foot', 1.27, .05, 'Tea_Gold', (0, 0, .12), n=48, k=6))
    P.append(line_ring(CUP_OUT, 2.55, 'Tea_Gold', .03)); P.append(line_ring(CUP_OUT, 1.45, 'Tea_PaintBlue', .03))
    # scalloped blue band near the lip
    for i in range(36):
        a = 2 * math.pi * i / 36
        P += place([sphere('scal', .14, 'Tea_PaintBlue', (0, 0, 0), (1, .55, .12), u=8, v=4)], surf_frame(r_at(CUP_OUT, 2.68) + .004, 2.68, a, slope_at(CUP_OUT, 2.68)))
    P += floral_band(CUP_OUT, 2.0, 10, .5, alt='Tea_PaintBlue')
    # handle: an ear loop on +X with a gold stripe
    hp = [(2.38, 0, 2.45), (2.85, 0, 2.62), (3.35, 0, 2.45), (3.5, 0, 1.95), (3.25, 0, 1.45), (2.75, 0, 1.15), (2.15, 0, 1.0)]
    P.append(tube('handle', hp, .2, 'Tea_Porcelain', n=14, smooth_pts=6, radii=[.24, .21, .2, .2, .19, .2, .23]))
    P.append(tube('hstripe', [(x, -.19, z) for x, _, z in hp[1:-1]], .03, 'Tea_Gold', n=5, smooth_pts=5))
    P.append(tube('hstripe', [(x, .19, z) for x, _, z in hp[1:-1]], .03, 'Tea_Gold', n=5, smooth_pts=5))
    # a puddle of tea in the bottom (flat landing)
    P.append(cyl('tea', 1.25, .04, 'Tea_Liquid', (0, 0, .57), n=48, bv=0))
    # a few painted flowers on the inside wall too
    IN = [(1.45, .72), (1.9, 1.25), (2.18, 2.05), (2.3, 2.85)]
    for i in range(4):
        a = 2 * math.pi * i / 4 + .4; z = 2.35; r = r_at(IN, z) - .006
        P += place(flower(.32, 'Tea_PaintBlue'), surf_frame(r, z, a, slope_at(IN, z) + math.pi))
    return [finish(P, 'teacup')]


SAUCER_TOP = [(3.3, .58), (3.0, .52), (2.6, .43), (2.0, .34), (1.7, .31)]


def build_saucer():
    P = []
    prof = [(0, 0), (1.35, 0), (1.45, .04), (1.48, .13), (1.42, .17), (2.4, .24), (3.2, .38), (3.48, .5), (3.5, .56), (3.44, .6), (3.3, .59), (3.0, .53),
            (2.6, .44), (2.0, .35), (1.72, .32), (1.65, .36), (1.58, .36), (1.5, .31), (0, .3)]
    P.append(lathe('saucer', prof, 'Tea_Porcelain', n=80, angle=25))
    P.append(torus('rim', 3.47, .05, 'Tea_Gold', (0, 0, .575), n=80, k=6))
    P.append(torus('well', 1.62, .045, 'Tea_Gold', (0, 0, .36), n=48, k=6))
    P.append(torus('foot', 1.46, .04, 'Tea_Gold', (0, 0, .09), n=48, k=6))
    # painted band on the flat rim (flowers lying on the gentle slope)
    for i in range(14):
        a = 2 * math.pi * i / 14
        s = math.radians(90 - 12)  # nearly facing up
        P += place(flower(.42, 'Tea_PaintRose' if i % 2 else 'Tea_PaintBlue'), surf_frame(2.72, .48, a, s) @ Matrix.Translation((0, 0, .005)))
        a2 = a + math.pi / 14
        P += place([sphere('dot', .07, 'Tea_Gold', (0, 0, 0), (1, 1, .35), u=6, v=4)], surf_frame(2.72, .485, a2, s))
    for r, z in ((3.15, .555), (2.3, .395)):
        P.append(torus('line', r, .025, 'Tea_PaintBlue', (0, 0, z + .01), n=72, k=5))
    # a sugar cube & a crumb resting on the saucer
    P.append(box('cube', (.5, .5, .5), 'Tea_Sugar', (2.4, -1.2, .65), (8, 4, 25), bv=.06))
    return [finish(P, 'saucer')]


POT_OUT = [(1.65, .25), (2.2, .6), (2.55, 1.3), (2.65, 2.0), (2.52, 2.75), (2.05, 3.45), (1.55, 3.85)]


def build_teapot():
    P = []
    prof = [(0, 0), (1.55, 0), (1.68, .07), (1.7, .2)] + POT_OUT + [(1.5, 3.98), (0, 3.98)]
    P.append(lathe('body', prof, 'Tea_Porcelain', n=72, angle=30))
    P.append(torus('neck', 1.55, .07, 'Tea_Gold', (0, 0, 3.92), n=56, k=6))
    P.append(torus('foot', 1.68, .05, 'Tea_Gold', (0, 0, .12), n=56, k=6))
    # lid + knob
    lid = [(0, 3.95), (1.62, 3.95), (1.66, 4.03), (1.6, 4.12), (1.35, 4.38), (.9, 4.62), (.42, 4.74), (.3, 4.76), (.4, 4.9), (.5, 5.15), (.48, 5.45), (.36, 5.72), (.16, 5.92), (0, 6.0)]
    P.append(lathe('lid', lid, 'Tea_Porcelain', n=56, angle=30))
    P.append(torus('lidrim', 1.6, .05, 'Tea_Gold', (0, 0, 4.1), n=56, k=6))
    P.append(torus('knobband', .48, .04, 'Tea_Gold', (0, 0, 5.2), n=24, k=5))
    P.append(sphere('knobtip', .14, 'Tea_Gold', (0, 0, 5.94), u=12, v=8))
    LID = [(1.6, 4.12), (1.35, 4.38), (.9, 4.62)]
    for i in range(8):
        a = 2 * math.pi * i / 8 + .2
        P += place(flower(.34, 'Tea_PaintBlue'), surf_frame(1.18, 4.47, a, math.radians(58)) @ Matrix.Translation((0, 0, .01)))
    # blue & white decoration: big flowers on the belly + gold/blue lines
    P += floral_band(POT_OUT, 1.9, 12, .62, petal='Tea_PaintBlue', alt='Tea_PaintRose')
    P.append(line_ring(POT_OUT, 1.15, 'Tea_PaintBlue', .035)); P.append(line_ring(POT_OUT, 2.7, 'Tea_PaintBlue', .035))
    P.append(line_ring(POT_OUT, 1.0, 'Tea_Gold', .03)); P.append(line_ring(POT_OUT, 2.85, 'Tea_Gold', .03))
    for i in range(24):
        a = 2 * math.pi * i / 24
        P += place([sphere('scal', .2, 'Tea_PaintBlue', (0, 0, 0), (1, .6, .12), u=8, v=4)], surf_frame(r_at(POT_OUT, 3.2) + .004, 3.2, a, slope_at(POT_OUT, 3.2)))
    # spout (+X) and handle (-X)
    sp = [(2.2, 0, 1.0), (3.0, 0, 1.35), (3.6, 0, 2.0), (4.05, 0, 2.9), (4.45, 0, 3.55)]
    P.append(tube('spout', sp, .5, 'Tea_Porcelain', n=18, smooth_pts=6, radii=[.75, .52, .38, .3, .3]))
    P.append(torus('spoutlip', .3, .06, 'Tea_Gold', (4.47, 0, 3.58), (0, -35, 0), n=20, k=6))
    hp = [(-2.3, 0, 3.1), (-3.2, 0, 3.25), (-3.85, 0, 2.7), (-3.9, 0, 1.8), (-3.35, 0, 1.05), (-2.45, 0, .75)]
    P.append(tube('handle', hp, .28, 'Tea_Porcelain', n=14, smooth_pts=6, radii=[.34, .28, .26, .26, .27, .32]))
    P.append(tube('hgold', [(x, 0, z + 0) for x, _, z in hp[1:-1]], .05, 'Tea_Gold', n=5, smooth_pts=5))
    P[-1].data.transform(Matrix.Translation((0, 0, 0)));
    for o in (P[-1],):
        for v in o.data.vertices: v.co.x -= .2 * (1 if v.co.x < -3.3 else 0) * 0
    o = finish(P, 'teapot'); return [o]


SB_OUT = [(1.2, .3), (1.6, .55), (1.88, 1.0), (2.0, 1.5), (1.98, 1.95)]


def build_sugar_bowl():
    P = []
    prof = [(0, 0), (1.05, 0), (1.15, .05), (1.18, .22), (1.1, .3)] + SB_OUT + [(2.0, 2.05), (1.94, 2.1), (1.86, 2.06), (1.82, 1.9), (1.7, 1.0), (1.3, .55), (0, .45)]
    P.append(lathe('bowl', prof, 'Tea_PorcelainMint', n=64, angle=30))
    P.append(torus('rim', 1.95, .05, 'Tea_Gold', (0, 0, 2.08), n=64, k=6))
    P.append(torus('foot', 1.16, .045, 'Tea_Gold', (0, 0, .12), n=40, k=6))
    P += floral_band(SB_OUT, 1.35, 9, .46, petal='Tea_PaintRose', alt='Tea_Porcelain')
    P.append(line_ring(SB_OUT, 1.8, 'Tea_Gold', .03)); P.append(line_ring(SB_OUT, .9, 'Tea_Gold', .03))
    # side handles (small ears)
    for sx in (-1, 1):
        hp = [(sx * 1.92, 0, 1.75), (sx * 2.4, 0, 1.75), (sx * 2.55, 0, 1.35), (sx * 2.2, 0, 1.0), (sx * 1.85, 0, .98)]
        P.append(tube('ear', hp, .14, 'Tea_PorcelainMint', n=12, smooth_pts=5))
        P.append(tube('earg', [(x, 0, z + .0) for x, _, z in hp[1:-1]], .04, 'Tea_Gold', n=5, smooth_pts=4))
    # heaped sugar cubes (standable mound)
    rr = random.Random(4)
    pts = []
    for layer, (rad, z) in enumerate(((1.55, 1.35), (1.2, 1.85), (.7, 2.3))):
        n = [14, 9, 4][layer]
        for i in range(n):
            a = 2 * math.pi * i / n + layer * .4; d = rad * rr.uniform(.35, 1.0) if layer else rad * (.55 + .45 * (i % 2))
            pts.append((d * math.cos(a), d * math.sin(a), z))
    pts.append((0, 0, 2.6))
    P.append(cyl('fill', 1.8, .2, 'Tea_SugarShade', (0, 0, 1.6), n=40, bv=0))
    for x, y, z in pts:
        P.append(box('cube', (.58, .58, .58), rr.choice(['Tea_Sugar', 'Tea_Sugar', 'Tea_SugarShade']), (x, y, z), (rr.uniform(-20, 20), rr.uniform(-20, 20), rr.uniform(0, 90)), bv=.07))
    # the lid, off and leaning against the bowl
    lid = [(0, 0), (1.9, 0), (1.95, .08), (1.8, .25), (1.3, .5), (.6, .65), (.3, .68), (.35, .8), (.4, .98), (.3, 1.12), (0, 1.15)]
    L = lathe('lid', lid, 'Tea_PorcelainMint', n=48, angle=30)
    extra = [torus('lrim', 1.9, .045, 'Tea_Gold', (0, 0, .07), n=48, k=6), sphere('ltip', .12, 'Tea_Gold', (0, 0, 1.12), u=10, v=6)]
    for i in range(6):
        a = 2 * math.pi * i / 6
        extra += place(flower(.3, 'Tea_PaintRose'), surf_frame(1.05, .43, a, math.radians(62)) @ Matrix.Translation((0, 0, .01)))
    for o in [L] + extra:
        o.data.transform(Matrix.Translation((.6, 2.4, .02)) @ Matrix.Rotation(math.radians(20), 4, 'Z') @ Matrix.Rotation(math.radians(68), 4, 'X'))
        o.data.update()
    P += [L] + extra
    o = finish(P, 'sugar_bowl'); lo, hi = bbox([o]); xform(o, (-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)); return [o]


# ---------------------------------------------------------------- sugar cube, spoon, kettle

def build_sugar_cube():
    P = []; S = 1.5; rr = random.Random(11)
    c = box('cube', (S, S, S), 'Tea_Sugar', (0, 0, S / 2), bv=.12, seg=2)
    subsurf_lv = c.modifiers.new('s', 'SUBSURF'); subsurf_lv.levels = 1; apply_mods(c)
    for v in c.data.vertices:
        if max(abs(v.co.x), abs(v.co.y), abs(v.co.z - S / 2)) > S / 2 - .2: pass
    jitter(c, .025, 3, 5.0); P.append(c)
    # crystals scattered over the faces + a chipped corner of loose grains
    for i in range(150):
        f = rr.randrange(5); u, v = rr.uniform(-.62, .62), rr.uniform(-.62, .62)
        n = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1)][f]
        p = Vector(n) * (S / 2 + .005) + Vector((0, 0, S / 2))
        if n[0]: p += Vector((0, u, v))
        elif n[1]: p += Vector((u, 0, v))
        else: p += Vector((u, v, 0))
        s = rr.uniform(.04, .09); p -= Vector(n) * s * .35
        P.append(box('xtal', (s, s, s * rr.uniform(.5, 1)), rr.choice(['Tea_Sugar', 'Tea_SugarShade', 'Tea_Cream']), tuple(p), (rr.uniform(0, 90), rr.uniform(0, 90), rr.uniform(0, 90)), bv=.012, seg=1))
    for i in range(10):
        s = rr.uniform(.08, .18)
        P.append(box('grain', (s, s, s), 'Tea_Sugar', (rr.uniform(.82, 1.1), rr.uniform(-1.05, -.6), s / 2), (0, 0, rr.uniform(0, 90)), bv=.015, seg=1))
    return [finish(P, 'sugar_cube')]


def build_spoon():
    P = []
    # bowl: dish lathe stretched along X (concave up), at -X end
    dish = [(0, 0), (.6, .03), (1.0, .14), (1.22, .35), (1.3, .6), (1.27, .66), (1.19, .63), (1.12, .4), (.92, .24), (.55, .16), (0, .15)]
    b = lathe('bowl', dish, 'Tea_Silver', n=56, angle=30); b.data.transform(Matrix.Translation((-2.6, 0, 0)) @ Matrix.Diagonal((1.55, 1.0, 1, 1))); b.data.update(); P.append(b)
    # handle: lofted flat bar rising slightly toward the end, flaring into a decorated terminal
    rings = []; N = 26
    for i in range(N + 1):
        t = i / N; x = -.75 + t * 4.95
        w = .32 + .03 * t + .42 * max(0, (t - .7) / .3) ** 1.6
        if t < .12: w = .45 - (.45 - .32) * t / .12
        th = .17 + .03 * math.sin(t * math.pi)
        z = .35 + .55 * t ** 2.2
        ring = []
        for k in range(12):
            a = 2 * math.pi * k / 12; ring.append((x, w * math.cos(a), z + th * math.sin(a)))
        rings.append(ring)
    h = loft('handle', rings, 'Tea_Silver', angle=50); P.append(h)
    # neck joint
    P.append(sphere('neck', .42, 'Tea_Silver', (-.75, 0, .42), (1.3, 1.1, .55), u=14, v=8))
    # engraved/gilt terminal: gold oval + scroll lines + flower
    P.append(sphere('cart', .42, 'Tea_Gold', (3.8, 0, 1.08), (1.25, 1, .22), (0, -13, 0), u=16, v=8))
    P += place(flower(.44, 'Tea_PaintRose'), Matrix.Translation((3.8, 0, 1.17)) @ Matrix.Rotation(math.radians(-13), 4, 'Y'))
    for s in (-1, 1):
        pts = [(x, s * (.16 + .05 * math.sin(x * 3)), .35 + .55 * ((x + .75) / 4.95) ** 2.2 + .18) for x in [1.0 + .25 * i for i in range(10)]]
        P.append(tube('engr', pts, .025, 'Tea_SilverDark', n=5, smooth_pts=3))
    P.append(torus('bowlrim', 1.28, .04, 'Tea_Gold', (0, 0, .64), n=48, k=5, scale=(1.55, 1, 1)))
    P[-1].data.transform(Matrix.Translation((-2.6, 0, 0))); P[-1].data.update()
    o = finish(P, 'spoon'); lo, hi = bbox([o]); xform(o, (-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)); return [o]


KET_OUT = [(1.82, .2), (1.86, .5), (1.82, 1.2), (1.68, 1.75), (1.4, 2.15), (.95, 2.4)]


def build_kettle():
    P = []
    prof = [(0, 0), (1.6, 0), (1.75, .05), (1.82, .2)] + KET_OUT[1:] + [(.85, 2.42), (0, 2.42)]
    P.append(lathe('body', prof, 'Tea_Enamel', n=64, angle=30))
    P.append(lathe('cband', [(0, .75), (r_at(KET_OUT, .75) + .012, .75), (r_at(KET_OUT, 1.35) + .012, 1.35), (0, 1.35)], 'Tea_EnamelCream', n=64, angle=30))
    P.append(torus('base', 1.78, .07, 'Tea_EnamelCream', (0, 0, .1), n=64, k=6))
    # polka dots / little flowers on the cream band
    for i in range(12):
        a = 2 * math.pi * i / 12
        P += place(flower(.34, 'Tea_Enamel', centre='Tea_EnamelCream', leaf='Tea_PaintLeaf', leaves=0), surf_frame(r_at(KET_OUT, 1.05) + .02, 1.05, a, slope_at(KET_OUT, 1.05)))
    # lid & knob
    P.append(lathe('lid', [(0, 2.38), (1.0, 2.38), (1.02, 2.46), (.85, 2.6), (.45, 2.72), (.2, 2.74), (0, 2.74)], 'Tea_EnamelCream', n=48, angle=30))
    P.append(lathe('knob', [(0, 2.72), (.18, 2.72), (.14, 2.8), (.26, 2.9), (.24, 3.02), (0, 3.05)], 'Plastic_Black', n=20))
    P.append(torus('lidrim', 1.0, .04, 'Tea_Enamel', (0, 0, 2.43), n=40, k=5))
    # spout (+X) with whistle cap
    sp = [(1.5, 0, .75), (2.05, 0, 1.05), (2.4, 0, 1.55), (2.6, 0, 2.0)]
    P.append(tube('spout', sp, .4, 'Tea_Enamel', n=16, smooth_pts=5, radii=[.5, .36, .28, .25]))
    wc = Vector((2.66, 0, 2.15)); ax = Vector((.45, 0, .89)).normalized()
    P.append(cyl('whistle', .3, .38, 'Tea_Silver', tuple(wc), (0, math.degrees(math.atan2(ax.x, ax.z)), 0), n=18, bv=.04))
    P.append(cyl('whole', .1, .05, 'Plastic_Black', tuple(wc + ax * .2), (0, math.degrees(math.atan2(ax.x, ax.z)), 0), n=10, bv=0))
    P.append(tube('flip', [tuple(wc + Vector((-.25, 0, .1))), tuple(wc + Vector((-.55, 0, .45)))], .05, 'Tea_Silver', n=6))
    P.append(sphere('flipk', .09, 'Plastic_Black', tuple(wc + Vector((-.58, 0, .5))), u=8, v=6))
    # bail handle arching over the top with a wooden grip, on brackets at ±Y
    arc = [(0, 1.15 * math.cos(math.radians(a)), 2.05 + 1.75 * math.sin(math.radians(a))) for a in range(0, 181, 15)]
    P.append(tube('bail', arc, .07, 'Tea_Silver', n=8, smooth_pts=3))
    P.append(tube('grip', [(0, -.55, 3.68), (0, .55, 3.68)], .17, 'Wood_Walnut', n=14, radii=[.15, .17]))
    P.append(tube('grip', [(0, -.55, 3.66), (0, -.2, 3.79), (0, .2, 3.79), (0, .55, 3.66)], .16, 'Wood_Walnut', n=14, smooth_pts=4))
    for sy in (-1, 1):
        P.append(box('brkt', (.3, .12, .3), 'Tea_Silver', (0, sy * 1.17, 2.0), bv=.04))
        P.append(stud('rivet', .06, .05, 'Tea_SilverDark', (0, sy * 1.24, 2.0), (0, sy, 0), n=8))
    return [finish(P, 'kettle')]


# ---------------------------------------------------------------- cake, biscuit, cake stand

def wedge(R, ang, d=0.0, n=16):
    a0 = math.pi / 2 - ang / 2; a1 = math.pi / 2 + ang / 2
    apex = (0, -d / math.sin(ang / 2))
    return [apex] + [((R + d) * math.cos(a0 + (a1 - a0) * i / n), (R + d) * math.sin(a0 + (a1 - a0) * i / n)) for i in range(n + 1)]


def build_cake_slice():
    P = []; R = 4.0; ang = math.radians(42)
    layers = [('Tea_Sponge', .52, 0), ('Tea_Jam', .1, .03), ('Tea_Cream', .16, .05), ('Tea_Sponge', .5, 0), ('Tea_Jam', .1, .03), ('Tea_Cream', .16, .05), ('Tea_Sponge', .45, 0)]
    z = 0
    for i, (m, h, d) in enumerate(layers):
        o = flat_prism('layer', wedge(R, ang, d), h, m, z, bv=min(.06, h * .3), seg=2)
        if m == 'Tea_Sponge': jitter(o, .03, i, 2.5)
        P.append(o); z += h
    # frosting cap with drips over the back arc
    P.append(flat_prism('icing', wedge(R, ang, .06), .16, 'Tea_Icing', z, bv=.07, seg=3)); zt = z + .16
    rr = random.Random(5)
    for i in range(9):
        a = math.pi / 2 - ang / 2 + ang * (i + .5) / 9; L = rr.uniform(.25, .7)
        p = Vector(((R + .05) * math.cos(a), (R + .05) * math.sin(a), zt - .05))
        P.append(tube('drip', [tuple(p), tuple(p + Vector((0, 0, -L)))], .1, 'Tea_Icing', n=8, radii=[.11, .13]))
        P.append(sphere('dripb', .13, 'Tea_Icing', tuple(p + Vector((0, 0, -L))), u=8, v=6))
    # piped cream rosettes along the back + cherry
    for i in range(5):
        a = math.pi / 2 - ang / 2 + ang * (i + .5) / 5; p = Vector(((R - .45) * math.cos(a), (R - .45) * math.sin(a), zt))
        for k, (rr_, hh) in enumerate(((.32, .0), (.24, .14), (.15, .26))):
            P.append(torus('ros', rr_, .11 - k * .02, 'Tea_Cream', tuple(p + Vector((0, 0, hh + .08))), n=16, k=8))
        P.append(lathe('rtip', [(0, 0), (.12, 0), (0, .22)], 'Tea_Cream', tuple(p + Vector((0, 0, .32))), n=10))
    cp = Vector((0, R - .45, zt + .62))
    P.append(sphere('cherry', .36, 'Tea_Cherry', tuple(cp), (1, 1, .92), u=20, v=14))
    P.append(tube('stem', [tuple(cp + Vector((0, 0, .3))), tuple(cp + Vector((.12, .05, .65))), tuple(cp + Vector((.35, .1, .85)))], .035, 'Tea_Stem', n=6, smooth_pts=4))
    # chocolate shavings & sprinkles
    for i in range(18):
        t = rr.uniform(.25, .85); a = math.pi / 2 + rr.uniform(-1, 1) * ang / 2 * t * .8
        P.append(box('shav', (.16, .06, .04), rr.choice(['Tea_Chocolate', 'Tea_Chocolate', 'Tea_Gold']), (R * t * math.cos(a), R * t * math.sin(a), zt + .02), (0, 0, rr.uniform(0, 180)), bv=.015, seg=1))
    o = finish(P, 'cake_slice'); lo, hi = bbox([o]); xform(o, (-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)); return [o]


def build_biscuit():
    P = []; R = 1.5; T = .5
    out = [((R - .07 + .07 * math.cos(20 * a)) * math.cos(a), (R - .07 + .07 * math.cos(20 * a)) * math.sin(a)) for a in [2 * math.pi * i / 160 for i in range(160)]]
    b = flat_prism('biscuit', out, T, 'Tea_Shortbread', 0, bv=.12, seg=3); jitter(b, .02, 2, 3); P.append(b)
    P.append(torus('edge', R - .1, .06, 'Tea_ShortbreadDark', (0, 0, .1), n=80, k=6))
    # embossed ring + petal motif + docking holes
    P.append(torus('ring', R - .32, .045, 'Tea_ShortbreadDark', (0, 0, T), n=64, k=6, scale=(1, 1, .6)))
    for i in range(8):
        a = 2 * math.pi * i / 8
        P.append(sphere('petal', .32, 'Tea_Shortbread', (.42 * math.cos(a), .42 * math.sin(a), T), (1, .45, .14), (0, 0, math.degrees(a)), u=12, v=6))
    P.append(sphere('ctr', .16, 'Tea_ShortbreadDark', (0, 0, T), (1, 1, .25), u=12, v=6))
    for ring_r, cnt in ((.9, 10), (.92, 0)):
        for i in range(cnt):
            a = 2 * math.pi * (i + .5) / cnt
            P.append(cyl('hole', .055, .02, 'Tea_Chocolate', (ring_r * math.cos(a), ring_r * math.sin(a), T + .002), n=8, bv=0))
    rr = random.Random(2)
    for i in range(30):
        a = rr.uniform(0, 6.28); d = rr.uniform(.2, 1.3)
        P.append(box('sug', (.05, .05, .04), 'Tea_Sugar', (d * math.cos(a), d * math.sin(a), T + .01), (0, 0, rr.uniform(0, 90)), bv=.01, seg=1))
    return [finish(P, 'biscuit')]


def plate(R, z, rim='Tea_Gold', band='Tea_PaintRose', body='Tea_Porcelain'):
    prof = [(0, z), (R * .45, z), (R * .5, z + .05), (R * .95, z + .18), (R, z + .26), (R * .98, z + .3), (R * .93, z + .28), (R * .55, z + .2), (R * .5, z + .17), (0, z + .17)]
    P = [lathe('plate', prof, body, n=64, angle=25)]
    P.append(torus('prim', R * .985, .04, rim, (0, 0, z + .285), n=64, k=6))
    P.append(torus('pband', R * .78, .03, band, (0, 0, z + .24), n=64, k=5))
    for i in range(int(R * 3)):
        a = 2 * math.pi * i / int(R * 3)
        P += place(flower(.28, band, leaves=1), surf_frame(R * .87, z + .258, a, math.radians(90 - 24)) @ Matrix.Translation((0, 0, .006)))
    return P


def build_cake_stand():
    P = []
    # foot
    P.append(lathe('foot', [(0, 0), (1.1, 0), (1.15, .06), (.9, .2), (.4, .35), (.25, .5), (0, .5)], 'Tea_Gold', n=40))
    tiers = [(2.5, .5), (1.9, 2.45), (1.3, 4.25)]
    for R, z in tiers: P += plate(R, z, band=['Tea_PaintRose', 'Tea_PaintBlue', 'Tea_PaintRose'][tiers.index((R, z))])
    # ornate rod segments between plates
    for (R0, z0), (R1, z1) in zip(tiers, tiers[1:]):
        a = z0 + .17; b = z1
        prof = [(0, a), (.32, a), (.2, a + .12), (.12, a + .4), (.15, (a + b) / 2 - .1), (.24, (a + b) / 2), (.15, (a + b) / 2 + .1), (.12, b - .4), (.2, b - .12), (.32, b), (0, b)]
        P.append(lathe('rod', prof, 'Tea_Gold', n=20))
    P.append(lathe('top', [(0, 4.42), (.3, 4.42), (.15, 4.55), (.1, 5.0), (.2, 5.15), (.1, 5.3), (0, 5.3)], 'Tea_Gold', n=20))
    P.append(torus('handle', .38, .07, 'Tea_Gold', (0, 0, 5.62), (90, 0, 0), n=28, k=8))
    P.append(sphere('tip', .1, 'Tea_Gold', (0, 0, 6.02), u=10, v=6))
    # treats near the plate edges (leave the middle of each plate free to land on)
    rr = random.Random(8)
    def macaron(p, m, rot):
        out = [cyl('m1', .26, .12, m, (0, 0, .06), n=18, bv=.05), cyl('mf', .23, .07, 'Tea_Cream', (0, 0, .15), n=18, bv=.02), cyl('m2', .26, .12, m, (0, 0, .24), n=18, bv=.05)]
        for o in out: o.data.transform(Matrix.Translation(p) @ Matrix.Rotation(rot, 4, 'Z')); o.data.update()
        return out
    for i in range(6):
        a = 2 * math.pi * i / 6 + .3; d = 2.5 * .66
        P += macaron(Vector((d * math.cos(a), d * math.sin(a), .5 + .17)), ['Tea_Icing', 'Tea_PorcelainMint', 'Tea_Sponge'][i % 3], a)
    for i in range(4):
        a = 2 * math.pi * i / 4 + .8; d = 1.9 * .62; p = Vector((d * math.cos(a), d * math.sin(a), 2.45 + .17))
        P.append(lathe('cupc', [(0, 0), (.24, 0), (.3, .3), (0, .3)], 'Tea_PorcelainPink', tuple(p), n=16))
        P.append(sphere('icing', .3, 'Tea_Cream', tuple(p + Vector((0, 0, .35))), (1, 1, .7), u=14, v=8))
        P.append(sphere('ch', .09, 'Tea_Cherry', tuple(p + Vector((0, 0, .58))), u=8, v=6))
    return [finish(P, 'cake_stand')]


PROPS = [
    ('teacup', build_teacup, dict(ao=1.0)),
    ('saucer', build_saucer, dict(ao=.8, dir=(.9, -1.5, 1.3))),
    ('teapot', build_teapot, dict(ao=1.2)),
    ('sugar_cube', build_sugar_cube, dict(ao=.4)),
    ('sugar_bowl', build_sugar_bowl, dict(ao=.8)),
    ('spoon', build_spoon, dict(ao=.6, dir=(.7, -1.5, 1.1))),
    ('kettle', build_kettle, dict(ao=.8)),
    ('cake_slice', build_cake_slice, dict(ao=.8)),
    ('biscuit', build_biscuit, dict(ao=.4, dir=(.9, -1.5, 1.3))),
    ('cake_stand', build_cake_stand, dict(ao=1.0)),
]

if __name__ == '__main__':
    run_kit(SUB, PROPS, bg='#C79A86')
