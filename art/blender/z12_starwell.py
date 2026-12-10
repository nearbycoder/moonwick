"""z12_starwell — Starwell and the Moon (space, indigo to black, gold, silver, starlight, pale moon stone).
Build: blender -b --factory-startup -P art/blender/z12_starwell.py   (ONLY=moon,moon_wick to rebuild some)"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from zkit_night import *
from mathutils.bvhtree import BVHTree

SUB = 'z12_starwell'


# ---------------------------------------------------------------- kit helpers
def bvh_of(objs):
    vs, fs = [], []
    for t in objs:
        b = len(vs); M = t.matrix_world
        vs += [M @ v.co for v in t.data.vertices]; fs += [tuple(b + i for i in p.vertices) for p in t.data.polygons]
    return BVHTree.FromPolygons(vs, fs)


def project_to(tree, p, centre, lift=0.0):
    """Project point p onto the surface by casting from outside towards `centre`."""
    c = V(centre); d = (V(p) - c).normalized(); start = c + d*50
    hit = tree.ray_cast(start, -d, 100)
    return (hit[0] + hit[1]*lift) if hit[0] is not None else V(p)


def star_outline(R, r, n=5, rot=90):
    out = []
    for i in range(2*n):
        a = math.radians(rot + 180*i/n); rr = R if i % 2 == 0 else r
        out.append((math.cos(a)*rr, math.sin(a)*rr))
    return out


# ---------------------------------------------------------------- props
def build_star_shard():
    parts = []
    R, r = 1.55, .66
    ol = star_outline(R, r)
    bm = bmesh.new()
    top_c = bm.verts.new((0, 0, .82)); bot_c = bm.verts.new((0, 0, 0))
    rt = [bm.verts.new((x, y, .58 if i % 2 == 0 else .66)) for i, (x, y) in enumerate(ol)]
    rb = [bm.verts.new((x*.96, y*.96, .38 if i % 2 == 0 else .3)) for i, (x, y) in enumerate(ol)]
    N = len(ol)
    for i in range(N):
        j = (i + 1) % N
        bm.faces.new((top_c, rt[i], rt[j])); bm.faces.new((rt[j], rt[i], rb[i], rb[j])); bm.faces.new((bot_c, rb[j], rb[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    body = mesh_from_bm('body', bm, 'Star_Crystal')
    # alternate facet tint for a cut-gem read
    for k, p in enumerate(body.data.polygons):
        if p.normal.z > .3 and (k // 3) % 2: p.material_index = slot(body, 'Star_IceCrust')
        if p.normal.z < -.3: p.material_index = slot(body, 'Star_Gold')
    bevel(body, .03, 1, 20); smooth(body, 20); parts.append(body)
    # glowing edges: rim outline and ridges from the centre to each point
    rim = [(x, y, (.58 if i % 2 == 0 else .66) + .01) for i, (x, y) in enumerate(ol)]
    parts.append(tube('rim', rim, .045, 'Star_Edge', n=6, closed=True))
    for i in range(0, N, 2):
        x, y = ol[i]; parts.append(tube(f'ridge{i}', [(0, 0, .83), (x*.97, y*.97, .59)], .035, 'Star_Edge', n=6))
    # gold girdle band around the edge
    parts.append(tube('girdle', [(x*1.0, y*1.0, .5 if i % 2 == 0 else .48) for i, (x, y) in enumerate(ol)], .05, 'Star_Gold', n=6, closed=True))
    # bright core gem
    parts.append(crystal('core', (0, 0, .7), (0, 0, 1), .32, .16, 'Star_Core', sides=6, tip=.45))
    # little satellite shards hanging under the points
    for i in range(0, N, 2):
        x, y = ol[i]
        parts.append(crystal(f'sh{i}', (x*.6, y*.6, .32), (x*.2, y*.2, -1), random.uniform(.35, .6), .1, 'Star_Crystal', sides=5, tip=.4))
    o = join(parts, 'star_shard')
    lo, hi = bbox([o]); xform(o, (0, 0, -lo.z))
    return [o]


def build_comet_rock():
    parts = []
    chunks = []
    # main chunk with a flat-ish top at ~2.4 m
    pts = [V((math.cos(a)*random.uniform(1.6, 2.0), math.sin(a)*random.uniform(1.3, 1.6), 2.3 + random.uniform(-.08, .1))) for a in [i*.7 for i in range(9)]]
    pts += [V((math.cos(a)*random.uniform(1.8, 2.15), math.sin(a)*random.uniform(1.5, 1.8), 1.5 + random.uniform(-.3, .3))) for a in [i*.6 + .2 for i in range(10)]]
    pts += [V((math.cos(a)*random.uniform(.9, 1.3), math.sin(a)*random.uniform(.8, 1.1), random.uniform(.0, .4))) for a in [i*.9 for i in range(7)]]
    main = hull('main', pts, 'Star_Rock', bv=.06); chunks.append(main)
    for k, (c, s) in enumerate((((1.3, .8, 1.9), 1.0), ((-1.4, -.5, 1.4), 1.1), ((.4, 1.2, .6), .9), ((-.6, -1.1, .5), .8))):
        cp = [V(c) + V((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-.8, .8)))*s for _ in range(12)]
        chunks.append(hull(f'ch{k}', cp, 'Star_Rock', bv=.05))
    for o in chunks:
        face_mats(o, lambda c, n, p: 'Star_RockDark' if n.z < -.2 else ('Star_RockDark' if noise.noise(c*.9) > .25 else None))
    parts += chunks
    tree = bvh_of(chunks); ctr = V((0, 0, 1.3))
    # glowing ice veins wrapping the rock
    for k in range(5):
        a0 = random.uniform(0, 6.28); b0 = random.uniform(-.5, .4); pts = []
        for i in range(14):
            t = i/13; a = a0 + t*random.uniform(1.6, 2.4); el = b0 + .7*math.sin(t*3 + k)
            d = V((math.cos(a)*math.cos(el), math.sin(a)*math.cos(el), math.sin(el)))
            pts.append(project_to(tree, ctr + d*3, ctr, lift=.0))
        parts.append(tube(f'vein{k}', pts, .09, 'Star_IceVein', n=6, radii=[.04 + .08*math.sin(math.pi*i/13) for i in range(14)], smooth_pts=3))
        # ice crystals sprouting where veins cross the surface
        for i in (4, 9):
            p = pts[i]; n = (p - ctr).normalized()
            parts.append(crystal(f'ic{k}{i}', p - n*.1, n + V((0, 0, .4)), random.uniform(.5, .9), random.uniform(.12, .2), 'Star_IceCrust', sides=6, tip=.35))
    # comet tail: a fan of ice shards streaming backward (+Y), anchored in the rock
    for i in range(7):
        a = math.radians(-35 + 70*i/6)
        d = V((math.sin(a)*.5, 1, .25 + .15*math.cos(i))).normalized()
        b = V((math.sin(a)*1.0, 1.1, 1.3 + .5*math.cos(i*1.3)))
        parts.append(crystal(f'tail{i}', b, d, random.uniform(1.3, 2.4), random.uniform(.18, .3), ['Star_IceCrust', 'Star_IceVein'][i % 2], sides=5, tip=.5, taper=.7))
    # frost crust patches on the top
    top = [o for o in chunks]
    parts.append(snow_drape('frost', top, (-.4, -.3, 2.4), .9, .7, .1, 'Star_IceCrust', droop=1.0, decimate=.3))
    o = join(parts, 'comet_rock')
    lo, hi = bbox([o]); xform(o, (-(lo.x + hi.x)/2, -(lo.y + hi.y)/2, -lo.z))
    return [o]


def build_telescope():
    parts = []
    head = V((0, 0, 3.0))
    # tripod: three walnut legs with brass shoes and a spreader tray
    feet = []
    for i in range(3):
        a = math.radians(90 + 120*i); f = V((math.cos(a)*1.9, math.sin(a)*1.9, .12)); feet.append(f)
        top = head + V((math.cos(a)*.3, math.sin(a)*.3, -.15))
        d = (f - top).normalized()
        L = (f - top).length
        leg = box(f'leg{i}', (.2, .14, L), 'Wood_Walnut', bv=.03)
        q = d.to_track_quat('Z', 'Y'); leg.data.transform(q.to_matrix().to_4x4()); xform(leg, tuple((top + f)/2))
        parts.append(leg)
        parts.append(lathe(f'shoe{i}', [(0, 0), (.16, 0), (.17, .08), (.12, .28), (0, .3)], 'Star_Gold', loc=(f.x, f.y, 0), n=12))
        for t in (.25, .55):
            p = top.lerp(f, t); parts.append(torus(f'lb{i}{t}', .13, .03, 'Star_Gold', loc=tuple(p), n=12, k=6, rot=tuple(math.degrees(x) for x in q.to_euler())))
    tray_z = 1.25
    tray_pts = [head.lerp(f, (head.z - tray_z)/(head.z - f.z)) for f in feet]
    tray = hull('tray', [p + V((0, 0, dz)) for p in tray_pts for dz in (-.04, .04)], 'Wood_Walnut', bv=.02)
    parts.append(tray)
    parts.append(lathe('trayboss', [(0, tray_z - .06), (.18, tray_z - .06), (.2, tray_z + .06), (0, tray_z + .08)], 'Star_Gold', n=16))
    # mount head: brass drum + fork
    parts.append(lathe('drum', [(0, 2.75), (.42, 2.75), (.45, 2.85), (.45, 3.0), (.38, 3.08), (.25, 3.15), (0, 3.15)], 'Star_Gold', n=32))
    parts.append(torus('drumring', .45, .035, 'Star_Silver', loc=(0, 0, 2.92), n=32, k=6))
    pivot = V((0, 0, 3.75))
    for s in (-1, 1):
        parts.append(box(f'fork{s}', (.12, .3, .9), 'Star_Gold', loc=(s*.62, 0, 3.45), bv=.03))
        parts.append(cyl(f'axle{s}', .13, .14, 'Star_Silver', loc=(s*.62, 0, pivot.z), rot=(0, 90, 0), n=16))
    parts.append(box('forkbase', (1.36, .32, .14), 'Star_Gold', loc=(0, 0, 3.08), bv=.03))
    # the tube: indigo enamel, gold bands, dew shield, drawtubes, eyepiece, lens
    prof = [(0, -2.4), (.14, -2.4), (.14, -2.25), (.1, -2.2), (.1, -2.05), (.19, -2.05), (.19, -1.95), (.26, -1.95), (.26, -1.7), (.36, -1.7), (.4, -1.55),
            (.42, 1.9), (.5, 1.95), (.52, 2.0), (.52, 3.5), (.56, 3.55), (.56, 3.62), (.48, 3.62), (.46, 3.58), (0, 3.56)]
    tubeo = lathe('tube', prof, 'Star_Indigo', n=32, angle=35)
    def tmat(c, n, p):
        z = c.z
        if z < -1.62: return 'Star_Gold'
        if z > 1.92: return 'Star_Gold'
        if any(abs(z - b) < .07 for b in (-.9, 0, .9)): return 'Star_Gold'
    face_mats(tubeo, tmat)
    lens = cyl('lens', .44, .06, 'Star_Lens', loc=(0, 0, 3.57), n=32, bv=.01)
    bands = [torus(f'tb{b}', .435, .045, 'Star_Silver', loc=(0, 0, b), n=32, k=6) for b in (-1.2, 1.4)]
    trunn = cyl('trunnion', .1, 1.25, 'Star_Silver', rot=(0, 90, 0), n=14)
    # finder scope
    finder = lathe('finder', [(0, -.7), (.08, -.7), (.08, .6), (.11, .65), (.11, .9), (0, .9)], 'Star_Gold', loc=(0, .62, .5), n=16)
    fb = [box(f'fbr{z}', (.06, .2, .06), 'Star_Gold', loc=(0, .5, z), bv=.01) for z in (-.3, .6)]
    tg = join([tubeo, lens, trunn, finder] + bands + fb, 'tubeg')
    # aim it up and to the front-left
    xform(tg, (0, 0, 0), (0, 60, 0)); xform(tg, (0, 0, 0), (0, 0, -30)); xform(tg, tuple(pivot))
    parts.append(tg)
    # a brass handle/slow-motion rod hanging off
    parts.append(tube('rod', [(-.62, .1, 3.6), (-.9, .7, 2.9), (-.95, .8, 2.6)], .035, 'Star_Silver', n=6))
    parts.append(sphere('rodk', .08, 'Star_Gold', (-.95, .8, 2.55), u=12, v=8))
    o = join(parts, 'telescope')
    return [o]


def build_orrery_ring():
    """Origin at the centre of the ring (pivot of rotation about the vertical axis)."""
    parts = []
    Ri, Ro = 4.8, 6.0
    band = lathe('band', [(Ri + .1, -.42), (Ro - .1, -.42), (Ro + .12, -.2), (Ro + .14, .12), (Ro, .26), (Ro - .14, .26), (Ro - .18, .18), (Ri + .18, .18), (Ri + .14, .26), (Ri, .26), (Ri - .12, .12), (Ri - .1, -.2)],
                 'Star_Gold', n=128, angle=30)
    parts.append(torus('outerbead', Ro + .14, .09, 'Star_Silver', loc=(0, 0, -.04), n=128, k=8))
    parts.append(torus('innerbead', Ri - .12, .08, 'Star_Silver', loc=(0, 0, -.04), n=128, k=8))
    face_mats(band, lambda c, n, p: 'BrassDark' if n.z < -.5 else None)
    parts.append(band)
    # silver inlay track and engraved gold ticks
    parts.append(lathe('track', [(5.25, .17), (5.55, .17), (5.55, .2), (5.25, .2)], 'Star_Silver', n=128, angle=30))
    for i in range(48):
        a = 2*math.pi*i/48; L = .34 if i % 4 == 0 else .18
        t = box(f'tk{i}', (L, .05, .03), 'Star_Gold' if i % 4 == 0 else 'BrassDark', loc=((Ri + .45)*math.cos(a), (Ri + .45)*math.sin(a), .19), rot=(0, 0, math.degrees(a)), bv=0)
        parts.append(t)
    for i in range(12):
        a = 2*math.pi*(i + .5)/12
        parts.append(crystal(f'zd{i}', ((Ro - .45)*math.cos(a), (Ro - .45)*math.sin(a), .16), (0, 0, 1), .08, .09, 'Star_Edge', sides=4, tip=.5, bv=0))
    # the sun at the centre, held by six spokes from beneath the band
    parts.append(sphere('sun', 1.0, 'Star_Sun', (0, 0, 0), u=32, v=18))
    for i in range(12):
        a = 2*math.pi*i/12
        parts.append(crystal(f'ray{i}', (math.cos(a)*.7, math.sin(a)*.7, 0), (math.cos(a), math.sin(a), .0), .9 if i % 2 else .6, .14, 'Star_Sun', sides=4, tip=.6, bv=0))
    parts.append(torus('sunring', 1.35, .09, 'Star_Gold', n=40, k=8))
    for i in range(6):
        a = 2*math.pi*i/6 + math.pi/6
        u = V((math.cos(a), math.sin(a), 0))
        parts.append(tube(f'spoke{i}', [u*1.38, u*3.0 + V((0, 0, -.55)), u*(Ri + .2) + V((0, 0, -.35))], .12, 'Brass', n=8, smooth_pts=4))
    # three planets on arms rising from the outer rim
    specs = [(0, 1.0, 'Star_PlanetA', True), (120, .75, 'Star_PlanetD', False), (240, .9, 'Star_PlanetE', False)]
    for k, (deg, pr, pm, ringed) in enumerate(specs):
        a = math.radians(deg); u = V((math.cos(a), math.sin(a), 0)); t = V((-u.y, u.x, 0))
        base = u*(Ro + .02) + V((0, 0, 0))
        tip = u*(Ro + 1.7) + V((0, 0, 2.4))
        arm = [base, u*(Ro + .7) + V((0, 0, .3)), u*(Ro + 1.3) + V((0, 0, 1.1)), tip - V((0, 0, pr + .1))]
        parts.append(tube(f'arm{k}', arm, .14, 'Star_Gold', n=8, smooth_pts=4))
        parts.append(lathe(f'knuckle{k}', [(0, -.25), (.22, -.25), (.26, 0), (.2, .22), (0, .25)], 'Star_Gold', loc=tuple(base + u*.1), n=16))
        parts.append(lathe(f'cup{k}', [(0, -.2), (.16, -.2), (.22, -.05), (.18, 0), (0, -.02)], 'Star_Gold', loc=tuple(tip - V((0, 0, pr - .05))), n=16))
        pl = sphere(f'pl{k}', pr, pm, tuple(tip), u=28, v=16)
        face_mats(pl, lambda c, n, p, tz=tip.z, pr=pr: 'Star_PlanetB' if int((c.z - tz)/pr*3 + 3) % 2 else None)
        parts.append(pl)
        if ringed:
            rg = lathe(f'plr{k}', [(pr*1.35, -.03), (pr*1.9, -.03), (pr*1.9, .03), (pr*1.35, .03)], 'Star_PlanetRing', n=40)
            xform(rg, (0, 0, 0), (20, 10, 0)); xform(rg, tuple(tip)); parts.append(rg)
        else:
            parts.append(sphere(f'mn{k}', pr*.28, 'Star_Silver', tuple(tip + t*pr*1.5 + V((0, 0, .3))), u=14, v=8))
            parts.append(tube(f'mna{k}', [tip, tip + t*pr*1.5 + V((0, 0, .3))], .03, 'Brass', n=6))
    o = join(parts, 'orrery_ring')
    return [o]


def build_planet_small():
    parts = []
    R = 1.5
    pl = sphere('planet', R, 'Star_PlanetB', (0, 0, 0), u=48, v=28)
    def bands(c, n, p):
        lat = c.z/R
        if abs(lat) > .82: return 'Star_PlanetE'
        if .45 < lat < .62 or -.38 < lat < -.2: return 'Star_PlanetA'
        if .05 < lat < .16 or -.7 < lat < -.6: return 'Star_PlanetC'
        if -.02 < lat < .03: return 'Star_PlanetE'
    face_mats(pl, bands); parts.append(pl)
    # broad, flat ring you can land on (inner cut keeps it clear of the planet)
    prof = [(2.0, -.07), (2.35, -.08), (2.45, -.08), (3.0, -.06), (3.05, 0), (3.0, .06), (2.45, .08), (2.35, .08), (2.0, .07), (1.96, 0)]
    ring = lathe('ring', prof, 'Star_PlanetRing', n=72, angle=30)
    face_mats(ring, lambda c, n, p: 'Star_Silver' if 2.3 < math.hypot(c.x, c.y) < 2.5 else None)
    parts.append(ring)
    parts.append(torus('ringgap', 2.0, .05, 'Star_Gold', n=72, k=6))
    xform(ring, (0, 0, 0), (12, 0, 0)); xform(parts[-1], (0, 0, 0), (12, 0, 0))
    # ring "spokes" connecting ring to planet so it is one solid piece
    for i in range(4):
        a = 2*math.pi*i/4 + .4
        s = tube(f'sp{i}', [(math.cos(a)*1.4, math.sin(a)*1.4, 0), (math.cos(a)*2.05, math.sin(a)*2.05, 0)], .05, 'Star_Gold', n=6)
        xform(s, (0, 0, 0), (12, 0, 0)); parts.append(s)
    # a tiny moonlet riding the ring
    parts.append(sphere('moonlet', .22, 'Star_MoonStone', (2.7, 0, .08), u=16, v=10))
    o = join(parts, 'planet_small')
    lo, hi = bbox([o]); xform(o, (0, 0, -lo.z))
    return [o]


# ---------------------------------------------------------------- the moon
MOON_R = 30.0
PATH_Z0, PATH_Z1, PATH_SLOPE, PATH_W = 16.0, 53.0, .19, 4.0
SUMMIT_Z = 59.4


def moon_rs(z):
    return math.sqrt(max(0.0, MOON_R**2 - (z - MOON_R)**2))


def moon_path():
    """Spiral ledge centre-line samples: (theta, z) with constant 8 degree grade along the outer surface."""
    out = []; th = .0; z = PATH_Z0; step = 1.4
    while z < PATH_Z1:
        out.append((th, z))
        rs = moon_rs(z) + PATH_W*.5
        th += step/rs; z += step*PATH_SLOPE
    out.append((th, PATH_Z1))
    return out


def build_moon():
    random.seed(1400)
    C = V((0, 0, MOON_R))
    path = moon_path()
    path_dirs = []
    for th, z in path[::3]:
        rs = moon_rs(z); path_dirs.append(V((math.cos(th)*rs, math.sin(th)*rs, z - MOON_R)).normalized())
    # craters: avoid the path and the summit
    craters = []
    tries = 0
    while len(craters) < 110 and tries < 6000:
        tries += 1
        d = V((random.gauss(0, 1), random.gauss(0, 1), random.gauss(0, 1))).normalized()
        rc = 2.2 + 12*random.random()**2.2
        if d.z > .9: continue
        ok = all(math.acos(max(-1, min(1, d.dot(p))))*MOON_R > rc*1.25 + 4.0 for p in path_dirs)
        if not ok: continue
        if any(math.acos(max(-1, min(1, d.dot(c[0]))))*MOON_R < (rc + c[1])*.8 for c in craters): continue
        craters.append((d, rc))
    def field(n):
        """radial displacement + crater floor weight for unit direction n."""
        disp = .5*noise.noise(n*3.0) + .2*noise.noise(n*9.0 + V((3, 1, 7)))
        floor = 0.0
        for d, rc in craters:
            cs = n.dot(d)
            if cs < .7: continue
            x = math.acos(min(1, cs))*MOON_R/rc
            if x > 1.8: continue
            h = rc*.28
            if x < 1: disp += -h*(1 - x*x)**1.5 + h*.08; floor = max(floor, 1 - x)
            disp += rc*.13*math.exp(-((x - 1)/.36)**2)
            if x < .25 and rc > 5: disp += h*.25*(1 - x/.25)   # central peak
        mare = noise.noise(n*1.1 + V((11, 4, 2))) + .35*noise.noise(n*3.3 + V((1, 9, 5)))
        if mare > .22: disp -= .35
        return disp, floor, mare
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=7, radius=1.0)
    for v in bm.verts:
        n = v.co.normalized(); d, _, _ = field(n); v.co = n*(MOON_R + d)
    for _ in range(2):
        bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    body = mesh_from_bm('moonbody', bm, 'Star_MoonStone')
    xform(body, tuple(C))
    # flat summit plateau for the wick
    for v in body.data.vertices:
        if v.co.z > SUMMIT_Z: v.co.z = SUMMIT_Z + (v.co.z - SUMMIT_Z)*.08
    body.data.update()
    decimate(body, .5)
    def mm(c, nrm, p):
        n = (c - C).normalized(); d, floor, mare = field(n)
        if c.z > SUMMIT_Z - .3: return 'Star_MoonPath'
        if mare > .22: return 'Star_MoonMare'
        if mare > .1: return 'Star_MoonDust'
    face_mats(body, mm)
    smooth(body, 180)
    parts = [body]
    # the spiral ridge path: a paved ledge with an outer curb, built as one swept solid
    bm = bmesh.new(); rings = []; seg_mats = []
    for k, (th, z) in enumerate(path):
        rs = moon_rs(z); u = V((math.cos(th), math.sin(th), 0))
        ri, ro = rs - 1.8, rs + PATH_W
        prof = [(ri, z), (ro - .45, z), (ro - .4, z + .32), (ro + .02, z + .32), (ro + .1, z - .2), (ro - .6, z - 1.1), (rs - .4, z - 2.0), (rs - 2.4, z - 2.6)]
        rings.append([bm.verts.new(u*r + V((0, 0, zz))) for r, zz in prof])
    P = len(rings[0])
    for k in range(len(rings) - 1):
        a, b = rings[k], rings[k + 1]
        for i in range(P):
            j = (i + 1) % P; bm.faces.new((a[i], b[i], b[j], a[j]))
    bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    pth = mesh_from_bm('path', bm, 'Star_MoonPath')
    def pmat(c, n, p):
        rr = math.hypot(c.x, c.y)
        if rr > moon_rs(c.z) + PATH_W - .5 and n.z > -.3 and c.z > 0: return 'Star_Gold' if n.z < .8 else 'Star_MoonStone'
        if n.z > .8:
            k = int(math.atan2(c.y, c.x)*moon_rs(c.z)/2.8)
            return 'Star_MoonPath' if k % 2 else 'Star_MoonDust'
        return 'Star_MoonStone'
    face_mats(pth, pmat)
    # retopo-free: flatten normals on the walk surface
    smooth(pth, 30); parts.append(pth)
    # stone corbels under the ledge for rhythm (every ~7 m)
    acc = 0.0; last = None
    for k, (th, z) in enumerate(path[:-2]):
        rs = moon_rs(z); u = V((math.cos(th), math.sin(th), 0)); t = V((-u.y, u.x, 0))
        p = u*(rs + PATH_W*.6) + V((0, 0, z))
        if last is not None: acc += (p - last).length
        last = p
        if acc > 7.0:
            acc = 0
            w = .45
            cp = []
            for dt in (-w, w):
                cp += [u*(rs + PATH_W - .3) + t*dt + V((0, 0, z - .9)), u*(rs - .5) + t*dt + V((0, 0, z - .6)),
                       u*(rs - .2) + t*dt + V((0, 0, z - 4.2)), u*(rs + PATH_W*.45) + t*dt*.7 + V((0, 0, z - 2.4))]
            parts.append(hull(f'corb{k}', cp, 'Star_MoonStone', bv=.06))
    # start landing (wider shelf) at the foot of the spiral
    th0, z0 = path[0]; u0 = V((math.cos(th0), math.sin(th0), 0)); rs0 = moon_rs(z0)
    land = lathe('landing', [(0, z0 - 2.4), (4.2, z0 - 2.0), (4.6, z0 - .3), (4.5, z0), (0, z0)], 'Star_MoonStone', n=20, angle=30)
    face_mats(land, lambda c, n, p: 'Star_MoonPath' if n.z > .8 else None)
    xform(land, tuple(u0*(rs0 + 1.2) + V((0, 0, 0)) - V((0, 0, 0)))); parts.append(land)
    # glowing guide crystals along the curb + silver posts
    acc = 0.0; last = None
    for k, (th, z) in enumerate(path):
        rs = moon_rs(z); u = V((math.cos(th), math.sin(th), 0)); p = u*(rs + PATH_W - .2) + V((0, 0, z + .3))
        if last is not None: acc += (p - last).length
        last = p
        if acc > 11 or k == 0:
            acc = 0
            parts.append(lathe(f'post{k}', [(0, 0), (.32, 0), (.26, .3), (.2, .35), (0, .35)], 'Star_Silver', loc=tuple(p), n=8))
            parts.append(crystal(f'lamp{k}', p + V((0, 0, .3)), (0, 0, 1), 1.3, .26, 'Star_PathGlow', sides=5, tip=.35, bv=0))
    # summit: silver socket ring for the wick, a ring of standing crystal shards
    parts.append(lathe('socket', [(1.6, SUMMIT_Z - .5), (2.4, SUMMIT_Z - .5), (2.5, SUMMIT_Z + .15), (2.3, SUMMIT_Z + .3), (1.7, SUMMIT_Z + .3), (1.6, SUMMIT_Z + .1)], 'Star_Silver', n=40, angle=30))
    parts.append(torus('socketg', 2.0, .07, 'Star_Gold', loc=(0, 0, SUMMIT_Z + .3), n=40, k=6))
    for i in range(8):
        a = 2*math.pi*i/8 + .2
        b = V((math.cos(a)*5.4, math.sin(a)*5.4, SUMMIT_Z - .5))
        parts.append(crystal(f'crown{i}', b, (math.cos(a)*.25, math.sin(a)*.25, 1), 1.6 if i % 2 else 1.1, .3, 'Star_Crystal', sides=5, tip=.35))
        parts.append(crystal(f'crowng{i}', b + V((math.cos(a)*.4, math.sin(a)*.4, 0)), (math.cos(a)*.6, math.sin(a)*.6, 1), .6, .12, 'Star_PathGlow', sides=5, tip=.4, bv=0))
    # boulders and crystal clusters scattered in a few craters
    tree = bvh_of([body])
    for i, (d, rc) in enumerate(sorted(craters, key=lambda c: -c[1])[:10]):
        p = project_to(tree, C + d*40, C)
        if i % 2 == 0:
            for j in range(3):
                q = project_to(tree, C + (d + V((random.uniform(-.04, .04), random.uniform(-.04, .04), random.uniform(-.04, .04)))).normalized()*40, C)
                parts.append(crystal(f'cc{i}{j}', q - d*.3, d + V((random.uniform(-.4, .4), random.uniform(-.4, .4), random.uniform(-.4, .4))), random.uniform(1.4, 2.6), random.uniform(.3, .5),
                                     ['Star_Crystal', 'Star_IceCrust', 'Star_PathGlow'][j], sides=6, tip=.3))
        else:
            q = project_to(tree, C + (d + V((.03, -.02, .01))).normalized()*40, C)
            bp = [q + V((random.uniform(-1.4, 1.4), random.uniform(-1.4, 1.4), random.uniform(-1.4, 1.4))) for _ in range(12)]
            b = hull(f'boulder{i}', bp, 'Star_MoonDust', bv=.08); parts.append(b)
    o = join(parts, 'moon')
    return [o]


def build_moon_wick():
    parts = []
    H = 6.0
    def spine(t):
        return V((.55*t*t, -.1*t*t*t, (H - .3)*t + .25))
    # three twisted strands make a braided cord
    for k in range(3):
        pts = []; radii = []
        for i in range(61):
            t = i/60; c = spine(t); a = t*7*math.pi + 2*math.pi*k/3; rr = .2*(1 - .25*t)
            pts.append(c + V((math.cos(a)*rr*1.3, math.sin(a)*rr*1.3, 0))); radii.append(.27*(1 - .3*t) + .03)
        parts.append(tube(f'strand{k}', pts, .2, 'Star_WickCord', n=10, radii=radii))
    # frayed fibres at the tip
    tipc = spine(1.0)
    for i in range(5):
        a = 2*math.pi*i/5 + .3; d = V((math.cos(a)*.7, math.sin(a)*.7, 1)).normalized()
        e = tipc + d*random.uniform(.22, .35)
        parts.append(tube(f'fib{i}', [tipc - V((0, 0, .2)), tipc.lerp(e, .5) + V((0, 0, .05)), e], .07, 'Star_WickChar', n=6, smooth_pts=3,
                          radii=[.09, .07, .04]))
    parts.append(sphere('tipglow', .26, 'Star_Ember', tuple(tipc - V((0, 0, .05))), scale=(1, 1, .8), u=16, v=10))
    o = join(parts, 'cord')
    def wm(c, n, p):
        if c.z > H - .35: return 'Star_Ember'
        if c.z > H - 1.4 + .15*math.sin(math.atan2(c.y, c.x)*3): return 'Star_WickChar'
        if c.z > H - 2.0 + .15*math.sin(math.atan2(c.y, c.x)*3): return 'Star_WickSinge'
    face_mats(o, wm)
    # pool of moon-white wax around the foot, with drips
    pool = [('ell', V((0, 0, .15)), (1.3, 1.2, .35))]
    for i in range(11):
        a = 2*math.pi*i/11 + random.uniform(-.25, .25); d = random.uniform(.9, 1.5); s_ = random.uniform(.3, .6)
        pool.append(('ell', V((math.cos(a)*d, math.sin(a)*d, .05)), (s_*1.2, s_, random.uniform(.1, .2))))
    pool.append(('cap', V((0, 0, .2)), V((.05, 0, 1.0)), .55, .3))
    wax = blob('wax', pool, 'Star_Wax', res=.05, sm=6, decimate=.3)
    for v in wax.data.vertices:
        if v.co.z < 0: v.co.z = 0
    wax.data.update()
    o = join([o, wax], 'moon_wick')
    lo, hi = bbox([o]); xform(o, (0, 0, -lo.z))
    return [o]


PROPS = [
    ('star_shard', build_star_shard, dict(ao=.5, cam=(.9, -1.3, 1.1))),
    ('comet_rock', build_comet_rock, dict(ao=1.0)),
    ('telescope', build_telescope, dict(ao=1.0, zoom=1.45)),
    ('orrery_ring', build_orrery_ring, dict(ao=1.0, cam=(.9, -1.3, .8), zoom=1.3)),
    ('planet_small', build_planet_small, dict(ao=.8, cam=(.9, -1.3, .7))),
    ('moon', build_moon, dict(ao=3.0, rays=20, zoom=1.2, cam=tuple(float(x) for x in os.environ.get('MOONCAM', '.9,-1.3,.6').split(',')))),
    ('moon_wick', build_moon_wick, dict(ao=.6, zoom=1.6, cam=(.9, -1.35, .5))),
]

run_kit(SUB, PROPS, bg='#1C2044')
