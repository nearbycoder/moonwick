"""z11_mothglass — Moth-Glass Dark (near black, warm candlelight, frosted moth-wing glass, wrought iron, wax).
Build: blender -b --factory-startup -P art/blender/z11_mothglass.py   (ONLY=cage,moth to rebuild some)"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from zkit_night import *

SUB = 'z11_mothglass'


# ---------------------------------------------------------------- kit helpers
def flat_prism(name, outline, t, m, z0=0, holes=(), bv=.02):
    """Extrude an XY outline upward by t (prism() works in XZ; rotate it flat)."""
    o = prism(name, [(x, -y) for x, y in outline], t, m, bv=bv, holes=[[(x, -y) for x, y in h] for h in holes])
    xform(o, (0, 0, 0), (90, 0, 0)); xform(o, (0, 0, z0 + t/2)); return o


def came(name, pts2d, z, r=.035, m='Moth_Iron', closed=False, sm=6):
    """Raised lead/iron came line on a glass surface (flattened tube)."""
    o = tube(name, [(x, y, z) for x, y in pts2d], r, m, n=6, closed=closed, smooth_pts=sm)
    for v in o.data.vertices: v.co.z = z + (v.co.z - z)*.55
    o.data.update(); return o


def ellipse2d(cx, cy, rx, ry, n=20, rot=0.0):
    out = []
    for i in range(n):
        a = 2*math.pi*i/n; x, y = math.cos(a)*rx, math.sin(a)*ry
        out.append((cx + x*math.cos(rot) - y*math.sin(rot), cy + x*math.sin(rot) + y*math.cos(rot)))
    return out


def rivets(prefix, pts, z, r=.045, m='Moth_Brass'):
    return [sphere(f'{prefix}{i}', r, m, (x, y, z), scale=(1, 1, .6), u=10, v=6) for i, (x, y) in enumerate(pts)]


def flame(name, base, h, r):
    outer = lathe(name, [(0, 0), (r*.7, h*.08), (r, h*.28), (r*.85, h*.5), (r*.45, h*.78), (0, h)], 'Moth_Flame', loc=base, n=16, angle=80)
    core = lathe(name + 'c', [(0, h*.04), (r*.55, h*.14), (r*.6, h*.3), (r*.35, h*.52), (0, h*.68)], 'Moth_FlameCore', loc=(base[0], base[1], base[2] - h*.02), n=12, angle=80)
    # slight flicker lean
    for o in (outer, core):
        for v in o.data.vertices:
            t = max(0, v.co.z - base[2])/h; v.co.x += .12*r*t*t
        o.data.update()
    return [outer, core]


def scroll_curve(p0, p1, curl=.25, n=10, side=(0, 0, 1)):
    """Wrought-iron S/C scroll between two points with a curled end."""
    P0, P1 = V(p0), V(p1); d = P1 - P0; s = V(side).normalized()
    pts = []
    for i in range(n + 1):
        t = i/n; pts.append(P0.lerp(P1, t) + s*math.sin(t*math.pi)*d.length*.18)
    # curl at the end
    c = P1 + s*curl*.6; a0 = math.atan2(0, 1)
    u = d.normalized(); w = s
    for k in range(1, 9):
        a = k/8*math.pi*1.6
        rr = curl*(1 - k/12)
        pts.append(c + (-w*math.cos(a) + u*math.sin(a))*rr*.6)
    return pts


# ---------------------------------------------------------------- props
def wing_veins_rect(W, D, z):
    """Symmetric moth-wing came pattern: a body down the middle, veins fanning to both sides, eye spots, scalloped margin."""
    out = []
    out.append(came('body', [(0, -D*.42), (0, D*.42)], z, r=.05, sm=0))
    for s in (1, -1):
        for i, (yr, ang) in enumerate(((-.25, -62), (-.12, -32), (0, -6), (.08, 18), (.2, 44), (.3, 68))):
            a = math.radians(ang); root = (0, yr*D)
            pts = []
            for k in range(11):
                t = k/10; L = W*.5
                x = math.cos(a)*L*t*1.1; y = math.sin(a)*L*t*.9 + root[1] + .06*math.sin(t*3)
                if abs(x) > W/2 - .04 or abs(y) > D/2 - .04:
                    pts.append((s*min(x, W/2 - .02), max(-D/2 + .02, min(D/2 - .02, y)))); break
                pts.append((s*x, y))
            out.append(came(f'vein{s}{i}', pts, z, r=.03))
        cx = s*W*.27
        out.append(came(f'eye{s}', ellipse2d(cx, D*.06, .3, .27, 22), z, closed=True))
        out.append(came(f'eyeb{s}', ellipse2d(cx, D*.06, .12, .11, 14), z, closed=True))
        # scalloped margin band
        band = [(s*(W*.42 - .05*abs(math.sin(i*1.1))), -D/2 + .06 + (D - .12)*i/12) for i in range(13)]
        out.append(came(f'band{s}', band, z, r=.03))
    out.append(sphere('head', .09, 'Moth_Brass', (0, -D*.42, z), scale=(1, 1, .5), u=12, v=8))
    return out


def build_mothglass_pane():
    W, D, T = 3.0, 2.0, .2
    parts = []
    outer = rrect(W, D, .22, 6); inner = rrect(W - .26, D - .26, .12, 6)
    frame = flat_prism('frame', outer, T, 'Moth_Iron', holes=[inner], bv=.025)
    parts.append(frame)
    glass = flat_prism('glass', rrect(W - .22, D - .22, .13, 6), .12, 'Moth_Glass', z0=.04, bv=.015)
    parts.append(glass)
    parts += wing_veins_rect(W - .26, D - .26, .165)
    # brass corner bosses and rivets on the frame
    cx, cy = W/2 - .13, D/2 - .13
    for i, (sx, sy) in enumerate(((1, 1), (1, -1), (-1, 1), (-1, -1))):
        parts.append(lathe(f'boss{i}', [(0, T + .06), (.08, T + .055), (.12, T + .02), (.13, T - .02), (0, T - .02)], 'Moth_Brass', loc=(sx*cx, sy*cy, 0), n=16))
    rv = [(x, s*(D/2 - .065)) for x in (-.9, -.3, .3, .9) for s in (1, -1)] + [(s*(W/2 - .065), y) for y in (-.4, .4) for s in (1, -1)]
    parts += rivets('rv', rv, T, .035)
    o = join(parts, 'mothglass_pane')
    return [o]


def build_mothglass_disc():
    R, T = 1.25, .2
    parts = []
    parts.append(lathe('ring', [(R - .14, 0), (R, 0), (R + .01, T*.5), (R, T), (R - .14, T), (R - .15, T*.5)], 'Moth_Iron', n=48, angle=40))
    parts.append(torus('rim', R - .02, .035, 'Moth_Brass', loc=(0, 0, T), n=48, k=8))
    glass = cyl('glass', R - .12, .12, 'Moth_Glass', loc=(0, 0, .1), bv=.015, n=48)
    parts.append(glass)
    z = .165
    parts.append(came('c1', ellipse2d(0, 0, .42, .42, 24), z, closed=True))
    parts.append(came('c2', ellipse2d(0, 0, .18, .18, 16), z, closed=True))
    parts.append(came('c3', [(math.cos(a)*(.82 + .06*math.sin(a*7)), math.sin(a)*(.82 + .06*math.sin(a*7))) for a in [2*math.pi*i/36 for i in range(36)]], z, closed=True, sm=3))
    for i in range(10):
        a = 2*math.pi*i/10 + .15
        pts = [(math.cos(a + .1*t*t)*rr, math.sin(a + .1*t*t)*rr) for t, rr in ((0, .44), (.5, .7), (1, 1.12))]
        parts.append(came(f'r{i}', pts, z, sm=4))
    parts.append(sphere('hub', .1, 'Moth_Brass', (0, 0, z), scale=(1, 1, .45), u=14, v=8))
    parts += rivets('rv', [(math.cos(a)*(R - .07), math.sin(a)*(R - .07)) for a in [2*math.pi*i/12 for i in range(12)]], T, .035)
    o = join(parts, 'mothglass_disc')
    return [o]


def build_lamp_post():
    parts = []
    # stepped square plinth
    parts.append(box('pl1', (1.0, 1.0, .22), 'Moth_Iron', loc=(0, 0, .11), bv=.04))
    parts.append(box('pl2', (.8, .8, .35), 'Moth_Iron', loc=(0, 0, .395), bv=.04))
    parts.append(box('pl3', (.66, .66, .12), 'Moth_IronWorn', loc=(0, 0, .63), bv=.03))
    for i, (sx, sy) in enumerate(((1, 1), (1, -1), (-1, 1), (-1, -1))):
        parts.append(sphere(f'pk{i}', .06, 'Moth_Brass', (sx*.33, sy*.33, .7), u=12, v=8))
    # door panel on plinth front
    parts.append(box('door', (.42, .04, .24), 'Moth_IronWorn', loc=(0, -.41, .4), bv=.015))
    # fluted column
    col = lathe('col', [(0, .69), (.24, .69), (.24, .78), (.19, .84), (.16, 1.0), (.13, 2.6), (.12, 3.45), (0, 3.45)], 'Moth_Iron', n=16, angle=25)
    for v in col.data.vertices:
        a = math.atan2(v.co.y, v.co.x); r = math.hypot(v.co.x, v.co.y)
        if 1.0 < v.co.z < 3.4 and r > .05:
            k = 1 - .1*(1 + math.cos(a*8))/2; v.co.x *= k; v.co.y *= k
    col.data.update(); parts.append(col)
    for z, r in ((1.0, .17), (2.0, .15), (3.4, .16)):
        parts.append(torus(f'col{z}', r, .035, 'Moth_Brass', loc=(0, 0, z), n=24, k=8))
    # ladder crossbar with ball ends
    parts.append(cyl('bar', .045, 1.1, 'Moth_Iron', loc=(0, 0, 3.1), rot=(0, 90, 0), n=10, bv=.01))
    for s in (-1, 1): parts.append(sphere(f'barb{s}', .08, 'Moth_Brass', (s*.56, 0, 3.1), u=12, v=8))
    # lantern seat and lantern
    parts.append(lathe('seat', [(0, 3.42), (.16, 3.42), (.32, 3.55), (.34, 3.6), (0, 3.6)], 'Moth_Iron', n=4, rot=(0, 0, 45), angle=30))
    lamp_r = .36
    parts.append(lathe('glass', [(0, 3.6), (lamp_r*.75, 3.6), (lamp_r, 4.3), (0, 4.3)], 'Moth_LampGlass', n=4, rot=(0, 0, 45), angle=30))
    for i in range(4):
        a = math.radians(45 + 90*i)
        parts.append(tube(f'post{i}', [(math.cos(a)*lamp_r*.78*1.05, math.sin(a)*lamp_r*.78*1.05, 3.6), (math.cos(a)*lamp_r*1.06, math.sin(a)*lamp_r*1.06, 4.3)], .03, 'Moth_Iron', n=6))
    for z, rr in ((3.62, lamp_r*.8), (4.28, lamp_r*1.03)):
        parts.append(lathe(f'band{z}', [(rr - .01, z - .03), (rr + .04, z - .03), (rr + .04, z + .03), (rr - .01, z + .03)], 'Moth_Brass', n=4, rot=(0, 0, 45), angle=30))
    # roof canopy rising to the walkable platform
    parts.append(lathe('roof', [(0, 4.3), (.5, 4.3), (.52, 4.34), (.36, 4.5), (.3, 4.6), (0, 4.6)], 'Moth_Iron', n=4, rot=(0, 0, 45), angle=30))
    # scrolled brackets under the platform
    for i in range(4):
        a = math.radians(90*i)
        u = V((math.cos(a), math.sin(a), 0))
        p0 = u*.2 + V((0, 0, 3.9)); p1 = u*.78 + V((0, 0, 4.66))
        parts.append(tube(f'scr{i}', scroll_curve(p0, p1, .18, side=(-u.x, -u.y, .6)), .03, 'Moth_Iron', n=6, smooth_pts=3))
    # walkable top platform (1.7 m across) with brass rim and studs
    parts.append(lathe('plat', [(0, 4.6), (.3, 4.6), (.82, 4.68), (.86, 4.74), (.86, 4.82), (.8, 4.84), (0, 4.84)], 'Moth_Iron', n=32, angle=30))
    parts.append(torus('platrim', .84, .035, 'Moth_Brass', loc=(0, 0, 4.82), n=40, k=8))
    parts += rivets('pr', [(math.cos(a)*.7, math.sin(a)*.7) for a in [2*math.pi*i/10 for i in range(10)]], 4.84, .035)
    # gas mantle glow inside (visible through the top seam), flame
    parts += flame('fl', (0, 0, 3.78), .32, .09)
    o = join(parts, 'lamp_post')
    return [o]


def build_cage():
    parts = []
    parts.append(lathe('base', [(0, 0), (1.05, 0), (1.18, .06), (1.24, .2), (1.3, .3), (1.32, .4), (1.2, .42), (0, .42)], 'Moth_Wood', n=40, angle=35))
    parts.append(torus('baserim', 1.28, .045, 'Moth_Brass', loc=(0, 0, .38), n=40, k=8))
    parts.append(torus('basefoot', 1.12, .04, 'Moth_Brass', loc=(0, 0, .05), n=40, k=8))
    top_z = 2.75
    def prof(z):
        t = (z - .42)/(top_z - .42); return 1.12 + .12*math.sin(t*math.pi) - .1*t
    N = 22; door = {0, 1, 2}
    for i in range(N):
        a = 2*math.pi*i/N - math.pi/2 - 2*math.pi*1/N
        if i in door: continue
        pts = [(math.cos(a)*prof(z), math.sin(a)*prof(z), z) for z in [.4 + (top_z - .4)*k/8 for k in range(9)]]
        parts.append(tube(f'bar{i}', pts, .04, 'Moth_Iron', n=6))
    for z in (.8, 1.7):
        r = prof(z); parts.append(torus(f'ring{z}', r, .045, 'Moth_IronWorn', loc=(0, 0, z), n=44, k=6))
    # flat top: domed underside plate, flat walkable lid with brass rim + hanging ring
    parts.append(lathe('lid', [(0, top_z - .05), (1.08, top_z - .05), (1.2, top_z + .02), (1.24, top_z + .12), (1.2, top_z + .18), (0, top_z + .18)], 'Moth_Iron', n=44, angle=35))
    parts.append(torus('lidrim', 1.2, .045, 'Moth_Brass', loc=(0, 0, top_z + .14), n=44, k=8))
    parts.append(lathe('knob', [(0, top_z + .18), (.18, top_z + .18), (.12, top_z + .26), (0, top_z + .28)], 'Moth_Brass', n=16))
    parts.append(torus('hang', .2, .04, 'Moth_Brass', loc=(0, 0, top_z + .46), rot=(90, 0, 0), n=24, k=6))
    # open door swung out on its hinge
    hinge_a = 2*math.pi*(-1)/N - math.pi/2 - 2*math.pi*1/N + 2*math.pi*3/N
    door_parts = []
    dw = 3*2*math.pi*1.12/N
    for k in range(4):
        x = dw*k/3
        door_parts.append(tube(f'db{k}', [(x, 0, .55), (x, 0, 1.6)], .035, 'Moth_Iron', n=6))
    door_parts.append(tube('dt', [(0, 0, 1.6), (dw, 0, 1.6)], .04, 'Moth_IronWorn', n=6))
    door_parts.append(tube('dbt', [(0, 0, .55), (dw, 0, .55)], .04, 'Moth_IronWorn', n=6))
    door_parts.append(torus('dlatch', .06, .02, 'Moth_Brass', loc=(dw + .05, 0, 1.08), rot=(90, 0, 0), n=12, k=6))
    dg = join(door_parts, 'door')
    hp = V((math.cos(hinge_a)*1.2, math.sin(hinge_a)*1.2, 0))
    xform(dg, (0, 0, 0), (0, 0, math.degrees(hinge_a) + 90 + 70)); xform(dg, tuple(hp))
    parts.append(dg)
    # perch, and a candle stub glowing inside
    parts.append(cyl('perch', .05, 1.9, 'Moth_Wood', loc=(0, .2, 1.3), rot=(0, 90, 0), n=10, bv=.01))
    parts.append(lathe('cand', [(0, .42), (.16, .42), (.16, .78), (.13, .82), (.06, .8), (0, .8)], 'Moth_Wax', n=16))
    parts += flame('fl', (0, 0, .8), .2, .06)
    parts.append(lathe('dish', [(0, .42), (.3, .42), (.32, .48), (.28, .48), (0, .45)], 'Moth_Brass', n=20))
    o = join(parts, 'cage')
    return [o]


def build_candle_stub():
    parts = []
    # brass chamberstick dish with finger ring
    parts.append(lathe('dish', [(0, 0), (.78, 0), (.88, .05), (.9, .16), (.86, .2), (.8, .14), (.6, .1), (0, .1)], 'Moth_Brass', n=40, angle=35))
    parts.append(lathe('cup', [(0, .08), (.58, .08), (.6, .3), (.55, .34), (0, .34)], 'BrassDark', n=32))
    parts.append(torus('handle', .22, .05, 'Moth_Brass', loc=(1.02, 0, .14), rot=(90, 0, 0), n=20, k=8))
    parts.append(box('hbar', (.22, .1, .05), 'Moth_Brass', loc=(.86, 0, .14), bv=.015))
    # wax body: slightly lumpy, melted crater top with a raised rim
    prof = [(0, .3), (.5, .3), (.5, .5), (.49, .9), (.5, 1.3), (.51, 1.4), (.49, 1.47), (.44, 1.5), (.38, 1.46), (.26, 1.41), (.08, 1.39), (0, 1.39)]
    body = lathe('wax', prof, 'Moth_Wax', n=40, angle=45)
    for v in body.data.vertices:
        r = math.hypot(v.co.x, v.co.y)
        if r > .3:
            a = math.atan2(v.co.y, v.co.x)
            k = 1 + .03*noise.noise(V((math.cos(a)*2, math.sin(a)*2, v.co.z*2)))
            v.co.x *= k; v.co.y *= k
            if v.co.z > 1.42: v.co.z += .05*math.sin(a*3) + .03*math.sin(a*7)
    body.data.update(); parts.append(body)
    # drips running down the side, ending in fat beads
    for i in range(9):
        a = 2*math.pi*i/9 + random.uniform(-.2, .2); L = random.uniform(.35, 1.0); w = random.uniform(.05, .09)
        z0 = 1.44; pts = []; radii = []
        for k in range(7):
            t = k/6; z = z0 - L*t
            rr = .5 + w*.05 - (.03 if t == 0 else 0)
            aa = a + .05*math.sin(t*4)
            pts.append((math.cos(aa)*rr, math.sin(aa)*rr, z)); radii.append(w*(1 - .35*t))
        dr = tube(f'drip{i}', pts, w, 'Moth_WaxDrip', n=8, radii=radii, smooth_pts=3)
        # flatten against the candle (squash radially)
        for v in dr.data.vertices:
            r = math.hypot(v.co.x, v.co.y); ang = math.atan2(v.co.y, v.co.x); r2 = .5 + (r - .5)*.6
            v.co.x, v.co.y = math.cos(ang)*r2, math.sin(ang)*r2
        dr.data.update(); parts.append(dr)
        e = pts[-1]
        bd = sphere(f'bead{i}', w*1.1, 'Moth_WaxDrip', (e[0]*.97, e[1]*.97, e[2] - w*.3), scale=(1, 1, 1.35), u=12, v=8)
        parts.append(bd)
    # wax puddle on the dish
    pool = [('ell', V((math.cos(a)*.55, math.sin(a)*.55, .3)), (.2, .2, .07)) for a in [i*.45 for i in range(14)]]
    pool += [('ell', V((math.cos(a)*.72, math.sin(a)*.72, .27)), (.12, .1, .05)) for a in (.4, 2.0, 3.9, 5.1)]
    parts.append(blob('pool', pool, 'Moth_WaxDrip', res=.025, sm=6, decimate=.3))
    # wick + flame
    parts.append(tube('wick', [(0, 0, 1.36), (.01, 0, 1.5), (.04, 0, 1.6)], .025, 'Moth_Wick', n=6))
    parts.append(sphere('ember', .03, 'Moth_Flame', (.045, 0, 1.61), u=8, v=6))
    parts += flame('fl', (.03, 0, 1.55), .42, .11)
    o = join(parts, 'candle_stub')
    return [o]


def wing(name, a0, a1, Rf, mats_fn, K=18, J=30, th=.035, spots=()):
    """Wing as a fan grid: rays from the root between angles a0..a1 (deg), length Rf(s). mats_fn(u, s) -> material.
    spots: (u, s, radius, [(frac, material), ...]) layered eye-spot discs lying on the wing."""
    def at(u, s_):
        a = math.radians(a0 + (a1 - a0)*s_); L = Rf(s_)
        return V((math.cos(a)*L*u, math.sin(a)*L*u, .04*math.sin(u*math.pi)*L))
    bm = bmesh.new(); root = bm.verts.new((0, 0, 0)); grid = []
    for j in range(J + 1):
        grid.append([bm.verts.new(at(k/K, j/J)) for k in range(1, K + 1)])
    fmat = []
    for j in range(J):
        bm.faces.new((root, grid[j][0], grid[j+1][0])); fmat.append(mats_fn(.5/K, (j + .5)/J))
        for k in range(K - 1):
            bm.faces.new((grid[j][k], grid[j][k+1], grid[j+1][k+1], grid[j+1][k])); fmat.append(mats_fn((k + 1.5)/K, (j + .5)/J))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = link(me, name, 'Moth_WingDust')
    for p, m in zip(o.data.polygons, fmat): p.material_index = slot(o, m)
    sm = o.modifiers.new('so', 'SOLIDIFY'); sm.thickness = th; sm.offset = 0; sm.use_rim = True
    apply_mods(o); smooth(o, 35)
    extra = []
    for u, s_, r, layers in spots:
        c = at(u, s_)
        for i, (fr, m) in enumerate(layers):
            for sd in (1, -1):
                d = cyl(f'{name}sp{i}{sd}', r*fr, .01, m, loc=(c.x, c.y, c.z + sd*(th/2 + .004 + .004*i)), n=24, bv=0)
                extra.append(d)
    return join([o] + extra, name) if extra else o


def build_moth():
    parts = []
    def fore_R(s):  # s: 0 = leading edge .. 1 = trailing edge
        return 1.0 + .45*math.sin(s*math.pi*.9) + .08*math.sin(s*14)*s
    def fore_m(u, s):
        if u < .2: return 'Moth_Fur'
        if .3 < u < .34: return 'Moth_WingDark'
        if .66 < u < .71: return 'Moth_WingDark'
        if .71 <= u < .79: return 'Moth_WingPale'
        if u > .9: return 'Moth_WingDark' if int(s*15) % 2 else 'Moth_WingPale'
        return 'Moth_WingDust'
    def hind_R(s):
        return .85 + .2*math.sin(s*math.pi) + .05*math.sin(s*20)
    def hind_m(u, s):
        if u < .28: return 'Moth_Fur'
        if .78 < u < .84: return 'Moth_WingDark'
        if u >= .84: return 'Moth_WingPale'
        return 'Moth_WingDust'
    fspots = [(.5, .5, .13, [(1, 'Moth_WingEye'), (.62, 'Moth_WingDark'), (.32, 'Moth_WingPale')])]
    hspots = [(.58, .45, .2, [(1, 'Moth_WingEye'), (.7, 'Eye_Pupil'), (.38, 'Moth_WingPale')])]
    for side in (1, -1):
        f = wing('fore', -24, 56, fore_R, fore_m, spots=fspots)
        h = wing('hind', 38, 112, hind_R, hind_m, spots=hspots)
        for w, rot in ((f, 0), (h, 0)):
            if side < 0:
                w.data.transform(Matrix.Diagonal((-1, 1, 1, 1))); w.data.flip_normals()
            # forward is -Y; wings spread along +-X, slight dihedral
            xform(w, (0, 0, 0), (0, -side*14, 0))
        # rotate so fan's 0deg (+X) is sideways and 90deg points back (+Y)
        for w in (f, h):
            xform(w, (side*.12, -.15 if w is f else .02, .32 if w is f else .27))
        parts += [f, h]
    # fuzzy body: thorax, abdomen segments, head with big eyes
    body = blob('body', [('ell', V((0, -.1, .32)), (.2, .28, .2)), ('ell', V((0, .3, .3)), (.17, .26, .16)), ('ell', V((0, .62, .27)), (.13, .22, .12)),
                         ('ell', V((0, .85, .25)), (.08, .14, .08)), ('ell', V((0, -.38, .34)), (.15, .13, .14))], 'Moth_Fur', res=.02, sm=4, decimate=.4)
    for v in body.data.vertices:
        v.co += v.normal*.015*noise.noise(v.co*14)
    body.data.update(); parts.append(body)
    for i, z in enumerate((.2, .38, .55, .72)):
        parts.append(torus(f'seg{i}', .16 - i*.025, .018, 'Moth_WingDust', loc=(0, z, .3 - i*.015), rot=(90, 0, 0), n=20, k=6))
    for s in (-1, 1):
        parts.append(sphere(f'eye{s}', .085, 'Eye_Pupil', (s*.1, -.47, .37), u=14, v=10))
        # feathery antennae: main shaft + comb
        shaft = [V((s*.06, -.5, .44)), V((s*.22, -.8, .62)), V((s*.42, -1.02, .7)), V((s*.62, -1.12, .68))]
        parts.append(tube(f'ant{s}', shaft, .018, 'Moth_Fur', n=6, smooth_pts=4))
        for k in range(1, 15):
            t = k/15; seg = min(2, int(t*3)); lt = t*3 - seg
            p = shaft[seg].lerp(shaft[seg+1], lt)
            d = (shaft[seg+1] - shaft[seg]).normalized(); perp = d.cross(V((0, 0, 1))).normalized()
            for sg in (-1, 1):
                L = .075*math.sin(t*math.pi) + .02
                parts.append(tube(f'comb{s}{k}{sg}', [p, p + perp*sg*L + V((0, 0, .02))], .007, 'Moth_Fur', n=4))
    # legs folded under
    for s in (-1, 1):
        for i, y in enumerate((-.2, 0, .2)):
            parts.append(tube(f'leg{s}{i}', [(s*.1, y, .22), (s*.3, y - .05, .14), (s*.36, y + .05, .0 + .02)], .02, 'Moth_WingDark', n=6, smooth_pts=3))
    o = join(parts, 'moth')
    lo, hi = bbox([o]); xform(o, (-(lo.x + hi.x)/2, -(lo.y + hi.y)/2, -lo.z))
    return [o]


def build_lantern_hanging():
    parts = []
    # chain of links from the hook down to the cap
    parts.append(torus('hook', .09, .025, 'Moth_Iron', loc=(0, 0, 1.92), rot=(90, 0, 0), n=16, k=6))
    z = 1.82
    for i in range(5):
        parts.append(torus(f'lk{i}', .07, .018, 'Moth_Iron', loc=(0, 0, z), rot=(90, 0, 90*(i % 2)), n=14, k=6, scale=(1, 1.6, 1)))
        z -= .13
    # cap
    parts.append(torus('capring', .06, .02, 'Moth_Brass', loc=(0, 0, 1.2), rot=(90, 0, 90), n=14, k=6))
    parts.append(lathe('cap', [(0, 1.22), (.08, 1.18), (.22, 1.1), (.4, 1.0), (.44, .97), (.42, .94), (0, .94)], 'Moth_Iron', n=6, angle=25))
    parts.append(lathe('capb', [(.36, .92), (.42, .92), (.42, .96), (.36, .96)], 'Moth_Brass', n=6, angle=25))
    # glowing glass body with iron mullions
    parts.append(lathe('glass', [(0, .36), (.24, .36), (.33, .7), (.3, .92), (0, .92)], 'Moth_LampGlass', n=6, angle=25))
    for i in range(6):
        a = 2*math.pi*i/6
        parts.append(tube(f'mul{i}', [(math.cos(a)*.25, math.sin(a)*.25, .36), (math.cos(a)*.345, math.sin(a)*.345, .7), (math.cos(a)*.31, math.sin(a)*.31, .93)], .022, 'Moth_Iron', n=6))
    parts.append(lathe('midband', [(.325, .66), (.36, .66), (.36, .72), (.325, .72)], 'Moth_Brass', n=6, angle=25))
    # base tray and finial down to z=0
    parts.append(lathe('tray', [(0, .4), (.3, .4), (.32, .34), (.26, .28), (.12, .22), (0, .22)], 'Moth_Iron', n=6, angle=25))
    parts.append(lathe('fin', [(0, .23), (.06, .22), (.08, .16), (.05, .1), (.02, .04), (0, 0)], 'Moth_Brass', n=8, angle=40))
    # wrought scrolls on the cap
    for i in range(3):
        a = 2*math.pi*i/3 + .5; u = V((math.cos(a), math.sin(a), 0))
        parts.append(tube(f'scr{i}', scroll_curve(u*.12 + V((0, 0, 1.15)), u*.38 + V((0, 0, 1.08)), .07, side=(0, 0, 1)), .015, 'Moth_Iron', n=5, smooth_pts=2))
    o = join(parts, 'lantern_hanging')
    return [o]


PROPS = [
    ('mothglass_pane', build_mothglass_pane, dict(ao=.4, cam=(.9, -1.3, 1.1))),
    ('mothglass_disc', build_mothglass_disc, dict(ao=.4, cam=(.9, -1.3, 1.1))),
    ('lamp_post', build_lamp_post, dict(ao=.5, zoom=1.75, cam=(.9, -1.35, .45))),
    ('cage', build_cage, dict(ao=.6)),
    ('candle_stub', build_candle_stub, dict(ao=.4)),
    ('moth', build_moth, dict(ao=.4, cam=(.35, -1.0, 1.0), zoom=1.2)),
    ('lantern_hanging', build_lantern_hanging, dict(ao=.3, zoom=1.7, cam=(.9, -1.35, .45))),
]

run_kit(SUB, PROPS, bg='#2E2836')
