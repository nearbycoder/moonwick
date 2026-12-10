"""Drowned Library (z06_library): teal dusk, leather bindings, gilt, ink, paper, brass.
Build: blender -b --factory-startup -P art/blender/z06_library.py   (ONLY=book_a,globe to rebuild some)"""
import sys, os, math, random, zlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
import bpy, bmesh
from mathutils import Vector, Matrix, noise
from mathutils.bvhtree import BVHTree

SUB = 'z06_library'; BG = '#5E8483'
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

# ---------------------------------------------------------------- library-specific helpers
LEATHER = ['Lib_LeatherRed', 'Lib_LeatherGreen', 'Lib_LeatherBlue', 'Lib_LeatherBrown', 'Lib_LeatherPlum', 'Lib_LeatherOchre', 'Lib_LeatherTeal']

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

def star_pts(R, r, k=5, cx=0, cy=0, a0=math.pi/2):
    return [(cx+(R if i % 2 == 0 else r)*math.cos(a0+math.pi*i/k), cy+(R if i % 2 == 0 else r)*math.sin(a0+math.pi*i/k)) for i in range(2*k)]

def crescent(R, cx=0, cy=0, n=20):
    r2, d = .85, .4; xi = (r2*r2-d*d-1)/(2*d); yi = math.sqrt(max(0, 1-xi*xi))
    ao = math.atan2(yi, xi); ai = math.atan2(yi, xi+d)
    out = [(cx+R*math.cos(ao-2*ao*t/n), cy+R*math.sin(ao-2*ao*t/n)) for t in range(n+1)]
    out += [(cx+R*(-d+r2*math.cos(-ai+2*ai*t/n)), cy+R*r2*math.sin(-ai+2*ai*t/n)) for t in range(1, n)]
    return out

def spine_text(s, size, x, y, z, m='Lib_Gilt'):
    """Text standing on a face that looks toward -X, reading along -Y."""
    t = text_mesh('tt', s, m, size, .035, res=2)
    t.data.transform(Matrix(((0, 0, -1, 0), (-1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 0, 1)))); t.data.update(); return xform(t, (x, y, z))

def make_book(W, H, T, cov, acc, title, edge='Lib_Paper', emblem='moon', clasps=False, mark='Lib_Ribbon', bands=5):
    """Closed book lying flat: spine on -X, fore-edge +X, head +Y. Returns parts."""
    P = []; tc = max(.08, T*.1); ov = .07; bx0 = -W/2+.12; bx1 = W/2; cx = (bx0+bx1)/2
    for z in (tc/2, T-tc/2): P.append(box('board', (bx1-bx0, H, tc), cov, loc=(cx, 0, z), bv=.035, seg=2))
    sr = T/2; sx = -W/2+.17
    def spc(name, r, h, m, y):
        o = cyl(name, r, h, m, rot=(90, 0, 0), n=24, bv=min(.02, h*.3)); xform(o, scale=(.5, 1, 1)); return xform(o, (sx, y, T/2))
    P.append(spc('spine', sr, H, cov, 0))
    ys = [(-.5+(k+.5)/bands)*H*.86 for k in range(bands)]
    for y in ys:
        P.append(spc('band', sr+.04, .14, cov, y))
        for d in (-.12, .12): P.append(spc('gl', sr+.014, .035, 'Lib_Gilt', y+d))
    lab = (ys[0]+ys[1])/2 if bands > 3 else 0
    P.append(spc('label', sr+.012, abs(ys[1]-ys[0])-.36, acc, ys[-1]-(ys[-1]-ys[-2])/2))
    P.append(spine_text(title, min(.26, T*.32), sx-sr*.5-.03, ys[-1]-(ys[-1]-ys[-2])/2, T/2))
    P.append(spc('label2', sr+.012, .4, acc, (ys[0]+ys[1])/2))
    P.append(flat('lstar', star_pts(.12, .05), .03, 'Lib_Gilt', bv=.006)); orient(P[-1], (-1, 0, 0), (sx-sr*.5-.015, (ys[0]+ys[1])/2, T/2))
    # page block with page lines
    px0, px1 = -W/2+.2, W/2-ov; ph = H-2*ov
    pg = box('pages', (px1-px0, ph, T-2*tc+.01), edge, loc=((px0+px1)/2, 0, T/2), bv=.02, seg=1)
    bm = bmesh.new(); bm.from_mesh(pg.data); bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if e.calc_length() > .3], cuts=6, use_grid_fill=True); bm.to_mesh(pg.data); bm.free(); P.append(pg)
    if edge == 'Lib_Paper':
        for k in range(1, 6):
            z = tc+(T-2*tc)*k/6
            P.append(box('pl', (px1-px0+.012, ph+.012, .01), 'Lib_PaperEdge', loc=((px0+px1)/2, 0, z), bv=0))
    # cover decoration on the top board
    fw, fh = bx1-bx0-.3, H-.3
    P.append(flat('frame', rrect(fw, fh, .08, 4, cx, 0), .02, 'Lib_Gilt', z=T+.006, bv=.005, seg=1, holes=[rrect(fw-.1, fh-.1, .05, 4, cx, 0)]))
    P.append(flat('frame2', rrect(fw-.32, fh-.32, .2, 4, cx, 0), .02, 'Lib_Gilt', z=T+.006, bv=.005, seg=1, holes=[rrect(fw-.38, fh-.38, .17, 4, cx, 0)]))
    for sy in (-1, 1):
        for zc in (tc/2, T-tc/2):
            c = flat('corner', [(bx1+.02, sy*(H/2+.02)), (bx1-.5, sy*(H/2+.02)), (bx1+.02, sy*(H/2-.5))], tc+.05, 'Lib_Brass', z=zc, bv=.015)
            P.append(c)
    em_r = min(fw, fh)*.22
    if emblem == 'moon':
        P.append(flat('emring', circ(em_r, 40, cx, 0), .025, 'Lib_Gilt', z=T+.01, bv=.006, holes=[circ(em_r-.07, 40, cx, 0)]))
        P.append(flat('emmoon', crescent(em_r*.62, cx-.05, 0), .03, 'Lib_Gilt', z=T+.012, bv=.006))
        for a in range(0, 360, 45):
            P.append(flat('emst', star_pts(.08, .03, 4, cx+(em_r+.22)*math.cos(math.radians(a)), (em_r+.22)*math.sin(math.radians(a))), .025, 'Lib_Gilt', z=T+.01, bv=.004))
    elif emblem == 'star':
        P.append(flat('emst', star_pts(em_r, em_r*.42, 8, cx, 0), .03, 'Lib_Gilt', z=T+.012, bv=.006))
        P.append(flat('emring', circ(em_r*1.2, 48, cx, 0), .025, 'Lib_Gilt', z=T+.01, bv=.006, holes=[circ(em_r*1.2-.06, 48, cx, 0)]))
        P.append(cyl('emgem', em_r*.25, .08, acc, loc=(cx, 0, T+.03), n=20, bv=.02))
    else:
        lz = [(cx+em_r, 0), (cx, em_r*1.5), (cx-em_r, 0), (cx, -em_r*1.5)]
        P.append(flat('emlz', lz, .03, 'Lib_Gilt', z=T+.012, bv=.006, holes=[[(cx+(x-cx)*.75, y*.75) for x, y in lz]]))
        P.append(flat('emlz2', [(cx+(x-cx)*.4, y*.4) for x, y in lz], .03, acc, z=T+.014, bv=.006))
        P.append(sphere('emb', .1, 'Lib_Brass', loc=(cx, 0, T+.03), scale=(1, 1, .5), u=12, v=6))
    if clasps:
        for y in (-H/4, H/4):
            P.append(box('strapT', (.75, .32, .05), cov, loc=(bx1-.3, y, T+.02), bv=.015, seg=1))
            P.append(box('strapB', (.75, .32, .05), cov, loc=(bx1-.3, y, -.02+.025), bv=.015, seg=1))
            P.append(box('strapE', (.06, .32, T+.04), cov, loc=(bx1+.06, y, T/2), bv=.02, seg=1))
            P.append(box('clasp', (.36, .42, .07), 'Lib_Brass', loc=(bx1-.45, y, T+.05), bv=.02))
            P.append(sphere('pin', .07, 'Lib_Brass', loc=(bx1-.45, y, T+.1), u=10, v=6))
            P.append(box('claspE', (.08, .38, .3), 'Lib_Brass', loc=(bx1+.1, y, T*.62), bv=.02))
    # ribbon marker hanging out of the tail
    mx = .2
    P.append(ribbon('mark', spline([(mx, -H/2+.4, T*.5), (mx, -H/2+.02, T*.5), (mx+.05, -H/2-.12, T*.3), (mx+.1, -H/2-.2, .02), (mx+.2, -H/2-.6, .012)], 4), .16, .02, mark, up=(0, -1, 1)))
    return P

