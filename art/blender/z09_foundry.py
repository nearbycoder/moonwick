"""Moonwick z09_foundry: Thunderhead Foundry props (storm grey-blue, black iron, copper, hot orange glow).
Build: blender -b --factory-startup -P art/blender/z09_foundry.py   (ONLY=anvil,chain_hang to rebuild some)"""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from common import *
import bmesh, math, random
from mathutils import Vector, Matrix

SUB = 'z09_foundry'
PREV = os.path.join(ROOT, 'build', 'art_preview', SUB)
V = Vector
BG = '#4A5468'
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
def rivet(name, loc, r=.045, h=.035, m='Fd_Iron', axis=(0, 0, 1)):
    o = cyl(name, r, h, m, loc=(0, 0, h/2), n=8, r2=r*.6, bv=0); return oriented(o, V(axis), V(loc))
def rrect3(w, d, r, z, n=3, cx=0, cy=0): return [(x, y, z) for x, y in rrect(w, d, r, n, cx, cy)]
def sweep(name, path, section, m, closed=False, up=(0, 0, 1)):
    """Sweep a 2D section [(u, v)] along a 3D path; u = sideways (path x up), v = up. Returns object + ring count."""
    P = [V(p) for p in path]; bm = bmesh.new(); rings = []; U = V(up); n = len(section)
    for i, p in enumerate(P):
        a = P[i-1] if (closed or i > 0) else p; b = P[(i+1) % len(P)] if (closed or i < len(P)-1) else p
        t = (b-a).normalized(); side = t.cross(U).normalized(); vv = side.cross(t).normalized()
        rings.append([bm.verts.new(p+side*u+vv*v) for u, v in section])
    L = len(rings)
    for i in range(L if closed else L-1):
        for k in range(n):
            f = bm.faces.new((rings[i][k], rings[i][(k+1) % n], rings[(i+1) % L][(k+1) % n], rings[(i+1) % L][k])); f.material_index = 0
    if not closed:
        bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = link(me, name, m); return smooth(o, 45)

