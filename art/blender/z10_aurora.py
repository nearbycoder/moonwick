"""z10_aurora — Aurora Glasswind (night, aurora green/teal/violet, ice, crystal, frost).
Build: blender -b --factory-startup -P art/blender/z10_aurora.py   (ONLY=ice_a,prism to rebuild some)"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from zkit_night import *

SUB = 'z10_aurora'


# ---------------------------------------------------------------- kit helpers
def ring_pts(cx, cy, z, rx, ry, n, jit=.12, zj=.05, ph=0.0):
    out = []
    for i in range(n):
        a = ph + 2*math.pi*i/n + random.uniform(-.18, .18)
        k = 1 + random.uniform(-jit, jit)
        out.append(V((cx + math.cos(a)*rx*k, cy + math.sin(a)*ry*k, z + random.uniform(-zj, zj))))
    return out


def ice_body(name, w, d, h, loc=(0, 0, 0), tilt=(0, 0), n=9, base=.62, bulge=1.06, m='Aurora_Ice'):
    """Angular ice slab: flat-ish faceted top, bulging facets, tapered underside."""
    cx, cy, cz = loc
    pts = ring_pts(cx, cy, cz + h, w/2, d/2, n, .1, .04)
    pts += ring_pts(cx, cy, cz + h*.62, w/2*bulge, d/2*bulge, n, .12, h*.08, .3)
    pts += ring_pts(cx, cy, cz + h*.18, w/2*base, d/2*base, n-2, .15, h*.06, .7)
    pts.append(V((cx + random.uniform(-.2, .2)*w, cy + random.uniform(-.1, .1)*d, cz)))
    tx, ty = tilt
    for p in pts: p.z += (p.x - cx)*tx + (p.y - cy)*ty
    o = hull(name, pts, m, bv=.05, seg=2, angle=20)
    return o


def ice_tone(o, h_split, deep='Aurora_IceDeep', top='Aurora_Ice', mid='Aurora_IceTeal'):
    """Two/three-tone ice: deep blue underside, teal band, pale top."""
    def f(c, n, p):
        if n.z < -.25: return deep
        if c.z < h_split*.55: return deep
        if c.z < h_split and n.z < .5: return mid
        if .3 < n.z < .93 and c.z > h_split: return 'Aurora_Frost'
        return top
    return face_mats(o, f)


def hang_icicles(o_ref, count, zlevel, r_range, len_range, ring, m='Aurora_Ice', name='ic'):
    """Icicles hanging from just under an overhanging rim: ring = list of (x, y) positions."""
    out = []
    for i in range(count):
        x, y = ring[i % len(ring)]
        L = random.uniform(*len_range); r = random.uniform(*r_range)
        out.append(icicle(f'{name}{i}', (x, y, zlevel), L, r, m, n=8, K=10))
    return out


def rim_points(o, z_min, outward=.0, count=12, below=.1):
    """Sample points on the outer facets of o (near height z_min..), for hanging icicles."""
    pts = []
    vs = [o.matrix_world @ v.co for v in o.data.vertices if v.co.z > z_min]
    random.shuffle(vs)
    for p in vs[:count]: pts.append((p.x, p.y, p.z - below))
    return pts


def snow_drift(name, c, rx, ry, h, targets=None):
    if targets: return snow_drape(name, targets, c, rx, ry, h, 'Aurora_Snow', decimate=.3)
    return snow_cap(name, c, rx, ry, h, 'Aurora_Snow', decimate=.3)


def crystal_spray(prefix, origin, count, lmin, lmax, rmin, rmax, mats, spread=40, up=(0, 0, 1), flat_first=False):
    out = []
    u = V(up).normalized()
    a, x, y = frame_of(u)
    for i in range(count):
        th = math.radians(random.uniform(spread*.25, spread)); ph = random.uniform(0, 2*math.pi) + i*2.4
        d = (a*math.cos(th) + (x*math.cos(ph) + y*math.sin(ph))*math.sin(th)).normalized()
        L = random.uniform(lmin, lmax); r = random.uniform(rmin, rmax)
        b = V(origin) + (x*math.cos(ph) + y*math.sin(ph))*r*.6
        out.append(crystal(f'{prefix}{i}', b, d, L, r, mats[i % len(mats)], sides=random.choice((5, 6, 6)), tip=random.uniform(.22, .35), twist=random.uniform(0, 1)))
    return out


# ---------------------------------------------------------------- props
def build_ice_a():
    parts = []
    main = ice_body('ice', 5.6, 4.0, 1.7, tilt=(.015, -.02))
    ice_tone(main, 1.25); parts.append(main)
    # a lower fused shelf on one side (stepping block)
    shelf = ice_body('shelf', 2.6, 2.2, 1.15, loc=(2.3, 1.1, -.0), tilt=(.04, 0), n=7)
    ice_tone(shelf, .8); parts.append(shelf)
    # under-keel shard so the silhouette has a deep blue belly
    keel = hull('keel', [V((random.uniform(-1.6, 1.6), random.uniform(-1.1, 1.1), random.uniform(.25, .9))) for _ in range(10)] + [V((.3, -.2, 0))], 'Aurora_IceDeep', bv=.04)
    parts.append(keel)
    # snow banks on two edges (the middle stays slick, shiny ice)
    parts.append(snow_drift('snowA', (-2.2, 1.3, 1.72), 1.3, .9, .22, [main]))
    parts.append(snow_drift('snowB', (1.8, -1.5, 1.66), 1.0, .6, .18, [main]))
    parts.append(snow_drift('snowC', (2.9, 1.3, 1.2), .8, .7, .14, [shelf]))
    # crystals growing out of the side facets
    parts += crystal_spray('cr', (-2.4, -1.0, .9), 4, .9, 1.7, .16, .3, ['Aurora_PrismViolet', 'Aurora_IceTeal'], spread=70, up=(-1, -.6, .5))
    parts += crystal_spray('crb', (.6, 1.85, .7), 3, .7, 1.3, .14, .24, ['Aurora_IceTeal', 'Aurora_Prism'], spread=60, up=(0, 1, .4))
    # icicles under the overhanging rim
    ring = []
    for i in range(14):
        a = 2*math.pi*i/14 + random.uniform(-.1, .1)
        ring.append((math.cos(a)*2.55, math.sin(a)*1.75))
    parts += hang_icicles(main, 14, 1.12, (.09, .2), (.45, 1.1), ring, m='Aurora_Ice')
    o = join(parts, 'ice_a')
    return [o]


def build_ice_b():
    parts = []
    # three fused columnar shards make a stepped, flattish top
    a = ice_body('a', 2.6, 2.4, 2.6, loc=(-.55, 0, 0), tilt=(.03, .01), n=7, base=.7, bulge=1.04)
    b = ice_body('b', 2.0, 2.0, 2.15, loc=(.95, .35, 0), tilt=(-.02, .03), n=6, base=.7)
    c = ice_body('c', 1.6, 1.5, 1.4, loc=(.2, -1.2, 0), tilt=(0, -.05), n=6, base=.75)
    for s, hh in ((a, 2.0), (b, 1.6), (c, 1.0)): ice_tone(s, hh); parts.append(s)
    # a leaning blade shard on the back
    blade = crystal('blade', (-1.2, 1.0, .2), (-.35, .45, 1), 3.4, .55, 'Aurora_IceTeal', sides=5, tip=.35, jit=.2)
    parts.append(blade)
    parts += crystal_spray('v', (1.1, -.5, 1.0), 3, .8, 1.5, .14, .26, ['Aurora_PrismViolet', 'Aurora_Prism'], spread=45, up=(1, -.6, .7))
    parts += crystal_spray('vt', (-1.4, -.6, 2.2), 4, .6, 1.3, .12, .22, ['Aurora_PrismViolet', 'Aurora_IceTeal'], spread=40, up=(-.5, -.4, 1))
    parts.append(snow_drift('sn', (-1.1, .6, 2.62), .9, .8, .16, [a]))
    parts.append(snow_drift('sn2', (1.4, .8, 2.15), .6, .55, .13, [b]))
    ring = [(-1.6, -.6), (-1.5, .7), (-.3, 1.25), (1.8, .2), (1.6, 1.0), (.9, -1.6), (-.4, -1.6), (-1.75, .1)]
    zs = [1.95, 1.9, 1.9, 1.6, 1.55, .95, .95, 1.9]
    for i, (x, y) in enumerate(ring):
        parts.append(icicle(f'ic{i}', (x*.92, y*.92, zs[i]), random.uniform(.5, 1.1), random.uniform(.1, .18), 'Aurora_Ice', n=8, K=10))
    o = join(parts, 'ice_b')
    return [o]


def facet_tint(o, mats, zmax=99, zmin=-99):
    """Alternate colours around the side facets (gem look)."""
    def f(c, n, p):
        if abs(n.z) > .35 or not (zmin < c.z < zmax): return None
        k = int((math.atan2(n.y, n.x) + math.pi) / (2*math.pi) * 6 + .5) % 6
        return mats[k % len(mats)]
    return face_mats(o, f)


def build_prism():
    parts = []
    pts = [V((math.cos(a)*random.uniform(1.3, 1.7), math.sin(a)*random.uniform(1.2, 1.6), random.uniform(.0, .12))) for a in [i*.62 for i in range(10)]]
    pts += [V((math.cos(a)*random.uniform(.9, 1.25), math.sin(a)*random.uniform(.9, 1.2), random.uniform(.5, .85))) for a in [i*.8+.3 for i in range(8)]]
    rock = hull('rock', pts, 'Aurora_Stone', bv=.05)
    face_mats(rock, lambda c, n, p: 'Aurora_StoneDark' if n.z < .3 else None); parts.append(rock)
    # hero column: flat-cut, frosted top you can stand on (about 1.5 m across)
    hero = crystal('hero', (0, 0, .3), (0, 0, 1), 3.75, .88, 'Aurora_Prism', sides=6, flat=True, tip=.1, jit=.04, taper=.97, bv=.025)
    facet_tint(hero, ['Aurora_Prism', 'Aurora_IceTeal', 'Aurora_Prism', 'Aurora_PrismViolet'], zmax=99)
    face_mats(hero, lambda c, n, p: 'Aurora_Frost' if n.z > .9 else ('Aurora_IceDeep' if c.z < 1.0 and abs(n.z) < .35 else None))
    parts.append(hero)
    # two tiers of surrounding crystals leaning out
    for i in range(9):
        a = i*2*math.pi/9 + random.uniform(-.15, .15)
        rr = random.uniform(.75, 1.05); b = V((math.cos(a)*rr, math.sin(a)*rr, .35))
        lean = random.uniform(.35, .75)
        d = V((math.cos(a)*lean, math.sin(a)*lean, 1))
        L = random.uniform(1.3, 2.9) if i % 2 else random.uniform(.9, 1.7)
        c = crystal(f'c{i}', b, d, L, random.uniform(.26, .46), ['Aurora_PrismViolet', 'Aurora_Prism', 'Aurora_IceTeal'][i % 3], sides=6, tip=.3, twist=random.uniform(0, 1))
        parts.append(c)
    for i in range(7):
        a = i*2*math.pi/7 + .4; b = V((math.cos(a)*1.25, math.sin(a)*1.15, .55))
        d = V((math.cos(a)*1.3, math.sin(a)*1.3, 1))
        parts.append(crystal(f'd{i}', b, d, random.uniform(.6, 1.1), random.uniform(.14, .22), ['Aurora_Prism', 'Aurora_PrismViolet'][i % 2], sides=5, tip=.35))
    # small glowing seed crystals at the foot
    for i in range(8):
        a = i*.8 + .1; b = V((math.cos(a)*1.3, math.sin(a)*1.2, .4))
        parts.append(crystal(f'g{i}', b, (math.cos(a)*.8, math.sin(a)*.8, 1), random.uniform(.35, .6), random.uniform(.07, .11), 'Aurora_PrismCore', sides=5, tip=.35))
    parts.append(snow_drift('sn', (-1.0, .6, .9), .6, .45, .1, [rock]))
    parts.append(snow_drift('sn2', (.9, -.8, .9), .5, .4, .09, [rock]))
    o = join(parts, 'prism')
    return [o]


def build_icicle():
    """Origin at the top (z=0); hangs downward to z=-2.5."""
    parts = []
    crust = hull('crust', [V((math.cos(a)*random.uniform(.8, 1.0)*1.0, math.sin(a)*random.uniform(.7, .9)*.8, random.uniform(-.06, 0))) for a in [i*.785 for i in range(8)]]
                 + [V((math.cos(a)*random.uniform(.55, .75), math.sin(a)*random.uniform(.45, .6), random.uniform(-.55, -.4))) for a in [i*1.05+.4 for i in range(6)]], 'Aurora_Ice', bv=.03)
    face_mats(crust, lambda c, n, p: 'Aurora_Frost' if n.z > .6 else ('Aurora_IceDeep' if n.z < -.3 else None))
    parts.append(crust)
    spec = [((0, 0), 2.05, .34), ((.45, .2), 1.5, .24), ((-.42, .15), 1.7, .26), ((.15, -.42), 1.2, .2), ((-.2, .45), 1.05, .18),
            ((.65, -.15), .8, .15), ((-.6, -.25), .95, .16), ((.35, .45), .7, .13), ((-.15, -.2), 1.4, .2)]
    for i, ((x, y), L, r) in enumerate(spec):
        parts.append(icicle(f'i{i}', (x, y, -.38), L, r, 'Aurora_Ice' if i % 3 else 'Aurora_IceTeal', n=10, K=16))
    # deep-blue tips: recolour faces near the tips
    o = join(parts, 'icicle')
    face_mats(o, lambda c, n, p: 'Aurora_IceDeep' if c.z < -1.7 else None)
    # frost cushion on top
    sn = snow_cap('snow', (0, 0, -.02), .7, .5, .14, 'Aurora_Snow', res=.05, sm=4, decimate=.35)
    o = join([o, sn], 'icicle')
    lo, hi = bbox([o]); xform(o, (0, 0, -hi.z)); print('ICICLE extent', lo.z - hi.z, 0)
    return [o]


def bell_profile(s=1.0):
    outer = [(0, 2.42), (.32, 2.4), (.58, 2.3), (.72, 2.12), (.77, 1.8), (.8, 1.4), (.88, 1.0), (1.02, .62), (1.18, .3), (1.3, .12), (1.32, .04), (1.26, 0)]
    inner = [(1.12, .04), (1.02, .3), (.88, .62), (.74, 1.0), (.66, 1.5), (.6, 1.95), (.4, 2.2), (0, 2.25)]
    return [(r*s, z*s) for r, z in outer + inner]


def build_frozen_bell():
    parts = []
    bell = lathe('bell', bell_profile(), 'Aurora_BellBronze', n=48, angle=35)
    def pat(c, n, p):
        v = noise.noise(c * 1.3 + V((3, 1, 2)))
        if v > .12 and c.z > .3: return 'Aurora_Verdigris'
    face_mats(bell, pat)
    bands = [torus('b1', 1.05, .07, 'Gold', loc=(0, 0, .52), n=48, k=8), torus('b2', .89, .05, 'Gold', loc=(0, 0, 1.0), n=48, k=8),
             torus('b3', .79, .06, 'Gold', loc=(0, 0, 1.78), n=40, k=8)]
    crown = cyl('crown', .38, .3, 'Aurora_BellBronze', loc=(0, 0, 2.52), bv=.04)
    canon = torus('canon', .28, .1, 'Aurora_BellBronze', loc=(0, 0, 2.86), rot=(90, 0, 0), n=24, k=8)
    bellg = join([bell, crown, canon] + bands, 'bellg')
    yoke = box('yoke', (2.9, .62, .5), 'Wood_Walnut', loc=(0, 0, 3.02), bv=.06)
    straps = join([box(f'st{i}', (.12, .68, .56), 'Iron_Cast', loc=(x, 0, 3.02), bv=.02) for i, x in enumerate((-1.15, -.45, .45, 1.15))], 'straps')
    for o in (bellg, yoke, straps):
        xform(o, (0, 0, 0), (0, 0, 0), (1.15, 1.15, 1.15)); xform(o, (0, 0, 0), (9, -7, 0)); xform(o, (.1, 0, .55))
    parts += [bellg, yoke, straps]
    # ice block the lip is frozen into
    blk = ice_body('blk', 4.0, 3.6, 1.2, n=10, base=.72)
    ice_tone(blk, .95); parts.append(blk)
    # ice sheath climbing the front-left of the bell
    sheath_pts = []
    for i in range(12):
        a = math.radians(-175 + 120*i/11); z = random.uniform(1.4, 2.2) if i % 2 else random.uniform(1.0, 1.5)
        rr = 1.0 + (2.9 - z)*.25 + random.uniform(.08, .22)
        sheath_pts.append(V((math.cos(a)*rr, math.sin(a)*rr, z)))
    sheath_pts += [V((-.3, -.3, 1.3)), V((.3, -.2, 1.4)), V((-1.2, -.6, 1.4)), V((-.6, -1.3, 1.4))]
    sh = hull('sheath', sheath_pts, 'Aurora_Ice', bv=.04)
    ice_tone(sh, 2.0, deep='Aurora_IceTeal'); parts.append(sh)
    parts += crystal_spray('cr', (-1.5, -1.1, .9), 3, .9, 1.6, .15, .26, ['Aurora_PrismViolet', 'Aurora_IceTeal'], spread=50, up=(-.8, -.6, .7))
    parts += crystal_spray('cr2', (1.6, 1.0, .8), 3, .7, 1.3, .14, .22, ['Aurora_Prism', 'Aurora_PrismViolet'], spread=40, up=(.8, .6, .6))
    # snow over yoke and crown: a broad cushion making a flat-ish top
    ylo, yhi = bbox([yoke]); yc = (ylo + yhi)/2
    parts.append(snow_drift('sn', (yc.x + .15, yc.y, yhi.z), 1.25, .42, .18, [yoke, straps, bellg]))
    parts.append(snow_drift('sn2', (1.3, -1.1, 1.4), .8, .55, .12, [blk]))
    parts.append(snow_drift('sn3', (-1.2, 1.0, 1.4), .7, .6, .12, [blk]))
    # icicles from the underside of the yoke ends
    M = yoke.matrix_world
    low = sorted([M @ v.co for v in yoke.data.vertices], key=lambda p: p.z)
    ends = [p for p in low if abs(p.x - .1) > 1.0][:40]
    used = []
    for p in ends:
        if all((p - q).length > .22 for q in used) and len(used) < 5:
            used.append(p); parts.append(icicle(f'yi{len(used)}', p + V((0, 0, .04)), random.uniform(.4, .8), .09, 'Aurora_Ice', n=8, K=10))
    o = join(parts, 'frozen_bell')
    lo, hi = bbox([o]); xform(o, (0, 0, -lo.z))
    return [o]


def curved_panel(name, r, z0, z1, a0, a1, t, m, n=16, rows=4, tear=.0):
    bm = bmesh.new(); grid = []
    for j in range(rows + 1):
        z = z0 + (z1 - z0)*j/rows; row = []
        for i in range(n + 1):
            a = math.radians(a0 + (a1 - a0)*i/n)
            zz = z + (random.uniform(-tear, tear) if j in (0, rows) else 0)
            row.append((bm.verts.new((math.cos(a)*r, math.sin(a)*r, zz)), bm.verts.new((math.cos(a)*(r+t), math.sin(a)*(r+t), zz))))
        grid.append(row)
    for j in range(rows):
        for i in range(n):
            a, b, c, d = grid[j][i], grid[j][i+1], grid[j+1][i+1], grid[j+1][i]
            bm.faces.new((a[1], b[1], c[1], d[1])); bm.faces.new((d[0], c[0], b[0], a[0]))
    for j in range(rows):
        for i in (0, n):
            a, d = grid[j][i], grid[j+1][i]
            bm.faces.new((a[0], a[1], d[1], d[0]))
    for j in (0, rows):
        for i in range(n):
            a, b = grid[j][i], grid[j][i+1]; bm.faces.new((a[0], b[0], b[1], a[1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return smooth(mesh_from_bm(name, bm, m), 50)


def build_bottle():
    parts = []
    prof = [(0, .22), (.45, .14), (.7, .03), (.82, 0), (.88, .06), (.9, .2), (.9, 2.2), (.87, 2.45), (.74, 2.72), (.52, 2.95), (.37, 3.12), (.33, 3.3),
            (.33, 3.52), (.4, 3.56), (.42, 3.66), (.4, 3.74), (.3, 3.76), (.28, 3.6), (0, 3.6)]
    body = lathe('body', prof, 'Aurora_BottleGlass', n=40, angle=35)
    cork = lathe('cork', [(0, 3.5), (.29, 3.5), (.29, 3.76), (.31, 3.95), (.3, 4.02), (.26, 4.06), (0, 4.06)], 'Cork', n=24)
    seal = lathe('seal', [(0, 4.12), (.22, 4.1), (.33, 4.02), (.35, 3.92), (.42, 3.86), (.44, 3.8), (.4, 3.74), (0, 3.74)], 'Enamel_CoralDark', n=24)
    twine = [torus(f'tw{i}', .345, .035, 'Rope', loc=(0, 0, 3.24 + i*.07), n=24, k=6) for i in range(3)]
    label = curved_panel('label', .9, .9, 1.85, -120, 70, .025, 'Paper_Old', n=20, rows=3, tear=.03)
    band = curved_panel('band', .905, 1.92, 2.0, -120, 70, .03, 'Gold', n=20, rows=1)
    band2 = curved_panel('band2', .905, .75, .83, -120, 70, .03, 'Gold', n=20, rows=1)
    stamp = cyl('stamp', .26, .05, 'Enamel_CoralDark', loc=(.0, -.93, 1.38), rot=(90, 0, 0), bv=.01, n=20)
    g = join([body, cork, seal, label, band, band2, stamp] + twine, 'bottle_g')
    # lay it on its side along X, label facing up-front
    xform(g, (0, 0, 0), (0, 0, 30))
    xform(g, (0, 0, 0), (0, 90, 0))
    xform(g, (-2.0, 0, .95))
    parts.append(g)
    # ice cradles frozen to its belly + a frosty ridge along the top
    for i, x in enumerate((-1.2, .9)):
        cr = hull(f'cr{i}', [V((x + random.uniform(-.6, .6), random.uniform(-1.0, 1.0), random.uniform(0, .35))) for _ in range(9)] + [V((x, 0, .55)), V((x+.3, .2, .5))], 'Aurora_Ice', bv=.03)
        ice_tone(cr, .4); parts.append(cr)
    for i, x in enumerate((-1.3, .2, 1.2)):
        parts.append(snow_drift(f'ridge{i}', (x, .05, 1.85), .75 if i != 1 else .9, .45, .12, [g]))
    for i, x in enumerate((-1.6, -1.1, -.5, .2, .7, 1.1)):
        y = (-1 if i % 2 else 1)*.62
        parts.append(icicle(f'i{i}', (x, y*.97, .95 + .62 - .05), random.uniform(.35, .6), .07, 'Aurora_Ice', n=8, K=10))
    o = join(parts, 'bottle')
    lo, hi = bbox([o]); xform(o, (-(lo.x+hi.x)/2, -(lo.y+hi.y)/2, -lo.z))
    return [o]


def build_snow_lantern():
    parts = []
    S = 1.0
    parts.append(lathe('base', [(0, 0), (.36, 0), (.36, .08), (.3, .12), (.3, .16), (.2, .2), (0, .2)], 'Aurora_StoneDark', n=6, angle=20))
    parts.append(lathe('pillar', [(0, .18), (.13, .18), (.11, .32), (.1, .5), (.12, .56), (0, .56)], 'Aurora_Stone', n=6, angle=20))
    parts.append(lathe('table', [(0, .54), (.16, .54), (.26, .6), (.27, .64), (0, .64)], 'Aurora_StoneDark', n=6, angle=20))
    fire = box('fire', (.36, .36, .26), 'Aurora_Stone', loc=(0, 0, .77), bv=.015)
    for ax in ((.5, 0), (0, .5)):
        cut = box('cut', (.2 if ax[0] == 0 else .6, .6 if ax[0] == 0 else .2, .16), 'Aurora_Stone', loc=(0, 0, .78), bv=0)
        boolean(fire, cut)
    parts.append(fire)
    parts.append(box('glow', (.24, .24, .18), 'Aurora_LanternGlow', loc=(0, 0, .78), bv=.01))
    # roof with upturned corners
    roof = lathe('roof', [(0, 1.04), (.05, 1.04), (.16, .99), (.3, .93), (.4, .9), (.42, .92), (.43, .89), (.4, .86), (0, .86)], 'Aurora_Stone', n=6, angle=25)
    for v in roof.data.vertices:
        rr = math.hypot(v.co.x, v.co.y)
        if rr > .33: v.co.z += (rr - .33)*.9
    roof.data.update(); parts.append(roof)
    parts.append(lathe('fin', [(0, 1.02), (.05, 1.02), (.06, 1.06), (.08, 1.11), (.05, 1.17), (.015, 1.2), (0, 1.21)], 'Aurora_StoneDark', n=8, angle=40))
    parts.append(snow_drape('snow', [roof], (0, 0, 1.0), .36, .36, .06, 'Aurora_Snow', droop=.8, decimate=.4))
    parts.append(snow_drape('snow2', [parts[2]], (.05, 0, .64), .22, .22, .03, 'Aurora_Snow', droop=.8, decimate=.4))
    parts.append(snow_drape('snow3', [parts[0]], (.2, -.12, .2), .16, .12, .03, 'Aurora_Snow', droop=.8, decimate=.4))
    # little icicles from the roof corners
    for i in range(6):
        a = math.radians(i*60)
        parts.append(icicle(f'i{i}', (math.cos(a)*.4, math.sin(a)*.4, .92), random.uniform(.06, .12), .015, 'Aurora_Ice', n=6, K=6))
    o = join(parts, 'snow_lantern')
    xform(o, (0, 0, 0), (0, 0, 30))
    return [o]


def build_ice_arch():
    parts = []
    # semi-elliptical arch of faceted ice voussoirs
    vous = []
    N = 9; A, B = 2.9, 3.5        # intrados half-span and height (above the feet)
    T = 1.25; D = 1.35; base = 1.3
    for i in range(N):
        t0 = math.pi*(1 - i/N); t1 = math.pi*(1 - (i+1)/N)
        pts = []
        for t in (t0 - .015, t1 + .015):
            ci = V((math.cos(t)*A, 0, base + math.sin(t)*B))
            co = V((math.cos(t)*(A+T), 0, base + math.sin(t)*(B+T)))
            for y in (-D, D):
                for p in (ci, co):
                    q = p + V((random.uniform(-.06, .06), y*random.uniform(.92, 1.06), random.uniform(-.06, .06)))
                    pts.append(q)
        # bulge on the outer face for a chunky, carved look
        tm = (t0 + t1)/2
        pts.append(V((math.cos(tm)*(A+T*1.12), random.uniform(-.3, .3), base + math.sin(tm)*(B+T*1.12))))
        pts.append(V((math.cos(tm)*(A+T*.5), -D*1.12, base + math.sin(tm)*(B+T*.5))))
        pts.append(V((math.cos(tm)*(A+T*.5), D*1.12, base + math.sin(tm)*(B+T*.5))))
        v = hull(f'v{i}', pts, 'Aurora_Ice', bv=.05)
        face_mats(v, lambda c, n, p: 'Aurora_IceDeep' if n.z < -.3 else ('Aurora_IceTeal' if abs(n.y) > .8 else None))
        parts.append(v); vous.append(v)
    # flattened walkway caps on the top course + a keystone crystal
    for i in range(N):
        tm = math.pi*(1 - (i+.5)/N)
        c = V((math.cos(tm)*(A+T), 0, base + math.sin(tm)*(B+T)))
        if c.z > base + B*.6:
            parts.append(snow_drift(f'sn{i}', c + V((0, random.uniform(-.2, .2), .02)), .95, 1.1, .14, vous))
    # feet: big ice plinths
    for s in (-1, 1):
        x = s*(A + T*.5)
        f = ice_body(f'foot{s}', 2.6, 3.4, 1.5, loc=(x + s*.15, 0, 0), n=8, base=.75, bulge=1.05)
        ice_tone(f, 1.1); parts.append(f)
        parts += crystal_spray(f'fc{s}', (x + s*.9, -.8*s, .8), 3, 1.0, 2.0, .16, .32, ['Aurora_PrismViolet', 'Aurora_IceTeal', 'Aurora_Prism'], spread=40, up=(s*.6, -.3, 1))
        parts += crystal_spray(f'fg{s}', (x - s*.4, 1.4, .9), 3, .3, .6, .06, .1, ['Aurora_PrismCore'], spread=35, up=(0, .5, 1))
    # icicles hanging from the intrados
    for i in range(15):
        t = math.pi*(.12 + .76*i/14) + random.uniform(-.03, .03)
        y = random.uniform(-D*.8, D*.8)
        p = V((math.cos(t)*A*.98, y, base + math.sin(t)*B*.98 + .05))
        L = (.6 + 1.4*math.sin(t)**3)*random.uniform(.7, 1.1)
        parts.append(icicle(f'ic{i}', p, L, random.uniform(.12, .22), 'Aurora_Ice' if i % 4 else 'Aurora_IceTeal', n=8, K=12))
    o = join(parts, 'ice_arch')
    return [o]


PROPS = [
    ('ice_a', build_ice_a, dict(ao=1.2)),
    ('ice_b', build_ice_b, dict(ao=1.2)),
    ('prism', build_prism, dict(ao=1.0)),
    ('icicle', build_icicle, dict(ao=.6, look_z=.5)),
    ('frozen_bell', build_frozen_bell, dict(ao=1.0)),
    ('bottle', build_bottle, dict(ao=1.0)),
    ('snow_lantern', build_snow_lantern, dict(ao=.3)),
    ('ice_arch', build_ice_arch, dict(ao=1.5, zoom=1.45)),
]

run_kit(SUB, PROPS, bg='#27304E')