# ---------------------------------------------------------------- props
def _book(name, *a, **k):
    P = make_book(*a, **k); body = join(P, name); ground([body], xy=(0, 0)); return body

@prop
def book_a():
    return dict(objs=[_book('book_a', 2.7, 3.6, .9, 'Lib_LeatherRed', 'Lib_LeatherGreen', 'TIDES', emblem='moon', mark='Lib_LeatherTeal')], view=(-1.0, -1.25, .9), ao=.4)

@prop
def book_b():
    return dict(objs=[_book('book_b', 3.1, 4.4, 1.15, 'Lib_LeatherGreen', 'Lib_LeatherRed', 'ORRERY', edge='Lib_Gilt', emblem='star', mark='Lib_Ribbon', bands=5)], view=(-1.0, -1.25, .9), ao=.45)

@prop
def book_c():
    return dict(objs=[_book('book_c', 2.3, 3.1, .75, 'Lib_LeatherBlue', 'Lib_LeatherOchre', 'KEEPER', emblem='lozenge', clasps=True, mark='Lib_LeatherOchre', bands=4)], view=(-1.0, -1.25, .9), ao=.35)

@prop
def book_open():
    """Open 4 m book: spine axis along Y at x=0; each cover+half-pages hinges about it."""
    Hy = 4.0; tc = .11; PW = 2.85; Hp = Hy-.16
    def top(x): return tc+.48*(1-math.exp(-x/.28))-.05*x/PW
    halves = []
    for sgn in (1, -1):
        H = []
        H.append(box('cover', (PW+.12, Hy+.14, tc), 'Lib_LeatherPlum', loc=((PW+.12)/2+.02, 0, tc/2), bv=.035, seg=2))
        prof = [(.03, tc-.005)]+[(x, top(x)) for x in [.03+(PW-.05)*(i/18)**1.4 for i in range(19)]]+[(PW+.01, top(PW)-.12), (PW-.0, tc-.005)]
        H.append(prism('pages', prof, Hp, 'Lib_Paper', bv=.02, seg=1))
        for f in (.35, .65):
            pl = [(x, tc+(z-tc)*f) for x, z in prof[1:-2]]+[(PW+.015, tc+(top(PW)-.1-tc)*f)]
            H.append(ribbon('pline', [(x, Hp/2+.004, z) for x, z in pl], .012, .012, 'Lib_PaperEdge', up=(0, 1, 0)))
            H.append(ribbon('pline', [(x, -Hp/2-.004, z) for x, z in pl], .012, .012, 'Lib_PaperEdge', up=(0, 1, 0)))
            H.append(ribbon('pline', [(PW+.012, y, tc+(top(PW)-.1-tc)*f) for y in (-Hp/2+.02, Hp/2-.02)], .014, .012, 'Lib_PaperEdge', up=(1, 0, 0)))
        for sy in (-1, 1):
            H.append(flat('corner', [(PW+.16, sy*(Hy/2+.09)), (PW-.38, sy*(Hy/2+.09)), (PW+.16, sy*(Hy/2-.45))], tc+.04, 'Lib_Gilt', z=tc/2, bv=.015))
        o = join(H, 'half')
        if sgn < 0:
            m = mirror_copy(o, 0, 'halfL'); bpy.data.objects.remove(o); o = m
        halves.append(o)
    R, L = halves
    # text lines
    random.seed(7); RP, LP = [R], [L]
    for sgn, lst in ((1, RP), (-1, LP)):
        y = 1.62
        while y > -1.75:
            if sgn > 0 and y > .15: y -= .15; continue
            x0 = .45 if not (sgn < 0 and y > 1.0) else 1.05
            x1 = 2.5 if random.random() > .15 else random.uniform(1.2, 2.2)
            xs = [x0+(x1-x0)*i/8 for i in range(9)]
            lst.append(ribbon('line', [(sgn*x, y, top(x)+.008) for x in xs], .055, .014, 'Lib_InkText'))
            y -= .15 if random.random() > .12 else .3
    # drop cap on the left page
    LP.append(box('capbox', (.5, .5, .03), 'Lib_LeatherTeal', loc=(-.72, 1.36, top(.72)+.015), bv=.01, seg=1))
    t = text_mesh('cap', 'M', 'Lib_Gilt', .42, .04, res=3); xform(t, (-.72, 1.34, top(.72)+.04)); LP.append(t)
    LP.append(flat('capfr', rrect(.6, .6, .04, 2, -.72, 1.36), .02, 'Lib_Gilt', z=top(.72)+.01, bv=.004, seg=1, holes=[rrect(.52, .52, .03, 2, -.72, 1.36)]))
    # illustration on the right page: a lighthouse beaming at a crescent moon
    def ink(pts, m='Lib_InkText', th=.016, holes=()):
        cxp = sum(p[0] for p in pts)/len(pts); o = flat('ink', pts, th, m, z=top(cxp)+.008, bv=.003, seg=1, holes=holes); return o
    lx, ly = .8, .45
    RP.append(ink([(lx-.17, ly), (lx+.17, ly), (lx+.11, ly+.72), (lx-.11, ly+.72)]))
    RP.append(ink([(lx-.14, ly+.74), (lx+.14, ly+.74), (lx+.14, ly+.9), (lx-.14, ly+.9)], 'Lib_Gilt'))
    RP.append(ink([(lx-.18, ly+.92), (lx+.18, ly+.92), (lx, ly+1.08)]))
    for k in range(3): RP.append(ink([(lx-.165+.0, ly+.18+.2*k), (lx+.16, ly+.18+.2*k), (lx+.155, ly+.23+.2*k), (lx-.16, ly+.23+.2*k)], 'Lib_Paper', th=.02))
    RP.append(ink([(lx+.15, ly+.84), (1.6, 1.55), (1.68, 1.3)], 'Lib_Gilt', th=.012))
    RP.append(ink(crescent(.28, 1.75, 1.38)))
    for sx, sy, r in ((1.3, 1.65, .06), (1.35, 1.1, .045), (1.95, .95, .05), (1.9, 1.7, .04)):
        RP.append(ink(star_pts(r, r*.4, 4, sx, sy)))
    RP.append(ink([(.4, ly-.05), (2.0, ly-.05), (2.0, ly-.01), (.4, ly-.01)]))
    # a page lifting at the right fore-edge
    lift = grid_quad('curl', [(2.05, -Hp/2+.03, 0), (PW-.02, -Hp/2+.03, 0), (PW-.02, Hp/2-.03, 0), (2.05, Hp/2-.03, 0)], 'Lib_Paper', 8, 6,
                     lambda u, v: Vector((-.18*u**2.5, 0, top(2.05+(PW-2.07)*u)+.012+.42*u**2.2+.04*math.sin(math.pi*v)*u)))
    solidify(lift, .02, 1); RP.append(lift)
    RP.append(ribbon('mark', spline([(.06, .25, top(.06)+.02), (.6, .1, top(.6)+.02), (1.4, -.4, top(1.4)+.02), (2.3, -1.1, top(2.3)+.02), (2.9, -1.4, top(2.9)), (3.02, -1.5, .15)], 4), .18, .02, 'Lib_Ribbon'))
    coverR = join(RP, 'book_open_CoverR'); coverL = join(LP, 'book_open_CoverL')
    S = [box('spine', (.36, Hy+.14, tc*.9), 'Lib_LeatherPlum', loc=(0, 0, tc*.45), bv=.03)]
    for sy in (-1, 1):
        for k in range(6):
            S.append(rod('hb', (-.15+.05*k, sy*(Hp/2-.02), tc+.07), (-.1+.05*k, sy*(Hp/2-.02), tc+.07), .065, 'Lib_Ribbon' if k % 2 == 0 else 'Lib_Gilt', n=8, bv=.005))
    S.append(box('gutter', (.1, Hp-.05, .25), 'Lib_PaperEdge', loc=(0, 0, tc+.1), bv=.02))
    spine = join(S, 'book_open')
    off = ground([spine, coverL, coverR], xy=(0, 0))
    piv = (0, 0, tc+off.z)
    def pose(objs):
        objs[1].rotation_euler = (0, math.radians(10), 0); objs[2].rotation_euler = (0, math.radians(-6), 0)
    return dict(objs=[spine, coverL, coverR], pivots={'book_open_CoverL': piv, 'book_open_CoverR': piv}, view=(.25, -1.2, 1.3), ao=.4, pose=pose)