@prop(view=dict(d=(1.1, -1.6, .8)))
def p_anvil():
    """3 m blacksmith's anvil on an iron-banded oak stump, a glowing billet on the face."""
    random.seed(2); p = []
    prof = [(0, 0), (.98, 0), (.97, .06), (.9, .18), (.88, .5), (.9, .8), (.92, .93), (.8, .95), (.6, .95), (.4, .95), (.2, .95), (0, .95)]
    st = lathe('stump', prof, 'Fd_Wood', n=32)
    for v in st.data.vertices:
        r = math.hypot(v.co.x, v.co.y)
        if r > .5 and v.co.z < .94:
            a = math.atan2(v.co.y, v.co.x); k = 1+.035*math.sin(a*5+1)+.025*math.sin(a*11)
            v.co.x *= k; v.co.y *= k
    paint(st, ['Fd_Wood', 'Fd_WoodEnd', 'Wood'], lambda c, n: (1 + int(rad(c)*5) % 2) if n.z > .8 else 0); p.append(st)
    for z in (.28, .72):
        p.append(lathe_closed('band', [(.93, z-.06), (.97, z-.06), (.97, z+.06), (.93, z+.06)], 'Fd_Iron', n=32))
        for i in range(10):
            a = TAU*i/10; p.append(rivet('rv', (math.cos(a)*.97, math.sin(a)*.97, z), .03, .025, 'Fd_Iron', (math.cos(a), math.sin(a), 0)))
    secs = [(1.5, 1.1, .95), (1.4, 1.0, 1.08), (.95, .68, 1.22), (.66, .48, 1.45), (.62, .46, 1.6), (.9, .6, 1.8), (1.55, .72, 1.92)]
    body = loft('body', [rrect3(w, d, min(w, d)*.18, z) for w, d, z in secs], 'Fd_Iron', angle=50)
    for ax in ('X', 'Y'):
        c = cyl('arch', .26, 3, 'Fd_Iron', loc=(0, 0, .95), rot=(90, 0, 0) if ax == 'X' else (0, 90, 0), n=20, bv=0)
        if ax == 'X': c.data.transform(Matrix.Diagonal((1.6, 1, 1, 1)))
        boolean(body, c)
    p.append(body)
    p.append(box('top', (1.9, .76, .34), 'Fd_Iron', loc=(0, 0, 2.06), bv=.05, seg=2))
    p.append(box('face', (1.8, .7, .05), 'Fd_SteelFace', loc=(.02, 0, 2.24), bv=.02, seg=2))
    p.append(box('step', (.32, .6, .26), 'Fd_Iron', loc=(-1.08, 0, 2.0), bv=.04, seg=2))
    p.append(box('stepF', (.3, .56, .03), 'Fd_SteelFace', loc=(-1.08, 0, 2.13), bv=.01, seg=1))
    hp = [(-1.2, 0, 2.03), (-1.5, 0, 2.02), (-1.8, 0, 1.98), (-2.05, 0, 1.9)]
    p.append(tube('horn', hp, .3, 'Fd_Iron', n=16, radii=[.3, .22, .12, .035], smooth_pts=5))
    heel = box('heel', (.5, .55, .3), 'Fd_Iron', loc=(1.18, 0, 2.08), bv=.04, seg=2)
    boolean(heel, box('hardy', (.14, .14, .5), 'Fd_Iron', loc=(1.2, -.08, 2.2), bv=0)); boolean(heel, cyl('pritchel', .045, .5, 'Fd_Iron', loc=(1.25, .15, 2.2), n=10, bv=0))
    p.append(heel); p.append(box('heelF', (.08, .55, .05), 'Fd_SteelFace', loc=(.97, 0, 2.24), bv=.015, seg=1))
    p.append(box('billet', (.75, .14, .12), 'Fd_Molten', loc=(.25, .12, 2.33), rot=(0, 0, 14), bv=.03, seg=2))
    p.append(box('billetT', (.25, .145, .125), 'Fd_MoltenHot', loc=(.55, .2, 2.33), rot=(0, 0, 14), bv=.03, seg=2))
    for s in (1, -1):
        p.append(tube('tong', [(-.6, -.92+s*.03, .02), (-.5, -.95+s*.05, .6), (-.35, -.98+s*.02, 1.25)], .03, 'Fd_Iron', n=6, smooth_pts=3))
    p.append(cyl('tongPin', .05, .12, 'Fd_Iron', loc=(-.5, -.95, .6), rot=(90, 0, 0), n=8))
    p.append(box('tongJaw', (.1, .12, .2), 'Fd_HotIron', loc=(-.35, -.98, 1.3), bv=.02, seg=1))
    return [join(ground(p), 'anvil')]

@prop(view=dict(d=(1.2, -1.6, .25), fill=1.3))
def p_chain_hang():
    """8 m hanging chain with a crane hook. Origin = top attachment (the eye lug), chain hangs down -Z."""
    p = []
    p.append(box('plate', (.9, .9, .12), 'Fd_IronBlue', loc=(0, 0, .3), bv=.03, seg=2))
    for sx in (1, -1):
        for sy in (1, -1): p.append(cyl('bolt', .06, .08, 'Steel', loc=(sx*.33, sy*.33, .39), n=6, bv=.008))
    p.append(box('lugBlock', (.18, .3, .2), 'Fd_IronBlue', loc=(0, 0, .16), bv=.03, seg=2))
    p.append(torus('lug', .14, .06, 'Fd_Iron', (0, 0, 0), (90, 0, 0), n=20, k=8))
    a, b, rw = .25, .19, .075; pitch = 2*a+2*(b-rw)-.02
    def link(i, zc, m):
        pts = []
        for k in range(9): t = math.pi*k/8; pts.append((b*math.cos(t), 0, zc+a+b*math.sin(t)))
        for k in range(9): t = math.pi+math.pi*k/8; pts.append((b*math.cos(t), 0, zc-a+b*math.sin(t)))
        o = tube('link', pts, rw, m, n=10, closed=True)
        if i % 2 == 0: o.data.transform(Matrix.Translation((0, 0, zc)) @ Matrix.Rotation(math.pi/2, 4, 'Z') @ Matrix.Translation((0, 0, -zc)))
        return o
    z0 = -.14-(a+b-rw); NL = 8
    for i in range(NL):
        m = 'Fd_Rust' if i in (2, 5) else ('Fd_Hazard' if i == NL-1 else 'Fd_Iron')
        p.append(link(i, z0-i*pitch, m))
    zl = z0-(NL-1)*pitch-(a+b-rw)
    p.append(torus('swRing', .16, .06, 'Fd_Iron', (0, 0, zl-.08), (0, 90, 0) if (NL-1) % 2 else (90, 0, 0), n=20, k=8))
    p.append(lathe('swivel', [(0, zl-.2), (.12, zl-.2), (.2, zl-.25), (.22, zl-.45), (.16, zl-.52), (.09, zl-.55), (0, zl-.55)], 'Fd_IronBlue', n=20))
    p.append(cyl('nut', .13, .1, 'Steel', loc=(0, 0, zl-.6), n=6, bv=.01))
    s0 = zl-.62; C = V((.55, 0, s0-.85)); R = .58; pts = [(0, 0, s0), (0, 0, s0-.4)]
    for k in range(1, 15):
        t = math.pi+(math.pi*1.12)*k/14; pts.append((C.x+R*math.cos(t), 0, C.z+R*math.sin(t)))
    rad_ = [.16, .18] + [.19+.1*math.sin(math.pi*min(1, k/10)) if k < 11 else .23-.04*(k-10) for k in range(1, 15)]
    hook = tube('hook', pts, .15, 'Fd_Hazard', n=14, radii=rad_, smooth_pts=3)
    paint(hook, ['Fd_Hazard', 'Fd_Iron'], lambda c, n: int((c.x-c.z)*3.2) % 2); p.append(hook)
    p.append(tube('latch', [(.12, 0, s0-.32), (1.02, 0, s0-.6)], .035, 'Steel', n=6))
    return [join(p, 'chain_hang')]

