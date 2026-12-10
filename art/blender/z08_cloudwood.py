"""Moonwick z08_cloudwood: Cloudwood props (violet twilight, bioluminescent, soft and organic).
Build: blender -b --factory-startup -P art/blender/z08_cloudwood.py   (ONLY=mushroom_a,fern to rebuild some)"""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from common import *
import bmesh, math, random
from mathutils import Vector, Matrix

SUB = 'z08_cloudwood'
PREV = os.path.join(ROOT, 'build', 'art_preview', SUB)
V = Vector
BG = '#4A3D66'
TAU = 2*math.pi

# ---------------------------------------------------------------- kit helpers
def setmats(o, names):
    o.data.materials.clear()
    for n in names: o.data.materials.append(mat(n))
    return o
def paint(o, names, fn):
    """Assign per-face materials: fn(centre, normal) -> index into names."""
    setmats(o, names)
    for p in o.data.polygons: p.material_index = fn(V(p.center), V(p.normal))
    return o
def ang(p, cx=0, cy=0): return math.atan2(p.y-cy, p.x-cx) % TAU
def rad(p, cx=0, cy=0): return math.hypot(p.x-cx, p.y-cy)
def slab(name, outline, z0, z1, m, bv=.02, seg=3, holes=()):
    """Outline in the XY plane, extruded from z0 to z1."""
    return prism(name, outline, z1-z0, m, loc=(0, 0, (z0+z1)/2), rot=(-90, 0, 0), bv=bv, seg=seg, holes=holes)
def circle(r, n=32, cx=0, cy=0, a0=0): return [(cx+r*math.cos(a0+TAU*i/n), cy+r*math.sin(a0+TAU*i/n)) for i in range(n)]
def star(ro, ri, n=5, a0=90):
    return [((ro if i % 2 == 0 else ri)*math.cos(math.radians(a0)+math.pi*i/n), (ro if i % 2 == 0 else ri)*math.sin(math.radians(a0)+math.pi*i/n)) for i in range(2*n)]
def crs(pts, k=6, closed=True):
    """Catmull-Rom resample of 2D or 3D points."""
    dim = len(pts[0]); P = [V((*p, 0)) if dim == 2 else V(p) for p in pts]; N = len(P); out = []
    for i in (range(N) if closed else range(N-1)):
        p0 = P[(i-1) % N] if (closed or i > 0) else P[0]; p1 = P[i]; p2 = P[(i+1) % N]; p3 = P[(i+2) % N] if (closed or i+2 < N) else P[-1]
        for s in range(k):
            t = s/k; out.append(.5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t**3))
    if not closed: out.append(P[-1])
    return [(q.x, q.y) for q in out] if dim == 2 else [tuple(q) for q in out]
def offset2d(pts, d):
    """Inward offset of a CCW polygon by d (mitred)."""
    out = []; n = len(pts)
    for i in range(n):
        a, b, c = V(pts[i-1]), V(pts[i]), V(pts[(i+1) % n])
        e1 = (b-a).normalized(); e2 = (c-b).normalized(); n1 = V((-e1.y, e1.x)); n2 = V((-e2.y, e2.x))
        m = (n1+n2); m = m.normalized() if m.length > 1e-6 else n1; s = d/max(.3, m.dot(n1)); q = b+m*s; out.append((q.x, q.y))
    return out