@prop
def bookshelf():
    P = []; W, D, Ht = 4.2, 1.3, 6.0; yf = -D/2
    for s in (-1, 1):
        P.append(box('side', (.2, D, Ht-.5), 'Lib_Mahogany', loc=(s*(W/2-.1), 0, .45+(Ht-.5)/2), bv=.04))
        P.append(box('panel', (.06, D-.4, Ht-1.6), 'Lib_Walnut', loc=(s*(W/2+.0), 0, .45+(Ht-.5)/2), bv=.03))
        P.append(box('pilaster', (.3, .12, Ht-.5), 'Lib_Walnut', loc=(s*(W/2-.12), yf-.02, .45+(Ht-.5)/2), bv=.03))
        for z in (1.0, Ht-.6): P.append(box('rosette', (.22, .06, .22), 'Lib_Gilt', loc=(s*(W/2-.12), yf-.1, z), bv=.03))
    P.append(box('back', (W-.3, .1, Ht-.6), 'Lib_Walnut', loc=(0, D/2-.06, .45+(Ht-.6)/2), bv=.02))
    P.append(box('plinth', (W+.3, D+.2, .45), 'Lib_Walnut', loc=(0, 0, .225), bv=.05))
    P.append(box('plinthtrim', (W+.36, D+.26, .08), 'Lib_Mahogany', loc=(0, 0, .42), bv=.03))
    zt = .45+Ht-.5
    P.append(box('frieze', (W+.1, D+.1, .3), 'Lib_Mahogany', loc=(0, 0, zt+.15), bv=.04))
    P.append(box('cornice', (W+.5, D+.4, .2), 'Lib_Walnut', loc=(0, 0, zt+.4), bv=.05))
    P.append(box('cornice2', (W+.3, D+.3, .12), 'Lib_Mahogany', loc=(0, 0, zt+.56), bv=.04))
    for i in range(22):
        x = -W/2-.05+(W+.1)*(i+.5)/22; P.append(box('dentil', (.1, .08, .12), 'Lib_Walnut', loc=(x, yf-.07, zt+.24), bv=.015, seg=1))
    P.append(box('frieze_gilt', (W-.2, .02, .05), 'Lib_Gilt', loc=(0, yf-.06, zt+.06), bv=.01))
    shelves = [.45, 1.6, 2.75, 3.9, 5.05]
    for z in shelves[1:]:
        P.append(box('shelf', (W-.3, D-.1, .12), 'Lib_Mahogany', loc=(0, 0, z), bv=.03))
        P.append(box('lip', (W-.3, .08, .16), 'Lib_Walnut', loc=(0, yf+.02, z), bv=.03))
        for x in (-1.2, 1.2): P.append(box('tag', (.28, .02, .1), 'Lib_Brass', loc=(x, yf-.03, z), bv=.01))
    random.seed(11)
    for si in range(4):
        zb = shelves[si]+.06; hmax = shelves[si+1]-shelves[si]-.18
        x = -W/2+.22; xe = W/2-.22; gap_at = random.uniform(-.5, 1.0)
        while x < xe-.15:
            if abs(x-gap_at) < .2 and si != 1: x += .55; continue
            w = random.uniform(.13, .28); h = random.uniform(.62, hmax); d = random.uniform(.75, 1.0); col = random.choice(LEATHER)
            if x+w > xe: break
            lean = 0
            if random.random() < .08 and x < xe-.6:
                lean = random.choice((-14, 14))
            yc = yf+.08+d/2
            bk = [box('b', (w, d, h), col, loc=(0, 0, h/2), bv=.015, seg=1)]
            for zz in (.14, .86): bk.append(box('g', (w+.006, .02, .035), 'Lib_Gilt', loc=(0, -d/2-.004, h*zz), bv=0))
            bk.append(box('lb', (w*.75, .02, h*.16), random.choice(LEATHER), loc=(0, -d/2-.006, h*.62), bv=0))
            if random.random() < .5: bk.append(box('g2', (w*.5, .024, .03), 'Lib_Gilt', loc=(0, -d/2-.008, h*.62), bv=0))
            b = join(bk, 'bk')
            if lean:
                xform(b, rot=(0, lean, 0)); xform(b, (x+w/2+h*math.sin(math.radians(abs(lean)))*.5, yc, zb))
                x += w+h*math.sin(math.radians(abs(lean)))+.02
            else:
                xform(b, (x+w/2, yc, zb)); x += w+random.uniform(.0, .03)
            P.append(b)
    # a horizontal stack on the top shelf
    zb = shelves[4]+.06
    for k in range(4):
        w = random.uniform(.85, 1.0); t = random.uniform(.14, .2)
        P.append(box('stk', (w, .85, t), random.choice(LEATHER), loc=(1.2+random.uniform(-.06, .06), yf+.55, zb+t/2+k*.2), bv=.015, seg=1))
    # library rail
    yr = yf-.32
    P.append(rod('rail', (-W/2-.05, yr, 5.45), (W/2+.05, yr, 5.45), .06, 'Lib_Brass', n=12))
    for x in (-W/2+.1, 0, W/2-.1):
        P.append(rod('rbr', (x, yf-.02, 5.45), (x, yr, 5.45), .045, 'Lib_Brass', n=8))
        P.append(cyl('rbase', .1, .04, 'Lib_Brass', loc=(x, yf-.02, 5.45), rot=(90, 0, 0), n=12))
    for x in (-W/2-.05, W/2+.05): P.append(sphere('rend', .1, 'Lib_Gilt', loc=(x, yr, 5.45), u=10, v=6))
    body = join(P, 'bookshelf'); xform(body, rot=(0, 9, 0)); ground([body])
    return dict(objs=[body], view=(.75, -1.6, .45), ao=.6)

