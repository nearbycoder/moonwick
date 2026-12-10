"""Helpers shared by the z01_harbor / z02_rooftops / z03_teatime kit scripts (kit-local, not part of common.py)."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
import bpy, bmesh, math, random
from mathutils import Vector, Matrix, Euler, noise

PREVIEW_ROOT = os.path.join(ROOT, 'build', 'art_preview')


def tris_of(objs):
    return sum(len(p.vertices) - 2 for o in objs if o.type == 'MESH' for p in o.data.polygons)


def bbox(objs):
    lo = Vector((1e9, 1e9, 1e9)); hi = Vector((-1e9, -1e9, -1e9))
    for o in objs:
        for v in o.data.vertices:
            p = o.matrix_world @ v.co
            lo = Vector(map(min, lo, p)); hi = Vector(map(max, hi, p))
    return lo, hi


def run_kit(sub, props, ao_dist=1.0, bg='#5C6A7A'):
    """props: list of (name, builder, opts). builder() returns list of objects to export (first = main)."""
    only = [s for s in os.environ.get('ONLY', '').split(',') if s]
    pdir = os.path.join(PREVIEW_ROOT, sub); os.makedirs(pdir, exist_ok=True)
    report = []
    for name, fn, opt in props:
        if only and name not in only: continue
        reset(); random.seed(hash(name) & 0xffff)
        objs = fn()
        objs = [o for o in objs if o]
        for o in objs:
            # drop any leftover helper objects' modifiers & make sure origin/scale are clean
            o.data.validate()
        stray = [o for o in bpy.context.scene.objects if o not in objs]
        for o in stray: bpy.data.objects.remove(o)
        bake_ao(objs, dist=opt.get('ao', ao_dist), rays=32)
        export(name, objs, sub=sub)
        t = tris_of(objs); report.append((name, t, [(o.name, tuple(round(c, 3) for c in o.location)) for o in objs[1:]]))
        lo, hi = bbox(objs); c = (lo + hi) / 2; ext = (hi - lo)
        rad = max(ext.length / 2, .5)
        d = Vector(opt.get('dir', (.95, -1.55, .95))).normalized()
        look = Vector(opt.get('look', (c.x, c.y, lo.z + ext.z * .45)))
        cam = opt.get('cam') or tuple(look + d * rad * opt.get('dist', 3.1))
        preview(os.path.join(pdir, name + '.png'), cam=cam, look=tuple(look), lens=opt.get('lens', 50), bg=bg)
    with open(os.path.join(pdir, '_tris.txt'), 'a') as f:
        for n, t, parts in report: f.write(f'{n} {t} {parts}\n')
    for n, t, parts in report: print(f'PROP {n} tris={t} parts={parts}')
    names = [p[0] for p in props]
    contact_sheet([os.path.join(pdir, n + '.png') for n in names], os.path.join(PREVIEW_ROOT, sub + '.png'), cols=4)


# ---------- geometry helpers ----------

def jitter(o, amt, seed=0, scale=1.0, axes=(1, 1, 1)):
    """Displace verts with smooth noise (coincident verts move together so nothing cracks)."""
    off = Vector((seed * 7.31, seed * 3.17, seed * 1.91))
    for v in o.data.vertices:
        p = (o.matrix_world @ v.co) * scale + off
        n = noise.noise_vector(p)
        v.co += Vector((n.x * axes[0], n.y * axes[1], n.z * axes[2])) * amt
    o.data.update(); return o


def wobble(o, amt, seed=0):
    """Small random rigid rotation+offset for hand-made placement."""
    r = random.Random(seed)
    c = sum((v.co for v in o.data.vertices), Vector()) / max(1, len(o.data.vertices))
    M = Matrix.Translation(c) @ Euler((r.uniform(-amt, amt), r.uniform(-amt, amt), r.uniform(-amt, amt))).to_matrix().to_4x4() @ Matrix.Translation(-c)
    o.data.transform(M); o.data.update(); return o


def sector(name, r0, r1, a0, a1, z0, z1, m, n=None, bv=.03, seg=1):
    """Curved block: annulus sector between radii r0..r1, angles a0..a1 (rad), heights z0..z1."""
    if n is None: n = max(2, int(abs(a1 - a0) / math.radians(7)) + 1)
    bm = bmesh.new(); rings = []
    for i in range(n + 1):
        a = a0 + (a1 - a0) * i / n; ca, sa = math.cos(a), math.sin(a)
        rings.append([bm.verts.new((r * ca, r * sa, z)) for r, z in ((r0, z0), (r1, z0), (r1, z1), (r0, z1))])
    for a, b in zip(rings, rings[1:]):
        for k in range(4): bm.faces.new((a[k], b[k], b[(k + 1) % 4], a[(k + 1) % 4]))
    bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = link(me, name, m)
    if bv: bevel(o, bv, seg, 30)
    return smooth(o, 35)


def loft(name, rings, m, closed_u=True, cap=True, angle=50):
    """rings: list of lists of points (same count). Builds a skinned surface; caps ends if closed."""
    bm = bmesh.new(); vs = [[bm.verts.new(p) for p in r] for r in rings]; k = len(rings[0])
    for a, b in zip(vs, vs[1:]):
        for i in range(k if closed_u else k - 1):
            j = (i + 1) % k; bm.faces.new((a[i], a[j], b[j], b[i]))
    if cap and closed_u:
        bm.faces.new(vs[0][::-1]); bm.faces.new(vs[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = link(me, name, m); return smooth(o, angle)


def rope(name, pts, r, m='Rope', n=7, twist=.18, closed=False):
    """Rope: Catmull-Rom tube with a ridged radius so it reads as twisted strands."""
    P = [Vector(p) for p in pts]; Q = []; N = len(P)
    for i in range(N if closed else N - 1):
        p0 = P[(i - 1) % N] if closed or i > 0 else P[0]; p1 = P[i]; p2 = P[(i + 1) % N]; p3 = P[(i + 2) % N] if closed or i + 2 < N else P[-1]
        steps = max(2, int((p2 - p1).length / (r * 1.7)))
        for s in range(steps):
            t = s / steps
            Q.append(.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    if not closed: Q.append(P[-1])
    radii = [r * (1 - twist * .5 + twist * .5 * math.cos(i * math.pi)) for i in range(len(Q))]
    return tube(name, [tuple(q) for q in Q], r, m, n=n, closed=closed, radii=radii)


def coil(name, R, r, turns, m='Rope', loc=(0, 0, 0), shrink=0.0, rise=None):
    """Coiled rope pile: a spiral of `turns` loops starting at radius R, stacking upward by `rise` per turn."""
    pts = []; steps = int(turns * 16); rise = r * 1.7 if rise is None else rise
    for i in range(steps + 1):
        t = i / steps; a = t * turns * 2 * math.pi; rr = R - shrink * R * t
        pts.append((loc[0] + rr * math.cos(a), loc[1] + rr * math.sin(a), loc[2] + r + t * turns * rise))
    return rope(name, pts, r, m)


def stud(name, r, h, m, loc, normal=(0, 0, 1), n=8):
    """Low-poly rivet / bolt head (dome) facing `normal`."""
    prof = [(r, 0), (r, h * .35), (r * .75, h * .8), (r * .35, h), (0, h)]
    o = lathe(name, prof + [], m, n=n, angle=60)
    q = Vector(normal).normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4()
    o.data.transform(Matrix.Translation(loc) @ q); o.data.update(); return o


def plank(name, L, W, T, m, loc=(0, 0, 0), rot=(0, 0, 0), bv=.03, seed=None, jit=.0):
    o = box(name, (L, W, T), m, (0, 0, 0), (0, 0, 0), bv=bv, seg=2)
    if seed is not None: wobble(o, jit or .02, seed)
    return xform(o, loc, rot)


def band(name, prof_r, z, w, t, m, n=48):
    """Flat strap ring hugging radius prof_r at height z (width w, thickness t)."""
    bm = bmesh.new(); sec = [(prof_r - .01, -w / 2), (prof_r + t * .8, -w / 2), (prof_r + t, -w * .3), (prof_r + t, w * .3), (prof_r + t * .8, w / 2), (prof_r - .01, w / 2)]
    rings = [[bm.verts.new((r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), z + dz)) for r, dz in sec] for i in range(n)]
    k = len(sec)
    for i in range(n):
        a, b = rings[i], rings[(i + 1) % n]
        for j in range(k): bm.faces.new((a[j], b[j], b[(j + 1) % k], a[(j + 1) % k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); return smooth(link(me, name, m), 50)


def ring_of(fn, n, R, z=0, a0=0.0):
    """Call fn(i, angle, (x,y,z)) for n points around a circle; returns objects."""
    out = []
    for i in range(n):
        a = a0 + 2 * math.pi * i / n
        out.append(fn(i, a, (R * math.cos(a), R * math.sin(a), z)))
    return out


def recolor_faces(o, matname, pred):
    """Assign material `matname` to faces whose world centre satisfies pred(center, normal)."""
    m = mat(matname)
    if m.name not in [s.name for s in o.data.materials if s]: o.data.materials.append(m)
    idx = [s.name if s else '' for s in o.data.materials].index(m.name)
    M = o.matrix_world; N = M.to_3x3()
    for p in o.data.polygons:
        if pred(M @ p.center, (N @ p.normal).normalized()): p.material_index = idx
    return o


def finish(objs, name):
    """Join kit parts into one export object."""
    objs = [x for x in objs if x]
    if os.environ.get('TRIDEBUG'):
        agg = {}
        for x in objs:
            k = x.name.split('.')[0]; a = agg.setdefault(k, [0, 0]); a[0] += 1; a[1] += tris_of([x])
        print('TRIS', name, sorted(agg.items(), key=lambda kv: -kv[1][1])[:30])
    o = join(objs, name)
    return o