@prop(view=dict(d=(1.1, -1.6, .6), fill=1.1))
def p_lightning_rod():
    """5 m lightning rod: riveted iron plinth, glass insulator stacks, copper coils, spiked crown."""
    p = []
    base = lathe('base', [(0, 0), (1.2, 0), (1.2, .16), (1.08, .2), (1.08, .4), (.82, .44), (.72, .6), (.42, .68), (.3, .8), (0, .8)], 'Fd_Iron', n=48)
    paint(base, ['Fd_Iron', 'Fd_Hazard', 'Fd_IronBlue'], lambda c, n: (1 if int(ang(c)/TAU*48+1e-4) % 4 < 2 else 0) if (abs(n.z) < .4 and .2 < c.z < .4) else (2 if n.z > .6 and c.z > .4 else 0)); p.append(base)
    for i in range(16):
        a = TAU*(i+.5)/16; p.append(cyl('bolt', .05, .06, 'Steel', loc=(math.cos(a)*1.0, math.sin(a)*1.0, .19), n=6, bv=.008))
    p.append(cyl('rod', .085, 4.0, 'Copper', loc=(0, 0, 2.75), n=16))
    for z in (1.0, 4.4): p.append(cyl('collar', .14, .12, 'Fd_Iron', loc=(0, 0, z), n=16, bv=.015))
    for z0 in (1.2, 2.45, 3.65):
        pr = []
        for k in range(4):
            zz = z0+k*.16; pr += [(.1, zz), (.36, zz+.03), (.37, zz+.06), (.16, zz+.1)]
        pr = [(0, z0-.05), (.13, z0-.05)] + pr + [(.13, z0+.7), (0, z0+.7)]
        p.append(lathe('insul', pr, 'Fd_Insulator', n=24, angle=35))
        p.append(cyl('cap', .17, .08, 'Steel', loc=(0, 0, z0-.06), n=16, bv=.012)); p.append(cyl('cap', .17, .08, 'Steel', loc=(0, 0, z0+.72), n=16, bv=.012))
    for za, zb in ((1.95, 2.4), (3.15, 3.6)):
        pts = [(.17*math.cos(t*TAU*5), .17*math.sin(t*TAU*5), za+(zb-za)*t) for t in [i/70 for i in range(71)]]
        p.append(tube('coil', pts, .03, 'Copper', n=6))
    p.append(lathe('crownBase', [(0, 4.5), (.2, 4.5), (.26, 4.58), (.22, 4.66), (0, 4.7)], 'Fd_CopperDark', n=20))
    p.append(ball('orb', .2, 'Copper', (0, 0, 4.75), 16, 10))
    p.append(cyl('spike', .05, .5, 'Chrome', loc=(0, 0, 5.15), n=10, r2=.005, bv=0))
    for i in range(5):
        a = TAU*i/5; d = V((math.cos(a)*.5, math.sin(a)*.5, 1)).normalized()
        p.append(oriented(cyl('spk', .035, .32, 'Chrome', loc=(0, 0, .16), n=8, r2=.004, bv=0), d, V((0, 0, 4.75))+d*.17))
    p.append(tube('ground', [(.09, 0, 1.6), (.3, 0, 1.3), (.55, .1, .85), (.75, .2, .55), (.85, .25, .48)], .045, 'Copper', n=8, smooth_pts=4))
    p.append(box('clamp', (.2, .2, .1), 'Fd_Iron', loc=(.85, .25, .48), bv=.02, seg=1))
    p.append(lathe('lamp', [(0, .44), (.12, .44), (.12, .5), (.1, .58), (.05, .62), (0, .63)], 'Fd_Lightning', loc=(-.6, -.55, 0), n=14))
    p.append(lathe('lampCage', [(.135, .43), (.15, .43), (.15, .5), (.135, .5)], 'Fd_Iron', loc=(-.6, -.55, 0), n=14))
    return [join(p, 'lightning_rod')]