@prop
def ladder_rolling():
    P = []; B = Vector((0, -1.05, .28)); T = Vector((0, .25, 4.85)); hw = .5
    for s in (-1, 1):
        a = B+Vector((s*hw, 0, 0)); b = T+Vector((s*hw, 0, 0)); d = b-a
        st = box('stile', (.12, .2, d.length+.2), 'Lib_Mahogany', bv=.03)
        ang = math.degrees(math.atan2(d.y, d.z)); xform(st, (a+b)/2, (-ang, 0, 0)); P.append(st)
        P.append(rod('ferrule', a-d.normalized()*.08, a+d.normalized()*.1, .095, 'Lib_Brass', n=12, bv=.015))
        # caster wheel
        P.append(box('fork', (.08, .2, .2), 'Lib_Brass', loc=(s*hw, B.y-.08, .17), bv=.02))
        P.append(rod('wheel', (s*hw-.05, B.y-.1, .13), (s*hw+.05, B.y-.1, .13), .13, 'Lib_Walnut', n=16, bv=.02))
        P.append(rod('axle', (s*hw-.07, B.y-.1, .13), (s*hw+.07, B.y-.1, .13), .04, 'Lib_Brass', n=8))
        # top hook over the rail
        hk = [tuple(b+Vector((0, 0, -.1))), tuple(b+Vector((0, .1, .12))), tuple(b+Vector((0, .3, .2))), tuple(b+Vector((0, .45, .08))), tuple(b+Vector((0, .42, -.12)))]
        P.append(tube('hook', [tuple(p) for p in spline(hk, 4)], .05, 'Lib_Brass', n=10))
        # handrail curl at the top
        hr = [tuple(b+Vector((s*.02, -.0, -.4))), tuple(b+Vector((0, -.12, .2))), tuple(b+Vector((0, -.16, .6))), tuple(b+Vector((0, -.12, .85)))]
        P.append(tube('handrail', [tuple(p) for p in spline(hr, 4)], .045, 'Lib_Brass', n=10))
        P.append(sphere('knob', .08, 'Lib_Gilt', loc=hr[-1], u=10, v=6))
    n = 12
    for i in range(n):
        t = (i+.6)/(n+.2); p = B.lerp(T, t)
        P.append(box('tread', (2*hw-.02, .3, .07), 'Lib_Walnut', loc=(0, p.y-.06, p.z), bv=.025))
        P.append(box('nose', (2*hw-.02, .04, .05), 'Lib_Brass', loc=(0, p.y-.22, p.z+.02), bv=.01, seg=1))
    for t in (.3, .7):
        p = B.lerp(T, t); P.append(rod('tie', (-hw-.07, p.y+.05, p.z-.15), (hw+.07, p.y+.05, p.z-.15), .025, 'Lib_Brass', n=6))
    # the brass rail it hangs on, with wall brackets
    yr = T.y+.42; zr = T.z-.05
    P.append(rod('rail', (-1.3, yr, zr), (1.3, yr, zr), .065, 'Lib_Brass', n=14))
    for x in (-1.1, 1.1):
        P.append(rod('rbr', (x, yr, zr), (x, yr+.35, zr), .045, 'Lib_Brass', n=8))
        P.append(box('rplate', (.3, .06, .4), 'Lib_Brass', loc=(x, yr+.36, zr), bv=.02))
    for x in (-1.3, 1.3): P.append(sphere('rend', .1, 'Lib_Gilt', loc=(x, yr, zr), u=10, v=6))
    body = join(P, 'ladder_rolling'); ground([body])
    return dict(objs=[body], view=(1.1, -1.3, .5), ao=.4, zoom=.82)

