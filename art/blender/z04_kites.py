"""Kite Orchard (z04_kites): windy golden light, painted silk, bamboo, string, apples.
Build: blender -b --factory-startup -P art/blender/z04_kites.py   (ONLY=windmill,spool to rebuild some)"""
import sys, os, math, random, zlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
import bpy, bmesh
from mathutils import Vector, Matrix, noise
from mathutils.bvhtree import BVHTree

SUB = 'z04_kites'; BG = '#7D6B57'
PREV = os.path.join(ROOT, 'build', 'art_preview', SUB)
FONT = '/System/Library/Fonts/Supplemental/Georgia Bold.ttf'
REG = []
def prop(fn): REG.append(fn); return fn

# ---------------------------------------------------------------- kit helpers
def orient(o, d, loc=(0, 0, 0), roll=0):
    """Rotate mesh so local +Z points along d, then move to loc."""
    d = Vector(d).normalized(); q = Vector((0, 0, 1)).rotation_difference(d)
    o.data.transform(Matrix.Translation(Vector(loc)) @ q.to_matrix().to_4x4() @ Matrix.Rotation(math.radians(roll), 4, 'Z')); o.data.update(); return o

def rod(name, p0, p1, r, m, n=16, bv=.01, r2=None):
    p0, p1 = Vector(p0), Vector(p1)
    return orient(cyl(name, r, (p1-p0).length, m, n=n, bv=bv, r2=r2), p1-p0, (p0+p1)/2)

def ring(name, R, r, m, p=(0, 0, 0), d=(0, 0, 1), n=24, k=8, scale=(1, 1, 1)):
    return orient(torus(name, R, r, m, n=n, k=k, scale=scale), d, p)

def flat(name, pts, th, m, z=0, bv=.01, seg=2, holes=()):
    """2D outline in XY, thickness th along Z centred on z."""
    return prism(name, pts, th, m, loc=(0, 0, z), rot=(-90, 0, 0), bv=bv, seg=seg, holes=holes)

def circ(r, n=32, cx=0, cy=0, a0=0):
    return [(cx+r*math.cos(a0+2*math.pi*i/n), cy+r*math.sin(a0+2*math.pi*i/n)) for i in range(n)]

def densify(pts, step=.1, closed=True):
    out = []; N = len(pts)
    for i in range(N if closed else N-1):
        a, b = Vector(pts[i]), Vector(pts[(i+1) % N]); k = max(1, int((b-a).length/step))
        for j in range(k): out.append(tuple(a.lerp(b, j/k)))
    if not closed: out.append(tuple(pts[-1]))
    return out

def spline(pts, k=6, closed=False):
    P = [Vector(p) for p in pts]; N = len(P); out = []
    for i in range(N if closed else N-1):
        p0 = P[(i-1) % N] if closed or i > 0 else P[0]; p1 = P[i]; p2 = P[(i+1) % N]; p3 = P[(i+2) % N] if closed or i+2 < N else P[-1]
        for s in range(k):
            t = s/k; out.append(.5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t**3))
    if not closed: out.append(P[-1])
    return out

def ribbon(name, pts, w, th, m, up=(0, 0, 1)):
    """Flat strip along a polyline (w wide in the plane ⟂ to up, th thick along up)."""
    P = [Vector(p) for p in pts]; U = Vector(up); bm = bmesh.new(); rings = []
    for i, p in enumerate(P):
        t = (P[min(i+1, len(P)-1)]-P[max(i-1, 0)]).normalized(); s = t.cross(U)
        if s.length < 1e-4: s = t.cross(Vector((1, 0, 0)))
        s.normalize(); nn = s.cross(t).normalized()
        rings.append([bm.verts.new(p+s*w/2+nn*th/2), bm.verts.new(p-s*w/2+nn*th/2), bm.verts.new(p-s*w/2-nn*th/2), bm.verts.new(p+s*w/2-nn*th/2)])
    for a, b in zip(rings, rings[1:]):
        for k in range(4): bm.faces.new((a[k], a[(k+1) % 4], b[(k+1) % 4], b[k]))
    bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); return smooth(link(me, name, m), 35)

def text_mesh(name, s, m, size, depth, res=3):
    cu = bpy.data.curves.new(name, 'FONT'); cu.body = s; cu.size = size; cu.extrude = depth/2; cu.resolution_u = res
    cu.align_x = 'CENTER'; cu.align_y = 'CENTER'
    if os.path.exists(FONT): cu.font = bpy.data.fonts.load(FONT, check_existing=True)
    tmp = bpy.data.objects.new('t', cu); bpy.context.scene.collection.objects.link(tmp)
    dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg)); bpy.data.objects.remove(tmp)
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); bm.to_mesh(me); bm.free()
    return smooth(link(me, name, m), 30)

def solidify(o, t, off=-1):
    s = o.modifiers.new('so', 'SOLIDIFY'); s.thickness = t; s.offset = off; s.use_even_offset = True; return apply_mods(o)

def grid_tri(name, a, b, c, m, n, zf):
    """Triangular patch a,b,c subdivided n times; z displaced by zf(u,v,w)."""
    bm = bmesh.new(); idx = {}
    for i in range(n+1):
        for j in range(n+1-i):
            u, v = i/n, j/n; w = 1-u-v; p = a*w+b*u+c*v; p = Vector((p.x, p.y, p.z+zf(u, v, w))); idx[i, j] = bm.verts.new(p)
    for i in range(n):
        for j in range(n-i):
            bm.faces.new((idx[i, j], idx[i+1, j], idx[i, j+1]))
            if i+j < n-1: bm.faces.new((idx[i+1, j], idx[i+1, j+1], idx[i, j+1]))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); return smooth(link(me, name, m), 60)

def grid_quad(name, corners, m, nu, nv, zf):
    a, b, c, d = [Vector(p) for p in corners]; bm = bmesh.new(); vs = {}
    for i in range(nu+1):
        for j in range(nv+1):
            u, v = i/nu, j/nv; p = (a.lerp(b, u)).lerp(d.lerp(c, u), v); vs[i, j] = bm.verts.new(p+zf(u, v))
    for i in range(nu):
        for j in range(nv): bm.faces.new((vs[i, j], vs[i+1, j], vs[i+1, j+1], vs[i, j+1]))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); return smooth(link(me, name, m), 60)

def jitter(o, amt, seed=0, scale=1.0):
    for v in o.data.vertices:
        v.co += Vector((noise.noise(v.co*scale+Vector((seed, 0, 0))), noise.noise(v.co*scale+Vector((0, seed+7, 0))), noise.noise(v.co*scale+Vector((0, 0, seed+13)))))*amt
    o.data.update(); return o

def bounds(objs):
    pts = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
    return Vector([min(p[i] for p in pts) for i in range(3)]), Vector([max(p[i] for p in pts) for i in range(3)])

def ground(objs, xy=None):
    mn, mx = bounds(objs)
    c = Vector(xy) if xy is not None else (mn+mx)/2
    for o in objs: xform(o, (-c[0], -c[1], -mn.z))
    return Vector((-c[0], -c[1], -mn.z))