@prop(view=dict(d=(.9, -1.6, .8), fill=.9))
def p_girder():
    """10 m riveted steel I-beam with stiffeners, splice plates and hazard stripes."""
    p = []; L = 10
    p.append(box('flangeT', (L, .9, .1), 'Fd_IronBlue', loc=(0, 0, .85), bv=.02, seg=2))
    p.append(box('flangeB', (L, .9, .1), 'Fd_IronBlue', loc=(0, 0, .05), bv=.02, seg=2))
    p.append(box('web', (L, .1, .72), 'Fd_IronBlue', loc=(0, 0, .45), bv=.01, seg=1))
    for k in range(-3, 4):
        x = k*1.3
        for s in (1, -1): p.append(box('stiff', (.08, .38, .7), 'Fd_IronBlue', loc=(x, s*.24, .45), bv=.01, seg=1))
    for sx in (1, -1):
        for s in (1, -1):
            p.append(box('splice', (.7, .04, .62), 'Fd_Rust', loc=(sx*(L/2-.4), s*.07, .45), bv=.01, seg=1))
            for i in range(3):
                for j in range(2): p.append(rivet('rv', (sx*(L/2-.6)+sx*j*.35, s*.09, .25+i*.2), .04, .03, 'Fd_Iron', (0, s, 0)))
            for i in range(6):  # hazard chevrons on the web near the ends
                x0 = sx*(L/2-1.3)-sx*i*.16
                hz = prism('hz', [(-.05, -.3), (.05, -.3), (.13, .3), (.03, .3)], .012, 'Fd_Hazard' if i % 2 == 0 else 'Fd_Iron', bv=0)
                hz.data.transform(Matrix.Translation((x0, s*.056, .45))); p.append(hz)
    for x in [-L/2+.25+i*.4 for i in range(24)]:
        for y in (-.32, .32):
            p.append(rivet('rv', (x, y, .9), .045, .03)); p.append(rivet('rv', (x+.2, y, 0), .045, .03, 'Fd_Iron', (0, 0, -1)))
    for (x, y, w, d) in ((-2.6, .1, .9, .5), (1.2, -.2, 1.3, .45), (3.6, .2, .7, .4)):
        random.seed(int(x*10)); pts = [(w/2*math.cos(a)*random.uniform(.7, 1), d/2*math.sin(a)*random.uniform(.7, 1)) for a in [TAU*i/14 for i in range(14)]]
        o = slab('rust', crs(pts, 3), .9, .906, 'Fd_Rust', bv=0); move(o, (x, y, 0)); p.append(o)
    return [join(ground(p), 'girder')]