@prop
def globe():
    P = []; ZC = 2.0; RG = .95
    # base: three curved legs with brass ball feet, a turned centre column and a stretcher
    P.append(lathe('column', [(0, .25), (.2, .25), (.24, .3), (.16, .4), (.12, .55), (.18, .7), (.14, .78), (.1, .85), (.14, .88), (0, .9)], 'Lib_Walnut', n=24, angle=50))
    for k in range(3):
        a = 2*math.pi*k/3+math.pi/2; c, s = math.cos(a), math.sin(a)
        pts = [(1.15*c, 1.15*s, .12), (1.2*c, 1.2*s, .75), (1.3*c, 1.3*s, 1.4), (1.22*c, 1.22*s, ZC-.1)]
        P.append(tube('leg', pts, .1, 'Lib_Walnut', n=10, radii=[.13, .11, .1, .09], smooth_pts=5))
        P.append(sphere('foot', .17, 'Lib_Brass', loc=(1.15*c, 1.15*s, .17), u=12, v=8))
        P.append(rod('stretch', (0, 0, .35), (1.17*c, 1.17*s, .38), .07, 'Lib_Walnut', n=8))
    P.append(flat('rose', star_pts(.5, .14, 8), .04, 'Lib_Gilt', z=.92, bv=.008))
    # horizon ring (wide, standable) with a paper zodiac band and ticks
    P.append(flat('horizon', circ(1.42, 72), .12, 'Lib_Walnut', z=ZC-.06, bv=.03, seg=2, holes=[circ(1.02, 72)]))
    P.append(flat('band', circ(1.34, 72), .02, 'Lib_Paper', z=ZC+.01, bv=.004, seg=1, holes=[circ(1.1, 72)]))
    for i in range(36):
        a = 2*math.pi*i/36; P.append(box('tick', (.12 if i % 3 == 0 else .06, .015, .02), 'Lib_InkText', loc=(1.31*math.cos(a)-(.03 if i % 3 else 0)*math.cos(a), 1.31*math.sin(a)-(.03 if i % 3 else 0)*math.sin(a), ZC+.025), rot=(0, 0, math.degrees(a)), bv=0))
    for i in range(12):
        a = 2*math.pi*(i+.5)/12; P.append(flat('zs', star_pts(.05, .02, 4, 1.18*math.cos(a), 1.18*math.sin(a)), .02, 'Lib_Gilt', z=ZC+.025, bv=.003))
    # brass meridian ring (vertical, XZ plane)
    mer = prism('meridian', circ(1.06, 72), .1, 'Lib_Brass', loc=(0, 0, ZC), bv=.015, seg=1, holes=[circ(.99, 72)])
    P.append(mer)
    for i in range(18):
        a = math.pi*i/18+math.pi/2*0; P.append(box('mt', (.04, .11, .015), 'Lib_InkText', loc=(1.025*math.cos(a), -.0, ZC+1.025*math.sin(a)), rot=(0, -math.degrees(a), 0), bv=0))
    P.append(rod('mstem', (0, 0, .86), (0, 0, ZC-1.0), .09, 'Lib_Brass', n=12))
    P.append(sphere('mtop', .09, 'Lib_Gilt', loc=(0, 0, ZC+1.12), u=10, v=6))
    for x in (-1, 1): P.append(box('mclip', (.18, .16, .14), 'Lib_Brass', loc=(x*1.09, 0, ZC-.06), bv=.03))
    stand = join(P, 'globe')
    # ---- the sphere (origin at its centre, spins about Z)
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=4, radius=RG)
    me = bpy.data.meshes.new('gs'); bm.to_mesh(me); bm.free()
    gs = link(me, 'gs', 'Lib_Ocean'); gs.data.materials.append(mat('Lib_Land'))
    bm = bmesh.new(); bm.from_mesh(gs.data); bm.faces.ensure_lookup_table()
    land = []
    for f in bm.faces:
        c = f.calc_center_median().normalized(); polar_ = abs(c.z)
        v = noise.noise(c*1.7+Vector((3.1, 1.7, 0)))+.45*noise.noise(c*4.2+Vector((0, 9, 2)))+(.5 if polar_ > .9 else 0)
        if v > .12: land.append(f)
    ext = bmesh.ops.extrude_face_region(bm, geom=land)
    nv = [e for e in ext['geom'] if isinstance(e, bmesh.types.BMVert)]
    for v in nv: v.co = v.co.normalized()*(RG+.03)
    for f in bm.faces:
        c = f.calc_center_median()
        f.material_index = 1 if c.length > RG+.01 else 0
    bm.to_mesh(gs.data); bm.free(); smooth(gs, 35)
    G = [gs]
    G.append(torus('equator', RG+.012, .016, 'Lib_Gilt', n=72, k=5))
    for lat in (-23.4, 23.4):
        z = RG*math.sin(math.radians(lat)); G.append(torus('trop', RG*math.cos(math.radians(lat))+.008, .01, 'Lib_PaperEdge', loc=(0, 0, z), n=64, k=4))
    for k in range(6):
        G.append(ring('merid', RG+.006, .008, 'Lib_PaperEdge', (0, 0, 0), (math.cos(math.pi*k/6), math.sin(math.pi*k/6), 0), n=64, k=4))
    G.append(rod('pin', (0, 0, -RG-.06), (0, 0, RG+.06), .05, 'Lib_Brass', n=10))
    for z in (-1, 1): G.append(cyl('pcap', .12, .04, 'Lib_Gilt', loc=(0, 0, z*(RG+.01)), n=16, bv=.01))
    sph = join(G, 'globe_Sphere'); xform(sph, (0, 0, ZC))
    off = ground([stand, sph], xy=(0, 0))
    return dict(objs=[stand, sph], pivots={'globe_Sphere': (0, 0, ZC+off.z)}, view=(.9, -1.5, .6), ao=.4)

