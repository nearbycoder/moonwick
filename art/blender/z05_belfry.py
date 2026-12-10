"""Clockwork Belfry (z05_belfry): amber light, brass, bronze, dark oak, enamel clock faces.
Build: blender -b --factory-startup -P art/blender/z05_belfry.py   (ONLY=gear_large,bell to rebuild some)"""
import sys, os, math, random, zlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
import bpy, bmesh
from mathutils import Vector, Matrix, noise
from mathutils.bvhtree import BVHTree

SUB = 'z05_belfry'; BG = '#A08C74'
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

# ---------------------------------------------------------------- belfry-specific helpers
def ringlathe(name, prof, m, n=48, angle=50):
    """Revolve a closed (r, z) loop about Z (for rings/bezels that don't touch the axis)."""
    bm = bmesh.new(); rings = [[bm.verts.new((r*math.cos(2*math.pi*i/n), r*math.sin(2*math.pi*i/n), z)) for i in range(n)] for r, z in prof]
    K = len(rings)
    for a in range(K):
        A, B = rings[a], rings[(a+1) % K]
        for i in range(n): bm.faces.new((A[i], A[(i+1) % n], B[(i+1) % n], B[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); return smooth(link(me, name, m), angle)

def chaikin(pts, it=2):
    for _ in range(it):
        out = []; N = len(pts)
        for i in range(N):
            a, b = Vector(pts[i]), Vector(pts[(i+1) % N]); out += [tuple(a.lerp(b, .25)), tuple(a.lerp(b, .75))]
        pts = out
    return pts

def polar(r, a): return (r*math.cos(a), r*math.sin(a))

def gear_outline(n, r_root, r_tip, tip=.3, root=.34, bulge=.14):
    p = 2*math.pi/n; fl = (1-tip-root)/2; rm = (r_root+r_tip)/2; pts = []
    for i in range(n):
        a = i*p
        for t in (0, .5): pts.append(polar(r_root, a+root*p*t))
        pts.append(polar(r_root, a+root*p))
        pts.append(polar(rm, a+(root+fl*.5)*p+fl*p*bulge))
        for t in (0, .5, 1): pts.append(polar(r_tip, a+(root+fl+tip*t)*p))
        pts.append(polar(rm, a+(root+fl*1.5+tip)*p-fl*p*bulge))
    return pts

def escape_outline(n, r_root, r_tip):
    p = 2*math.pi/n; pts = []
    for i in range(n):
        a = i*p
        pts += [polar(r_root, a), polar(r_root+.25*(r_tip-r_root), a+.3*p), polar(r_root+.7*(r_tip-r_root), a+.6*p), polar(r_tip, a+.8*p), polar(r_tip-.03, a+.86*p), polar(r_root+.1*(r_tip-r_root), a+.9*p)]
    return pts

def spoke_holes(S, r_in, r_out, w, curve=0.0, k=10, a0=0.0):
    def th(s, r): t = (r-r_in)/(r_out-r_in); return a0+2*math.pi*s/S+curve*math.sin(math.pi*t)
    def dl(r): return math.asin(min(.95, w/2/r))
    holes = []
    for s in range(S):
        pts = []
        for i in range(k+1):
            r = r_in; a = (th(s, r)+dl(r))*(1-i/k)+(th(s+1, r)-dl(r))*(i/k); pts.append(polar(r, a))
        for i in range(1, k):
            r = r_in+(r_out-r_in)*i/k; pts.append(polar(r, th(s+1, r)-dl(r)))
        for i in range(k+1):
            r = r_out; a = (th(s+1, r)-dl(r))*(1-i/k)+(th(s, r)+dl(r))*(i/k); pts.append(polar(r, a))
        for i in range(k-1, 0, -1):
            r = r_in+(r_out-r_in)*i/k; pts.append(polar(r, th(s, r)+dl(r)))
        holes.append(chaikin(pts, 2))
    return holes

def bolt_ring(n, R, z, r, h, m, a0=0, hexa=True):
    return [cyl('bolt', r, h, m, loc=(R*math.cos(a0+2*math.pi*i/n), R*math.sin(a0+2*math.pi*i/n), z+h/2), n=6 if hexa else 10, bv=min(.015, r*.3)) for i in range(n)]

def rivets(pts, r, m):
    return [sphere('rv', r, m, loc=p, scale=(1, 1, .55), u=7, v=4) for p in pts]

def crescent(R, cx=0, cy=0, n=20):
    """Crescent moon outline (horns point to -x)."""
    r2, d = .85, .4; xi = (r2*r2-d*d-1)/(2*d); yi = math.sqrt(max(0, 1-xi*xi))
    ao = math.atan2(yi, xi); ai = math.atan2(yi, xi+d)
    out = [(cx+R*math.cos(ao-2*ao*t/n), cy+R*math.sin(ao-2*ao*t/n)) for t in range(n+1)]
    out += [(cx+R*(-d+r2*math.cos(-ai+2*ai*t/n)), cy+R*r2*math.sin(-ai+2*ai*t/n)) for t in range(1, n)]
    return out

def star_pts(R, r, k=5, cx=0, cy=0, a0=math.pi/2):
    return [(cx+(R if i % 2 == 0 else r)*math.cos(a0+math.pi*i/k), cy+(R if i % 2 == 0 else r)*math.sin(a0+math.pi*i/k)) for i in range(2*k)]

# ---------------------------------------------------------------- props
@prop
def gear_large():
    P = []; T = .8
    holes = spoke_holes(6, 1.25, 3.0, .55, 0, 10, a0=math.radians(15))
    P.append(flat('gear', gear_outline(44, 3.62, 4.0), T, 'Bel_Brass', z=T/2, bv=.05, seg=2, holes=holes))
    P.append(flat('rimband', circ(3.5, 96), .12, 'Bel_BrassAged', z=T+.04, bv=.03, seg=2, holes=[circ(3.02, 96)]))
    P.append(flat('hubband', circ(1.3, 48), .12, 'Bel_BrassAged', z=T+.04, bv=.03, seg=2, holes=[circ(.95, 48)]))
    P.append(cyl('hub', .95, .34, 'Bel_BronzeDark', loc=(0, 0, T+.13), bv=.06, seg=3, n=40))
    P += bolt_ring(8, .72, T+.3, .08, .1, 'Bel_Steel', a0=math.radians(22.5))
    P.append(cyl('axle', .38, .5, 'Bel_Steel', loc=(0, 0, T+.45), bv=.05, seg=3, n=32))
    P.append(box('key', (.16, .3, .52), 'Bel_Iron', loc=(0, .34, T+.46), bv=.02))
    P.append(cyl('axcap', .2, .1, 'Bel_Brass', loc=(0, 0, T+.73), bv=.03, n=20))
    P += rivets([(3.26*math.cos(a), 3.26*math.sin(a), T+.1) for a in [2*math.pi*i/36 for i in range(36)]], .08, 'Bel_Bronze')
    for s in range(6):
        a = math.radians(15)+2*math.pi*s/6+math.pi/6+math.pi*0
        a = 2*math.pi*s/6+math.radians(15)
        rb = box('rib', (1.75, .16, .1), 'Bel_BrassAged', loc=(2.12, 0, T+.03), bv=.03, seg=2); xform(rb, rot=(0, 0, math.degrees(a))); P.append(rb)
    body = join(P, 'gear_large'); ground([body])
    return dict(objs=[body], view=(.9, -1.2, 1.25), ao=.6)

@prop
def gear_small():
    P = []; T = .6
    holes = spoke_holes(5, 1.02, 1.46, .26, .22, 8)
    P.append(flat('gear', gear_outline(24, 1.72, 2.0, tip=.28, root=.36), T, 'Bel_Bronze', z=T/2, bv=.04, seg=2, holes=holes))
    P.append(flat('rimband', circ(1.66, 72), .1, 'Bel_BronzeDark', z=T+.03, bv=.025, seg=2, holes=[circ(1.47, 72)]))
    P += rivets([(1.565*math.cos(a), 1.565*math.sin(a), T+.08) for a in [2*math.pi*i/24 for i in range(24)]], .05, 'Bel_Brass')
    # compound pinion on top of the hub
    P.append(flat('pinion', gear_outline(12, .72, .92, tip=.3, root=.32), .55, 'Bel_Brass', z=T+.275, bv=.035, seg=1))
    P.append(flat('hubdisc', circ(1.04, 48), .08, 'Bel_BronzeDark', z=T+.02, bv=.02, seg=1))
    P.append(cyl('pcollar', .62, .12, 'Bel_BrassAged', loc=(0, 0, T+.6), bv=.03, n=32))
    P.append(cyl('axle', .3, .3, 'Bel_Steel', loc=(0, 0, T+.75), bv=.04, seg=3, n=28))
    P += bolt_ring(6, .46, T+.66, .06, .08, 'Bel_Steel')
    P.append(cyl('jewel', .12, .06, 'Bel_Jewel', loc=(0, 0, T+.92), bv=.02, n=16))
    body = join(P, 'gear_small'); ground([body])
    return dict(objs=[body], view=(.9, -1.2, 1.1), ao=.4)

@prop
def pendulum():
    """Origin at the top pivot; swings about the Y axis (in the XZ plane)."""
    P = []
    P.append(rod('pivot', (0, -.6, 0), (0, .6, 0), .17, 'Bel_Steel', n=20, bv=.03))
    for y in (-.62, .62): P.append(rod('pcap', (0, y-.06, 0), (0, y+.06, 0), .26, 'Bel_Brass', n=20, bv=.03))
    P.append(box('crutch', (.75, .62, 1.0), 'Bel_BronzeDark', loc=(0, 0, -.32), bv=.08))
    P.append(box('plate', (.6, .66, .5), 'Bel_Brass', loc=(0, 0, -.38), bv=.05))
    P.append(box('susp', (1.0, .5, .3), 'Bel_BronzeDark', loc=(0, 0, -.88), bv=.06))
    xs = [-.34, -.17, 0, .17, .34]
    for i, x in enumerate(xs):
        P.append(rod('grid', (x, 0, -.9), (x, 0, -7.5), .065, 'Bel_Brass' if i % 2 == 0 else 'Bel_Steel', n=10, bv=.01))
    for z in (-.95, -2.6, -4.2, -5.8, -7.45):
        P.append(box('bar', (.95, .3, .24), 'Bel_BronzeDark', loc=(0, 0, z), bv=.05))
        for x in xs: P.append(cyl('nut', .06, .34, 'Bel_Brass', loc=(x, 0, z), rot=(90, 0, 0), n=6, bv=.01))
    # lyre-shaped ornament mid rod
    for s in (-1, 1):
        pts = [(s*.48, 0, -3.0-.9*math.sin(math.pi*t)*0 - 2.4*t) for t in (0, .5, 1)]
        pts = [(s*(.5+.28*math.sin(math.pi*t)), 0, -2.9-2.6*t) for t in [i/8 for i in range(9)]]
        P.append(tube('lyre', pts, .05, 'Bel_Gilt', n=8))
    P.append(rod('rodlow', (0, 0, -7.4), (0, 0, -7.9), .16, 'Bel_Steel', n=16))
    P.append(cyl('rating', .28, .22, 'Bel_Brass', loc=(0, 0, -7.75), n=24, bv=.04))
    for k in range(12):
        a = 2*math.pi*k/12; P.append(box('knurl', (.05, .05, .2), 'Bel_BrassAged', loc=(.29*math.cos(a), .29*math.sin(a), -7.75), bv=.01))
    # bob: thick lens facing -Y
    zb = -8.75
    prof = [(0, .45), (.4, .44), (.75, .4), (.93, .34), (1.0, .25), (1.02, .0), (1.0, -.25), (.93, -.34), (.75, -.4), (.4, -.44), (0, -.45)]
    bob = lathe('bob', [(r, z) for r, z in prof], 'Bel_Brass', n=48, angle=40); xform(bob, rot=(90, 0, 0)); xform(bob, (0, 0, zb)); P.append(bob)
    P.append(ring('bobrim', 1.02, .08, 'Bel_BrassAged', (0, 0, zb), (0, 1, 0), n=48, k=8))
    for s in (-1, 1):
        P.append(ring('bring', .7, .045, 'Bel_Gilt', (0, s*.41, zb), (0, 1, 0), n=40, k=6))
        dsc = cyl('enamel', .52, .06, 'Bel_EnamelBlue', n=40, bv=.02); orient(dsc, (0, s, 0), (0, s*.44, zb)); P.append(dsc)
        mo = flat('moon', crescent(.36), .05, 'Bel_Gilt', bv=.012); orient(mo, (0, s, 0), (-.04, s*.48, zb), roll=0); P.append(mo)
        for k in range(3):
            st = flat('st', star_pts(.07, .03), .04, 'Bel_Gilt', bv=.006); orient(st, (0, s, 0), (.2+.06*k, s*.48, zb+.22-.2*k)); P.append(st)
        for k in range(16):
            a = 2*math.pi*k/16; r0, r1 = .78, .92
            rr = box('ray', (.14, .04, .04), 'Bel_Gilt', bv=.01, seg=1); xform(rr, rot=(0, -math.degrees(a), 0)); xform(rr, ((r0+r1)/2*math.cos(a), s*.37, zb+(r0+r1)/2*math.sin(a))); P.append(rr)
    body = join(P, 'pendulum')
    return dict(objs=[body], view=(1.0, -1.6, .25), ao=.5, zoom=.78)

@prop
def clock_face():
    P = []; ZC = 5.85; R = 4.95
    def front(o, z=0):  # lathe-space (z toward viewer) -> world (dial centre, -Y front)
        xform(o, rot=(90, 0, 0)); xform(o, (0, -z, ZC)); return o
    P.append(front(lathe('case', [(0, -1.2), (5.2, -1.2), (5.3, -1.1), (5.3, -.1), (5.2, 0), (0, 0)], 'Bel_Oak', n=72, angle=40)))
    for zz in (-.9, -.45):
        P.append(front(ringlathe('caseband', [(5.28, zz-.08), (5.36, zz-.06), (5.36, zz+.06), (5.28, zz+.08)], 'Bel_BrassAged', n=72)))
    P.append(front(ringlathe('bezel', [(4.88, 0), (5.36, 0), (5.42, .12), (5.32, .3), (5.12, .38), (4.96, .32), (4.88, .16)], 'Bel_Brass', n=96)))
    P.append(front(cyl('dial', R, .14, 'Bel_Enamel', loc=(0, 0, .05), n=96, bv=.02)))
    P.append(front(flat('chapter', circ(4.78, 96), .06, 'Bel_EnamelBlue', z=.14, bv=.01, seg=1, holes=[circ(3.55, 96)])))
    for rr in (3.5, 4.82):
        P.append(front(torus('gring', rr, .05, 'Bel_Gilt', loc=(0, 0, .15), n=72, k=5)))
    for i in range(60):
        a = math.radians(90-6*i); big = i % 5 == 0
        t = box('tick', (.34 if big else .2, .06 if big else .04, .05), 'Bel_Gilt', bv=.01, seg=1)
        xform(t, rot=(0, 0, math.degrees(a))); xform(t, (4.58*math.cos(a), 4.58*math.sin(a), .19)); P.append(front(t))
    nums = ['XII', 'I', 'II', 'III', 'IIII', 'V', 'VI', 'VII', 'VIII', 'IX', 'X', 'XI']
    for i, s in enumerate(nums):
        a = math.radians(90-30*i)
        t = text_mesh('num', s, 'Bel_Gilt', .78, .07, res=2)
        xform(t, rot=(0, 0, -30*i)); xform(t, (4.06*math.cos(a), 4.06*math.sin(a), .2)); P.append(front(t))
    # guilloche sunburst and a starry centre with a crescent
    for i in range(36):
        a = 2*math.pi*i/36; ry = box('ray', (1.9, .05, .03), 'Bel_BrassAged' if i % 2 else 'Bel_Gilt', bv=.01, seg=1)
        xform(ry, rot=(0, 0, math.degrees(a))); xform(ry, (2.4*math.cos(a), 2.4*math.sin(a), .13)); P.append(front(ry))
    P.append(front(cyl('cdisc', 1.35, .06, 'Bel_EnamelBlue', loc=(0, 0, .15), n=64, bv=.015)))
    P.append(front(torus('cring', 1.38, .06, 'Bel_Gilt', loc=(0, 0, .17), n=64, k=6)))
    mo = flat('moon', crescent(.42), .05, 'Bel_Gilt', z=.2, bv=.012); xform(mo, (-.7, .55, 0)); P.append(front(mo))
    for x, y, r in ((.55, .7, .14), (.85, .1, .1), (.35, -.6, .12), (-.4, -.85, .09), (-.9, -.3, .08)):
        P.append(front(flat('st', star_pts(r, r*.42), .05, 'Bel_Gilt', z=.2, bv=.008)))
        P[-1].data.transform(Matrix.Translation((x, 0, y))); P[-1].data.update()
    P.append(front(cyl('boss', .34, .62, 'Bel_Brass', loc=(0, 0, .4), n=28, bv=.05)))
    P.append(front(cyl('bossring', .5, .12, 'Bel_BrassAged', loc=(0, 0, .2), n=28, bv=.03)))
    P.append(front(sphere('nut', .3, 'Bel_Gilt', loc=(0, 0, 1.18), scale=(1, 1, .7), u=20, v=10)))
    P.append(front(cyl('pin', .17, .5, 'Bel_Steel', loc=(0, 0, .95), n=16, bv=.02)))
    # plinth with scroll brackets
    P.append(box('plinth', (5.0, 2.0, .5), 'Bel_Oak', loc=(0, .5-.6, .25), bv=.08))
    P.append(box('plinthtop', (4.6, 1.75, .12), 'Bel_BrassAged', loc=(0, -.1, .55), bv=.04))
    for s in (-1, 1):
        P.append(box('foot', (.9, 1.1, .5), 'Bel_Brass', loc=(s*1.45, .35, .75), rot=(0, s*-20, 0), bv=.08))
        P.append(sphere('ball', .24, 'Bel_Gilt', loc=(s*2.15, -.55, .82), u=14, v=8))
    P.append(sphere('fin', .32, 'Bel_Gilt', loc=(0, .4, ZC+5.62), u=18, v=10))
    P.append(cyl('finst', .14, .45, 'Bel_Brass', loc=(0, .4, ZC+5.3), n=12))
    body = join(P, 'clock_face')
    # ---- hands, built pointing up (12 o'clock) in the XZ plane, origin at the dial centre
    def hand(name, outline, reach, tail_r, tail_z, y, m='Bel_Iron', holes=()):
        H = [prism('h', outline, .26, m, bv=.04, seg=2, holes=holes)]
        H.append(prism('tail', circ(tail_r, 28, 0, tail_z), .26, m, bv=.04, seg=2, holes=[circ(tail_r*.5, 20, 0, tail_z)]))
        H.append(prism('tailg', circ(tail_r*.5+.02, 20, 0, tail_z), .1, 'Bel_Gilt', bv=.02))
        H.append(prism('hub', circ(.55, 32), .3, m, bv=.05, seg=2))
        H.append(prism('hubg', circ(.42, 28), .36, 'Bel_Gilt', bv=.04, holes=[circ(.24, 20)]))
        o = join(H, name); xform(o, (0, y, ZC)); return o
    hr = [(-.25, 0), (.25, 0), (.25, 2.3), (.42, 2.36), (.62, 2.62), (.6, 2.95), (.34, 3.18), (0, 3.55), (-.34, 3.18), (-.6, 2.95), (-.62, 2.62), (-.42, 2.36), (-.25, 2.3)]
    hour = hand('clock_face_Hour', hr, 3.55, .42, -.62, -.56, holes=[[(0, 2.55), (.22, 2.8), (0, 3.08), (-.22, 2.8)]])
    mn = [(-.25, 0), (.25, 0), (.22, 3.5), (.4, 3.68), (.36, 3.9), (0, 4.45), (-.36, 3.9), (-.4, 3.68), (-.22, 3.5)]
    minute = hand('clock_face_Minute', mn, 4.45, .36, -.55, -.92, holes=[[(0, 3.68), (.15, 3.85), (0, 4.1), (-.15, 3.85)]])
    off = ground([body, hour, minute])
    def pose(objs):
        objs[1].rotation_euler = (0, math.radians(-60), 0); objs[2].rotation_euler = (0, math.radians(60), 0)
    return dict(objs=[body, hour, minute], pivots={'clock_face_Hour': (off.x, -.56+off.y, ZC+off.z), 'clock_face_Minute': (off.x, -.92+off.y, ZC+off.z)},
                view=(.55, -1.6, .35), ao=.6, pose=pose)

@prop
def bell():
    P = []; ZT = 3.5  # bell crown height
    prof = [(0, 2.72), (.55, 2.68), (.86, 2.55), (.98, 2.3), (.97, 1.95), (1.0, 1.5), (1.07, 1.05), (1.22, .65), (1.42, .32), (1.55, .1), (1.53, 0),
            (1.38, .02), (1.32, .22), (1.13, .58), (.96, 1.02), (.87, 1.5), (.85, 1.95), (.84, 2.25), (.7, 2.46), (0, 2.52)]
    b = lathe('bell', prof, 'Bel_Bronze', n=56, angle=55); P.append(b)
    for z, r in ((2.32, .985), (2.12, .97), (.55, 1.27), (.42, 1.34)):
        P.append(torus('band', r, .035, 'Bel_BronzeDark', loc=(0, 0, z), n=56, k=6))
    txt = 'SALTLANTERN * RING TRUE * '
    for i, ch in enumerate(txt):
        if ch == ' ': continue
        a = 2*math.pi*i/len(txt)
        t = text_mesh('ch', ch, 'Bel_Gilt', .15, .05); xform(t, rot=(90, 0, 0)); xform(t, (0, -.975, 2.22)); xform(t, rot=(0, 0, math.degrees(a))); P.append(t)
    for i in range(8):
        a = 2*math.pi*i/8; P.append(flat('fl', star_pts(.09, .04, 4), .04, 'Bel_Gilt', bv=.008))
        orient(P[-1], (math.cos(a), math.sin(a), -.35), (1.2*math.cos(a), 1.2*math.sin(a), .78))
    for a in (0, 90):
        P.append(ring('canon', .32, .09, 'Bel_BronzeDark', (0, 0, 2.72), (math.cos(math.radians(a)), math.sin(math.radians(a)), 0), n=20, k=8))
    P.append(rod('clap', (0, 0, 2.5), (0, 0, .45), .07, 'Bel_Iron', n=10))
    P.append(sphere('clapb', .24, 'Bel_Iron', loc=(0, 0, .35), scale=(1, 1, 1.3), u=16, v=10))
    bell_o = join(P, 'b'); xform(bell_o, (0, 0, ZT-2.72)); P = [bell_o]
    # headstock and iron straps
    zh = ZT+.3
    P.append(box('headstock', (3.9, .62, .6), 'Bel_Oak', loc=(0, 0, zh), bv=.07))
    for x in (-.45, .45):
        P.append(box('strap', (.16, .7, .72), 'Bel_Iron', loc=(x, 0, zh-.08), bv=.03))
        P.append(box('strapdn', (.16, .08, .7), 'Bel_Iron', loc=(x, -.36, zh-.5), bv=.02))
        P.append(box('strapdn', (.16, .08, .7), 'Bel_Iron', loc=(x, .36, zh-.5), bv=.02))
    P += rivets([(x, -.35, zh+dz) for x in (-1.4, -1.0, 1.0, 1.4) for dz in (-.15, .15)], .05, 'Bel_Iron')
    for s in (-1, 1):
        P.append(rod('gudgeon', (s*1.95, 0, zh), (s*2.4, 0, zh), .14, 'Bel_Steel', n=14))
    # A-frame trestles + sills
    for s in (-1, 1):
        x = s*2.2
        for y in (-1, 1):
            P.append(rod('leg', (x, y*1.55, .1), (x, y*.22, zh-.3), .16, 'Bel_OakMid', n=4, bv=.03))
        P.append(box('tie', (.3, 2.3, .25), 'Bel_Oak', loc=(x, 0, 1.6), bv=.04))
        P.append(box('bearing', (.6, .8, .5), 'Bel_BronzeDark', loc=(x, 0, zh-.25), bv=.06))
        P.append(box('cap', (.7, .9, .14), 'Bel_Brass', loc=(x, 0, zh+.06), bv=.04))
        P += rivets([(x+s*.31, yy, zh-.25) for yy in (-.25, .25)], .05, 'Bel_Steel')
        for y in (-1, 1):
            P.append(box('plate', (.36, .36, .36), 'Bel_Iron', loc=(x, y*.78, 1.6), bv=.03))
    for y in (-1, 1):
        P.append(box('sill', (5.0, .4, .3), 'Bel_Oak', loc=(0, y*1.55, .15), bv=.05))
        for s in (-1, 1): P.append(box('shoe', (.5, .5, .35), 'Bel_Iron', loc=(s*2.2, y*1.55, .2), bv=.04))
    body = join(P, 'bell'); ground([body])
    return dict(objs=[body], view=(.8, -1.5, .5), ao=.6)

@prop
def shaft():
    P = []; ZS = 1.3; L = 10.0
    P.append(rod('shaft', (-L/2, 0, ZS), (L/2, 0, ZS), .42, 'Bel_Brass', n=32, bv=.04))
    for x in (-L/2, L/2): P.append(rod('end', (x-.05, 0, ZS), (x+.05, 0, ZS), .3, 'Bel_Steel', n=24, bv=.03))
    for x in (-3.6, 0, 3.6):
        P.append(box('base', (1.0, 1.9, .3), 'Bel_Iron', loc=(x, 0, .15), bv=.06))
        P.append(box('pedestal', (.8, 1.2, ZS-.3), 'Bel_BronzeDark', loc=(x, 0, .3+(ZS-.3)/2), bv=.08))
        P.append(rod('housing', (x-.4, 0, ZS), (x+.4, 0, ZS), .78, 'Bel_BronzeDark', n=32, bv=.06))
        P.append(box('cap', (.9, 1.0, .22), 'Bel_Brass', loc=(x, 0, ZS+.72), bv=.06))
        P.append(cyl('oiler', .1, .3, 'Bel_Brass', loc=(x, 0, ZS+.95), n=12, bv=.02))
        P.append(sphere('oilerb', .13, 'Bel_Gilt', loc=(x, 0, ZS+1.13), u=12, v=8))
        for y in (-.75, .75):
            P.append(cyl('bolt', .09, .1, 'Bel_Steel', loc=(x, y, .35), n=6, bv=.015))
        for s in (-1, 1): P.append(ring('collar', .45, .08, 'Bel_BrassAged', (x+s*.55, 0, ZS), (1, 0, 0), n=32, k=8))
    # flanged coupling
    for x in (-1.85, -1.55):
        P.append(rod('flange', (x-.12, 0, ZS), (x+.12, 0, ZS), .8, 'Bel_Steel', n=40, bv=.04))
    for i in range(8):
        a = 2*math.pi*i/8; P.append(rod('cbolt', (-2.05, .62*math.cos(a), ZS+.62*math.sin(a)), (-1.35, .62*math.cos(a), ZS+.62*math.sin(a)), .07, 'Bel_Iron', n=6, bv=.01))
    # spoked pulley
    xp = 1.8
    pul = [ringlathe('rim', [(.9, -.35), (1.02, -.38), (.98, 0), (1.02, .38), (.9, .35), (.86, 0)], 'Bel_Oak', n=48)]
    pul.append(cyl('phub', .5, .5, 'Bel_BrassAged', n=28, bv=.04))
    for k in range(6):
        a = 2*math.pi*k/6; pul.append(rod('sp', (.45*math.cos(a), .45*math.sin(a), 0), (.9*math.cos(a), .9*math.sin(a), 0), .09, 'Bel_Brass', n=8, bv=.01))
    po = join(pul, 'pul'); xform(po, rot=(0, 90, 0)); xform(po, (xp, 0, ZS)); P.append(po)
    # drive gear at the end
    g = flat('gear', gear_outline(22, .95, 1.15), .4, 'Bel_Brass', bv=.03, seg=2, holes=spoke_holes(4, .55, .78, .22, 0, 8))
    xform(g, rot=(0, 90, 0)); xform(g, (4.6, 0, ZS)); P.append(g)
    P.append(rod('ghub', (4.35, 0, ZS), (4.85, 0, ZS), .55, 'Bel_BronzeDark', n=24, bv=.04))
    body = join(P, 'shaft'); ground([body])
    return dict(objs=[body], view=(.7, -1.5, .7), ao=.6, zoom=1.0)

@prop
def beam():
    P = []; L = 8.0; W, H = .9, .8
    P.append(box('beam', (L, W, H), 'Bel_OakMid', loc=(0, 0, H/2), bv=.07, seg=1))
    random.seed(4)
    for i in range(9):
        x0 = random.uniform(-3.6, 2.8); ln = random.uniform(.6, 1.4); side = random.choice(((0, -W/2, H*random.uniform(.25, .75)), (0, W/2, H*random.uniform(.25, .75)), (0, random.uniform(-.25, .25), H)))
        if side[2] == H: P.append(box('check', (ln, .04, .03), 'Bel_Oak', loc=(x0+ln/2, side[1], H+.003), bv=.01, seg=1))
        else: P.append(box('check', (ln, .03, .04), 'Bel_Oak', loc=(x0+ln/2, side[1]+(.003 if side[1] > 0 else -.003), side[2]), bv=.01, seg=1))
    for s in (-1, 1):
        for k, rr in enumerate((.12, .22, .32)):
            P.append(ring('grain', rr, .018, 'Bel_Oak', (s*(L/2+.002), .05, H/2+.03), (1, 0, 0), n=24, k=4, scale=(1, 1.1, 1)))
    for x in (-3.4, -1.3, 1.3, 3.4):
        st = prism('strap', rrect(W+.08, H+.08, .06, 3), .26, 'Bel_Iron', bv=.02, seg=2, holes=[rrect(W-.02, H-.02, .04, 3)])
        xform(st, rot=(0, 0, 90)); xform(st, (x, 0, H/2)); P.append(st)
        P += rivets([(x+dx, -W/2-.04, H/2+dz) for dx in (-.07, .07) for dz in (-.22, .22)], .045, 'Bel_Steel')
        P += rivets([(x+dx, W/2+.04, H/2+dz) for dx in (-.07, .07) for dz in (-.22, .22)], .045, 'Bel_Steel')
        P += rivets([(x+dx, dy, H+.04) for dx in (-.07, .07) for dy in (-.25, .25)], .045, 'Bel_Steel')
    # end caps with brass plates
    # mortise on top + iron ring hanging from an eye bolt underneath
    m = box('cut', (.5, .3, .4), 'Bel_Oak', loc=(2.4, 0, H))
    boolean(P[0], m)
    P.append(box('mort', (.48, .28, .02), 'Bel_Oak', loc=(2.4, 0, H-.19), bv=0))
    P.append(cyl('eye', .1, .2, 'Bel_Iron', loc=(-.2, 0, -.05), n=10))
    P.append(ring('hang', .35, .07, 'Bel_Iron', (-.2, 0, -.5), (1, 0, 0), n=24, k=8))
    body = join(P, 'beam'); ground([body])
    return dict(objs=[body], view=(.75, -1.4, .9), ao=.5)

@prop
def chime_tubes():
    P = []; xs = [-1.0, -.5, 0, .5, 1.0]; Ls = [3.0, 2.75, 2.5, 2.25, 2.0]; zt = 3.75
    P.append(box('sill', (3.8, .9, .3), 'Bel_Oak', loc=(0, 0, .15), bv=.06))
    P.append(box('sillcap', (3.6, .7, .08), 'Bel_BrassAged', loc=(0, 0, .34), bv=.03))
    for s in (-1, 1):
        P.append(box('post', (.32, .32, zt), 'Bel_OakMid', loc=(s*1.6, 0, zt/2), bv=.05))
        P.append(box('foot', (.8, .8, .2), 'Bel_Oak', loc=(s*1.6, 0, .4), bv=.05))
        P.append(rod('brace', (s*1.6, 0, 1.0), (s*1.1, 0, .35), .07, 'Bel_Brass', n=8))
        P.append(box('capblock', (.46, .46, .14), 'Bel_Brass', loc=(s*1.6, 0, zt+.3), bv=.04))
        P.append(sphere('fin', .2, 'Bel_Gilt', loc=(s*1.6, 0, zt+.52), u=14, v=8))
    P.append(box('top', (3.9, .42, .36), 'Bel_Oak', loc=(0, 0, zt+.05), bv=.06))
    P.append(box('toptrim', (3.7, .48, .08), 'Bel_BrassAged', loc=(0, 0, zt-.17), bv=.03))
    for x, L, i in zip(xs, Ls, range(5)):
        ztop = zt-.55; zb = ztop-L
        tb = lathe('tube', [(0, zb+.3), (.12, zb+.3), (.12, zb+.02), (.14, zb), (.17, zb), (.18, zb+.02), (.18, ztop-.02), (.17, ztop), (0, ztop)], 'Bel_Brass' if i % 2 == 0 else 'Bel_Steel', n=24, angle=50)
        tb.data.transform(Matrix.Translation((x, 0, 0))); P.append(tb)
        P.append(ring('band', .185, .03, 'Bel_Gilt', (x, 0, ztop-.25), n=24, k=6))
        P.append(ring('band', .185, .03, 'Bel_Gilt', (x, 0, zb+.18), n=24, k=6))
        for sx in (-1, 1): P.append(rod('cord', (x+sx*.1, 0, ztop-.05), (x, 0, zt-.13), .022, 'Bel_Iron', n=5, bv=0))
        P.append(ring('eye', .08, .022, 'Bel_Iron', (x, 0, zt-.17), (0, 1, 0), n=12, k=5))
    # striker
    P.append(rod('mallet_cord', (1.42, 0, zt-.2), (1.42, 0, zt-1.1), .02, 'Bel_Iron', n=5, bv=0))
    P.append(rod('mallet', (1.42, 0, zt-1.1), (1.42, 0, zt-1.7), .04, 'Bel_OakMid', n=8))
    P.append(cyl('mhead', .12, .3, 'Bel_EnamelRed', loc=(1.42, 0, zt-1.8), rot=(90, 0, 0), n=16, bv=.03))
    body = join(P, 'chime_tubes'); ground([body])
    return dict(objs=[body], view=(.7, -1.6, .5), ao=.5)

@prop
def escapement():
    P = []; ZW = 1.5; RW = 1.1
    P.append(box('plinth', (2.8, 1.2, .32), 'Bel_Oak', loc=(0, .1, .16), bv=.06))
    P.append(box('plinthtop', (2.6, 1.0, .08), 'Bel_BrassAged', loc=(0, .1, .36), bv=.03))
    # ornate back cock (plate) with lightening holes
    out = [(-1.0, .4), (1.0, .4), (1.0, 2.2)]+[(1.0*math.cos(math.radians(a)), 2.2+.95*math.sin(math.radians(a))) for a in range(10, 180, 10)]+[(-1.0, 2.2)]
    hl = [circ(.24, 24, -.6, .9), circ(.24, 24, .6, .9), circ(.3, 24, 0, 3.05-.0)]
    P.append(prism('cock', out, .12, 'Bel_BrassAged', loc=(0, .42, 0), bv=.03, holes=hl))
    for x in (-.85, .85): P.append(rod('pillar', (x, .42, .4), (x, -.3, .4), .07, 'Bel_Brass', n=10))
    # escape wheel (in XZ plane, faces -Y)
    w = prism('ewheel', escape_outline(30, .9, RW), .14, 'Bel_Brass', bv=.02, seg=2, holes=[[(x, z) for x, z in h] for h in spoke_holes(4, .3, .78, .12, .7, 10)])
    xform(w, (0, 0, ZW)); P.append(w)
    P.append(prism('wrim', circ(.88, 60), .2, 'Bel_BrassAged', loc=(0, 0, ZW), bv=.02, holes=[circ(.78, 60)]))
    P.append(rod('arbor', (0, .45, ZW), (0, -.3, ZW), .08, 'Bel_Steel', n=12))
    P.append(rod('ehub', (0, .12, ZW), (0, -.16, ZW), .2, 'Bel_Brass', n=20, bv=.03))
    pn = prism('pinion', gear_outline(8, .2, .28), .22, 'Bel_Steel', bv=.015); xform(pn, (0, .26, ZW)); P.append(pn)
    # anchor
    ZA = ZW+1.55; Ra, ra = 1.42, 1.22
    arc = [polar(Ra, math.radians(a)) for a in range(38, 143, 5)]+[polar(ra, math.radians(a)) for a in range(142, 37, -5)]
    an = prism('anchor', [(x, z) for x, z in arc], .16, 'Bel_Steel', loc=(0, -.22, ZW), bv=.03, seg=2); P.append(an)
    for a in (40, 140):
        c = Vector((math.cos(math.radians(a)), 0, math.sin(math.radians(a))))
        p0 = Vector((0, -.22, ZW))+c*1.22; p1 = Vector((0, -.22, ZW))+c*1.02
        pal = rod('pallet', p0, p1, .07, 'Bel_Jewel', n=6, bv=.01); P.append(pal)
        P.append(sphere('ball', .1, 'Bel_Brass', loc=tuple(Vector((0, -.22, ZW))+c*1.42), u=10, v=6))
    P.append(box('stem', (.22, .16, ZA-ZW-1.42+.1), 'Bel_Steel', loc=(0, -.22, (ZW+1.42+ZA)/2), bv=.03))
    P.append(rod('ahub', (0, .45, ZA), (0, -.36, ZA), .16, 'Bel_Brass', n=18, bv=.03))
    P.append(rod('crutch', (0, -.3, ZA), (0, -.3, ZA+.6), .05, 'Bel_Steel', n=8))
    P.append(sphere('cball', .1, 'Bel_Gilt', loc=(0, -.3, ZA+.62), u=10, v=6))
    P.append(cyl('jewel', .07, .06, 'Bel_Jewel', loc=(0, -.38, ZA), rot=(90, 0, 0), n=12, bv=.01))
    P.append(cyl('jewel', .07, .06, 'Bel_Jewel', loc=(0, -.33, ZW), rot=(90, 0, 0), n=12, bv=.01))
    body = join(P, 'escapement'); ground([body])
    return dict(objs=[body], view=(.55, -1.6, .35), ao=.4)

run()
