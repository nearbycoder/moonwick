"""Moonwick z07_carnival: Carnival Adrift props (sunset magenta, red/gold/cream stripes, lights, brass).
Build: blender -b --factory-startup -P art/blender/z07_carnival.py   (ONLY=drum,carousel to rebuild some)"""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from common import *
import bmesh, math, random
from mathutils import Vector, Matrix

SUB = 'z07_carnival'
PREV = os.path.join(ROOT, 'build', 'art_preview', SUB)
V = Vector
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
        preview(os.path.join(PREV, name+'.png'), cam=cam, look=look, lens=kw.get('view', {}).get('lens', 50))
    contact_sheet([os.path.join(PREV, n+'.png') for n, _, _ in PROPS], os.path.join(ROOT, 'build', 'art_preview', SUB+'.png'))

# ---------------------------------------------------------------- props
@prop()
def p_drum():
    """3 m bass drum on its side (head up), rope tensioning with leather tugs."""
    R, H = 1.42, 1.62; parts = []
    sh = lathe('shell', [(0, .2), (R, .2), (R, .6), (R, .64), (R, .98), (R, 1.02), (R, H-.2), (0, H-.2)], 'Carn_Red', n=64)
    paint(sh, ['Carn_Red', 'Carn_Cream', 'Gold'], lambda c, n: 0 if abs(n.z) > .5 else (2 if (.6 < c.z < .64 or .98 < c.z < 1.02) else (1 if .64 < c.z < .98 else 0)))
    parts.append(sh)
    for z0 in (0, H-.27):
        hp = lathe_closed('hoop', [(R-.05, z0), (R+.07, z0), (R+.1, z0+.035), (R+.1, z0+.235), (R+.07, z0+.27), (R-.05, z0+.27)], 'Carn_Navy', n=64)
        paint(hp, ['Carn_Navy', 'Carn_Cream'], lambda c, n: 1 if abs(n.z) > .6 else 0); parts.append(hp)
        parts.append(torus('bead', R+.1, .025, 'Gold', (0, 0, z0+.035), n=48, k=5)); parts.append(torus('bead', R+.1, .025, 'Gold', (0, 0, z0+.235), n=48, k=5))
        for i in range(24):
            a = TAU*(i+.5)/24; parts.append(ball('tack', .04, 'Gold', (math.cos(a)*(R+.1), math.sin(a)*(R+.1), z0+.135), 6, 4))
    zs = H-.08
    sk = lathe('skin', [(0, zs), (.92, zs), (1.0, zs), (1.08, zs), (R-.04, zs), (R-.04, H-.3), (0, H-.3)], 'Carn_DrumSkin', n=64)
    paint(sk, ['Carn_DrumSkin', 'Carn_Magenta'], lambda c, n: 1 if (n.z > .5 and .92 < rad(c) < 1.08) else 0); parts.append(sk)
    bs = lathe('skinB', [(0, .08), (R-.04, .08), (R-.04, .3), (0, .3)], 'Carn_DrumSkin', n=48); parts.append(bs)
    stp = slab('star', star(.62, .27), zs, zs+.025, 'Gold', bv=.008); parts.append(stp)
    for i in range(10):
        a = TAU*i/10+.31; parts.append(slab('dot', circle(.06, 10, .8*math.cos(a), .8*math.sin(a)), zs, zs+.015, 'Carn_Red', bv=.005))
    # zig-zag rope
    N = 12; pts = []
    for i in range(N):
        a = TAU*i/N; b = a+math.pi/N
        pts.append((math.cos(a)*(R+.08), math.sin(a)*(R+.08), H-.2)); pts.append((math.cos(b)*(R+.08), math.sin(b)*(R+.08), .2))
    parts.append(tube('rope', pts, .055, 'Rope', n=8, closed=True))
    for i in range(N):
        b = TAU*i/N+math.pi/N; f = .32; z = .2+f*(H-.4); w = 2*(R+.08)*f*math.pi/N+.16
        parts.append(box('tug', (w, .07, .24), 'LeatherTan', loc=(math.cos(b)*(R+.12), math.sin(b)*(R+.12), z), rot=(0, 0, math.degrees(b)+90), bv=.025))
    return [join(parts, 'drum')]

@prop()
def p_drum_small():
    """1.6 m snare: teal shell, chrome hoops, lugs and tension rods."""
    R, H = .78, .78; parts = []
    sh = lathe('shell', [(0, .08), (R, .08), (R, .36), (R, .38), (R, .42), (R, .44), (R, H-.08), (0, H-.08)], 'Carn_Teal', n=48)
    paint(sh, ['Carn_Teal', 'Gold'], lambda c, n: 1 if (abs(n.z) < .5 and (.36 < c.z < .38 or .42 < c.z < .44)) else 0); parts.append(sh)
    for z0 in (0, H-.12):
        parts.append(lathe_closed('hoop', [(R-.03, z0), (R+.06, z0), (R+.08, z0+.03), (R+.08, z0+.09), (R+.06, z0+.12), (R-.03, z0+.12)], 'Chrome', n=48))
    zs = H-.04
    sk = lathe('skin', [(0, zs), (.2, zs), (.26, zs), (R-.03, zs), (R-.03, H-.2), (0, H-.2)], 'Carn_DrumSkin', n=48)
    paint(sk, ['Carn_DrumSkin', 'Carn_Red'], lambda c, n: 1 if (n.z > .5 and rad(c) < .26) else 0); parts.append(sk)
    for i in range(8):
        a = TAU*i/8; ca, sa = math.cos(a), math.sin(a)
        parts.append(lathe('lug', [(0, .28), (.03, .28), (.05, .31), (.05, .49), (.03, .52), (0, .52)], 'Chrome', loc=(ca*(R+.04), sa*(R+.04), 0), n=12))
        parts.append(cyl('rod', .016, H-.04, 'Steel', loc=(ca*(R+.1), sa*(R+.1), H/2), n=8))
        for z in (H+.01, .03):
            parts.append(cyl('nut', .032, .05, 'Chrome', loc=(ca*(R+.1), sa*(R+.1), z), n=6))
    a = 0.4; parts.append(box('strainer', (.1, .08, .2), 'Chrome', loc=(math.cos(a)*(R+.05), math.sin(a)*(R+.05), .4), rot=(0, 0, math.degrees(a)), bv=.02))
    parts.append(tube('lever', [(math.cos(a)*(R+.1), math.sin(a)*(R+.1), .48), (math.cos(a+.08)*(R+.14), math.sin(a+.08)*(R+.14), .62)], .018, 'Chrome', n=8))
    b = math.pi+.2; parts.append(sphere('badge', 1, 'Gold', (math.cos(b)*(R+.005), math.sin(b)*(R+.005), .4), (.07, .07, .045), (0, 0, 0), 16, 10))
    return [join(parts, 'drum_small')]