@prop
def inkwell():
    P = []
    P.append(lathe('foot', [(0, 0), (1.12, 0), (1.15, .05), (1.12, .14), (1.06, .17), (0, .17)], 'Lib_Brass', rot=(0, 0, 22.5), n=8, angle=40))
    for k in range(4):
        a = math.pi/4+math.pi/2*k; P.append(sphere('ball', .1, 'Lib_Brass', loc=(1.0*math.cos(a), 1.0*math.sin(a), .05), u=10, v=6))
    prof = [(0, .16), (1.0, .16), (1.03, .22), (1.0, .85), (.9, 1.05), (.78, 1.14), (0, 1.14)]
    P.append(lathe('glass', prof, 'Lib_InkGlass', rot=(0, 0, 22.5), n=8, angle=30))
    P.append(ringlathe('collar', [(.66, 1.08), (.84, 1.08), (.86, 1.16), (.84, 1.3), (.78, 1.36), (.66, 1.36)], 'Lib_Brass', n=40))
    P.append(cyl('pool', .67, .2, 'Lib_Ink', loc=(0, 0, 1.24), n=40, bv=.0))
    for rr in (.2, .38): P.append(torus('ripple', rr, .01, 'Lib_InkText', loc=(.12, -.08, 1.34), n=40, k=4, scale=(1, 1, .4)))
    for k in range(16):
        a = 2*math.pi*k/16; P.append(sphere('bead', .035, 'Lib_Gilt', loc=(.85*math.cos(a), .85*math.sin(a), 1.2), u=8, v=5))
    # hinged lid flipped open at the back
    lid = [lathe('lid', [(0, .0), (.86, 0), (.88, .05), (.78, .16), (.5, .28), (.2, .33), (0, .34)], 'Lib_Brass', n=32, angle=50)]
    lid.append(sphere('lknob', .14, 'Lib_Gilt', loc=(0, 0, .42), u=12, v=8))
    lid.append(torus('lring', .6, .03, 'Lib_Gilt', loc=(0, 0, .2), n=32, k=5))
    lid.append(flat('lin', circ(.7, 40), .03, 'Lib_Gilt', z=-.012, bv=.006, seg=1, holes=[circ(.62, 40)]))
    lid.append(flat('lstar', star_pts(.42, .16, 8), .03, 'Lib_Gilt', z=-.012, bv=.006, seg=1))
    lid.append(cyl('lgem', .12, .06, 'Lib_InkGlass', loc=(0, 0, -.03), n=16, bv=.015))
    lo = join(lid, 'lidj'); xform(lo, (0, -.86, 0)); xform(lo, rot=(-112, 0, 0)); xform(lo, (0, .86+.02, 1.36)); P.append(lo)
    P.append(rod('hinge', (-.25, .9, 1.36), (.25, .9, 1.36), .07, 'Lib_Brass', n=10))
    P.append(box('hblock', (.42, .14, .2), 'Lib_Brass', loc=(0, .86, 1.27), bv=.03))
    # paper label on the front facet + ink drips
    ap = 1.025*math.cos(math.radians(22.5))+.01
    lab = box('label', (.8, .03, .45), 'Lib_Paper', bv=.01, seg=1); xform(lab, (0, -ap-.005, .55), (-3, 0, 0)); P.append(lab)
    t = text_mesh('ink', 'INK', 'Lib_InkText', .26, .02); xform(t, rot=(90, 0, 0)); xform(t, (0, -ap-.03, .56)); P.append(t)
    for zz in (.38, .72): P.append(box('lline', (.62, .02, .02), 'Lib_InkText', loc=(0, -ap-.025, zz), bv=0))
    for a, L in ((200, .35), (250, .2), (320, .45), (40, .25), (130, .3)):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a)); r0 = .83
        P.append(tube('drip', [(r0*c, r0*s, 1.1), ((r0+.06)*c, (r0+.06)*s, 1.02), ((r0+.1)*c, (r0+.1)*s, 1.02-L)], .045, 'Lib_Ink', n=8, radii=[.06, .045, .05]))
        P.append(sphere('dripb', .06, 'Lib_Ink', loc=((r0+.1)*c, (r0+.1)*s, 1.02-L), u=10, v=6))
    body = join(P, 'inkwell'); ground([body])
    return dict(objs=[body], view=(.8, -1.4, .9), ao=.35, zoom=.88)