def loft(name, rings, m, cap=True, angle=40):
    bm = bmesh.new(); R = [[bm.verts.new(p) for p in ring] for ring in rings]; n = len(rings[0])
    for a, b in zip(R, R[1:]):
        for i in range(n): j = (i+1) % n; bm.faces.new((a[i], a[j], b[j], b[i]))
    if cap:
        f0 = bm.faces.new(R[0][::-1]); f1 = bm.faces.new(R[-1]); bmesh.ops.triangulate(bm, faces=[f0, f1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); return smooth(link(me, name, m), angle)
def lathe_closed(name, prof, m, n=48, loc=(0, 0, 0), angle=40):
    """Revolve a CLOSED (r, z) cross-section about Z (rings, hoops, rims)."""
    rings = [[(r*math.cos(TAU*i/n), r*math.sin(TAU*i/n), z) for i in range(n)] for r, z in prof]
    bm = bmesh.new(); R = [[bm.verts.new(p) for p in ring] for ring in rings]; L = len(R)
    for k in range(L):
        a, b = R[k], R[(k+1) % L]
        for i in range(n): j = (i+1) % n; bm.faces.new((a[i], a[j], b[j], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = link(me, name, m); xform(o, loc); return smooth(o, angle)
def rot_about(o, pivot, axis, deg):
    P = V(pivot); o.data.transform(Matrix.Translation(P) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-P)); o.data.update(); return o
def move(o, d): o.data.transform(Matrix.Translation(V(d))); o.data.update(); return o
def tris(objs): return sum(len(p.vertices)-2 for o in objs for p in o.data.polygons)
def decimate_to(o, n):
    t = tris([o])
    if t > n:
        d = o.modifiers.new('d', 'DECIMATE'); d.ratio = n/t; apply_mods(o)
    return o
def ball(name, r, m, loc, u=10, v=7): return sphere(name, r, m, loc, u=u, v=v)
def bbox(objs):
    P = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
    return V((min(p.x for p in P), min(p.y for p in P), min(p.z for p in P))), V((max(p.x for p in P), max(p.y for p in P), max(p.z for p in P)))
def scallops(name, pts, z_top, h, depth, per, thick, m2):
    """Hanging scalloped valance along a closed CCW 2D path; alternates the two materials per scallop."""
    n = len(pts); bm = bmesh.new(); rings = []
    for i, p in enumerate(pts):
        a = V((*pts[i-1], 0)); b = V((*pts[(i+1) % n], 0)); t = (b-a).normalized(); nr = V((t.y, -t.x, 0))
        u = (i % per)/per; zb = z_top-h-depth*math.sin(math.pi*u)**.8; P = V((*p, 0)); q = P-nr*thick
        rings.append([bm.verts.new((P.x, P.y, z_top)), bm.verts.new((P.x, P.y, zb)), bm.verts.new((q.x, q.y, zb)), bm.verts.new((q.x, q.y, z_top))])
    idx = []
    for i in range(n):
        A, B = rings[i], rings[(i+1) % n]
        for k in range(4):
            f = bm.faces.new((A[k], B[k], B[(k+1) % 4], A[(k+1) % 4])); idx.append(f)
            f.material_index = (i//per) % 2
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = link(me, name)
    for m in m2: o.data.materials.append(mat(m))
    return smooth(o, 30)
def ground(objs):
    lo, _ = bbox(objs)
    for o in objs: move(o, (0, 0, -lo.z))
    return objs
def bend(o, H, dx, dy, z0=0.0):
    for v in o.data.vertices:
        t = max(0., (v.co.z-z0)/H); v.co.x += dx*t*t; v.co.y += dy*t*t
    o.data.update(); return o
def surface_points(o, origin, dirs):
    from mathutils.bvhtree import BVHTree
    me = o.data; tree = BVHTree.FromPolygons([v.co.copy() for v in me.vertices], [tuple(p.vertices) for p in me.polygons])
    out = []
    for d in dirs:
        hit = tree.ray_cast(V(origin), V(d).normalized(), 50)
        if hit[0] is not None:
            n = hit[1] if hit[1].dot(V(d)) > 0 else -hit[1]; out.append((hit[0], n))
    return out
def fib_dirs(n):
    out = []
    for i in range(n):
        z = 1-2*(i+.5)/n; r = math.sqrt(max(0, 1-z*z)); a = i*2.399963; out.append(V((r*math.cos(a), r*math.sin(a), z)))
    return out
def oriented(o, n, loc):
    o.data.transform(V(n).to_track_quat('Z', 'Y').to_matrix().to_4x4()); move(o, loc); return o
def scale_dummy(objs):
    """1 m stand-in for Wick, preview only (never exported)."""
    lo, hi = bbox(objs); x, y, z = lo.x-.45, lo.y+.2, lo.z
    b = cyl('dummy', .2, .55, 'Fabric_Grey', loc=(x, y, z+.32), n=16); h = sphere('dummyH', .2, 'Glow_Warm', (x, y, z+.8), u=12, v=8)
    return [b, h]
def view_of(objs, d=(1.0, -1.55, .85), fill=1.0, lens=50, look_off=(0, 0, 0)):
    lo, hi = bbox(objs); c = (lo+hi)/2; r = (hi-lo).length/2
    vf = 2*math.atan(36*700/900/2/lens); dist = r/math.sin(vf/2)*fill*.9
    return tuple(c+V(d).normalized()*dist + V(look_off)), tuple(c+V(look_off))

PROPS = []
def prop(**kw):
    def deco(fn): PROPS.append((fn.__name__[2:], fn, kw)); return fn
    return deco

def run():
    only = [s for s in os.environ.get('ONLY', '').split(',') if s]
    os.makedirs(PREV, exist_ok=True)
    for name, fn, kw in PROPS:
        if only and name not in only: continue
        reset(); random.seed(7); objs = fn()
        for o in objs: uv_box(o, .5)
        bake_ao(objs, dist=kw.get('ao', .7), strength=kw.get('aos', .9))
        export(name, objs, sub=SUB)
        for o in objs:
            print(f'PART {name}: {o.name} origin={tuple(round(c, 3) for c in o.location)} tris={tris([o])}')
        lo, hi = bbox(objs); print(f'BBOX {name}: size={tuple(round(c, 2) for c in hi-lo)} min={tuple(round(c, 2) for c in lo)}')
        cam, look = view_of(objs, **kw.get('view', {}))
        if kw.get('dummy', True): scale_dummy(objs)
        preview(os.path.join(PREV, name+'.png'), cam=cam, look=look, lens=kw.get('view', {}).get('lens', 50), bg=BG)
    contact_sheet([os.path.join(PREV, n+'.png') for n, _, _ in PROPS], os.path.join(ROOT, 'build', 'art_preview', SUB+'.png'))

# ---------------------------------------------------------------- props
def shroom(H, capR, capH, sr, capm, spotm=None, nspots=0, gillm='Cw_GillGlow', bendxy=(0, 0), ngill=40, n=40, spot_r=(.1, .22), skirt=True, flat=1.0, x=0, y=0, seed=1):
    """One mushroom: bent stem with a skirt, lathe cap with lip, radial gills and spots. Returns list of objects."""
    random.seed(seed); parts = []
    st = lathe('stem', [(0, 0), (sr*1.35, 0), (sr*1.5, .07*H), (sr*1.25, .18*H), (sr*1.02, .34*H), (sr*.92, .6*H), (sr*.95, .85*H), (sr*1.12, H+.1), (0, H+.1)], 'Cw_Stem', n=24)
    paint(st, ['Cw_Stem', 'Cw_StemShade'], lambda c, nn: 1 if c.z < .12*H else 0); parts.append(st)
    if skirt:
        parts.append(lathe_closed('skirt', [(sr*.9, .74*H), (sr*1.75, .66*H), (sr*1.85, .62*H), (sr*1.7, .63*H), (sr*.92, .7*H)], 'Cw_Stem', n=24))
    for o in parts: bend(o, H, *bendxy)
    top = V((x+bendxy[0], y+bendxy[1], 0))
    uh = min(.22, capH*.28); lp = min(.06, capH*.08)
    cap = lathe('cap', [(0, H+uh), (sr*1.15, H+uh*.92), (capR*.82, H+lp), (capR*.95, H+lp*.5), (capR*1.0, H+capH*.22), (capR*.95, H+capH*.5*flat+capH*.08),
                        (capR*.78, H+capH*(.8 if flat > .9 else .9)), (capR*.45, H+capH*.97), (0, H+capH)], capm, n=n, angle=60)
    paint(cap, [capm, 'Cw_Gill'], lambda c, nn: 1 if nn.z < -.35 else 0)
    gl = []
    for i in range(ngill):
        a = TAU*i/ngill
        g = prism('gill', [(sr*1.15, H+uh*.9), (capR*.8, H+lp*1.1), (capR*.74, H+lp*.2-uh*.1), (sr*1.2, H+uh*.25)], min(.03, capR*.03), gillm, bv=0)
        g.data.transform(Matrix.Rotation(a, 4, 'Z')); gl.append(g)
    gills = join(gl, 'gills')
    sp = []
    if spotm and nspots:
        cands = [(V(q.center), V(q.normal)) for q in cap.data.polygons if q.normal.z > .12]; random.shuffle(cands); picked = []
        for c, nn in cands:
            r = random.uniform(*spot_r)
            if all((c-q).length > (r+rq)*1.3 for q, rq in picked): picked.append((c, r))
            if len(picked) >= nspots: break
        for p, r in picked:
            nn = next(n_ for c_, n_ in cands if c_ == p); s = sphere('spot', 1, spotm, (0, 0, 0), (r, r, r*.35), (0, 0, 0), 12, 6); sp.append(oriented(s, nn, p))
    cp = [cap, gills] + sp
    for o in cp: move(o, top)
    for o in parts: move(o, (x, y, 0))
    return parts + cp

def moss(name, elems, m='Cw_Moss', res=.05, tri=1200):
    return decimate_to(blob(name, elems, m, res=res, sm=4), tri)

def little_caps(center, count, hrange, seed, caps=('Cw_GlowCyan', 'Cw_GlowPink')):
    random.seed(seed); out = []
    for i in range(count):
        a = random.uniform(0, TAU); d = random.uniform(.0, .35); h = random.uniform(*hrange); cr = h*random.uniform(.35, .5)
        out += shroom(h, cr, cr*.85, h*.09, caps[i % len(caps)], gillm='Cw_GillGlow', bendxy=(math.cos(a)*h*.25, math.sin(a)*h*.25), ngill=10, n=14, skirt=False,
                      x=center[0]+math.cos(a)*d, y=center[1]+math.sin(a)*d, seed=seed+i)
    for o in out: move(o, (0, 0, center[2]))
    return out

@prop(view=dict(fill=.95))
def p_mushroom_a():
    """5 m violet cap on a 4 m stem, glowing gills and spots; bouncy cap."""
    p = shroom(4.0, 2.5, 1.3, .55, 'Cw_CapViolet', 'Cw_GlowCyan', 22, bendxy=(.35, .2), ngill=56, n=56, spot_r=(.12, .28), seed=3)
    p.append(moss('moss', [('ell', (0, 0, .05), (1.25, 1.1, .3)), ('ell', (.7, .3, .1), (.5, .5, .3)), ('ell', (-.6, -.5, .08), (.55, .45, .25)), ('ell', (.2, -.8, .05), (.45, .4, .2))], res=.05))
    p += little_caps((-.95, -.55, .2), 3, (.3, .6), 11)
    p += little_caps((.95, .5, .25), 2, (.25, .45), 21)
    return [join(ground(p), 'mushroom_a')]

@prop(view=dict(fill=.92))
def p_mushroom_b():
    """Cluster of three mushrooms on a mossy root, tallest 5 m."""
    p = shroom(3.95, 1.65, 1.0, .38, 'Cw_CapPink', 'Cw_Spot', 16, bendxy=(-.35, .2), ngill=40, n=40, spot_r=(.08, .18), x=-.3, y=.2, seed=4)
    p += shroom(2.7, 1.35, .75, .32, 'Cw_CapTan', 'Cw_GlowLime', 12, bendxy=(.7, -.2), ngill=36, n=36, spot_r=(.06, .12), flat=.6, x=.45, y=-.15, seed=5)
    p += shroom(1.6, .95, .7, .24, 'Cw_CapViolet', 'Cw_GlowCyan', 10, bendxy=(-.2, -.75), ngill=28, n=32, spot_r=(.06, .12), x=-.35, y=-.45, seed=6)
    p.append(moss('root', [('ell', (0, 0, .05), (1.2, 1.0, .35)), ('ell', (.6, -.3, .08), (.6, .5, .3)), ('ell', (-.6, .4, .08), (.55, .55, .3)), ('ell', (-.4, -.7, .05), (.5, .4, .25))], res=.05))
    p += little_caps((.75, .55, .25), 3, (.25, .5), 31)
    return [join(ground(p), 'mushroom_b')]

@prop(view=dict(fill=.95))
def p_toadstool():
    """3 m red toadstool with raised white warts; bouncy."""
    p = shroom(1.75, 1.5, 1.15, .42, 'Cw_CapRed', 'Cw_Spot', 20, gillm='Cw_Gill', bendxy=(.12, -.08), ngill=44, n=48, spot_r=(.14, .26), seed=8)
    p.append(moss('tuft', [('ell', (0, 0, .03), (.95, .85, .2)), ('ell', (.45, -.3, .06), (.4, .35, .2)), ('ell', (-.5, .3, .06), (.4, .35, .18))], m='Cw_MossDark', res=.04, tri=800))
    p += little_caps((.75, -.45, .12), 2, (.2, .35), 41)
    return [join(ground(p), 'toadstool')]

def pad_mesh(R, notch, thick, curl, M=72, K=9, a_off=0):
    a0 = notch/2+a_off; a1 = TAU-notch/2+a_off; bm = bmesh.new(); top, bot = [], []
    for i in range(K+1):
        r = .02+(R-.02)*i/K; rt, rb = [], []
        for j in range(M+1):
            a = a0+(a1-a0)*j/M; w = (r/R)**5*curl + .03*math.sin(a*7)*(r/R)**3
            rt.append(bm.verts.new((r*math.cos(a), r*math.sin(a), thick+w))); rb.append(bm.verts.new((r*math.cos(a)*.985, r*math.sin(a)*.985, w*.8)))
        top.append(rt); bot.append(rb)
    F = []
    for i in range(K):
        for j in range(M):
            F.append((bm.faces.new((top[i][j], top[i][j+1], top[i+1][j+1], top[i+1][j])), 'top', j))
            F.append((bm.faces.new((bot[i][j], bot[i+1][j], bot[i+1][j+1], bot[i][j+1])), 'bot', j))
    for j in range(M): F.append((bm.faces.new((top[K][j], top[K][j+1], bot[K][j+1], bot[K][j])), 'edge', j))
    for i in range(K):
        F.append((bm.faces.new((top[i][0], top[i+1][0], bot[i+1][0], bot[i][0])), 'edge', 0))
        F.append((bm.faces.new((top[i][M], bot[i][M], bot[i+1][M], top[i+1][M])), 'edge', 0))
    F.append((bm.faces.new([top[0][j] for j in range(M+1)] + [bot[0][j] for j in range(M, -1, -1)]), 'edge', 0))
    for f, kind, j in F: f.material_index = {'top': 0 if (j//4) % 2 else 1, 'bot': 2, 'edge': 1}[kind]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new('pad'); bm.to_mesh(me); bm.free(); o = link(me, 'pad')
    for m in ('Cw_LilyGreen', 'Cw_LilyDark', 'Cw_LilyUnder'): o.data.materials.append(mat(m))
    return smooth(o, 50)

@prop(view=dict(d=(1.0, -1.5, 1.25), fill=.9))
def p_lily_pad():
    """3.5 m lily pad with glowing veins and a water lily; sinks."""
    R, th, curl = 1.75, .12, .22; p = [pad_mesh(R, math.radians(26), th, curl, a_off=-math.pi/2)]
    def zt(r, a): return th+(r/R)**5*curl+.03*math.sin(a*7)*(r/R)**3
    for k in range(13):
        a = -math.pi/2+math.radians(20)+k*(TAU-math.radians(40))/12
        pts = [(r*math.cos(a+.05*math.sin(r*2)), r*math.sin(a+.05*math.sin(r*2)), zt(r, a)+.006) for r in [.12+i*(R-.3)/10 for i in range(11)]]
        p.append(tube('vein', pts, .028, 'Cw_VeinGlow', n=5, radii=[.035-.02*i/10 for i in range(11)]))
    p.append(cyl('hub', .14, .04, 'Cw_VeinGlow', loc=(0, 0, th+.01), n=16))
    fx, fy = .55, .55; fz = zt(.78, math.pi/4)
    for ring, (cnt, L, tilt, m, sc) in enumerate(((9, .42, 12, 'Cw_Lotus', 1.0), (8, .34, 38, 'Cw_Lotus', .9), (6, .24, 62, 'Cw_LotusDeep', .8))):
        for i in range(cnt):
            a = TAU*i/cnt+ring*.35
            pt = sphere('petal', 1, m, (L*.55, 0, 0), (L*.55, .11*sc, .035), (0, 0, 0), 12, 6)
            for v in pt.data.vertices: v.co.z += .5*(v.co.x/L)**2*L*.6
            pt.data.transform(Matrix.Rotation(math.radians(-tilt), 4, 'Y')); pt.data.transform(Matrix.Rotation(a, 4, 'Z')); move(pt, (fx, fy, fz+.05+ring*.03)); p.append(pt)
    p.append(cyl('pod', .11, .12, 'Enamel_Mustard', loc=(fx, fy, fz+.15), n=16))
    for i in range(14):
        a = TAU*i/14; p.append(tube('stamen', [(fx+.1*math.cos(a), fy+.1*math.sin(a), fz+.12), (fx+.17*math.cos(a), fy+.17*math.sin(a), fz+.3)], .013, 'Glow_Amber', n=4))
        p.append(ball('anther', .025, 'Glow_Amber', (fx+.17*math.cos(a), fy+.17*math.sin(a), fz+.31), 6, 4))
    for (dx, dy, r) in ((-.7, .2, .09), (-.35, -.8, .06), (.9, -.55, .07)):
        p.append(sphere('drop', r, 'Glass', (dx, dy, zt(math.hypot(dx, dy), 0)+r*.55), (1, 1, .7), (0, 0, 0), 12, 8))
    return [join(ground(p), 'lily_pad')]

@prop(view=dict(fill=.95), aos=.6)
def p_dandelion():
    """2.5 m dandelion clock: solid seed core with glowing pappus fluff on a short stalk."""
    p = []; C = V((0, 0, 1.38)); rc = .5
    p.append(tube('stalk', [(0, 0, 0), (.04, .02, .4), (.02, -.02, .8), (0, 0, 1.0)], .09, 'Cw_Fern', n=10, radii=[.1, .09, .085, .1], smooth_pts=4))
    for i in range(12):
        a = TAU*i/12; p.append(tube('sepal', [(.12*math.cos(a), .12*math.sin(a), 1.02), (.3*math.cos(a), .3*math.sin(a), .98), (.36*math.cos(a), .36*math.sin(a), .8)], .035, 'Cw_FernDark', n=5, radii=[.05, .035, .01], smooth_pts=3))
    core = sphere('core', rc, 'Cw_SeedCore', tuple(C), (1, 1, .9), (0, 0, 0), 24, 14); p.append(core)
    seeds, fluff = [], []; i_ = 0
    for d in fib_dirs(112):
        if d.z < -.72: continue
        L = .62 if d.z < .7 else .62-.5*(d.z-.7)/.3
        a = C+V((d.x*rc, d.y*rc, d.z*rc*.9)); b = a+d*L
        seeds.append(tube('beak', [tuple(a-d*.05), tuple(b)], .011, 'Cw_SeedStalk', n=3))
        seeds.append(ball('achene', .035, 'Cw_ShellDark', tuple(a+d*.02), 6, 4))
        q = d.to_track_quat('Z', 'Y').to_matrix(); sp_ = []
        for k in range(8):
            a = TAU*k/8+i_*.7; e = V((math.cos(a)*.17, math.sin(a)*.17, .07)); fluff.append(tube('spoke', [tuple(b), tuple(b+q@(e*.55)+q@V((0, 0, .02))), tuple(b+q@e)], .007, 'Cw_SeedFluff', n=3))
        fluff.append(ball('tip', .02, 'Cw_SeedFluff', tuple(b), 4, 3))
        i_ += 1
    p += [join(seeds, 'seeds'), join(fluff, 'fluff')]
    return [join(ground(p), 'dandelion')]

def shell_mesh(R1=1.5, turns=3.4, g=2.0, k=.37, n=28, per_turn=34, lean=.28):
    b = math.log(g)/TAU; th1 = -math.pi/2; th0 = th1-turns*TAU; N = int(turns*per_turn)
    bm = bmesh.new(); rings = []; centres = []
    for i in range(N+1):
        th = th0+(th1-th0)*i/N; Rr = R1*math.exp(b*(th-th1)); r = k*Rr
        if i > N-3: r *= 1.0+.12*(i-(N-3))/3
        c = V((Rr*math.cos(th), -lean*Rr, Rr*math.sin(th))); centres.append(c)
    for i, c in enumerate(centres):
        t = (centres[min(i+1, N)]-centres[max(i-1, 0)]).normalized(); ax = V((0, 1, 0)); nx = t.cross(ax).normalized(); ny = nx.cross(t).normalized()
        th = th0+(th1-th0)*i/N; Rr = R1*math.exp(b*(th-th1)); r = k*Rr*(1.0+.12*max(0, i-(N-3))/3)
        rings.append([bm.verts.new(c+(nx*math.cos(TAU*j/n)+ny*math.sin(TAU*j/n)*1.4)*r) for j in range(n)])
    for i in range(N):
        for j in range(n):
            f = bm.faces.new((rings[i][j], rings[i][(j+1) % n], rings[i+1][(j+1) % n], rings[i+1][j]))
            band = (j in (5, 6, 7)) or (j in (20, 21))
            f.material_index = 4 if i >= N-3 else (1 if band or (i % 9 in (0,)) else 0)
    f0 = bm.faces.new(rings[0][::-1]); f0.material_index = 1
    f1 = bm.faces.new(rings[N]); f1.material_index = 3
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new('shell'); bm.to_mesh(me); bm.free(); o = link(me, 'shell')
    for m in ('Cw_Shell', 'Cw_ShellDark', 'Cw_ShellLip', 'Cw_ShellInner', 'Cw_ShellLip'): o.data.materials.append(mat(m))
    return smooth(o, 60), centres[-1]

@prop(view=dict(d=(-.6, -1.6, .8), fill=.95))
def p_snail_shell():
    """4 m spiral snail shell, glossy banded, with moss and glowcaps on top."""
    sh, mouth = shell_mesh(); p = [sh]
    lo, hi = bbox([sh]); topz = hi.z
    p.append(moss('moss', [('ell', (-.3, -.2, topz-.08), (.7, .55, .18)), ('ell', (.25, -.1, topz-.15), (.45, .4, .15))], res=.04, tri=700))
    p += little_caps((-.35, -.25, topz-.05), 3, (.25, .5), 51)
    p += little_caps((1.6, -.3, .1), 2, (.3, .5), 61)
    return [join(ground(p), 'snail_shell')]

@prop(view=dict(fill=.95))
def p_glowcap():
    """1 m cluster of glowing mushrooms on a moss mound."""
    p = [moss('mound', [('ell', (0, 0, .05), (.55, .45, .18)), ('ell', (.25, .15, .1), (.3, .28, .14))], res=.025, tri=600)]
    random.seed(5)
    for i, (x, y, h, m) in enumerate(((0, 0, .85, 'Cw_GlowCyan'), (.28, .12, .6, 'Cw_GlowPink'), (-.25, .18, .5, 'Cw_GlowCyan'), (.15, -.25, .42, 'Cw_GlowLime'), (-.2, -.2, .32, 'Cw_GlowPink'), (.38, -.12, .25, 'Cw_GlowCyan'))):
        a = math.atan2(y, x) if (x or y) else 0
        p += shroom(h, h*.42, h*.38, h*.075, m, 'Cw_CapViolet', 6, spot_r=(h*.04, h*.07), bendxy=(math.cos(a)*h*.22, math.sin(a)*h*.22), ngill=16, n=24, skirt=False, x=x, y=y, seed=70+i)
    return [join(ground(p), 'glowcap')]

def frond(phi, height, reach, curl, leaf_m, seed, fiddle=False):
    random.seed(seed); pts = []
    if fiddle:
        for i in range(14):
            s = i/13; pts.append((reach*.15*s, 0, .15+height*s))
        cx, cz, r0 = reach*.15+.22, .15+height, .22
        for i in range(1, 24):
            t = i/23; a = math.pi-t*TAU*1.25; r = r0*(1-.8*t); pts.append((cx+r*math.cos(a), 0, cz+r*math.sin(a)))
    else:
        for i in range(24):
            s = i/23; u = reach*s; v = .15+height*math.sin(s*math.pi*.62)-curl*s**4; pts.append((u, 0, v))
        cx, cz = pts[-1][0], pts[-1][2]
        for i in range(1, 5):
            t = i/4; pts.append((cx+.12*t, 0, cz-.18*t*t))
    P = [V(q) for q in pts]; o = [tube('rachis', pts, .05, leaf_m, n=6, radii=[.06-.045*i/len(pts) for i in range(len(pts))])]
    if fiddle:
        o.append(ball('bud', .07, 'Cw_GlowLime', tuple(P[-1]), 8, 5))
        for i in range(4, 13, 2):
            for s in (1, -1):
                q = P[i]; o.append(oriented(sphere('cur', 1, leaf_m, (0, 0, 0), (.05, .05, .12), (0, 0, 0), 8, 4), V((0, s*.6, .8)), q))
    else:
        for i in range(3, 25):
            s = i/25; L = .62*math.sin(math.pi*min(1, s*1.1))+.08; q = P[i]; t = (P[i+1]-P[i-1]).normalized()
            for side in (1, -1):
                d = (t.cross(V((0, 0, 1)))*side).normalized(); d = (d+V((0, 0, -.25))+t*.35).normalized()
                lf = sphere('leaf', 1, leaf_m, (L*.5, 0, 0), (L*.5, .12, .018), (0, 0, 0), 8, 4)
                lf.data.transform(V(d).to_track_quat('X', 'Z').to_matrix().to_4x4()); move(lf, q); o.append(lf)
            if i % 4 == 0: o.append(ball('sori', .03, 'Cw_GlowLime', tuple(q+V((0, 0, .03))), 6, 4))
    f = join(o, 'frond'); f.data.transform(Matrix.Rotation(phi, 4, 'Z')); return f

@prop(view=dict(fill=.95))
def p_fern():
    """3 m curled fern: arching fronds plus two glowing fiddleheads."""
    p = [moss('clump', [('ell', (0, 0, .1), (.45, .4, .25)), ('ell', (.2, .1, .15), (.3, .3, .2))], m='Cw_MossDark', res=.03, tri=600)]
    for i, (phi, h, r, c) in enumerate(((0, 2.4, 1.6, .9), (1.25, 2.6, 1.4, .8), (2.4, 2.2, 1.7, 1.0), (3.6, 2.5, 1.5, .9), (4.9, 2.3, 1.6, .9))):
        p.append(frond(phi, h, r, c, 'Cw_Fern' if i % 2 else 'Cw_FernDark', 80+i))
    p.append(frond(.6, 2.6, 1, 0, 'Cw_Fern', 90, fiddle=True)); p.append(frond(3.0, 2.2, 1, 0, 'Cw_FernDark', 91, fiddle=True))
    return [join(ground(p), 'fern')]

@prop(view=dict(d=(1.0, -1.6, .9), fill=.9), ao=1.4, aos=.7)
def p_cloud_puff():
    """6 m soft cloud lump with a broad flattish top (toon-banded lilac shading)."""
    E = [('ell', (0, 0, 1.0), (2.4, 1.8, .85)), ('ell', (1.7, .3, .95), (1.3, 1.2, .8)), ('ell', (-1.8, -.2, .9), (1.2, 1.15, .75)),
         ('ell', (.5, -1.2, .8), (1.3, .9, .7)), ('ell', (-.7, 1.1, .85), (1.4, 1.0, .75)), ('ell', (.9, 1.2, .75), (.9, .8, .6)),
         ('ell', (-1.0, -1.1, .7), (1.0, .8, .6)), ('ell', (0, 0, .45), (1.9, 1.4, .5)), ('ell', (2.5, -.5, .8), (.6, .6, .55)), ('ell', (-2.6, .5, .75), (.6, .6, .5)),
         ('ell', (.2, -1.7, .75), (.6, .5, .5)), ('ell', (1.3, -.9, 1.2), (.9, .8, .65)), ('ell', (-1.2, .5, 1.3), (1.0, .9, .6))]
    o = blob('cloud', E, 'Cw_Cloud', res=.105, sm=8)
    zt = 1.75
    for v in o.data.vertices:
        if v.co.z > zt: v.co.z = zt+(v.co.z-zt)*.35
    decimate_to(o, 13000)
    bm = bmesh.new(); bm.from_mesh(o.data)
    for z in (.55, 1.45):
        g = bm.verts[:]+bm.edges[:]+bm.faces[:]; bmesh.ops.bisect_plane(bm, geom=g, plane_co=(0, 0, z), plane_no=(0, 0, 1))
    bm.to_mesh(o.data); bm.free(); smooth(o, 180)
    paint(o, ['Cw_Cloud', 'Cw_CloudLilac', 'Cw_CloudShade'], lambda c, n: 0 if c.z > 1.45 else (2 if c.z < .55 else 1))
    o.name = 'cloud_puff'; o.data.name = 'cloud_puff'
    return ground([o])

if __name__ == '__main__':
    run()