@prop(view=dict(d=(1.0, -1.6, .9), fill=.95))
def p_crucible():
    """3 m tilting crucible of glowing molten metal on a trunnion stand over a coal bed."""
    p = []; zb, zm = .7, 2.55
    pot = lathe('pot', [(0, zb), (.75, zb), (.98, zb+.12), (1.12, zb+.6), (1.2, zb+1.3), (1.26, 2.62), (1.34, 2.72), (1.36, 2.82), (1.28, 2.88), (1.16, 2.86),
                        (1.12, 2.7), (1.1, zm+.03), (.9, zm), (.45, zm), (0, zm)], 'Fd_Clay', n=48)
    def fp(c, n):
        r = rad(c)
        if c.z > zm-.01 and c.z < zm+.05 and n.z > .8: return 2 if r < .45 else 1
        if r < 1.15 and c.z < 2.75 and c.z > zm: return 3
        return 0
    paint(pot, ['Fd_Clay', 'Fd_Molten', 'Fd_MoltenHot', 'Fd_HotIron'], fp); p.append(pot)
    random.seed(4)
    for i in range(7):
        a = random.uniform(0, TAU); r = random.uniform(.55, .95); s = random.uniform(.08, .16)
        p.append(sphere('slag', 1, 'Fd_Slag', (math.cos(a)*r, math.sin(a)*r, zm+.01), (s*1.4, s, s*.35), (0, 0, math.degrees(a)), 10, 6))
    p.append(prism('spout', [(-.22, 0), (.22, 0), (.12, .16), (-.12, .16)], .45, 'Fd_Clay', loc=(0, -1.38, 2.72), bv=.02))
    p.append(box('spoutM', (.18, .45, .02), 'Fd_Molten', loc=(0, -1.38, 2.86), bv=.008, seg=1))
    p.append(tube('drip', [(0, -1.58, 2.82), (0, -1.6, 2.6), (.03, -1.35, 2.2), (.02, -1.3, 1.9)], .05, 'Fd_Molten', n=8, radii=[.06, .05, .045, .03], smooth_pts=3))
    for z in (1.35, 2.25):
        p.append(lathe_closed('band', [(1.16 if z < 2 else 1.22, z-.09), (1.26 if z < 2 else 1.32, z-.09), (1.26 if z < 2 else 1.32, z+.09), (1.16 if z < 2 else 1.22, z+.09)], 'Fd_Iron', n=48))
        for i in range(16):
            a = TAU*i/16; rr = 1.26 if z < 2 else 1.32; p.append(rivet('rv', (math.cos(a)*rr, math.sin(a)*rr, z), .035, .025, 'Fd_Iron', (math.cos(a), math.sin(a), 0)))
    zt = 1.85
    for s in (1, -1):
        p.append(cyl('trunnion', .14, .5, 'Fd_Iron', loc=(s*1.42, 0, zt), rot=(0, 90, 0), n=16, bv=.02))
        p.append(box('post', (.24, .5, zt-.05), 'Fd_IronBlue', loc=(s*1.68, 0, (zt-.05)/2), bv=.03, seg=2))
        p.append(box('cradle', (.3, .56, .14), 'Fd_Iron', loc=(s*1.68, 0, zt-.12), bv=.03, seg=2))
        p.append(box('foot', (.5, 1.1, .12), 'Fd_IronBlue', loc=(s*1.68, 0, .06), bv=.03, seg=2))
        p.append(tube('brace', [(s*1.68, -.5, .1), (s*1.68, -.12, zt-.4)], .05, 'Fd_Iron', n=8)); p.append(tube('brace', [(s*1.68, .5, .1), (s*1.68, .12, zt-.4)], .05, 'Fd_Iron', n=8))
    p.append(torus('wheel', .5, .045, 'Fd_IronBlue', (1.98, 0, zt), (0, 90, 0), n=28, k=8))
    for i in range(6):
        a = TAU*i/6; p.append(tube('spoke', [(1.98, 0, zt), (1.98, math.cos(a)*.5, zt+math.sin(a)*.5)], .03, 'Fd_Iron', n=6))
        p.append(ball('knob', .06, 'Fd_Iron', (1.98, math.cos(a)*.58, zt+math.sin(a)*.58), 8, 5))
    p.append(cyl('hub', .12, .14, 'Fd_Iron', loc=(1.98, 0, zt), rot=(0, 90, 0), n=12))
    p.append(lathe('tray', [(0, .12), (1.0, .12), (1.08, .2), (1.08, .38), (1.0, .38), (.95, .22), (0, .22)], 'Fd_Iron', n=40))
    for i in range(26):
        a = random.uniform(0, TAU); r = random.uniform(0, .85); s = random.uniform(.1, .18)
        p.append(sphere('coal', s, random.choice(['Fd_Slag', 'Fd_Molten', 'Fd_HotIron']), (math.cos(a)*r, math.sin(a)*r, .26+s*.4), (1, 1, .7), (0, 0, 0), 8, 5))
    for s in (1, -1): p.append(box('trayLeg', (.15, 1.9, .12), 'Fd_IronBlue', loc=(s*.6, 0, .06), bv=.02, seg=1))
    return [join(ground(p), 'crucible')]