@prop
def quill():
    """6 m feather quill lying nearly flat along X (nib at -X)."""
    P = []
    def bend(x, y): return .22+.12*math.sin(math.pi*(x+3)/6)-.08*(y/.6)**2+.04*x/3
    def wL(x):  # vane widths (left side wider)
        t = (x+1.05)/4.05
        return max(0, .62*math.sin(math.pi*min(1, t)**.75)**.8*(1-t**6))
    xs = [-1.05+4.05*(i/40) for i in range(41)]
    notches = {(1, 11), (1, 23), (-1, 17), (-1, 29), (1, 31)}
    for side, k in ((1, 1.0), (-1, .62)):
        for i in range(40):
            x0, x1 = xs[i], xs[i+1]
            w0, w1 = wL(x0)*k, wL(x1)*k
            if (side, i) in notches: w1 *= .45
            if (side, i-1) in notches: w0 *= .45
            if max(w0, w1) < .01: continue
            sweep = .35
            poly = [(x0, side*.035), (x1, side*.035), (x1+sweep*w1, side*max(w1, .036)), (x0+sweep*w0, side*max(w0, .036))]
            m = 'Lib_Feather'
            if i in (24, 25, 29, 30, 34, 35) or i >= 38: m = 'Lib_FeatherBar'
            if i in (27, 32, 36, 37): m = 'Lib_FeatherTeal'
            seg = flat('vane', densify(poly, .06), .05, m, bv=.006, seg=1)
            for v in seg.data.vertices: v.co.z += bend(v.co.x, v.co.y)
            seg.data.update(); P.append(seg)
    rach = [(-2.35+(5.45)*i/24, 0, 0) for i in range(25)]
    P.append(tube('rachis', [(x, 0, bend(x, 0)+.02) for x, _, _ in rach], .07, 'Lib_PaperEdge', n=10, radii=[.1-.085*(i/24)**.8 for i in range(25)]))
    # downy afterfeather near the base
    for i in range(9):
        x = -1.15+random.uniform(-.1, .25); y = random.choice((-1, 1))*random.uniform(.05, .3)
        P.append(sphere('down', random.uniform(.08, .13), 'Lib_Feather', loc=(x, y, bend(x, y)+.02), scale=(1.6, 1, .6), u=10, v=6))
    # brass ferrule and steel-blue nib
    P.append(rod('ferrule', (-2.42, 0, bend(-2.42, 0)+.02), (-2.2, 0, bend(-2.2, 0)+.02), .13, 'Lib_Brass', n=16, bv=.02))
    for x in (-2.38, -2.24): P.append(ring('fring', .13, .025, 'Lib_Gilt', (x, 0, bend(x, 0)+.02), (1, 0, 0), n=16, k=5))
    nib = [(-3.05, 0), (-2.75, .1), (-2.5, .16), (-2.38, .13), (-2.38, -.13), (-2.5, -.16), (-2.75, -.1)]
    nb = flat('nib', densify(nib, .05), .035, 'Lib_Brass', bv=.006, seg=1, holes=[circ(.035, 10, -2.62, 0)])
    for v in nb.data.vertices: v.co.z += bend(-2.4, 0)+.02-.06*(1-(v.co.y/.16)**2)+(v.co.x+2.4)*.12
    nb.data.update(); P.append(nb)
    P.append(box('slit', (.3, .012, .04), 'Lib_Ink', loc=(-2.85, 0, bend(-2.4, 0)-.05-.0+(-2.85+2.4)*.12), bv=0))
    P.append(sphere('inkdrop', .07, 'Lib_Ink', loc=(-3.06, 0, bend(-2.4, 0)+.02+(-3.06+2.4)*.12-.04), scale=(1.3, 1, .7), u=10, v=6))
    body = join(P, 'quill'); xform(body, rot=(0, 0, 0)); ground([body])
    return dict(objs=[body], view=(.45, -1.2, 1.0), ao=.3, zoom=1.12)

@prop
def scroll():
    P = []; L = 2.5; R = .45
    P.append(rod('roll', (-L/2, 0, R), (L/2, 0, R), R, 'Lib_Paper', n=36, bv=.03))
    for s in (-1, 1):
        pts = []
        for i in range(120):
            t = i/119*5.2*2*math.pi; r = .1+.33*t/(5.2*2*math.pi); pts.append((s*(L/2+.012), r*math.cos(t), R+r*math.sin(t)))
        P.append(tube('spiral', pts, .014, 'Lib_PaperEdge', n=5))
        P.append(rod('dowel', (s*(L/2-.1), 0, R), (s*(L/2+.32), 0, R), .1, 'Lib_Walnut', n=14, bv=.02))
        kn = lathe('knob', [(0, 0), (.12, 0), (.2, .06), (.22, .16), (.16, .24), (.1, .28), (.13, .32), (0, .38)], 'Lib_Walnut', n=20, angle=50)
        xform(kn, rot=(0, s*90, 0)); xform(kn, (s*(L/2+.3), 0, R)); P.append(kn)
        P.append(sphere('kcap', .08, 'Lib_Gilt', loc=(s*(L/2+.3+.4), 0, R), u=10, v=6))
        P.append(ring('kring', .2, .03, 'Lib_Gilt', (s*(L/2+.38), 0, R), (1, 0, 0), n=20, k=5))
    # unrolled tongue of paper with writing
    zf = lambda u, v: Vector((0, 0, .02+.25*max(0, (v-.75)/.25)**2))
    tg = grid_quad('tongue', [(-L/2+.05, -.05, 0), (L/2-.05, -.05, 0), (L/2-.05, -1.45, 0), (-L/2+.05, -1.45, 0)], 'Lib_Paper', 4, 10, zf)
    solidify(tg, .025, 0); P.append(tg)
    random.seed(3)
    for k in range(7):
        y = -.3-.13*k; x1 = L/2-.3 if k % 3 != 2 else random.uniform(-.2, .6)
        P.append(box('ln', (x1-(-L/2+.3), .05, .012), 'Lib_InkText', loc=((x1-L/2+.3)/2, y, .035), bv=0))
    P.append(flat('mapc', crescent(.14, L/2-.42, -1.1), .012, 'Lib_InkText', z=.04, bv=.003, seg=1))
    # ribbon tie, bow and wax seal
    for x in (-.12, .12): P.append(torus('tie', R+.012, .03, 'Lib_Ribbon', loc=(x, 0, R), rot=(0, 90, 0), n=36, k=6, scale=(1, 1, 2.4)))
    for s in (-1, 1):
        loop = [(0, -.05, 2*R+.02), (s*.2, -.15, 2*R+.12), (s*.42, -.05, 2*R+.1), (s*.35, .1, 2*R+.04), (0, 0, 2*R+.03)]
        P.append(ribbon('loop', spline(loop, 4, closed=False), .14, .025, 'Lib_Ribbon', up=(0, 0, 1)))
        tail = [(0, -.05, 2*R+.02), (s*.12, -.32, 2*R-.06), (s*.2, -.48, R+.1), (s*.28, -.52, .2)]
        P.append(ribbon('tail', spline(tail, 4), .13, .02, 'Lib_Ribbon', up=(0, -1, .4)))
    P.append(sphere('knot', .09, 'Lib_Ribbon', loc=(0, -.04, 2*R+.04), scale=(1, .8, .7), u=12, v=8))
    seal = [cyl('seal', .2, .06, 'Lib_Wax', n=18, bv=.02)]
    for k in range(7):
        a = 2*math.pi*k/7; seal.append(sphere('sb', .05, 'Lib_Wax', loc=(.19*math.cos(a), .19*math.sin(a), 0), scale=(1, 1, .6), u=8, v=5))
    seal.append(flat('sealm', crescent(.1), .04, 'Lib_Wax', z=.03, bv=.008))
    so = join(seal, 'seal'); orient(so, (0, -1, -.15), (0, -R-.04, R+.08)); P.append(so)
    body = join(P, 'scroll'); ground([body])
    return dict(objs=[body], view=(.75, -1.35, .9), ao=.35)