def horse(bodym, manem, saddlem, blanketm):
    B = [('ell', (0, 0, 0), (.78, .33, .37)), ('ell', (.5, 0, .06), (.42, .31, .4)), ('ell', (-.5, 0, .04), (.42, .34, .38)),
         ('cap', (.6, 0, .2), (.92, 0, .8), .22, .15), ('cap', (.92, 0, .84), (1.22, 0, .58), .15, .1), ('ell', (.9, 0, .86), (.18, .14, .16)),
         ('cap', (.93, .07, .98), (.9, .09, 1.12), .045, .02), ('cap', (.93, -.07, .98), (.9, -.09, 1.12), .045, .02),
         ('cap', (.58, .15, -.12), (.92, .15, -.3), .11, .08), ('cap', (.92, .15, -.3), (.84, .15, -.62), .08, .065),
         ('cap', (.58, -.15, -.12), (.86, -.15, -.42), .11, .08), ('cap', (.86, -.15, -.42), (.78, -.15, -.72), .08, .065),
         ('cap', (-.6, .16, -.1), (-.82, .16, -.5), .14, .09), ('cap', (-.82, .16, -.5), (-1.06, .16, -.84), .08, .065),
         ('cap', (-.6, -.16, -.1), (-.78, -.16, -.52), .14, .09), ('cap', (-.78, -.16, -.52), (-.98, -.16, -.9), .08, .065)]
    body = decimate_to(blob('hb', B, bodym, res=.03, sm=4), 950)
    M = []
    for i in range(7):
        t = i/6; p = V((.98, 0, 1.0)).lerp(V((.4, 0, .4)), t) + V((-.1, .06*(1 if i % 2 else -1), .08))
        M.append(('ell', tuple(p), (.12, .1, .17), (0, -35, 0)))
    M += [('ell', (1.04, 0, .97), (.08, .07, .1), (0, 30, 0)), ('cap', (-.82, 0, .16), (-1.12, .04, -.02), .1, .08),
          ('cap', (-1.12, .04, -.02), (-1.24, -.03, -.36), .08, .07), ('cap', (-1.24, -.03, -.36), (-1.16, .02, -.62), .07, .03)]
    mane = decimate_to(blob('hm', M, manem, res=.03, sm=3), 300)
    parts = [body, mane]
    parts.append(sphere('blanket', 1, blanketm, (-.05, 0, .3), (.42, .36, .1), (0, -4, 0), 14, 7))
    parts.append(sphere('saddle', 1, saddlem, (-.05, 0, .37), (.3, .3, .09), (0, -4, 0), 14, 7))
    parts.append(ball('pommel', .06, 'Gold', (.22, 0, .45), 10, 6))
    for s in (1, -1):
        parts.append(tube('strap', [(-.05, .3*s, .33), (-.05, .38*s, .1), (-.05, .38*s, -.08)], .015, 'Leather', n=5))
        parts.append(torus('stirrup', .065, .016, 'Gold', (-.05, .38*s, -.14), (90, 0, 0), n=12, k=5))
        parts.append(ball('eye', .035, 'Eye_Pupil', (1.0, .1*s, .86), 8, 5))
        parts.append(tube('rein', [(1.12, .09*s, .64), (.8, .2*s, .5), (.24, .12*s, .45)], .014, saddlem, n=5))
        parts.append(ball('rosette', .04, 'Gold', (1.06, .11*s, .7), 8, 5))
    parts.append(torus('bridle', .11, .022, saddlem, (1.12, 0, .63), (0, 131, 0), n=14, k=5))
    for a, b in (((.84, .15, -.62), (.92, .15, -.3)), ((.78, -.15, -.72), (.86, -.15, -.42)), ((-1.06, .16, -.84), (-.82, .16, -.5)), ((-.98, -.16, -.9), (-.78, -.16, -.52))):
        A, Bv = V(a), V(b); d = (A-Bv).normalized(); parts.append(tube('hoof', [tuple(A-d*.02), tuple(A+d*.07)], .072, 'Gold', n=10))
    return join(parts, 'horse')