@prop(view=dict(d=(1.1, -1.5, 1.0), fill=.95))
def p_bellows():
    """4 m forge bellows: two pear-shaped oak boards, pleated leather, copper nozzle, brass studs."""
    raw = [(1.55, -.2), (.6, -.62)] + [(-1.0+math.cos(math.radians(d)), math.sin(math.radians(d))) for d in range(290, 69, -20)] + [(.6, .62), (1.55, .2)]
    raw = [(x, -y) for x, y in raw][::-1]
    O = crs(raw, 3); area = sum(O[i-1][0]*O[i][1]-O[i][0]*O[i-1][1] for i in range(len(O)))
    if area < 0: O = O[::-1]
    p = []; tilt = 7; piv = V((1.55, 0, .98))
    p.append(slab('boardB', O, .25, .38, 'Fd_Wood', bv=.03, seg=2))
    for x in (-1.2, .6): p.append(box('foot', (.25, 1.0 if x > 0 else 1.6, .25), 'Fd_Iron', loc=(x, 0, .125), bv=.03, seg=1))
    def ztop(x): return .98+(piv.x-x)*math.sin(math.radians(tilt))
    cx = sum(q[0] for q in O)/len(O); cy = sum(q[1] for q in O)/len(O); rings = []; K = 9
    for k in range(K+1):
        s = 1.0 if k in (0, K) else (.9 if k % 2 else .985)
        rings.append([(cx+(x-cx)*s, cy+(y-cy)*s, .38+(ztop(x)-.38)*k/K) for x, y in O])
    lea = loft('leather', rings, 'Fd_Leather', cap=False, angle=30); p.append(lea)
    top = [slab('boardT', O, .98, 1.1, 'Fd_Wood', bv=.03, seg=2)]
    stud = []
    for q in offset2d(O, .08)[::2]:
        top.append(ball('stud', .04, 'Brass', (q[0], q[1], 1.105), 6, 4)); stud.append(ball('stud', .04, 'Brass', (q[0], q[1], .385), 6, 4))
    top.append(box('strap', (2.3, .16, .03), 'Fd_Iron', loc=(-.5, 0, 1.115), bv=.01, seg=1))
    for s in (1, -1):
        top.append(tube('curl', [(-1.2+.3*math.cos(t), s*(.25+.25*math.sin(t)), 1.115) for t in [math.pi*k/12 for k in range(25)]], .035, 'Fd_Iron', n=6))
    top.append(slab('emblem', star(.22, .1, 6), 1.1, 1.12, 'Copper', bv=.004)); move(top[-1], (-.9, 0, 0))
    top.append(tube('handleT', [(-1.9, 0, 1.04), (-2.5, 0, 1.12)], .07, 'Fd_Wood', n=10)); top.append(cyl('ferrT', .085, .14, 'Brass', loc=(-1.97, 0, 1.05), rot=(0, 82, 0), n=12))
    top.append(ball('knobT', .11, 'Fd_Wood', (-2.55, 0, 1.13), 12, 8))
    T = join(top, 'top'); rot_about(T, piv, 'Y', tilt); p.append(T); p += stud
    p.append(tube('handleB', [(-1.9, 0, .31), (-2.5, 0, .31)], .07, 'Fd_Wood', n=10)); p.append(ball('knobB', .11, 'Fd_Wood', (-2.55, 0, .31), 12, 8))
    p.append(cyl('ferrB', .085, .14, 'Brass', loc=(-1.97, 0, .31), rot=(0, 90, 0), n=12))
    p.append(box('head', (.4, .5, .62), 'Fd_Wood', loc=(1.45, 0, .68), bv=.04, seg=2))
    p.append(cyl('nozzle', .2, .95, 'Copper', loc=(2.1, 0, .68), rot=(0, 90, 0), n=20, r2=.07, bv=.01))
    for x, r in ((1.72, .21), (2.25, .14), (2.52, .085)): p.append(cyl('ring', r, .07, 'Fd_Iron', loc=(x, 0, .68), rot=(0, 90, 0), n=20, bv=.01))
    for o in p: o.data.transform(Matrix.Diagonal((.8, .85, .85, 1))); o.data.update()
    return [join(ground(p), 'bellows')]