@prop
def reading_lamp():
    P = []
    base = lathe('base', [(0, 0), (1.0, 0), (1.04, .06), (1.0, .12), (.82, .16), (.78, .24), (.55, .3), (.5, .36), (0, .36)], 'Lib_Brass', n=40, angle=45)
    xform(base, scale=(1, .72, 1)); P.append(base)
    P.append(torus('btrim', .9, .03, 'Lib_Gilt', loc=(0, 0, .14), n=40, k=5, scale=(1, .72, 1)))
    P.append(lathe('stem', [(0, .34), (.2, .34), (.24, .42), (.14, .55), (.1, 1.0), (.16, 1.08), (.1, 1.16), (.09, 1.9), (.15, 1.96), (.12, 2.06), (0, 2.1)], 'Lib_Brass', n=24, angle=50))
    P.append(cyl('switch', .06, .2, 'Lib_Walnut', loc=(.3, -.25, .3), n=10, bv=.02))
    # yoke
    zs = 2.35
    P.append(rod('yoke', (-.45, 0, 2.05), (.45, 0, 2.05), .06, 'Lib_Brass', n=10))
    for x in (-.45, .45):
        P.append(rod('yup', (x, 0, 2.05), (x, 0, zs), .05, 'Lib_Brass', n=8))
        P.append(sphere('yknob', .09, 'Lib_Gilt', loc=(x, -.0, zs), u=10, v=6))
    # half-cylinder glass shade along X
    Ro, Ri, Ls = .66, .6, 2.3
    half = [polar_ for polar_ in [(Ro*math.cos(math.radians(a)), Ro*math.sin(math.radians(a))) for a in range(0, 181, 10)]]+[(Ri*math.cos(math.radians(a)), Ri*math.sin(math.radians(a))) for a in range(180, -1, -10)]
    sh = prism('shade', half, Ls, 'Lib_ShadeGreen', bv=.015, seg=1); xform(sh, rot=(0, 0, 90)); xform(sh, (0, 0, zs)); P.append(sh)
    inner = [(Ri*math.cos(math.radians(a)), Ri*math.sin(math.radians(a))) for a in range(0, 181, 10)]+[((Ri-.025)*math.cos(math.radians(a)), (Ri-.025)*math.sin(math.radians(a))) for a in range(180, -1, -10)]
    si = prism('shadein', inner, Ls-.04, 'Lib_ShadeInner', bv=0); xform(si, rot=(0, 0, 90)); xform(si, (0, 0, zs)); P.append(si)
    rim = [(Ro*math.cos(math.radians(a))+.0, Ro*math.sin(math.radians(a))) for a in range(-8, 189, 10)]
    rim = [((Ro+.04)*math.cos(math.radians(a)), (Ro+.04)*math.sin(math.radians(a))) for a in range(-6, 187, 8)]+[((Ri-.03)*math.cos(math.radians(a)), (Ri-.03)*math.sin(math.radians(a))) for a in range(186, -7, -8)]
    for x in (-Ls/2, Ls/2):
        r = prism('rim', rim, .08, 'Lib_Brass', bv=.015, seg=1); xform(r, rot=(0, 0, 90)); xform(r, (x, 0, zs)); P.append(r)
    for x in (-Ls/2+.02, Ls/2-.02):
        P.append(rod('lip', (x, -Ro-.02, zs-.02), (x, Ro+.02, zs-.02), .035, 'Lib_Brass', n=8))
    P.append(box('spine', (Ls+.1, .14, .06), 'Lib_Brass', loc=(0, 0, zs+Ro+.02), bv=.02))
    P.append(sphere('finial', .1, 'Lib_Gilt', loc=(0, 0, zs+Ro+.09), u=10, v=6))
    # glowing tube bulb and sockets
    P.append(rod('bulb', (-.8, 0, zs+.12), (.8, 0, zs+.12), .15, 'Lib_Bulb', n=16, bv=.05))
    for x in (-.88, .88): P.append(rod('sock', (x-.08, 0, zs+.12), (x+.08, 0, zs+.12), .18, 'Lib_Brass', n=14, bv=.02))
    # pull chain
    for k in range(10):
        P.append(sphere('chain', .03, 'Lib_Brass', loc=(.55, -.2, zs+.05-.08*k), u=6, v=4))
    P.append(cyl('pull', .06, .18, 'Lib_Gilt', loc=(.55, -.2, zs-.85), n=10, r2=.03, bv=.01))
    body = join(P, 'reading_lamp'); ground([body])
    return dict(objs=[body], view=(.8, -1.4, .45), ao=.4)

run()