def cam_for(objs, d=(1.0, -1.5, .8), zoom=1.0, look=(0, 0, 0)):
    mn, mx = bounds(objs); c = (mn+mx)/2+Vector(look); r = (mx-mn).length/2
    return tuple(c+Vector(d).normalized()*r*3.0/zoom), tuple(c)

def run():
    os.makedirs(PREV, exist_ok=True)
    only = [s for s in os.environ.get('ONLY', '').split(',') if s]
    for fn in REG:
        name = fn.__name__
        if only and name not in only: continue
        reset(); random.seed(zlib.crc32(name.encode()))
        r = fn(); objs = r['objs']; piv = r.get('pivots', {})
        for o in objs: uv_box(o)
        bake_ao(objs, dist=r.get('ao', .8), strength=r.get('aok', 1.0))
        for o in objs:
            if o.name in piv: set_origin(o, piv[o.name])
        bpy.context.view_layer.update()
        export(name, objs, sub=SUB)
        for o in objs: print(f'  part {o.name} origin={tuple(round(x, 3) for x in o.location)} tris={sum(len(p.vertices)-2 for p in o.data.polygons)}')
        cam, look = cam_for(r.get('frame', objs), r.get('view', (1.0, -1.5, .8)), r.get('zoom', 1.0), r.get('look', (0, 0, 0)))
        if 'pose' in r: r['pose'](objs); bpy.context.view_layer.update()
        preview(os.path.join(PREV, name+'.png'), cam=cam, look=look, bg=BG)
    contact_sheet([os.path.join(PREV, f.__name__+'.png') for f in REG], os.path.join(ROOT, 'build', 'art_preview', SUB+'.png'))

# ---------------------------------------------------------------- kite-specific helpers
def bamboo(name, p0, p1, r, every=.55, cap='Kite_BambooNode'):
    p0, p1 = Vector(p0), Vector(p1); d = p1-p0; L = d.length
    out = [rod(name, p0, p1, r, 'Kite_Bamboo', n=12, bv=min(.02, r*.3))]
    k = max(1, round(L/every))
    for i in range(1, k): out.append(ring(name+'n', r*1.0, r*.3, 'Kite_BambooNode', p0+d*(i/k), d, n=12, k=5))
    for p in (p0, p1): out.append(ring(name+'c', r*.9, r*.28, cap, p-d.normalized()*r*.2*(1 if p is p1 else -1), d, n=12, k=5))
    return out

def lash(p, d, r, count=4, m='Kite_String', pitch=None):
    d = Vector(d).normalized(); pitch = pitch or r*.55
    return [ring('lash', r*1.02, r*.22, m, Vector(p)+d*(i-(count-1)/2)*pitch, d, n=12, k=5) for i in range(count)]

def apple(name, R, p, m='Kite_Apple', up=(0, 0, 1)):
    prof = [(0, -R*.92)]
    for i in range(1, 8):
        f = math.pi*i/8; prof.append((R*math.sin(f)*(.86+.2*(i/8)), -R*1.02*math.cos(f)))
    prof.append((0, R*.82))
    a = lathe(name, prof, m, n=12, angle=80)
    st = rod('st', (0, 0, R*.7), (R*.15, 0, R*1.3), R*.06, 'Kite_Stem', n=5, bv=0)
    lf = flat('lf', [(0, 0), (R*.35, R*.18), (R*.75, 0), (R*.35, -R*.18)], R*.05, 'Kite_LeafDark', bv=0)
    xform(lf, (R*.1, 0, R*.95), (0, -25, 30))
    o = join([a, st, lf], name)
    return orient(o, up, p, roll=random.uniform(0, 360))

def bow(name, m, w=.5, h=.32):
    pts = [(-w/2, h/2), (-.05, .06), (.05, .06), (w/2, h/2), (w/2, -h/2), (.05, -.06), (-.05, -.06), (-w/2, -h/2)]
    b = flat(name, pts, .035, m, bv=.008)
    k = flat('knot', circ(.07, 10), .07, m, bv=.01)
    return join([b, k], name)