@prop(view=dict(d=(.9, -1.5, 1.2)))
def p_horseshoe():
    """2.5 m horseshoe lying flat, fullered groove with nail holes, one heel still glowing hot."""
    Rc = 1.0; N = 64; a0, a1 = math.radians(140), math.radians(400)
    path = [(Rc*math.cos(a0+(a1-a0)*i/N), Rc*math.sin(a0+(a1-a0)*i/N), 0) for i in range(N+1)]
    sec = [(-.26, .02), (-.27, .26), (-.24, .3), (-.1, .3), (-.07, .25), (.07, .25), (.1, .3), (.24, .3), (.27, .26), (.26, .02), (.22, 0), (-.22, 0)]
    o = sweep('shoe', path, sec, 'Fd_Iron')
    nsec = len(sec)
    def f(c, n):
        a = (math.atan2(c.y, c.x)-a0) % TAU; t = a/(a1-a0)
        if t > .94: return 3
        if t > .86: return 2
        if t > .77: return 1
        return 0
    paint(o, ['Fd_Iron', 'Fd_Rust', 'Fd_HotIron', 'Fd_Molten'], f)
    p = [o]
    for d in (160, 190, 220, 248, 292, 320, 350, 380):
        a = math.radians(d); x, y = Rc*math.cos(a), Rc*math.sin(a)
        p.append(box('hole', (.06, .13, .03), 'Fd_Slag', loc=(x, y, .25), rot=(0, 0, d), bv=.008, seg=1))
    for d, ang_ in ((190, 30), (292, -40)):
        a = math.radians(d); x, y = Rc*math.cos(a), Rc*math.sin(a)
        p.append(cyl('nailH', .07, .05, 'Steel', loc=(x, y, .28), n=6, bv=.01))
        p.append(tube('nail', [(x, y, .3), (x, y, .45), (x+.1*math.cos(math.radians(ang_)), y+.1*math.sin(math.radians(ang_)), .55)], .025, 'Steel', n=5))
    p.append(prism('clip', [(-.16, 0), (.16, 0), (.08, .2), (-.08, .2)], .05, 'Fd_Iron', loc=(0, -1.24, .26), bv=.015))
    return [join(ground(p), 'horseshoe')]

@prop(view=dict(d=(1.0, -1.5, 1.2)))
def p_iron_plate():
    """4 x 4 m riveted iron deck plate with angle-iron frame, seam strap, hatch and hazard edge."""
    p = []
    for s in (1, -1): p.append(box('half', (4, 1.98, .2), 'Fd_IronBlue', loc=(0, s*1.0, .25), bv=.02, seg=1))
    for y in (-1.3, 0, 1.3): p.append(box('rib', (3.8, .16, .15), 'Fd_Iron', loc=(0, y, .075), bv=.02, seg=1))
    p.append(box('seam', (4, .3, .04), 'Fd_Iron', loc=(0, 0, .37), bv=.01, seg=1))
    for sx in (1, -1):
        p.append(box('frameX', (.2, 4, .07), 'Fd_Iron', loc=(sx*1.9, 0, .385), bv=.015, seg=1))
    p.append(box('frameY', (3.6, .2, .07), 'Fd_Iron', loc=(0, 1.9, .385), bv=.015, seg=1))
    p.append(box('frameH', (3.6, .2, .07), 'Fd_Iron', loc=(0, -1.9, .385), bv=.015, seg=1))
    for i in range(17):
        x0 = -1.7+i*.2; hz = slab('hz', [(-.0, -.09), (.1, -.09), (.2, .09), (.1, .09)], .418, .424, 'Fd_Hazard', bv=0); move(hz, (x0-.1, -1.9, 0)); p.append(hz)
    for i in range(13):
        t = -1.8+i*.3
        p.append(rivet('rv', (1.9, t, .42), .04, .025, 'Steel')); p.append(rivet('rv', (-1.9, t, .42), .04, .025, 'Steel'))
        p.append(rivet('rv', (t, .08, .39), .035, .025)); p.append(rivet('rv', (t, -.08, .39), .035, .025))
        if abs(t) < 1.7: p.append(rivet('rv', (t, 1.9, .42), .04, .025, 'Steel'))
    for sx in (1, -1):
        for sy in (1, -1): p.append(cyl('bolt', .09, .08, 'Steel', loc=(sx*1.9, sy*1.9, .45), n=6, bv=.01))
    hx, hy = 1.0, -1.0
    p.append(cyl('hatchRim', .55, .05, 'Fd_Iron', loc=(hx, hy, .37), n=28, bv=.01))
    p.append(cyl('hatch', .46, .05, 'Fd_IronBlue', loc=(hx, hy, .4), n=28, bv=.015))
    p.append(torus('handle', .14, .025, 'Steel', (hx, hy, .43), n=16, k=6))
    p.append(box('hinge', (.2, .1, .06), 'Fd_Iron', loc=(hx, hy+.52, .4), bv=.015, seg=1))
    for (x, y, w, d) in ((-1.0, .9, 1.1, .6), (.6, .7, .7, .45), (-.9, -1.0, .8, .55)):
        random.seed(int(x*13+y*7)); pts = [(w/2*math.cos(a)*random.uniform(.65, 1), d/2*math.sin(a)*random.uniform(.65, 1)) for a in [TAU*i/14 for i in range(14)]]
        o = slab('rust', crs(pts, 3), .35, .356, 'Fd_Rust', bv=0); move(o, (x, y, 0)); p.append(o)
    return [join(ground(p), 'iron_plate')]