@prop(view=dict(fill=.92))
def p_carousel():
    """8 m carousel: static base + carousel_Spin (canopy, column, poles, 6 horses)."""
    base = []
    bp = lathe('base', [(0, 0), (3.7, 0), (3.8, .06), (3.8, .68), (3.98, .72), (3.98, .92), (3.9, .97), (0, .97)], 'Carn_Red', n=72)
    def fb(c, n):
        a = ang(c); s = int(a/TAU*72+1e-4)
        if n.z < -.5: return 4
        if n.z > .5: return 2 + (s % 2)
        if rad(c) > 3.85: return 5
        return (s//6) % 2
    paint(bp, ['Carn_Red', 'Carn_Cream', 'Wood_Oak', 'Wood', 'Carn_RedDeep', 'Gold'], fb); base.append(bp)
    base.append(torus('edge', 3.93, .05, 'Gold', (0, 0, .96), n=72, k=6))
    for i in range(6):
        a = TAU*(i*2+.5)/12
        p = V((math.cos(a)*3.8, math.sin(a)*3.8, .38))
        base.append(cyl('medF', .2, .04, 'Gold', loc=tuple(p+V((math.cos(a), math.sin(a), 0))*.01), rot=(90, 0, math.degrees(a)+90), n=18, bv=.01))
        base.append(cyl('medM', .15, .04, 'Carn_Teal', loc=tuple(p+V((math.cos(a), math.sin(a), 0))*.03), rot=(90, 0, math.degrees(a)+90), n=18, bv=.01))
    for i in range(24):
        a = TAU*(i+.5)/24; base.append(ball('bulb', .06, 'Carn_BulbWarm' if i % 2 else 'Carn_BulbPink', (math.cos(a)*4.0, math.sin(a)*4.0, .82), 8, 5))
    for k, (y0, y1, h) in enumerate(((-4.75, -4.1, .34), (-4.3, -3.75, .66))):
        base.append(box('step', (1.8-k*.2, y1-y0, h), 'Carn_RedDeep', loc=(0, (y0+y1)/2, h/2), bv=.03))
        base.append(box('tread', (1.84-k*.2, y1-y0+.04, .05), 'Wood_Oak', loc=(0, (y0+y1)/2, h+.02), bv=.015))
    base = join(base, 'carousel')

    sp = []
    col = lathe('column', [(0, .97), (.95, .97), (.95, 1.17), (.78, 1.27), (.78, 4.7), (.95, 4.85), (.95, 5.15), (0, 5.15)], 'Carn_Mirror', n=48)
    paint(col, ['Carn_Cream', 'Gold', 'Carn_RedDeep'], lambda c, n: 2 if (c.z < 1.3 or c.z > 4.68) and abs(n.z) < .9 else (1 if int(ang(c)/TAU*48+1e-4) % 4 == 0 else 0)); sp.append(col)
    cp = lathe('canopy', [(0, 5.15), (1.5, 5.15), (3.0, 5.15), (4.22, 5.15), (4.26, 5.2), (4.26, 5.28), (4.26, 5.87), (4.26, 5.95), (4.52, 6.0), (4.52, 6.12),
                          (3.4, 6.5), (2.3, 6.88), (1.2, 7.26), (.5, 7.5), (0, 7.55)], 'Carn_Cream', n=72)
    for v in cp.data.vertices:
        r = math.hypot(v.co.x, v.co.y)
        if v.co.z > 6.15 and r > .6:
            u = (ang(v.co)*24/TAU) % 1; v.co.z -= .13*math.sin(math.pi*u)**2*(r/4.5)
    def fc(c, n):
        a = ang(c); r = rad(c)
        if n.z < -.7: return int(a*24/TAU) % 2 * 1 + 0 if r < 4.2 else 2
        if c.z < 6.0 and r > 4.2:
            if c.z < 5.28 or c.z > 5.87: return 2
            return 2 if int(a/TAU*72+1e-4) % 6 == 0 else 0
        if c.z < 6.13 and r > 4.45: return 2
        return 3 if int(a*24/TAU) % 2 else 0
    paint(cp, ['Carn_Cream', 'Carn_Red', 'Gold', 'Carn_Red'], fc); sp.append(cp)
    for i in range(24):
        a = TAU*i/24; ca, sa = math.cos(a), math.sin(a)
        sp.append(tube('rib', [(ca*4.52, sa*4.52, 6.14), (ca*.5, sa*.5, 7.52)], .045, 'Gold', n=6))
    sp.append(scallops('valance', circle(4.27, 96), 5.2, .08, .4, 4, .04, ['Carn_Red', 'Carn_Cream']))
    for i in range(24):
        a = TAU*(i+.5)/24; sp.append(ball('bulb', .075, ('Carn_BulbWarm', 'Carn_BulbPink', 'Carn_BulbTeal')[i % 3], (math.cos(a)*4.24, math.sin(a)*4.24, 4.68), 8, 5))
    for i in range(12):
        a = TAU*(i+.5)/12; ca, sa = math.cos(a), math.sin(a)
        sp.append(cyl('ovF', .22, .04, 'Gold', loc=(ca*4.27, sa*4.27, 5.58), rot=(90, 0, math.degrees(a)+90), n=16, bv=0))
        sp.append(cyl('ovM', .16, .04, 'Carn_Teal', loc=(ca*4.29, sa*4.29, 5.58), rot=(90, 0, math.degrees(a)+90), n=16, bv=0))
        a2 = TAU*i/12; sp.append(ball('bulbB', .07, 'Carn_BulbWarm', (math.cos(a2)*4.3, math.sin(a2)*4.3, 5.58), 8, 5))
    cr = lathe('crown', [(0, 7.45), (.62, 7.45), (.66, 7.52), (.56, 7.6), (.56, 7.92), (.68, 7.97), (.66, 8.04), (.3, 8.1), (0, 8.12)], 'Carn_Red', n=24)
    paint(cr, ['Carn_Red', 'Gold'], lambda c, n: 0 if (abs(n.z) < .5 and 7.6 < c.z < 7.92) else 1); sp.append(cr)
    sp.append(ball('finial', .2, 'Gold', (0, 0, 8.3), 16, 10)); sp.append(cyl('spike', .035, 1.0, 'Gold', loc=(0, 0, 8.9), n=8))
    sp.append(prism('pennant', [(0, 0), (.7, -.14), (0, -.32)], .03, 'Carn_Magenta', loc=(.03, 0, 9.36), bv=.008))
    # barley-twist poles + horses
    looks = [('Carn_HorseWhite', 'Gold', 'Carn_Red', 'Carn_Navy'), ('Carn_HorsePalomino', 'Carn_Cream', 'Carn_Magenta', 'Carn_Teal'), ('Carn_HorseGrey', 'Carn_Cream', 'Carn_Teal', 'Carn_RedDeep')]
    tmpl = [horse(*l) for l in looks]
    for k in range(6):
        phi = TAU*k/6+math.pi/6; cx, cy = 2.9*math.cos(phi), 2.9*math.sin(phi)
        bm = bmesh.new(); rings = []; NR, NL = 24, 3
        for i in range(NR+1):
            t = i/NR; z = .97+t*4.18; tw = t*TAU*4; ring = []
            for j in range(NL*3):
                a = TAU*j/(NL*3)+tw; rr = .085 if j % 3 == 0 else .062; ring.append(bm.verts.new((cx+rr*math.cos(a), cy+rr*math.sin(a), z)))
            rings.append(ring)
        for a, b in zip(rings, rings[1:]):
            for j in range(NL*3): bm.faces.new((a[j], a[(j+1) % (NL*3)], b[(j+1) % (NL*3)], b[j]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new('pole'); bm.to_mesh(me); bm.free(); sp.append(smooth(link(me, 'pole', 'Brass'), 70))
        for z in (1.05, 5.05): sp.append(ball('collar', .13, 'Gold', (cx, cy, z), 10, 6))
        h = 2.05 if k % 2 else 2.55
        sp.append(dup(tmpl[k % 3], loc=(cx, cy, h), rot=(0, 0, math.degrees(phi)+90), name='horse'))
    for t in tmpl: bpy.data.objects.remove(t)
    spin = join(sp, 'carousel_Spin'); set_origin(spin, (0, 0, 0))
    return [base, spin]

def piano_outline():
    curve = crs([(1.35, -.4), (1.3, .25), (1.0, .85), (.62, 1.35), (.38, 1.85), (.22, 2.3), (-.05, 2.62), (-.5, 2.76), (-.95, 2.68), (-1.25, 2.42), (-1.35, 2.0)], k=5, closed=False)
    return [(-1.35, -1.5), (1.35, -1.5)] + curve
def ymax_at(poly, x):
    best = -9
    for i in range(len(poly)):
        (x0, y0), (x1, y1) = poly[i], poly[(i+1) % len(poly)]
        if (x0-x)*(x1-x) <= 0 and x0 != x1: best = max(best, y0+(y1-y0)*(x-x0)/(x1-x0))
    return best

@prop(view=dict(d=(1.5, -1.0, 1.05), fill=.95))
def p_piano():
    """5 m grand piano, lid propped open."""
    P = piano_outline(); Pin = offset2d(P, .09); parts = []
    parts.append(slab('bottom', P, 1.3, 1.46, 'Carn_PianoBlack', bv=.03))
    parts.append(slab('rim', P, 1.44, 2.15, 'Carn_PianoBlack', bv=.03, holes=(Pin[::-1],)))
    parts.append(tube('pin', [(x, y, 2.04) for x, y in offset2d(P, -.004)], .012, 'Gold', n=6, closed=True))
    parts.append(slab('soundboard', Pin, 1.46, 1.6, 'Wood_Oak', bv=0))
    holes = [circle(.2, 16, x, y) for x, y in ((-.75, .1), (-.15, -.2), (-.75, 1.2), (-.2, .9), (.45, .2))]
    parts.append(slab('plate', offset2d(P, .2), 1.6, 1.7, 'Enamel_Mustard', bv=.02, seg=2, holes=holes))
    strs = []
    x = -1.12
    while x < 1.15:
        y1 = ymax_at(Pin, x)-.3; y0 = -1.12
        if y1 > y0+.3: strs.append(box('str', (.018, y1-y0, .018), 'Steel', loc=(x, (y0+y1)/2, 1.76), bv=0))
        x += .055
    parts.append(join(strs, 'strings'))
    parts.append(box('damper', (2.4, .16, .07), 'Velvet_Red', loc=(-.02, -.95, 1.8), bv=.02))
    parts.append(box('pinblock', (2.5, .3, .1), 'Wood_Walnut', loc=(0, -1.3, 1.65), bv=.02))
    # keyboard
    parts.append(box('keybed', (2.7, .84, .2), 'Carn_PianoBlack', loc=(0, -1.9, 1.4), bv=.03))
    for s in (1, -1): parts.append(box('cheek', (.13, .84, .34), 'Carn_PianoBlack', loc=(s*1.285, -1.9, 1.6), bv=.04))
    W = 24; kw = 2.44/W
    for i in range(W):
        x = -1.22+kw*(i+.5); parts.append(box('wk', (kw-.012, .66, .1), 'Carn_Ivory', loc=(x, -1.98, 1.55), bv=.012, seg=1))
        if i % 7 in (0, 1, 3, 4, 5) and i < W-1:
            parts.append(box('bk', (kw*.56, .4, .1), 'Carn_PianoBlack', loc=(x+kw/2, -1.84, 1.62), bv=.012, seg=1))
    parts.append(box('fallboard', (2.44, .12, .3), 'Carn_PianoBlack', loc=(0, -1.55, 1.65), bv=.03))
    parts.append(box('logo', (.32, .02, .05), 'Gold', loc=(0, -1.615, 1.7), bv=.005))
    # music desk
    desk = [box('desk', (1.05, .05, .4), 'Carn_PianoBlack', loc=(0, 0, .2), bv=.015), box('deskF', (1.09, .03, .44), 'Gold', loc=(0, .015, .2), bv=.01),
            box('ledge', (1.05, .12, .04), 'Carn_PianoBlack', loc=(0, -.05, .0), bv=.01),
            box('sheet', (.36, .012, .28), 'Paper', loc=(-.2, -.04, .2), rot=(0, 0, 3), bv=0), box('sheet', (.36, .012, .28), 'Paper', loc=(.19, -.04, .21), rot=(0, 0, -2), bv=0)]
    for i in range(5): desk.append(box('staff', (.3, .014, .006), 'Ink', loc=(-.2, -.048, .13+i*.035), rot=(0, 0, 3), bv=0))
    d = join(desk, 'desk'); xform(d, (0, -1.1, 2.17), (-12, 0, 0)); parts.append(d)
    # lid
    th = 34; lid = [slab('lid', P, 2.15, 2.21, 'Carn_PianoBlack', bv=.02), tube('inlay', [(x, y, 2.212) for x, y in offset2d(P, .12)], .012, 'Gold', n=6, closed=True)]
    lid = join(lid, 'lid'); rot_about(lid, (-1.35, 0, 2.15), 'Y', -th); parts.append(lid)
    for y in (-.9, .6, 1.9): parts.append(cyl('hinge', .045, .22, 'Gold', loc=(-1.36, y, 2.15), rot=(90, 0, 0), n=10))
    x0 = 1.0; X = -1.35+(x0+1.35)*math.cos(math.radians(th)); Z = 2.15+(x0+1.35)*math.sin(math.radians(th))
    parts.append(cyl('stick', .04, Z-2.15, 'Carn_PianoBlack', loc=(X, .3, (Z+2.15)/2), n=10)); parts.append(ball('tip', .05, 'Gold', (X, .3, Z-.02), 8, 5))
    # legs + lyre
    for (x, y) in ((-1.1, -1.25), (1.1, -1.25), (-.6, 2.3)):
        parts.append(lathe('leg', [(0, .14), (.1, .14), (.12, .2), (.1, .3), (.085, .52), (.12, .62), (.155, .68), (.12, .74), (.13, 1.04), (.17, 1.14), (.17, 1.3), (0, 1.3)], 'Carn_PianoBlack', loc=(x, y, 0), n=20))
        parts.append(torus('collar', .15, .025, 'Gold', (x, y, .68), n=20, k=6))
        parts.append(cyl('caster', .07, .06, 'Brass', loc=(x, y, .07), rot=(0, 90, 0), n=14)); parts.append(box('yoke', (.12, .08, .06), 'Brass', loc=(x, y, .14), bv=.01))
    for s in (1, -1): parts.append(tube('lyre', [(s*.14, -1.0, 1.3), (s*.26, -1.0, .95), (s*.2, -1.0, .6), (s*.12, -1.0, .32)], .04, 'Carn_PianoBlack', n=8, smooth_pts=4))
    parts.append(box('pedalbox', (.62, .24, .13), 'Carn_PianoBlack', loc=(0, -1.0, .26), bv=.03))
    for x in (-.16, 0, .16): parts.append(box('pedal', (.08, .22, .035), 'Gold', loc=(x, -1.18, .27), rot=(-8, 0, 0), bv=.012))
    return [join(parts, 'piano')]

@prop(view=dict(d=(1.3, -1.1, 1.0)))
def p_piano_key_w():
    p = [box('wood', (.44, 2.3, .3), 'Wood_Oak', loc=(0, .04, .15), bv=.02), box('ivory', (.5, 2.4, .12), 'Carn_Ivory', loc=(0, 0, .34), bv=.035),
         box('lip', (.5, .08, .2), 'Carn_Ivory', loc=(0, -1.16, .25), bv=.03), box('felt', (.44, .24, .04), 'Velvet_Red', loc=(0, .95, .015), bv=.01),
         box('felt2', (.3, .08, .05), 'Velvet_Red', loc=(0, -1.08, .02), bv=.01)]
    for s in (1, -1): p.append(cyl('lead', .06, .02, 'SteelDark', loc=(s*.221, -.6, .15), rot=(0, 90, 0), n=14))
    return [join(ground(p), 'piano_key_w')]

@prop(view=dict(d=(1.3, -1.1, 1.0)))
def p_piano_key_b():
    e = prism('ebony', [(-.15, .12), (.15, .12), (.115, .5), (-.115, .5)], 1.5, 'Carn_PianoBlack', bv=.03)
    for v in e.data.vertices:
        if v.co.y < -.6: v.co.y += .16*(v.co.z-.12)/.38
    p = [e, box('wood', (.26, 1.44, .13), 'Wood_Oak', loc=(0, .03, .065), bv=.015), box('felt', (.26, .2, .03), 'Velvet_Red', loc=(0, .6, .01), bv=.008)]
    return [join(ground(p), 'piano_key_b')]

def balloon_prof(r=.52):
    pr = []
    for i in range(15):
        ph = math.pi*i/14; k = (1-math.cos(ph))/2
        pr.append((r*math.sin(ph)*(.78+.22*k**.6), -math.cos(ph)*r*1.12))
    pr = pr[::-1][::-1]
    return [(0, -r*1.12-.1), (.05, -r*1.12-.08), (.04, -r*1.12-.03)] + pr[1:]

@prop(view=dict(fill=.95))
def p_balloon_bunch():
    """3 m balloon cluster tied to a sandbag; the top tier is level enough to stand on."""
    gather = V((0, 0, .62)); parts = []; cols = ['Carn_BalloonRed', 'Carn_BalloonGold', 'Carn_BalloonTeal', 'Carn_BalloonPink', 'Carn_BalloonViolet']
    spots = [((0, 0, 2.42), .56)] + [((.82*math.cos(a), .82*math.sin(a), 2.3), .52) for a in [TAU*i/5+.3 for i in range(5)]] + \
            [((1.0*math.cos(a), 1.0*math.sin(a), 1.55), .46) for a in [TAU*i/4+.9 for i in range(4)]]
    for i, (c, r) in enumerate(spots):
        c = V(c); d = (c-gather).normalized()
        b = lathe('balloon', balloon_prof(r), cols[i % 5], n=28, angle=60)
        b.data.transform(d.to_track_quat('Z', 'Y').to_matrix().to_4x4()); move(b, c); parts.append(b)
        knot = c - d*(r*1.12+.1)
        mid = knot.lerp(gather, .5) + V((random.uniform(-.08, .08), random.uniform(-.08, .08), 0))
        parts.append(tube('string', [tuple(knot), tuple(mid), tuple(gather)], .014, 'Paper', n=5, smooth_pts=4))
    # bow + curly ribbons
    for s in (1, -1):
        parts.append(sphere('bow', 1, 'Carn_Magenta', (s*.13, 0, .64), (.14, .05, .08), (0, s*25, 0), 14, 8))
    parts.append(ball('knotB', .06, 'Carn_Magenta', tuple(gather), 10, 6))
    for k, (col, ph) in enumerate((('Carn_Magenta', 0), ('Gold', 2.0), ('Carn_Teal', 4.0))):
        pts = [(.08*math.cos(ph+t*12)+(.1*(k-1))*t, .08*math.sin(ph+t*12), .6-t*.36) for t in [i/30 for i in range(31)]]
        parts.append(tube('curl', pts, .012, col, n=5))
    parts.append(tube('tie', [tuple(gather), (0, 0, .4), (0, 0, .3)], .015, 'Paper', n=5))
    bag = blob('sandbag', [('ell', (0, 0, .15), (.24, .22, .16)), ('ell', (0, 0, .25), (.12, .12, .1)), ('cap', (0, 0, .3), (0, 0, .36), .05, .07)], 'Canvas', res=.012, sm=4)
    parts.append(decimate_to(bag, 700)); parts.append(torus('bagtie', .055, .018, 'Rope', (0, 0, .31), n=12, k=5))
    lo, _ = bbox(parts)
    for p in parts: move(p, (0, 0, -lo.z))
    return [join(parts, 'balloon_bunch')]

@prop(view=dict(fill=.95))
def p_ticket_booth():
    """3 m striped ticket booth with a marquee sign and scalloped roof."""
    p = []; W, D = 2.0, 1.8
    def bx(*a, **k): k.setdefault("seg", 1); return box(*a, **k)
    p.append(bx('plinth', (W+.16, D+.16, .16), 'Carn_RedDeep', loc=(0, 0, .08), bv=.03))
    p.append(bx('lower', (W, D, 1.0), 'Carn_Red', loc=(0, 0, .66), bv=.03))
    def panel(x, y, rz):
        q = [bx('pf', (.74, .04, .64), 'Gold', loc=(0, 0, 0), bv=.012), bx('pc', (.64, .06, .54), 'Carn_Cream', loc=(0, -.01, 0), bv=.02),
             slab('ps', star(.13, .055), .04, .06, 'Carn_Red', bv=.004)]
        q[2].data.transform(Matrix.Rotation(math.radians(90), 4, 'X')); q[2].data.update()
        o = join(q, 'panel'); xform(o, (x, y, .66), (0, 0, rz)); return o
    for x in (-.48, .48): p.append(panel(x, -D/2-.02, 0)); p.append(panel(x, D/2+.02, 180))
    for y in (-.42, .42): p.append(panel(W/2+.02, y, 90)); p.append(panel(-W/2-.02, y, -90))
    p.append(bx('counter', (W+.3, .6, .08), 'Wood_Walnut', loc=(0, -D/2+.12, 1.2), bv=.025))
    # striped board walls (back + sides)
    nb = 9
    for i in range(nb):
        bw = W/nb; m = 'Carn_Red' if i % 2 else 'Carn_Cream'
        p.append(bx('bb', (bw, .08, 1.1), m, loc=(-W/2+bw*(i+.5), D/2-.04, 1.71), bv=.012))
    nb2 = 8
    for i in range(nb2):
        bw = D/nb2; m = 'Carn_Red' if i % 2 else 'Carn_Cream'
        for s in (1, -1): p.append(bx('sb', (.08, bw, 1.1), m, loc=(s*(W/2-.04), -D/2+bw*(i+.5), 1.71), bv=.012))
    for sx in (1, -1):
        for sy in (1, -1):
            p.append(cyl('post', .075, 1.12, 'Gold', loc=(sx*(W/2), sy*(D/2), 1.71), n=14))
            p.append(ball('postB', .1, 'Gold', (sx*(W/2), sy*(D/2), 1.18), 12, 7))
    # brass grille in the front window, ticket slot below
    for i in range(11):
        x = -.85+i*.17; p.append(cyl('bar', .018, .62, 'Brass', loc=(x, -D/2+.06, 1.96), n=8))
    p.append(bx('grilleRail', (W-.1, .06, .06), 'Brass', loc=(0, -D/2+.06, 1.64), bv=.02))
    p.append(bx('backWallIn', (W-.2, .04, .45), 'Carn_Plum', loc=(0, D/2-.1, 1.45), bv=.01))
    p.append(bx('ceil', (W+.2, D+.2, .1), 'Carn_RedDeep', loc=(0, 0, 2.31), bv=.03))
    p.append(bx('ceilTrim', (W+.26, D+.26, .05), 'Gold', loc=(0, 0, 2.25), bv=.015))
    # roof: striped pyramid + scallops
    def rect_path(w, d, per_side):
        pts = []
        for (x0, y0), (x1, y1) in (((-w/2, -d/2), (w/2, -d/2)), ((w/2, -d/2), (w/2, d/2)), ((w/2, d/2), (-w/2, d/2)), ((-w/2, d/2), (-w/2, -d/2))):
            for i in range(per_side): t = i/per_side; pts.append((x0+(x1-x0)*t, y0+(y1-y0)*t))
        return pts
    base_r = rect_path(W+.5, D+.5, 16); top_r = rect_path(.26, .26, 16)
    roof = loft('roof', [[(x, y, 2.36) for x, y in base_r], [(x, y, 2.42) for x, y in base_r], [(x, y, 3.02) for x, y in top_r]], 'Carn_Red', angle=20)
    paint(roof, ['Carn_Red', 'Carn_Cream'], lambda c, n: (int(ang(c)/TAU*32)) % 2); p.append(roof)
    p.append(scallops('val', rect_path(W+.5, D+.5, 16), 2.42, .06, .2, 4, .03, ['Carn_Cream', 'Carn_Red']))
    p.append(bx('cap', (.34, .34, .08), 'Gold', loc=(0, 0, 3.04), bv=.02))
    p.append(ball('finial', .14, 'Gold', (0, 0, 3.22), 14, 9)); p.append(cyl('fpole', .025, .5, 'Gold', loc=(0, 0, 3.5), n=8))
    p.append(prism('flag', [(0, 0), (.5, -.1), (0, -.22)], .025, 'Carn_Magenta', loc=(.02, 0, 3.74), bv=.006))
    # marquee sign
    so = [(-.85, 0), (.85, 0), (.85, .32)] + [(.85*math.cos(a), .32+.2*math.sin(a)) for a in [math.pi*i/12 for i in range(1, 12)]] + [(-.85, .32)]
    sy = -D/2-.4
    sg = prism('sign', so, .1, 'Carn_Navy', loc=(0, sy, 2.4), bv=.02)
    sf = prism('signF', so, .06, 'Gold', loc=(0, sy+.06, 2.4), bv=.01)
    for v in sf.data.vertices: v.co.x *= 1.07; v.co.z = 2.4+(v.co.z-2.4)*1.12-.03
    p += [sg, sf]
    for x in (-.6, .6): p.append(bx('bracket', (.06, .5, .06), 'Brass', loc=(x, sy+.3, 2.5), bv=.015))
    for i, x in enumerate((-.5, 0, .5)): p.append(slab('sstar', star(.13 if i == 1 else .1, .05), 0, .03, 'Gold', bv=.005))
    for o, x, z in zip(p[-3:], (-.5, 0, .5), (2.62, 2.66, 2.62)):
        o.data.transform(Matrix.Rotation(math.radians(90), 4, 'X')); o.data.transform(Matrix.Translation((x, sy-.05, z))); o.data.update()
    for i in range(13):
        t = i/12; a = math.pi*t; x = .92*math.cos(a); z = 2.4+.36+.24*math.sin(a)
        p.append(ball('mb', .045, 'Carn_BulbWarm' if i % 2 else 'Carn_BulbPink', (x, sy-.06, z), 8, 5))
    # counter props
    p.append(cyl('roll', .1, .14, 'Carn_Red', loc=(.55, -D/2-.05, 1.33), rot=(0, 90, 0), n=16))
    p.append(bx('tix', (.1, .22, .005), 'Paper', loc=(.55, -D/2-.2, 1.245), bv=0))
    p.append(lathe('bell', [(0, 1.24), (.09, 1.24), (.085, 1.27), (.06, 1.32), (0, 1.34)], 'Brass', loc=(-.6, -D/2-.05, 0), n=16))
    p.append(ball('bellK', .018, 'Brass', (-.6, -D/2-.05, 1.36), 8, 5))
    return [join(p, 'ticket_booth')]

@prop(view=dict(d=(1.3, -1.4, .7), fill=.92))
def p_horn():
    """4 m brass-and-copper petal gramophone horn on a cabinet; mouth faces -Y (front)."""
    y0, y1, cz, Rm, r0, n, T, wall = 1.3, -1.65, 1.85, 1.45, .15, 60, 26, .05
    def rr(t): return r0+(Rm-r0)*t**2.4
    bm = bmesh.new(); out, inn = [], []
    for i in range(T+1):
        t = (i/T)**.8; y = y0+(y1-y0)*t; r = rr(t); ro, ri = [], []
        for j in range(n):
            a = TAU*j/n; f = 1+.035*t*math.sin(math.pi*((j % 6)/6))
            ro.append(bm.verts.new((r*f*math.cos(a), y, cz+r*f*math.sin(a)))); ri.append(bm.verts.new(((r*f-wall)*math.cos(a), y, cz+(r*f-wall)*math.sin(a))))
        out.append(ro); inn.append(ri)
    for i in range(T):
        for j in range(n):
            k = (j+1) % n
            f = bm.faces.new((out[i][j], out[i][k], out[i+1][k], out[i+1][j])); f.material_index = (j//6) % 2
            f = bm.faces.new((inn[i][j], inn[i+1][j], inn[i+1][k], inn[i][k])); f.material_index = 2+(j//6) % 2
    for j in range(n):
        k = (j+1) % n
        f = bm.faces.new((out[T][j], out[T][k], inn[T][k], inn[T][j])); f.material_index = 0
        f = bm.faces.new((out[0][j], inn[0][j], inn[0][k], out[0][k])); f.material_index = 0
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new('horn'); bm.to_mesh(me); bm.free(); hn = link(me, 'horn')
    for m in ('Brass', 'Copper', 'Carn_Red', 'Carn_Cream'): hn.data.materials.append(mat(m))
    smooth(hn, 30)
    p = [hn]
    for j in range(0, n, 6):
        a = TAU*j/n; pts = []
        for i in range(0, T+1, 2):
            t = (i/T)**.8; r = rr(t)+.012; pts.append((r*math.cos(a), y0+(y1-y0)*t, cz+r*math.sin(a)))
        p.append(tube('seam', pts, .026, 'Gold', n=5))
    p.append(torus('rim', Rm+.01, .075, 'Gold', (0, y1, cz), (90, 0, 0), n=64, k=8))
    p.append(cyl('collar', r0+.04, .14, 'Gold', loc=(0, y0+.02, cz), rot=(90, 0, 0), n=20))
    p.append(tube('elbow', [(0, y0, cz), (0, y0+.28, cz), (0, y0+.5, cz-.25), (0, y0+.52, cz-.6), (0, y0+.5, 1.0)], .14, 'Brass', n=16, smooth_pts=4))
    p.append(cyl('collar2', .2, .12, 'Gold', loc=(0, y0+.5, 1.0), n=20))
    # cabinet
    cy = 1.75
    p.append(box('cab', (1.3, 1.3, .8), 'Wood_Walnut', loc=(0, cy, .5), bv=.04))
    p.append(box('cabTop', (1.42, 1.42, .1), 'Wood_Gloss', loc=(0, cy, .93), bv=.03))
    p.append(box('cabBase', (1.42, 1.42, .1), 'Wood_Gloss', loc=(0, cy, .14), bv=.03))
    for sx in (1, -1):
        for sy in (1, -1): p.append(ball('foot', .07, 'Gold', (sx*.6, cy+sy*.6, .05), 10, 6)); p.append(cyl('corner', .04, .78, 'Gold', loc=(sx*.66, cy+sy*.66, .52), n=8))
    for rz, (dx, dy) in ((0, (0, -.66)), (90, (.66, 0)), (180, (0, .66)), (-90, (-.66, 0))):
        p.append(box('inset', (.9, .03, .5), 'Wood_Oak', loc=(dx, cy+dy, .52), rot=(0, 0, rz), bv=.015))
    p.append(cyl('crankHub', .08, .08, 'Brass', loc=(.71, cy, .55), rot=(0, 90, 0), n=12))
    p.append(tube('crank', [(.72, cy, .55), (.86, cy, .55), (.86, cy, .78), (.98, cy, .78)], .025, 'Brass', n=6))
    p.append(cyl('knob', .05, .14, 'Wood_Gloss', loc=(1.04, cy, .78), rot=(0, 90, 0), n=10))
    # cradle under the bell
    t = (y0-(-.9))/(y0-y1); zc = cz-rr(t)
    p.append(lathe('cradle', [(0, 0), (.32, 0), (.32, .1), (.22, .16), (.15, .3), (.18, .5), (.13, .7), (.13, zc-.16), (.2, zc-.1), (0, zc-.1)], 'Wood_Walnut', loc=(0, -.9, 0), n=20))
    p.append(box('saddle', (.5, .25, .14), 'Brass', loc=(0, -.9, zc-.05), bv=.03))
    return [join(ground(p), 'horn')]

@prop(view=dict(d=(1.2, -1.5, .5)))
def p_pin():
    """2 m juggling pin, standing on its body."""
    pr = [(0, 0), (.26, 0), (.31, .05), (.34, .18), (.36, .32), (.36, .42), (.34, .58), (.3, .74), (.25, .86), (.19, .98), (.14, 1.1), (.11, 1.2)]
    pr += [(.1, 1.24+i*.05) for i in range(12)] + [(.12, 1.84), (.15, 1.88), (.15, 1.95), (.11, 2.0), (0, 2.02)]
    o = lathe('pin', pr, 'Carn_Cream', n=40)
    def f(c, n):
        z = c.z
        if z < .03: return 2
        if z > 1.8: return 2
        if z > 1.2: return 3 if int(ang(c)/TAU*40+1e-4)//5 % 2 else 1
        if .25 < z < .37 or .6 < z < .66: return 1
        if .37 < z < .6: return 4
        if 1.08 < z < 1.2: return 1
        return 0
    paint(o, ['Carn_Cream', 'Gold', 'Carn_Red', 'Carn_Magenta', 'Carn_Red'], f)
    for v in o.data.vertices:  # twist the handle so the tape stripes spiral cleanly
        if 1.2 < v.co.z < 1.82:
            t = (v.co.z-1.2)*6.0; c, s_ = math.cos(t), math.sin(t); x, y = v.co.x, v.co.y; v.co.x, v.co.y = x*c-y*s_, x*s_+y*c
        elif v.co.z >= 1.82:
            t = .62*6.0; c, s_ = math.cos(t), math.sin(t); x, y = v.co.x, v.co.y; v.co.x, v.co.y = x*c-y*s_, x*s_+y*c
    return [o]

@prop(view=dict(d=(.6, -1.6, .45), fill=.9))
def p_bulb_string():
    """6 m twisted-cable string of carnival bulbs (glowing)."""
    p = []; cols = ['Carn_BulbWarm', 'Carn_BulbPink', 'Carn_BulbTeal', 'Carn_BulbWarm', 'Glow_Amber']
    def wz(x): return .5+.55*(x/3)**2
    pts = [(-3+6*i/80, 0, wz(-3+6*i/80)) for i in range(81)]
    for ph in (0, math.pi):
        tw = [(x, .018*math.cos(ph+i*.9), z+.018*math.sin(ph+i*.9)) for i, (x, y, z) in enumerate(pts)]
        p.append(tube('wire', tw, .016, 'Plastic_Black', n=5))
    for s in (-1, 1):
        p.append(torus('eye', .07, .018, 'Brass', (s*3.06, 0, wz(3)), (90, 0, 0), n=14, k=6))
    for i in range(12):
        x = -2.75+i*.5; z = wz(x)
        p.append(cyl('drop', .012, .08, 'Plastic_Black', loc=(x, 0, z-.04), n=6))
        p.append(lathe('socket', [(0, z-.22), (.055, z-.22), (.06, z-.18), (.05, z-.1), (.03, z-.07), (0, z-.07)], 'Brass', loc=(x, 0, 0), n=12))
        bl = [(0, -.22), (.045, -.22), (.075, -.29), (.1, -.36), (.105, -.42), (.085, -.48), (.045, -.52), (0, -.53)]
        p.append(lathe('bulb', [(r, z+dz) for r, dz in bl][::-1], cols[i % 5], loc=(x, 0, 0), n=14))
    lo, _ = bbox(p)
    for o in p: move(o, (0, 0, -lo.z))
    return [join(p, 'bulb_string')]

if __name__ == '__main__':
    run()