# ---------------------------------------------------------------- props
@prop
def kite_diamond():
    T, B, L, R, C = Vector((0, 1.6, 0)), Vector((0, -2.4, 0)), Vector((-1.45, .35, 0)), Vector((1.45, .35, 0)), Vector((0, .35, 0))
    panels = [(T, L, C, 'Kite_SilkRed'), (T, C, R, 'Kite_SilkCream'), (L, B, C, 'Kite_SilkCream'), (C, B, R, 'Kite_SilkRed')]
    bill = .16
    def bary(p, a, b, c):
        v0, v1, v2 = b-a, c-a, p-a; d00, d01, d11, d20, d21 = v0.dot(v0), v0.dot(v1), v1.dot(v1), v2.dot(v0), v2.dot(v1)
        den = d00*d11-d01*d01; u = (d11*d20-d01*d21)/den; v = (d00*d21-d01*d20)/den; return u, v, 1-u-v
    def kz(x, y):
        p = Vector((x, y, 0))
        for a, b, c, _ in panels:
            u, v, w = bary(p, a, b, c)
            if min(u, v, w) > -1e-3: return bill*27*max(0, u)*max(0, v)*max(0, w)
        return 0.0
    P = []
    for a, b, c, m in panels:
        s = grid_tri('silk', a, b, c, m, 10, lambda u, v, w: bill*27*u*v*w); solidify(s, .06); P.append(s)
    def decal(pts, m, th=.03, holes=()):
        d = flat('dec', densify(pts, .12), th, m, bv=.006, holes=[densify(h, .12) for h in holes])
        for v in d.data.vertices: v.co.z += kz(v.co.x, v.co.y)+th/2+.004
        d.data.update(); return d
    # painted panel frames (inset triangles) and a sun medallion
    for a, b, c, m in panels:
        cen = (a+b+c)/3; col = 'Kite_SilkGold' if m == 'Kite_SilkRed' else 'Kite_SilkTeal'
        o1 = [tuple(cen+(q-cen)*.82)[:2] for q in (a, b, c)]; o2 = [tuple(cen+(q-cen)*.7)[:2] for q in (a, b, c)]
        P.append(decal(o1, col, holes=[o2]))
        st = [(cen.x+(.26 if i % 2 == 0 else .09)*math.cos(math.pi*i/4+math.pi/2), cen.y+(.26 if i % 2 == 0 else .09)*math.sin(math.pi*i/4+math.pi/2)) for i in range(8)]
        P.append(decal(st, 'Kite_SilkIndigo' if m == 'Kite_SilkCream' else 'Kite_SilkCream'))
    rays = []
    for i in range(8):
        a0 = math.radians(22.5+45*i); w = math.radians(9)
        rays.append(decal([(C.x+.62*math.cos(a0-w), C.y+.62*math.sin(a0-w)), (C.x+1.02*math.cos(a0), C.y+1.02*math.sin(a0)), (C.x+.62*math.cos(a0+w), C.y+.62*math.sin(a0+w))], 'Kite_SilkGold'))
    P += rays
    P.append(decal(circ(.6, 40, C.x, C.y), 'Kite_SilkIndigo', holes=[circ(.48, 40, C.x, C.y)]))
    # bamboo spars on the face, bowed cross spar
    r1, r2 = .075, .065
    P += bamboo('spine', T+Vector((0, .16, r1)), B-Vector((0, .16, -r1)), r1)
    P += bamboo('cross', L+Vector((-.14, 0, 2*r1+r2-.02)), R+Vector((.14, 0, 2*r1+r2-.02)), r2)
    P += lash(C+Vector((0, 0, r1)), (0, 1, 0), r1, 5)
    P += lash(C+Vector((0, 0, 2*r1+r2-.02)), (1, 0, 0), r2, 5)
    P.append(cyl('boss', .2, .12, 'Brass', loc=(C.x, C.y, 2*r1+2*r2+.02), bv=.03, n=20))
    for q, d in ((T, (0, 1, 0)), (B, (0, -1, 0)), (L, (-1, 0, 0)), (R, (1, 0, 0))):
        P.append(rod('tip', q+Vector(d)*.0+Vector((0, 0, r1)), q+Vector(d)*.2+Vector((0, 0, r1)), .085, 'Brass', n=12, bv=.02))
    # hem cord
    hem = [T, R, B, L]; hp = [(p[0], p[1], .03) for p in densify([tuple(q) for q in hem], .2)]
    P.append(tube('hem', hp, .045, 'Kite_SilkIndigo', n=8, closed=True))
    # ribbon tail with bows
    tail = [B+Vector((math.sin(i*.8)*.45*min(1, i/3), -.34*i, -.03*i-.007*i*i)) for i in range(11)]
    tp = spline(tail, 4)
    P.append(tube('tail', [tuple(p) for p in tp], .028, 'Kite_String', n=6))
    cols = ['Kite_SilkGold', 'Kite_SilkTeal', 'Kite_SilkRed']
    for i in range(2, len(tail), 2):
        b = bow('bow', cols[(i//2) % 3], .7-.02*i, .42-.01*i); t = (tail[min(i+1, len(tail)-1)]-tail[i-1]).normalized()
        ang = math.degrees(math.atan2(t.y, t.x))+90
        xform(b, tail[i], (math.degrees(math.atan2(-t.z, math.hypot(t.x, t.y)))*.6, 0, ang)); P.append(b)
    body = join(P, 'kite_diamond')
    fr = box('fr', (3.2, 4.4, .4), 'Iron', loc=(0, -.35, .1))
    xform(body, rot=(7, 0, 0))
    xform(fr, rot=(7, 0, 0)); off = ground([body], xy=(0, -.35*math.cos(math.radians(7)))); xform(fr, off)
    def pose(objs): bpy.data.objects.remove(fr)
    return dict(objs=[body], view=(.9, -1.3, 1.25), ao=.5, zoom=1.0, frame=[fr], pose=pose)

@prop
def kite_box():
    P = []; S = 1.1; Lk = 3.0; cw = 1.0
    cells = ((-1, 'Kite_SilkTeal', 'Kite_SilkGold', 'Kite_SilkRed'), (1, 'Kite_SilkRed', 'Kite_SilkCream', 'Kite_SilkTeal'))
    for sgn, c0, c1, c2 in cells:
        yc = sgn*(Lk/2-cw/2-.08); hole = rrect(S-.1, S-.1, .05, 4)
        P.append(prism('band', rrect(S, S, .08, 4), cw-.26, c0, loc=(0, yc, 0), bv=.012, seg=2, holes=[hole]))
        for e in (-1, 1):
            P.append(prism('stripe', rrect(S+.04, S+.04, .1, 4), .11, c1, loc=(0, yc+e*(cw/2-.07), 0), bv=.012, seg=2, holes=[hole]))
        # painted star + dot on each outer face
        star = []
        for i in range(10):
            a = math.pi/2+math.pi*i/5; rr = .3 if i % 2 == 0 else .13; star.append((rr*math.cos(a), rr*math.sin(a)))
        for nrm in ((1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1)):
            n = Vector(nrm); base = n*(S/2+.012)+Vector((0, yc, 0))
            st = flat('star', star, .03, c2, bv=.006); orient(st, n, base+n*.012, roll=90 if nrm[2] == 0 else 0); P.append(st)
            dot = flat('dot', circ(.38, 24), .02, c1, bv=.005, seg=1, holes=[circ(.33, 24)]); orient(dot, n, base+n*.008); P.append(dot)
        # cross spreaders inside the cell
        h = S/2-.1
        P += bamboo('spr', (-h, yc, -h), (h, yc, h), .045, every=2)
        P += bamboo('spr', (-h, yc+.06, h), (h, yc+.06, -h), .045, every=2)
    # longerons at the corners
    for x in (-1, 1):
        for z in (-1, 1):
            P += bamboo('lon', (x*(S/2-.02), -Lk/2-.05, z*(S/2-.02)), (x*(S/2-.02), Lk/2+.05, z*(S/2-.02)), .062)
            for sgn in (-1, 1):
                yc = sgn*(Lk/2-cw/2-.08)
                P += lash((x*(S/2-.02), yc+sgn*(cw/2+.03), z*(S/2-.02)), (0, 1, 0), .062, 2)
    # bridle ring on the front cell and two streamers off the back
    P.append(ring('bring', .12, .03, 'Brass', (0, -.55, S/2+.18), (1, 0, 0), n=16, k=6))
    P.append(tube('bridle', [(-S/2+.02, -1.3, S/2), (0, -.55, S/2+.16), (S/2-.02, .2, S/2)], .02, 'Kite_String', n=5))
    for x, m in ((-1, 'Kite_SilkGold'), (1, 'Kite_SilkTeal')):
        pts = [(x*(S/2-.02)+x*.05*i, Lk/2+.05+.32*i, S/2-.02-.03*i*i+.06*math.sin(i)) for i in range(8)]
        P.append(ribbon('stream', spline(pts, 3), .16, .025, m))
    body = join(P, 'kite_box'); xform(body, rot=(0, 0, 0)); ground([body])
    return dict(objs=[body], view=(1.1, -1.3, .9), ao=.5)

@prop
def windmill():
    P = []; c225 = math.cos(math.radians(22.5))
    def R_at(z): return 2.62+(1.72-2.62)*(z-1.2)/(6.3-1.2)
    # stone base, coursed
    prof = [(0, 0)]; z = 0
    for i in range(4):
        z0 = .3*i; Rb = 3.0-.03*i
        prof += [(Rb-.03, z0+.0), (Rb+.02, z0+.03), (Rb+.02, z0+.26), (Rb-.03, z0+.3)]
    prof += [(2.95, 1.25), (0, 1.25)]
    P.append(lathe('base', prof, 'Stone_Warm', rot=(0, 0, 22.5), n=8, angle=40))
    # weatherboarded tower
    prof = [(0, 1.2)]; nb = 16; hb = (6.3-1.2)/nb
    for i in range(nb):
        z0 = 1.2+i*hb; prof += [(R_at(z0)+.07, z0+.002), (R_at(z0+hb)+.015, z0+hb-.002)]
    prof += [(R_at(6.3), 6.3), (0, 6.3)]
    P.append(lathe('tower', prof, 'Kite_Whitewash', rot=(0, 0, 22.5), n=8, angle=40))
    # corner posts
    for k in range(8):
        a = math.radians(22.5+45*k)
        P.append(rod('post', ((R_at(1.2)+.07)*math.cos(a), (R_at(1.2)+.07)*math.sin(a), 1.2), ((R_at(6.3)+.05)*math.cos(a), (R_at(6.3)+.05)*math.sin(a), 6.32), .1, 'WoodDark', n=6, bv=.02))
    # windows on faces (local: built facing -Y, then spun to face angle)
    batter = math.degrees(math.atan((2.62-1.72)/(5.1)))
    def window(face_deg, z, w=.7, h=.85):
        ap = R_at(z)*c225+.06; parts = []
        parts.append(box('wf', (w+.2, .16, h+.2), 'WoodDark', bv=.03))
        parts.append(box('wp', (w, .1, h), 'Screen_Dark', loc=(0, -.04, 0), bv=.01))
        parts.append(box('wm', (.07, .14, h), 'WoodDark', loc=(0, -.02, 0), bv=.01))
        parts.append(box('wm', (w, .14, .07), 'WoodDark', loc=(0, -.02, 0), bv=.01))
        parts.append(box('sill', (w+.36, .3, .1), 'Kite_CapRed', loc=(0, -.08, -h/2-.12), bv=.03))
        for x in (-1, 1): parts.append(box('shut', (w/2+.02, .06, h+.1), 'Kite_SilkTeal', loc=(x*(w/2+.32), -.04, 0), rot=(0, 0, x*-12), bv=.02))
        o = join(parts, 'win'); xform(o, (0, -ap, z), (-batter, 0, 0)); xform(o, rot=(0, 0, face_deg-270)); return o
    P += [window(0, 4.3), window(180, 3.6), window(90, 4.9), window(315, 1.9+2.6)]
    # door with arch on -X
    door = []
    arch = [(-.55, 0), (.55, 0), (.55, 1.5)]+[(.55*math.cos(math.radians(a)), 1.5+.55*math.sin(math.radians(a))) for a in range(15, 180, 15)]+[(-.55, 1.5)]
    door.append(prism('door', arch, .16, 'Kite_SilkTeal', loc=(0, 0, 0), bv=.03))
    fr = [(-.75, -.02), (.75, -.02), (.75, 1.5)]+[(.75*math.cos(math.radians(a)), 1.5+.75*math.sin(math.radians(a))) for a in range(15, 180, 15)]+[(-.75, 1.5)]
    door.append(prism('frame', fr, .12, 'Stone_Floor', loc=(0, .06, 0), bv=.03, holes=[arch]))
    for x in (-.28, 0, .28): door.append(box('plank', (.04, .04, 1.9), 'Kite_SilkIndigo', loc=(x, -.1, .95), bv=.0))
    for zz in (.35, 1.3): door.append(box('hinge', (.9, .05, .08), 'Iron', loc=(-.05, -.11, zz), bv=.01))
    door.append(ring('knock', .1, .025, 'Brass', (.32, -.14, .95), (0, 1, 0), n=12, k=6))
    d = join(door, 'door'); xform(d, (0, -2.78, .02)); xform(d, rot=(0, 0, -90)); P.append(d)
    # gallery stage
    zg = 2.6
    P.append(lathe('stage', [(0, zg-.1), (3.3, zg-.1), (3.3, zg+.1), (0, zg+.1)], 'Wood_Oak', rot=(0, 0, 22.5), n=8, angle=40))
    P.append(lathe('stagetrim', [(3.0, zg-.16), (3.36, zg-.16), (3.36, zg-.02), (3.0, zg-.02)], 'Kite_CapRed', rot=(0, 0, 22.5), n=8, angle=40))
    rail = []
    for k in range(16):
        a = math.radians(22.5*k+22.5); rr = 3.18 if k % 2 == 0 else 3.18*c225/math.cos(math.radians(0))*1.0
        rr = 3.18 if k % 2 == 0 else 3.18*math.cos(math.radians(22.5))
        rail.append(rod('bal', (rr*math.cos(a), rr*math.sin(a), zg+.1), (rr*math.cos(a), rr*math.sin(a), zg+1.0), .055, 'WoodDark', n=6, bv=0))
    oct_pts = [(3.18*math.cos(math.radians(22.5+45*k)), 3.18*math.sin(math.radians(22.5+45*k))) for k in range(8)]
    for zz, rr in ((zg+1.02, .075), (zg+.55, .045)):
        rail.append(tube('rail', [(x, y, zz) for x, y in densify(oct_pts, 5)], rr, 'Wood_Oak', n=8, closed=True))
    P += rail
    for k in range(8):
        a = math.radians(22.5+45*k)
        P.append(rod('strut', (R_at(1.4)*math.cos(a), R_at(1.4)*math.sin(a), 1.4), (3.05*math.cos(a), 3.05*math.sin(a), zg-.12), .07, 'WoodDark', n=6, bv=.01))
    # cap: curb, shingled ogee dome, finial, shaft hood
    P.append(lathe('curb', [(0, 6.25), (2.1, 6.25), (2.12, 6.5), (0, 6.5)], 'WoodDark', n=32, angle=40))
    prof = [(2.18, 6.48)]; rows = 7
    for i in range(rows):
        t0, t1 = i/rows, (i+1)/rows
        def rz(t): return 2.1*math.cos(t*math.pi/2)**.8, 6.5+1.45*math.sin(t*math.pi/2)**1.15
        a0, a1 = rz(t0), rz(t1)
        prof += [(a0[0]+.06, a0[1]+.01), (a1[0]+.02, a1[1]-.01)]
    prof = [(0, 6.48)]+prof+[(0, 7.96)]
    P.append(lathe('cap', prof, 'Kite_CapRed', n=32, angle=50))
    P.append(cyl('fin', .1, .5, 'Gold', loc=(0, 0, 8.1), n=12))
    P.append(sphere('finb', .2, 'Gold', loc=(0, 0, 8.32), u=16, v=10))
    P.append(cyl('fins', .07, .35, 'Gold', loc=(0, 0, 8.6), r2=.0, n=10, bv=0))
    hood = [box('hood', (1.15, 1.6, .8), 'Kite_Whitewash', loc=(0, -1.75, 6.75), bv=.05)]
    hood.append(prism('hoodroof', [(-.75, 0), (.75, 0), (0, .5)], 1.75, 'Kite_CapRed', loc=(0, -1.75, 7.12), bv=.04))
    hood.append(box('hoodtrim', (1.25, .12, .12), 'WoodDark', loc=(0, -2.58, 6.38), bv=.02))
    P += hood
    HUB = Vector((0, -3.7, 6.75))
    P.append(rod('shaft', (0, -1.4, 6.75), (0, -3.35, 6.75), .23, 'Iron_Cast', n=16, bv=.02))
    P.append(ring('shaftcol', .27, .06, 'Brass', (0, -2.65, 6.75), (0, 1, 0), n=16, k=6))
    # fantail at the back (static)
    F = Vector((0, 3.05, 7.5))
    for x in (-.35, .35):
        P.append(rod('fstrut', (x, 1.3, 6.5), (x*.4, F.y, F.z), .06, 'WoodDark', n=6, bv=.01))
        P.append(rod('fstrut', (x, 1.6, 7.3), (x*.4, F.y, F.z), .05, 'WoodDark', n=6, bv=.01))
    P.append(rod('fhub', (-.3, F.y, F.z), (.3, F.y, F.z), .12, 'Iron_Cast', n=10))
    for k in range(6):
        a = 60*k; bl = box('fb', (.06, .36, .95), 'Kite_SilkRed' if k % 2 else 'Kite_Canvas', loc=(0, 0, .6), rot=(0, 20, 0), bv=.02)
        xform(bl, rot=(a, 0, 0)); xform(bl, F); P.append(bl)
    body = join(P, 'windmill')
    # ---- sails (separate, origin on hub, spins about the Y axis that points out of the front)
    S = []
    S.append(rod('hub', (0, .35, 0), (0, -.45, 0), .5, 'Iron_Cast', n=20, bv=.04))
    S.append(sphere('boss', .36, 'Brass', loc=(0, -.48, 0), scale=(1, .6, 1), u=20, v=10))
    for k in range(8):
        a = 2*math.pi*k/8; S.append(rod('bolt', (.38*math.cos(a), -.46, .38*math.sin(a)), (.38*math.cos(a), -.56, .38*math.sin(a)), .05, 'Brass', n=6, bv=.01))
    S.append(box('stockA', (9.0, .3, .32), 'WoodDark', bv=.05))
    S.append(box('stockB', (.32, .3, 9.0), 'WoodDark', loc=(0, -.02, 0), bv=.05))
    for k in range(4):
        sail = []
        r0, r1, w = 1.0, 4.4, 1.55
        sail.append(box('hem', (.14, .16, r1-r0), 'Wood_Oak', loc=(w, -.02, (r0+r1)/2), bv=.03, seg=2))
        sail.append(box('lead', (.32, .08, r1-r0), 'Wood_Oak', loc=(-.3, -.02, (r0+r1)/2), bv=.02, seg=2))
        nbar = 9
        for i in range(nbar):
            zz = r0+(r1-r0)*i/(nbar-1); sail.append(box('bar', (w+.55, .1, .1), 'Wood_Oak', loc=(w/2-.2, -.06, zz), bv=.02, seg=1))
        bulge = lambda u, v: Vector((0, .16*math.sin(math.pi*u)*math.sin(math.pi*v), 0))
        cl = grid_quad('cloth', [(.2, .08, r0+.15), (w-.1, .08, r0+.15), (w-.1, .08, r1-.15), (.2, .08, r1-.15)], 'Kite_Canvas', 6, 10, bulge)
        solidify(cl, .05, 0); sail.append(cl)
        stripe = grid_quad('cstripe', [(.18, .02, r1-.75), (w-.08, .02, r1-.75), (w-.08, .02, r1-.45), (.18, .02, r1-.45)], 'Kite_SilkRed', 6, 2,
                           lambda u, v: Vector((0, .16*math.sin(math.pi*u)*math.sin(math.pi*((r1-.75-r0-.15+.3*v)/(r1-r0-.3))), 0)))
        solidify(stripe, .05, 0); sail.append(stripe)
        for zz in (r0+.2, r1-.2): sail.append(box('tie', (.08, .36, .2), 'Iron', loc=(0, 0, zz), bv=.02, seg=1))
        so = join(sail, 'sail'); xform(so, rot=(0, 90*k, 0)); S.append(so)
    blades = join(S, 'windmill_Blades'); xform(blades, HUB)
    off = ground([body, blades], xy=(0, 0))
    pivot = HUB+off
    def pose(objs):
        objs[1].rotation_euler = (0, math.radians(20), 0)
    return dict(objs=[body, blades], pivots={'windmill_Blades': tuple(pivot)}, view=(1.05, -1.55, .55), ao=.9, pose=pose, zoom=1.05)

@prop
def weathervane():
    P = []
    P.append(box('plinth', (1.7, 1.7, .55), 'Stone_Warm', loc=(0, 0, .275), bv=.07))
    P.append(box('plcap', (1.45, 1.45, .16), 'Stone_Floor', loc=(0, 0, .63), bv=.05))
    for x in (-1, 1):
        for y in (-1, 1): P.append(sphere('stud', .07, 'Iron', loc=(x*.6, y*.6, .72), scale=(1, 1, .6), u=10, v=6))
    prof = [(0, .7), (.42, .7), (.42, .8), (.3, .86), (.22, 1.05), (.16, 1.3), (.145, 1.5), (.19, 1.54), (.19, 1.62), (.145, 1.66),
            (.13, 3.0), (.17, 3.04), (.17, 3.1), (.13, 3.14), (.12, 4.6), (.1, 5.55), (0, 5.55)]
    P.append(lathe('pole', prof, 'Iron_Cast', n=20, angle=50))
    zc = 4.1
    P.append(rod('armx', (-1.25, 0, zc), (1.25, 0, zc), .05, 'Iron', n=8))
    P.append(rod('army', (0, -1.25, zc), (0, 1.25, zc), .05, 'Iron', n=8))
    P.append(sphere('armhub', .16, 'Copper', loc=(0, 0, zc), u=16, v=10))
    for (x, y), L, rz in (((1.38, 0), 'E', 0), ((-1.38, 0), 'W', 0), ((0, 1.38), 'N', 90), ((0, -1.38), 'S', 90)):
        P.append(sphere('ball', .08, 'Gold', loc=(x*.9, y*.9, zc), u=10, v=6))
        t = text_mesh('L'+L, L, 'Gold', .5, .07); xform(t, (x, y, zc+.02), (90, 0, rz)); P.append(t)
    P.append(sphere('ball2', .26, 'Copper', loc=(0, 0, 4.62), u=20, v=12))
    P.append(sphere('finb', .13, 'Gold', loc=(0, 0, 5.6), u=14, v=8))
    P.append(cyl('fins', .06, .4, 'Gold', loc=(0, 0, 5.85), r2=0, n=8, bv=0))
    body = join(P, 'weathervane')
    # ---- arrow (origin on the post axis, rotates about Z)
    ZA = 5.05; A = []
    A.append(lathe('sleeve', [(0, -.3), (.24, -.3), (.26, -.24), (.22, -.18), (.22, .18), (.26, .24), (.24, .3), (0, .3)], 'Gold', n=20, angle=50))
    A.append(box('shaft', (4.9, .26, .22), 'Copper', loc=(-.4, 0, 0), bv=.05))
    head = [(2.7, 0), (1.8, .62), (1.98, .17), (1.9, 0), (1.98, -.17), (1.8, -.62)]
    A.append(prism('head', head, .16, 'Copper', bv=.03, holes=[[(2.42, 0), (2.08, .2), (2.08, -.2)]]))
    A.append(prism('headg', [(2.42, 0), (2.08, .2), (2.08, -.2)], .06, 'Gold', bv=.01))
    for x in (1.75, -2.85): A.append(box('collar', (.12, .32, .3), 'Gold', loc=(x, 0, 0), bv=.03))
    D = [(-2.3, 1.0), (-1.55, 0), (-2.3, -.82), (-3.05, 0)]; c = Vector((-2.3, 0, 0))
    holes = []
    for i in range(4):
        a, b = Vector((*D[i], 0)), Vector((*D[(i+1) % 4], 0)); cen = (a+b+Vector((-2.3, 0, 0)))/3
        holes.append([tuple((cen+(q-cen)*.68))[:2] for q in (a, b, Vector((-2.3, 0, 0)))])
    A.append(prism('kite', D, .12, 'Copper', bv=.025, holes=holes))
    for i in (0, 2):
        h = holes[i]; cen = sum((Vector((*q, 0)) for q in h), Vector())/3
        A.append(prism('kfill', [tuple(cen+(Vector((*q, 0))-cen)*1.02)[:2] for q in h], .05, 'Kite_Verdigris', bv=.008))
    tl = [(-2.3, 0, -.82), (-2.2, 0, -1.05), (-2.35, 0, -1.3), (-2.2, 0, -1.55)]
    A.append(tube('ktail', [tuple(p) for p in spline(tl, 4)], .03, 'Gold', n=6))
    for i, p in enumerate(tl[1:]):
        b = bow('kb', 'Gold', .3, .18); xform(b, p, (90, 0, 0)); A.append(b)
    for sx in (1, -1):
        pts = []
        for i in range(26):
            t = i/25*2.4*math.pi; r = .32*(1-t/(2.6*math.pi)); pts.append((sx*(.75+r*math.cos(t)), 0, .26+.28+r*math.sin(t)*1.0))
        pts = [(sx*.35, 0, .12)]+pts
        A.append(tube('scroll', pts, .035, 'Gold', n=6))
    arrow = join(A, 'weathervane_Arrow'); xform(arrow, (0, 0, ZA))
    off = ground([body, arrow], xy=(0, 0))
    def pose(objs): objs[1].rotation_euler = (0, 0, math.radians(-25))
    return dict(objs=[body, arrow], pivots={'weathervane_Arrow': (0, 0, ZA+off.z)}, view=(.9, -1.6, .45), ao=.5, pose=pose, zoom=1.1)

@prop
def tree_crown():
    P = []
    # earth clump
    el = [('ell', (0, 0, 2.75), (2.5, 2.3, .65)), ('ell', (.1, 0, 2.1), (1.9, 1.75, .9)), ('ell', (0, -.1, 1.45), (1.2, 1.1, .8)), ('ell', (.15, .05, .95), (.6, .55, .5))]
    for i in range(7):
        a = 2*math.pi*i/7+.3; el.append(('ell', (1.6*math.cos(a), 1.5*math.sin(a), 2.35+random.uniform(-.2, .1)), (1.0, .9, .65)))
    soil = blob('soil', el, 'Kite_Soil', res=.18, sm=3, decimate=.6); jitter(soil, .09, 3, .9)
    P.append(soil)
    grass = blob('grass', [('ell', (0, 0, 3.05), (2.75, 2.55, .32))]+[('ell', (2.3*math.cos(a), 2.15*math.sin(a), 3.0), (.55, .55, .3)) for a in [i*.785 for i in range(8)]], 'Kite_Grass', res=.16, sm=3, decimate=.6)
    jitter(grass, .07, 5, 1.2); P.append(grass)
    for i in range(7):
        a = random.uniform(0, 6.28); rr = random.uniform(1.0, 1.8); z = random.uniform(1.4, 2.6)
        rk = sphere('rock', random.uniform(.3, .5), 'Stone_Warm', loc=(rr*math.cos(a), rr*math.sin(a), z), scale=(1, .9, .75), u=7, v=5)
        jitter(rk, .08, i, 2.0); smooth(rk, 30); P.append(rk)
    for i in range(8):
        a = 2*math.pi*i/8+random.uniform(-.3, .3); r0 = random.uniform(.6, 1.6); z0 = 1.5+r0*.6
        pts = [(r0*math.cos(a), r0*math.sin(a), z0)]
        for k in range(1, 6):
            rr = r0+k*random.uniform(.15, .35); pts.append((rr*math.cos(a+k*.15)+random.uniform(-.15, .15), rr*math.sin(a+k*.15)+random.uniform(-.15, .15), z0-k*random.uniform(.3, .45)))
        P.append(tube('root', [tuple(p) for p in pts], .1, 'Kite_Bark', n=8, radii=[.2, .15, .11, .08, .05, .03], smooth_pts=3))
    # trunk + branches
    P.append(tube('trunk', [(0, 0, 2.8), (.1, .05, 3.6), (.25, .1, 4.4), (.3, .1, 5.2)], .5, 'Kite_Bark', n=14, radii=[.62, .5, .45, .4], smooth_pts=4))
    for i in range(5):
        a = 2*math.pi*i/5+.4
        P.append(tube('br', [(.25, .1, 4.3), (.25+1.0*math.cos(a), .1+1.0*math.sin(a), 4.9), (.25+2.0*math.cos(a), .1+2.0*math.sin(a), 5.3)], .2, 'Kite_Bark', n=8, radii=[.28, .2, .12], smooth_pts=3))
    # crown: dark underside + light, broad, flattish top
    under = [('ell', (0, 0, 5.3), (3.4, 3.0, .75))]
    for i in range(10):
        a = 2*math.pi*i/10+random.uniform(-.2, .2); R = random.uniform(2.6, 3.0)
        under.append(('ell', (R*math.cos(a), R*math.sin(a)*.9, 5.1+random.uniform(-.2, .2)), (1.1, 1.1, .85)))
    for i in range(5):
        a = random.uniform(0, 6.28); R = random.uniform(.8, 2.0); under.append(('ell', (R*math.cos(a), R*math.sin(a), 4.9), (.9, .9, .7)))
    cu = blob('crown_under', under, 'Kite_LeafDark', res=.24, sm=3, decimate=.55); jitter(cu, .14, 11, .8); P.append(cu)
    top = [('ell', (0, 0, 6.15), (3.6, 3.25, .8))]
    for i in range(12):
        a = 2*math.pi*i/12+random.uniform(-.15, .15); R = random.uniform(3.05, 3.35)
        top.append(('ell', (R*math.cos(a), R*math.sin(a)*.9, 5.95+random.uniform(-.15, .15)), (1.05, 1.05, .85)))
    for i in range(8):
        a = 2*math.pi*i/8+.2; R = random.uniform(1.4, 2.3)
        top.append(('ell', (R*math.cos(a), R*math.sin(a)*.9, 6.55), (1.25, 1.25, .45)))
    top.append(('ell', (0, 0, 6.6), (1.4, 1.4, .45)))
    ct = blob('crown_top', top, 'Kite_Leaf', res=.22, sm=3, decimate=.55); jitter(ct, .14, 21, .8); P.append(ct)
    # apples on the crown sides
    tree = BVHTree.FromPolygons([v.co.copy() for v in ct.data.vertices]+[v.co.copy() for v in cu.data.vertices],
                                [tuple(p.vertices) for p in ct.data.polygons]+[tuple(len(ct.data.vertices)+i for i in p.vertices) for p in cu.data.polygons])
    n_ap = 0; tries = 0
    while n_ap < 22 and tries < 200:
        tries += 1; a = random.uniform(0, 6.28); el_ = math.radians(random.uniform(-55, 25))
        d = Vector((math.cos(a)*math.cos(el_), math.sin(a)*math.cos(el_), math.sin(el_)))
        o = Vector((0, 0, 5.6))+d*9; hit = tree.ray_cast(o, -d, 12)
        if hit[0] is None: continue
        R = random.uniform(.22, .3); P.append(apple('ap', R, hit[0]+hit[1]*R*.45, 'Kite_AppleGold' if n_ap % 6 == 5 else 'Kite_Apple', up=(hit[1]*.4+Vector((0, 0, 1))).normalized())); n_ap += 1
    for x, y in ((.8, -.5), (-1.3, .9)):
        P.append(apple('ap', .28, (x, y, 7.12), 'Kite_Apple'))
    # a little kite snagged in the branches with its tail hanging
    kp = []
    k4 = [(0, .75), (.5, .15), (0, -.85), (-.5, .15)]
    for i, m in enumerate(('Kite_SilkGold', 'Kite_SilkTeal', 'Kite_SilkGold', 'Kite_SilkTeal')):
        kp.append(flat('kt', [k4[i], k4[(i+1) % 4], (0, .15)], .05, m, bv=.01))
    kp.append(rod('ks', (0, .8, .05), (0, -.9, .05), .035, 'Kite_Bamboo', n=6))
    kp.append(rod('ks', (-.55, .15, .07), (.55, .15, .07), .03, 'Kite_Bamboo', n=6))
    kk = join(kp, 'snag'); xform(kk, rot=(68, 0, 0), scale=(1.3, 1.3, 1.3)); xform(kk, rot=(0, 0, 38)); xform(kk, (2.55, -2.75, 5.05)); P.append(kk)
    tp = [(2.35, -3.0, 3.95), (2.5, -3.15, 3.4), (2.3, -3.25, 2.9), (2.45, -3.35, 2.4)]
    P.append(tube('ktail', [tuple(p) for p in spline(tp, 4)], .025, 'Kite_String', n=6))
    for i, p in enumerate(tp[1:]):
        b = bow('kb', ('Kite_SilkRed', 'Kite_SilkGold', 'Kite_SilkRed')[i], .4, .24); xform(b, p, (90, 0, 38)); P.append(b)
    body = join(P, 'tree_crown'); ground([body])
    return dict(objs=[body], view=(1.0, -1.45, .55), ao=1.2, aok=.9)

@prop
def spool():
    P = []; H = 1.9; tf = .2
    holes = [circ(.12, 16, .86*math.cos(2*math.pi*k/6), .86*math.sin(2*math.pi*k/6)) for k in range(6)]
    for z in (tf/2, H-tf/2):
        P.append(flat('flange', circ(1.0, 48), tf, 'Wood_Oak', z=z, bv=.05, seg=2, holes=holes))
        P.append(torus('rim', 1.0, .05, 'Iron', loc=(0, 0, z), n=48, k=6, scale=(1, 1, 1.7)))
        for k in range(12):
            a = 2*math.pi*(k+.5)/12; P.append(cyl('bolt', .045, .04, 'Iron', loc=(.93*math.cos(a), .93*math.sin(a), z+(tf/2+.01)*(1 if z > 1 else -1)), n=6, bv=.01))
        for k in range(6):
            a = 2*math.pi*k/6; P.append(torus('hr', .12, .022, 'Brass', loc=(.86*math.cos(a), .86*math.sin(a), z+(tf/2)*(1 if z > 1 else -1)), n=16, k=6))
    P.append(cyl('core', .5, H-2*tf, 'WoodDark', loc=(0, 0, H/2), n=24))
    prof = [(0, tf)]; z = tf+.005; i = 0
    while z < H-tf-.03:
        t = (z-tf)/(H-2*tf); b = .72+.035*math.sin(math.pi*t)
        prof += [(b-.012, z), (b+.012, z+.025)]; z += .05
    prof += [(.72, H-tf), (0, H-tf)]
    P.append(lathe('wind', prof, 'Kite_String', n=32, angle=60))
    prof = [(0, .85)]; z = .86
    while z < 1.22:
        prof += [(.765, z), (.79, z+.025)]; z += .05
    prof += [(.77, 1.24), (0, 1.24)]
    P.append(lathe('wind2', prof, 'Kite_Twine', n=32, angle=60))
    hel = [(.8*math.cos(t*.5), .8*math.sin(t*.5), tf+.05+(H-2*tf-.1)*t/18) for t in range(19)]
    P.append(tube('helix', spline(hel, 3), .022, 'Kite_Twine', n=6))
    loose = [(.79, -.2, 1.05), (1.0, -.35, .95), (1.12, -.5, .6), (1.05, -.75, .3), (1.2, -.95, .05)]
    P.append(tube('loose', [tuple(p) for p in spline(loose, 4)], .03, 'Kite_Twine', n=6))
    for z, s in ((H, 1), (0, -1)):
        P.append(flat('hub', circ(.32, 28), .07, 'Brass', z=z+s*.03, bv=.02, holes=[circ(.13, 20)]))
        P.append(cyl('hole', .13, .02, 'Iron', loc=(0, 0, z+s*.005), n=20, bv=0))
    body = join(P, 'spool'); ground([body])
    return dict(objs=[body], view=(1.0, -1.35, 1.0), ao=.4)

@prop
def ladder():
    """Tapered orchard ladder lying flat (6 m along X): rungs + rails make a bridge-like step."""
    P = []; Lx = 6.0; w0, w1 = 1.3, .75
    def wid(x): return w0+(w1-w0)*(x+Lx/2)/Lx
    for s in (-1, 1):
        a = Vector((-Lx/2, s*wid(-Lx/2)/2, .13)); b = Vector((Lx/2, s*wid(Lx/2)/2, .13)); d = b-a
        rl = box('rail', (d.length, .17, .26), 'Wood_Oak', bv=.04)
        xform(rl, (a+b)/2, (0, 0, math.degrees(math.atan2(d.y, d.x)))); P.append(rl)
        for x in (-Lx/2+.08, Lx/2-.08):
            sh = box('shoe', (.2, .21, .3), 'Iron', bv=.03); xform(sh, (x, s*wid(x)/2, .13), (0, 0, math.degrees(math.atan2(d.y, d.x)))); P.append(sh)
    n = 14
    for i in range(n):
        x = -Lx/2+.3+i*(Lx-.6)/(n-1); w = wid(x)
        P.append(rod('rung', (x, -w/2-.1, .14), (x, w/2+.1, .14), .07, 'Wood', n=10, bv=.015))
        for s in (-1, 1): P.append(box('wedge', (.05, .05, .12), 'WoodDark', loc=(x, s*(w/2+.11), .14), bv=.01))
    for x in (-1.5, 1.5):
        P.append(rod('tie', (x, -wid(x)/2-.12, .05), (x, wid(x)/2+.12, .05), .022, 'Iron', n=6, bv=0))
        for s in (-1, 1): P.append(cyl('nut', .045, .03, 'Iron', loc=(x, s*(wid(x)/2+.12), .05), rot=(90, 0, 0), n=6, bv=.005))
    for i in range(6):
        x = -2.65+i*.09; w = wid(x)
        P.append(ring('rope', .17, .035, 'Rope', (x, -w/2, .13), (1, 0, 0), n=16, k=6))
    rp = [(-2.2, -wid(-2.2)/2, .02), (-1.9, -wid(-2.2)/2-.3, .03), (-1.5, -wid(-2.2)/2-.25, .03), (-1.2, -wid(-2.2)/2-.45, .03)]
    P.append(tube('ropet', [tuple(p) for p in spline(rp, 4)], .04, 'Rope', n=6))
    tw = [(.4, -wid(.4)/2, .22), (.75, -.1, .25), (1.15, .2, .22), (1.5, wid(1.5)/2, .22), (1.9, wid(1.9)/2+.4, .03), (2.4, wid(1.9)/2+.6, .03)]
    P.append(tube('twine', [tuple(p) for p in spline(tw, 4)], .02, 'Kite_Twine', n=5))
    b = bow('bow', 'Kite_SilkGold', .4, .25); xform(b, (2.4, wid(1.9)/2+.6, .03)); P.append(b)
    body = join(P, 'ladder'); ground([body])
    return dict(objs=[body], view=(.8, -1.3, 1.1), ao=.35)

@prop
def hay_bale():
    P = []; Rb = 1.0; W = 1.5
    prof = [(0, -W/2-.03)]
    for i in range(1, 9):
        r = Rb*i/9; prof.append((r, -W/2-.02*math.sin(i*1.7)-(.02 if i % 2 else 0)))
    prof += [(Rb-.02, -W/2+.01), (Rb+.01, -W/2+.08)]
    z = -W/2+.12
    while z < W/2-.1:
        prof += [(Rb+.01, z), (Rb-.012, z+.04)]; z += .08
    prof += [(Rb+.01, W/2-.08), (Rb-.02, W/2-.01)]
    for i in range(8, 0, -1):
        r = Rb*i/9; prof.append((r, W/2+.02*math.sin(i*1.3)+(.02 if i % 2 else 0)))
    prof.append((0, W/2+.03))
    hb = lathe('bale', prof, 'Kite_Hay', n=48, angle=60); jitter(hb, .015, 2, 6); P.append(hb)
    for s in (-1, 1):
        pts = []
        for i in range(160):
            t = i/159*5.5*2*math.pi; r = .1+.82*t/(5.5*2*math.pi); pts.append((r*math.cos(t*s), r*math.sin(t*s), s*(W/2+.035)))
        P.append(tube('spiral', pts, .022, 'Kite_HayDark', n=5))
    for z in (-.45, -.15, .15, .45):
        P.append(torus('twine', Rb+.005, .022, 'Kite_Twine', loc=(0, 0, z), n=64, k=6))
    for i in range(45):
        a = random.uniform(0, 6.28); z = random.uniform(-W/2+.05, W/2-.05); L = random.uniform(.3, .55); da = L/Rb*random.uniform(-.8, .8); dz = random.uniform(-.25, .25)
        pts = [((Rb+.012+.05*t)*math.cos(a+da*t), (Rb+.012+.05*t)*math.sin(a+da*t), z+dz*t) for t in (0, 1)]
        P.append(tube('straw', pts, .018, 'Kite_HayDark' if i % 3 == 0 else 'Kite_Hay', n=4))
    body = join(P, 'hay_bale'); xform(body, rot=(0, 90, 0)); xform(body, scale=(1, 1, .96)); ground([body])
    return dict(objs=[body], view=(1.15, -1.3, .7), ao=.35)

@prop
def wheelbarrow():
    P = []
    zb = .6
    P.append(box('floor', (1.0, 1.15, .08), 'Wood', loc=(0, .05, zb), bv=.02))
    def side(s):
        parts = []
        for k, h in enumerate((.0, .22)):
            parts.append(box('sb', (.07, 1.5 - .1*k*0, .2), 'Kite_BarnRed', loc=(0, 0, .12+h), bv=.025))
        parts.append(box('cap', (.11, 1.55, .06), 'Wood', loc=(0, 0, .46), bv=.02))
        for y in (-.62, .62): parts.append(box('br', (.1, .07, .44), 'Iron', loc=(.0, y, .24), bv=.01))
        o = join(parts, 'side'); xform(o, (0, 0, 0), (0, s*-18, 0)); xform(o, (s*.55, .05, zb)); return o
    P += [side(-1), side(1)]
    fb = [box('fb', (1.25, .07, .2), 'Kite_BarnRed', loc=(0, 0, .12+h), bv=.025) for h in (0, .22)]+[box('fcap', (1.38, .11, .06), 'Wood', loc=(0, 0, .46), bv=.02)]
    fo = join(fb, 'front'); xform(fo, rot=(-35, 0, 0)); xform(fo, (0, -.72, zb)); P.append(fo)
    bb = [box('bb', (1.25, .07, .2), 'Kite_BarnRed', loc=(0, 0, .12+h), bv=.025) for h in (0, .22)]+[box('bcap', (1.4, .11, .06), 'Wood', loc=(0, 0, .46), bv=.02)]
    bo = join(bb, 'back'); xform(bo, rot=(12, 0, 0)); xform(bo, (0, .82, zb)); P.append(bo)
    # handles / frame
    for s in (-1, 1):
        P.append(rod('handle', (s*.3, -1.05, .42), (s*.52, 1.3, .72), .065, 'Wood_Oak', n=10, bv=.02))
        P.append(rod('grip', (s*.52, 1.05, .69), (s*.55, 1.38, .73), .075, 'WoodDark', n=10, bv=.02))
        P.append(rod('leg', (s*.45, .62, .62), (s*.5, .72, .0+.04), .06, 'Wood_Oak', n=8, bv=.02))
        P.append(box('foot', (.14, .14, .07), 'Iron', loc=(s*.5, .72, .035), bv=.02))
        P.append(rod('stay', (s*.44, .2, .55), (s*.5, .7, .2), .025, 'Iron', n=6))
    # wheel
    W = Vector((0, -1.05, .45)); wh = []
    wh.append(torus('tyre', .43, .045, 'Iron', n=40, k=8, scale=(1, 1, 1.8)))
    wh.append(lathe('rim', [(.33, -.07), (.41, -.07), (.41, .07), (.33, .07), (.33, -.07)], 'Wood', n=40, angle=60))
    for k in range(10):
        a = 2*math.pi*k/10; wh.append(rod('spoke', (.08*math.cos(a), .08*math.sin(a), 0), (.37*math.cos(a), .37*math.sin(a), 0), .028, 'Wood_Oak', n=6, bv=0))
    wh.append(cyl('whub', .11, .22, 'Kite_BarnRed', n=16, bv=.02))
    wh.append(cyl('axle', .04, .7, 'Iron', n=8, bv=0))
    wo = join(wh, 'wheel'); xform(wo, rot=(0, 90, 0)); xform(wo, W); P.append(wo)
    # apples heaped in the tray
    random.seed(5)
    for i in range(30):
        x = random.uniform(-.38, .38); y = random.uniform(-.45, .55); r = math.hypot(x/.45, (y-.05)/.6)
        z = zb+.12+.22*max(0, 1-r)+random.uniform(0, .12)+(.12 if i > 18 else 0)
        P.append(apple('ap', random.uniform(.13, .16), (x, y, z), 'Kite_AppleGold' if i % 5 == 0 else 'Kite_Apple'))
    body = join(P, 'wheelbarrow'); ground([body])
    return dict(objs=[body], view=(1.25, -1.15, .85), ao=.3)

run()