@prop(view=dict(d=(1.0, -1.6, .55), fill=.95), ao=2.0, aos=.6)
def p_storm_cloud():
    """10 m dark thunderhead with an anvil top and glowing lightning forks below."""
    random.seed(9)
    E = [('ell', (0, 0, 1.2), (4.0, 2.4, 1.0)), ('ell', (0, 0, 2.2), (2.6, 1.8, 1.3)), ('ell', (.2, 0, 3.0), (1.8, 1.4, 1.0))]
    for k in range(9):
        a = TAU*k/9+.2; E.append(('ell', (math.cos(a)*3.4, math.sin(a)*1.9, 1.2+random.uniform(-.1, .4)), (random.uniform(1.1, 1.5), random.uniform(1.0, 1.3), random.uniform(.8, 1.1))))
    for k in range(6):
        a = TAU*k/6; E.append(('ell', (.2+math.cos(a)*1.6, math.sin(a)*1.1, 2.5+random.uniform(0, .5)), (1.0, .9, .9)))
    for k in range(7):
        a = TAU*k/7+.4; E.append(('ell', (.4+math.cos(a)*2.6, math.sin(a)*1.5, 3.95+random.uniform(-.15, .15)), (random.uniform(1.2, 1.7), random.uniform(1.0, 1.3), .5)))
    E.append(('ell', (.4, 0, 3.9), (2.6, 1.6, .55)))
    o = blob('cloud', E, 'Fd_Cloud', res=.15, sm=8)
    for v in o.data.vertices:
        if v.co.z < .7: v.co.z = .7-(.7-v.co.z)*.4
    decimate_to(o, 9000)
    bm = bmesh.new(); bm.from_mesh(o.data)
    for z in (.95, 2.9):
        g = bm.verts[:]+bm.edges[:]+bm.faces[:]; bmesh.ops.bisect_plane(bm, geom=g, plane_co=(0, 0, z), plane_no=(0, 0, 1))
    bm.to_mesh(o.data); bm.free(); smooth(o, 180)
    paint(o, ['Fd_CloudDark', 'Fd_Cloud', 'Fd_CloudLit'], lambda c, n: 0 if c.z < .95 else (2 if c.z > 2.9 else 1))
    p = [o]
    for (x, y, L) in ((-1.8, .3, 2.4), (1.2, -.4, 3.0), (3.0, .5, 1.6)):
        pts = [(x, y, .9)]; cx, cy = x, y
        for k in range(1, 7):
            cx += random.uniform(-.35, .35); cy += random.uniform(-.2, .2); pts.append((cx, cy, .9-L*k/6))
        p.append(tube('bolt', pts, .08, 'Fd_Lightning', n=6, radii=[.09-.012*k for k in range(7)]))
        m = pts[3]; p.append(tube('fork', [m, (m[0]+.5, m[1], m[2]-.4), (m[0]+.6, m[1]+.1, m[2]-.9)], .04, 'Fd_Lightning', n=5, radii=[.05, .035, .015]))
    o.name = 'storm_cloud_body'
    return [join(ground(p), 'storm_cloud')]

if __name__ == '__main__':
    run()
