"""Helpers shared by the z10_aurora / z11_mothglass / z12_starwell kit scripts (kit-local, not part of common.py)."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
import bpy, bmesh, math, random
from mathutils import Vector, Matrix, Euler, noise

PREVIEW_ROOT = os.path.join(ROOT, 'build', 'art_preview')
V = Vector


def tris_of(objs):
    return sum(len(p.vertices) - 2 for o in objs if o.type == 'MESH' for p in o.data.polygons)


def bbox(objs):
    lo = V((1e9, 1e9, 1e9)); hi = V((-1e9, -1e9, -1e9))
    for o in objs:
        for v in o.data.vertices:
            p = o.matrix_world @ v.co
            lo = V(map(min, lo, p)); hi = V(map(max, hi, p))
    return lo, hi


def slot(o, name):
    """Material slot index for palette material `name` on o (adds it if missing)."""
    for i, m in enumerate(o.data.materials):
        if m and m.name == name: return i
    o.data.materials.append(mat(name)); return len(o.data.materials) - 1


def face_mats(o, fn):
    """fn(centre, normal, poly) -> palette name or None (keep). World-space centre/normal."""
    M = o.matrix_world; N = M.to_3x3()
    for p in o.data.polygons:
        r = fn(M @ p.center, (N @ p.normal).normalized(), p)
        if r: p.material_index = slot(o, r)
    return o


def mesh_from_bm(name, bm, m):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); return link(me, name, m)


def hull(name, pts, m, bv=.04, seg=2, angle=25, flat=True):
    """Faceted convex hull of points (ice, crystal, rock)."""
    bm = bmesh.new()
    for p in pts: bm.verts.new(p)
    r = bmesh.ops.convex_hull(bm, input=bm.verts)
    dead = {g for g in r['geom_interior'] + r['geom_unused'] if isinstance(g, bmesh.types.BMVert)}
    if dead: bmesh.ops.delete(bm, geom=list(dead), context='VERTS')
    loose = [v for v in bm.verts if not v.link_faces]
    if loose: bmesh.ops.delete(bm, geom=loose, context='VERTS')
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(2), verts=bm.verts, edges=bm.edges)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = mesh_from_bm(name, bm, m)
    if bv: bevel(o, bv, seg, angle)
    return smooth(o, 20 if flat else 60)


def frame_of(axis):
    a = V(axis).normalized(); ref = V((0, 0, 1)) if abs(a.z) < .9 else V((1, 0, 0))
    x = a.cross(ref).normalized(); y = a.cross(x); return a, x, y


def crystal(name, base, axis, length, r, m, sides=6, tip=.3, flat=False, jit=.12, twist=0.0, taper=.9, bv=.02):
    """Faceted crystal: n-sided prism along `axis` with a pointed (or flat-cut) tip."""
    a, x, y = frame_of(axis); b = V(base); pts = []
    body = length * (1 - tip)
    for k in range(sides):
        ang = twist + 2*math.pi*k/sides; rr = r * (1 + random.uniform(-jit, jit))
        d = x*math.cos(ang) + y*math.sin(ang)
        pts.append(b + d*rr*1.02 - a*r*.2)
        pts.append(b + d*rr*taper + a*body)
        if flat: pts.append(b + d*rr*taper*.72 + a*(length))
    if not flat: pts.append(b + a*length + (x*random.uniform(-.1, .1) + y*random.uniform(-.1, .1))*r)
    return hull(name, pts, m, bv=bv, seg=1, angle=20)


def icicle(name, top, length, r, m, n=10, rip=5, rot=(0, 0, 0), K=14):
    """Hanging icicle from `top` downward: rippled, slightly lumpy cone, origin-free (world coords)."""
    ph = random.uniform(0, 6.28)
    prof = [(0, r*.25), (r*1.05, r*.2)]
    for i in range(K + 1):
        t = i / K
        rr = r * (1 - t)**1.25 * (1 + .14*math.sin(t*rip*math.pi*2 + ph))
        prof.append((max(rr, .01) if i < K else 0, -t*length))
    o = lathe(name, prof, m, n=n, angle=60)
    # bend a little
    bx, by = random.uniform(-.08, .08), random.uniform(-.08, .08)
    for v in o.data.vertices:
        t = -v.co.z/length; v.co.x += bx*length*t*t; v.co.y += by*length*t*t
    o.data.transform(Euler([math.radians(v) for v in rot]).to_matrix().to_4x4())
    o.data.transform(Matrix.Translation(V(top))); o.data.update(); return o


def snow_cap(name, centre, rx, ry, h, m, res=None, sm=4, decimate=.35, lobes=9):
    """A lumpy snow cushion: cluster of soft ellipsoids, voxel-remeshed and relaxed."""
    c = V(centre); els = [('ell', c, (rx*.7, ry*.7, h))]
    for i in range(lobes):
        a = random.uniform(0, 6.28); d = math.sqrt(random.random())*.8
        s = random.uniform(.32, .55)
        els.append(('ell', c + V((math.cos(a)*rx*d, math.sin(a)*ry*d, -h*random.uniform(0, .35))), (rx*s, ry*s, h*random.uniform(.55, 1.0))))
    res = res or max(.012, min(rx, ry)*.07)
    return blob(name, els, m, res=res, sm=sm, decimate=decimate)


def snow_drape(name, targets, centre, rx, ry, h, m, res=None, droop=1.6, decimate=.35, lobes=9):
    """Snow that drapes over `targets`: lumpy cushion whose underside follows the surface below
    and whose edges droop over the rim where there is no surface underneath."""
    from mathutils.bvhtree import BVHTree
    o = snow_cap(name, centre, rx, ry, h, m, res=res, sm=4, decimate=decimate, lobes=lobes)
    vs, fs = [], []
    for t in targets:
        b = len(vs); M = t.matrix_world
        vs += [M @ v.co for v in t.data.vertices]; fs += [tuple(b + i for i in p.vertices) for p in t.data.polygons]
    tree = BVHTree.FromPolygons(vs, fs)
    cz = V(centre).z
    for v in o.data.vertices:
        hit = tree.ray_cast(V((v.co.x, v.co.y, cz + 50)), V((0, 0, -1)), 200)
        rel = v.co.z - cz
        floor = cz - h*droop
        surf = max(hit[0].z, floor) if hit[0] is not None else floor
        v.co.z = surf + (rel if rel > 0 else rel*.6) + h*.15
    o.data.update(); return smooth(o, 180)


def displace(o, fn):
    for v in o.data.vertices: v.co = fn(v.co)
    o.data.update(); return o


def decimate(o, ratio):
    d = o.modifiers.new('d', 'DECIMATE'); d.ratio = ratio; return apply_mods(o)


def tri_count(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)


def run_kit(sub, props, bg='#2A3350', ao_dist=1.0):
    """props: list of (name, builder, opts). builder() returns the list of top-level objects to export.
    opts: ao (AO distance), cam (direction), zoom, look_z (fraction of height)."""
    only = [s for s in os.environ.get('ONLY', '').split(',') if s]
    pdir = os.path.join(PREVIEW_ROOT, sub); os.makedirs(pdir, exist_ok=True)
    for name, fn, opt in props:
        if only and name not in only: continue
        reset(); random.seed(sum(map(ord, name)) * 7919)
        objs = [o for o in fn() if o]
        for o in [o for o in bpy.context.scene.objects if o not in objs]: bpy.data.objects.remove(o)
        for o in objs:
            o.data.validate(); uv_box(o, .5)
        bake_ao(objs, dist=opt.get('ao', ao_dist), rays=opt.get('rays', 32))
        export(name, objs, sub=sub)
        lo, hi = bbox(objs); c = (lo + hi) / 2; size = (hi - lo).length
        look = V((c.x, c.y, lo.z + (hi.z - lo.z) * opt.get('look_z', .5)))
        d = V(opt.get('cam', (.95, -1.35, .75))).normalized()
        cam = look + d * size * opt.get('zoom', 1.55)
        preview(os.path.join(pdir, name + '.png'), cam=tuple(cam), look=tuple(look), bg=bg, key=opt.get('key', 1.0))
        print(f'PROP {name} tris={tris_of(objs)} objs={[o.name for o in objs]} origins={[tuple(round(x, 3) for x in o.location) for o in objs]}')
    names = [p[0] for p in props]
    contact_sheet([os.path.join(pdir, n + '.png') for n in names], os.path.join(PREVIEW_ROOT, sub + '.png'), cols=4)
