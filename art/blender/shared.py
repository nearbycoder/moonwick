"""Shared kit: Wick (the hero), beacon (save point), ember (pickup), gull (deco).
Build: blender -b --factory-startup -P art/blender/shared.py      (ONLY=wick,beacon to rebuild some)"""
import sys, os, json, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from common import *
import bpy, bmesh
from mathutils import Vector, Matrix, Euler, Quaternion

ONLY = set(filter(None, os.environ.get('ONLY', '').split(',')))
PREV = os.path.join(ROOT, 'build', 'art_preview', 'shared'); os.makedirs(PREV, exist_ok=True)
HERE = os.path.dirname(os.path.abspath(__file__))
def want(n): return not ONLY or n in ONLY

# ---------------------------------------------------------------- helpers
def M(loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
    return Matrix.Translation(loc) @ Euler([math.radians(a) for a in rot]).to_matrix().to_4x4() @ Matrix.Diagonal((*scale, 1))

def tf(o, mat4):
    o.data.transform(mat4); o.data.update(); return o

def aim(o, d, loc=(0, 0, 0)):
    """Mesh built along +Z: rotate so +Z points along d, then move to loc."""
    q = Vector((0, 0, 1)).rotation_difference(Vector(d).normalized())
    return tf(o, Matrix.Translation(loc) @ q.to_matrix().to_4x4())

def domes(name, items, m, n=5):
    """Many small rivet domes in one mesh. items: (pos, normal, r). Base sinks slightly below the surface."""
    bm = bmesh.new()
    prof = [(1.0, -.25), (.82, .5), (0, .88)]
    for p, nrm, r in items:
        q = Vector((0, 0, 1)).rotation_difference(Vector(nrm).normalized()); p = Vector(p)
        rings = []
        for rr, z in prof:
            if rr == 0: rings.append([bm.verts.new(p + q @ Vector((0, 0, z*r)))])
            else: rings.append([bm.verts.new(p + q @ Vector((rr*r*math.cos(2*math.pi*i/n), rr*r*math.sin(2*math.pi*i/n), z*r))) for i in range(n)])
        bm.faces.new(rings[0][::-1])
        for a, b in zip(rings, rings[1:]):
            for i in range(n):
                j = (i+1) % n
                if len(b) == 1: bm.faces.new((a[i], a[j], b[0]))
                else: bm.faces.new((a[i], a[j], b[j], b[i]))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); o = link(me, name, m); return smooth(o, 60)

def lerp_prof(prof, z):
    """prof: [(r, z)] sorted by z -> radius at z."""
    for (r0, z0), (r1, z1) in zip(prof, prof[1:]):
        if z0 <= z <= z1: return r0 + (r1-r0)*(z-z0)/max(1e-9, z1-z0)
    return prof[0][0] if z < prof[0][1] else prof[-1][0]

def wrap(o, Rf, ang=0):
    """Bend a part built facing -Y (x lateral, -y outward from the surface, z up) onto a vertical surface of revolution
    with radius Rf(z). ang=0 front (-Y), 90 the +X side, 180 the back."""
    for v in o.data.vertices:
        x, y, z = v.co; R = Rf(z); th = math.radians(ang) + x/R; rad = R - y
        v.co = (rad*math.sin(th), -rad*math.cos(th), z)
    o.data.update(); return o

def finish(objs):
    for o in objs:
        uv_box(o, 1.0)

_join = join
def join(objs, name):
    if os.environ.get('TRIDEBUG'):
        from collections import Counter
        c = Counter()
        for o in objs:
            if o: c[o.name.split('.')[0]] += sum(len(p.vertices)-2 for p in o.data.polygons)
        print('TRIS', name, sorted(c.items(), key=lambda kv: -kv[1])[:40])
    return _join(objs, name)

def glass_preview():
    """Preview-only: render the Glass material blended instead of dithered (does not affect the FBX)."""
    g = bpy.data.materials.get('Glass')
    if g:
        try: g.surface_render_method = 'BLENDED'
        except Exception: pass

def tris(objs): return sum(len(p.vertices)-2 for o in objs for p in o.data.polygons)

def hide_others(keep):
    for o in bpy.context.scene.objects:
        if o.type == 'MESH': o.hide_render = o not in keep

# ================================================================ WICK
# Key heights (metres)
HIP_Z, KNEE_Z, ANKLE_Z = .355, .215, .088
HIP_X = .086
SHOULDER = Vector((.198, 0, .585))
NECK_Z = .645
FLAME_Z = .721
ARM_TILT = 12

BODY_PROF = [(.0, .300), (.120, .300), (.146, .303), (.156, .312), (.163, .330), (.172, .380), (.178, .440), (.180, .490),
             (.178, .540), (.173, .585), (.166, .610), (.152, .626), (.126, .638), (.090, .645), (.0, .648)]
def RB(z): return lerp_prof([(r, z) for r, z in BODY_PROF if r > .14], z)
BAND = (.468, .532)
def RBAND(z): return RB(z) + .006

def build_body():
    parts = []
    parts.append(lathe('barrel', BODY_PROF, 'Wick_Teal', n=36, angle=30))
    # cream band (thin shell sitting proud of the barrel) + brass piping
    z0, z1 = BAND; zs = [z0 + (z1-z0)*i/4 for i in range(5)]
    prof = [(RB(z0)-.004, z0-.0005), (RBAND(z0)-.001, z0)] + [(RBAND(z), z) for z in zs] + [(RBAND(z1)-.001, z1), (RB(z1)-.004, z1+.0005)]
    parts.append(lathe('band', prof, 'Wick_Cream', n=36, angle=60))
    for z in (z0, z1): parts.append(torus('pipe', RBAND(z)+.001, .0055, 'Brass', loc=(0, 0, z), n=30, k=4))
    # brass trims at hem and shoulder
    parts.append(torus('hem', RB(.318)+.002, .009, 'Brass', loc=(0, 0, .318), n=30, k=5))
    parts.append(torus('yoke', RB(.606)+.002, .008, 'Brass', loc=(0, 0, .606), n=30, k=5))
    # bottom plate (dark) where the legs come out
    parts.append(cyl('seat', .135, .02, 'Iron', loc=(0, 0, .305), n=16, bv=0))
    # neck ring on top
    parts.append(torus('neckring', .088, .009, 'BrassDark', loc=(0, 0, .641), n=28, k=6))
    # rivets: hem and yoke rows
    riv = []
    for z, cnt in ((.338, 26), (.591, 26)):
        R = RB(z)
        for i in range(cnt):
            a = 2*math.pi*(i+.5)/cnt; nrm = Vector((math.sin(a), -math.cos(a), 0))
            if abs(math.sin(a)) > .93 and z > .5: continue  # under the shoulders
            riv.append((nrm*(R-.001) + Vector((0, 0, z)), nrm, .0062))
    # back seam: raised strip with rivets (the camera mostly sees the back)
    seam = box('seam', (.030, .007, .27), 'Wick_TealDeep', loc=(0, -.0025, .462), bv=.0025, seg=1)
    wrap(seam, RB, 180); parts.append(seam)
    for z in (.338, .438, .456, .550, .568, .586):
        for xo in (-.008, .008):
            th = math.pi + xo/RB(z); nrm = Vector((math.sin(th), -math.cos(th), 0)); riv.append((nrm*(RB(z)+.005) + Vector((0, 0, z)), nrm, .0042))
    # shoulder sockets
    for sx in (1, -1):
        s = torus('sock', .036, .0085, 'Brass', loc=(sx*(RB(SHOULDER.z)-.004), 0, SHOULDER.z), rot=(0, 90, 0), n=18, k=5)
        parts.append(s)
        for i in range(8):
            a = 2*math.pi*i/8; p = Vector((sx*(RB(SHOULDER.z)-.0045), .049*math.cos(a), SHOULDER.z + .049*math.sin(a)))
            if p.z < .603: riv.append((p, Vector((sx, 0, 0)), .0042))
    # --- front: plaque on the band
    pl = prism('plaque', rrect(.086, .034, .007, 4), .007, 'Brass', loc=(0, -.0025, .500), bv=.0018, seg=2)
    wrap(pl, RBAND, 0); parts.append(pl)
    for dz in (.006, -.006):
        ln = box('engr', (.056 if dz > 0 else .04, .003, .0028), 'BrassDark', loc=(0, -.0055, .5+dz), bv=0)
        wrap(ln, RBAND, 0); parts.append(ln)
    for sx in (-1, 1):
        for sz in (-1, 1):
            p = Vector((sx*.036, 0, .5+sz*.010)); th = p.x/RBAND(.5)
            nrm = Vector((math.sin(th), -math.cos(th), 0)); riv.append((nrm*(RBAND(.5)+.006) + Vector((0, 0, p.z)), nrm, .0028))
    # --- front: little hinged hatch on the belly (oil-filler door)
    HZ = .405
    hatch = prism('hatch', rrect(.104, .074, .02, 4), .010, 'Wick_TealDeep', loc=(0, -.003, HZ), bv=.0025, seg=2)
    wrap(hatch, RB, 0); parts.append(hatch)
    frame = prism('hframe', rrect(.120, .090, .026, 4), .008, 'Brass', loc=(0, -.0015, HZ), bv=.002, seg=2,
                  holes=[rrect(.104, .074, .02, 4)])
    wrap(frame, RB, 0); parts.append(frame)
    for dz in (-.022, .022):  # hinge knuckles on the hero's right side of the door (-X)
        k = cyl('hinge', .0065, .02, 'Brass', loc=(-.058, -.008, HZ+dz), n=12, bv=.0015)
        wrap(k, RB, 0); parts.append(k)
    k = cyl('hingepin', .0035, .066, 'BrassDark', loc=(-.058, -.008, HZ), n=8, bv=0); wrap(k, RB, 0); parts.append(k)
    kn = sphere('knob', .009, 'Brass', loc=(.040, -.016, HZ), u=12, v=8); wrap(kn, RB, 0); parts.append(kn)
    kb = cyl('knobstem', .0045, .014, 'BrassDark', loc=(.040, -.009, HZ), rot=(90, 0, 0), n=8, bv=0); wrap(kb, RB, 0); parts.append(kb)
    # tiny porthole gauge on the hatch showing the warm oil glow
    gl = cyl('gauge', .013, .006, 'Glow_Amber', loc=(-.006, -.010, HZ+.004), rot=(90, 0, 0), n=16, bv=0); wrap(gl, RB, 0); parts.append(gl)
    gr = torus('gaugering', .0145, .0035, 'Brass', loc=(-.006, -.013, HZ+.004), rot=(90, 0, 0), n=16, k=5); wrap(gr, RB, 0); parts.append(gr)
    # --- back: key escutcheon on the band
    KZ = .50
    esc = cyl('esc', .03, .008, 'Brass', loc=(0, -.002, KZ), rot=(90, 0, 0), n=20, bv=.002, seg=1)
    wrap(esc, RBAND, 180); parts.append(esc)
    esc2 = cyl('esc2', .016, .006, 'BrassDark', loc=(0, -.007, KZ), rot=(90, 0, 0), n=20, bv=.0015)
    wrap(esc2, RBAND, 180); parts.append(esc2)
    for i in range(6):
        a = 2*math.pi*(i+.5)/6; x = .023*math.cos(a); z = KZ + .023*math.sin(a); th = math.pi + x/RBAND(z)
        nrm = Vector((math.sin(th), -math.cos(th), 0)); riv.append((nrm*(RBAND(z)+.006) + Vector((0, 0, z)), nrm, .0032))
    # --- back: louvred vent on the lower back
    for i, z in enumerate((.372, .392, .412)):
        lv = box('louvre', (.07 - i*.006, .009, .007), 'BrassDark', loc=(0, -.004, z), rot=(-35, 0, 0), bv=.002, seg=1)
        wrap(lv, RB, 180); parts.append(lv)
    vf = prism('ventframe', rrect(.092, .066, .012, 3), .006, 'Brass', loc=(0, -.0015, .392), bv=.0015, seg=2,
               holes=[rrect(.078, .052, .008, 3)])
    wrap(vf, RB, 180); parts.append(vf)
    vb = prism('ventback', rrect(.08, .054, .008, 3), .004, 'Iron', loc=(0, .0005, .392), bv=0)
    wrap(vb, RB, 180); parts.append(vb)
    # --- back: speaking tube (brass pipe over the right shoulder ending in a little horn by the head)
    pts = [(-.080, RB(.565)-.01, .560), (-.094, RB(.585)+.012, .588), (-.115, .172, .632), (-.135, .184, .664), (-.152, .198, .694)]
    parts.append(tube('speakpipe', pts, .0105, 'Brass', n=10, smooth_pts=5))
    for p in ((-.080, RB(.565)+.002, .562),):
        c = cyl('pipeflange', .018, .008, 'BrassDark', n=20, bv=.0015); aim(c, (0, 1, 0), p); parts.append(c)
    d = (Vector(pts[-1]) - Vector(pts[-2])).normalized()
    bell = lathe('horn', [(.0108, -.004), (.012, .010), (.016, .024), (.024, .036), (.034, .045), (.040, .049), (.0395, .053),
                          (.034, .051), (.024, .043), (.013, .034), (0, .030)], 'Brass', n=20, angle=50)
    aim(bell, d, pts[-1]); parts.append(bell)
    ring = torus('hornring', .0128, .0038, 'BrassDark', n=16, k=5); aim(ring, d, Vector(pts[-1]) + d*.008); parts.append(ring)
    parts.append(domes('rivets', riv, 'Brass'))
    body = join(parts, 'Body')
    return body

def build_head():
    parts = []
    A = .095          # half width of the glass box
    G0, G1 = .703, .880  # glass bottom / top
    N = NECK_Z
    # neck + flared skirt up to the base plate
    parts.append(cyl('neck', .066, .036, 'BrassDark', loc=(0, 0, N+.016), n=24, bv=.003, seg=1))
    parts.append(lathe('skirt', [(.0, N+.024), (.074, N+.024), (.080, N+.029), (.092, N+.035), (.102, N+.039), (.106, N+.043), (.0, N+.043)], 'Brass', n=32, angle=35))
    parts.append(torus('neckbead', .07, .006, 'Brass', loc=(0, 0, N+.026), n=20, k=4))
    # square base plate (stepped)
    parts.append(box('base1', (2*A+.040, 2*A+.040, .014), 'Brass', loc=(0, 0, G0-.009), bv=.005, seg=2))
    parts.append(box('base2', (2*A+.020, 2*A+.020, .010), 'BrassDark', loc=(0, 0, G0-.002), bv=.003, seg=2))
    # glass
    g = box('glass', (2*A, 2*A, G1-G0), 'Glass', loc=(0, 0, (G0+G1)/2), bv=.004, seg=2)
    parts.append(g)
    # corner posts and frame rails
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(box('post', (.024, .024, G1-G0+.004), 'Brass', loc=(sx*A, sy*A, (G0+G1)/2), rot=(0, 0, 45), bv=.006, seg=1))
    for z in (G0+.006, G1-.006):
        for rot in (0, 90):
            for s in (-1, 1):
                if rot == 0: parts.append(box('rail', (2*A, .010, .012), 'Brass', loc=(0, s*(A+.002), z), bv=.002, seg=1))
                else: parts.append(box('rail', (.010, 2*A, .012), 'Brass', loc=(s*(A+.002), 0, z), bv=.002, seg=1))
    # thin guard wires across the side and back panes (leave the face pane clear)
    for side in ('L', 'R', 'B'):
        for z in (.768, .815):
            if side == 'B': parts.append(cyl('wire', .0028, 2*A, 'Brass', loc=(0, A+.006, z), rot=(0, 90, 0), n=8, bv=0))
            else:
                sx = 1 if side == 'L' else -1
                parts.append(cyl('wire', .0028, 2*A, 'Brass', loc=(sx*(A+.006), 0, z), rot=(90, 0, 0), n=8, bv=0))
    # top plate + dome cap with a brim
    parts.append(box('top1', (2*A+.020, 2*A+.020, .010), 'BrassDark', loc=(0, 0, G1+.003), bv=.003, seg=2))
    parts.append(box('top2', (2*A+.036, 2*A+.036, .012), 'Brass', loc=(0, 0, G1+.012), bv=.005, seg=2))
    # bell-shaped hood with a brim, then a little chimney stack
    dome = lathe('dome', [(.0, .884), (.140, .884), (.146, .889), (.144, .895), (.126, .898), (.118, .906), (.110, .918), (.096, .932),
                          (.076, .944), (.054, .951), (.036, .954), (.0, .955)], 'Brass', n=32, angle=28)
    parts.append(dome)
    # vent holes around the dome
    vents = []
    for i in range(8):
        a = 2*math.pi*(i+.5)/8; R = .104
        vents.append((Vector((R*math.cos(a), R*math.sin(a), .925)), Vector((math.cos(a)*.8, math.sin(a)*.8, .6)), .0072))
    vo = domes('vents', vents, 'Iron', n=6); parts.append(vo)
    parts.append(torus('domebead', .118, .0045, 'BrassDark', loc=(0, 0, .904), n=28, k=4))
    # finial + ring handle
    parts.append(lathe('chimney', [(.0, .950), (.024, .950), (.024, .958), (.020, .960), (.020, .966), (.030, .967), (.031, .971), (.022, .975),
                                   (.010, .978), (.0, .979)], 'Brass', n=20, angle=40))
    parts.append(torus('handle', .0142, .0048, 'Brass', loc=(0, 0, .981), rot=(90, 0, 90), n=18, k=6))
    # burner inside: brass cup with a dark wick
    parts.append(lathe('burner', [(.0, G0), (.030, G0), (.032, G0+.007), (.026, G0+.014), (.022, FLAME_Z), (.0, FLAME_Z)], 'Brass', n=24, angle=40))
    parts.append(cyl('wickstub', .006, .012, 'Iron', loc=(0, 0, FLAME_Z+.004), n=10, bv=0))
    # soot-painted eyes on the front pane (the flame glows behind them); their own objects (EyeL, EyeR) so the game can blink them
    eyes = {}
    for sx in (-1, 1):
        e = sphere('eye', 1, 'Wick_Soot', loc=(sx*.039, -A-.0035, .792), scale=(.0165, .0035, .0235), rot=(0, sx*-8, 0), u=16, v=8)
        h = sphere('glint', 1, 'Eye_White', loc=(sx*.039 + .0058, -A-.0068, .801), scale=(.0048, .0012, .0058), u=8, v=5)
        eyes['EyeL' if sx > 0 else 'EyeR'] = (join([e, h], 'EyeL' if sx > 0 else 'EyeR'), Vector((sx*.039, -A-.0035, .792)))
    # little rivets on the base plate
    riv = []
    for sx in (-1, 1):
        for i in range(3):
            x = -A + .03 + i*(2*A-.06)/2
            riv.append((Vector((x, sx*(A+.020), G0-.009)), Vector((0, sx, 0)), .0035))
            riv.append((Vector((sx*(A+.020), x, G0-.009)), Vector((sx, 0, 0)), .0035))
    parts.append(domes('hriv', riv, 'BrassDark', n=6))
    return join(parts, 'Head'), eyes

def build_flame():
    H = .142
    prof = [(.0, .0), (.010, .002), (.022, .012), (.030, .028), (.032, .044), (.028, .064), (.021, .086), (.013, .108), (.006, .127), (.0, H)]
    f = lathe('Flame', prof, 'Wick_Flame', n=24, angle=80)
    for v in f.data.vertices:  # gentle flicker curl
        t = v.co.z/H; v.co.x += .013*t*t*t; v.co.y += -.004*t*t
    f.data.update(); tf(f, Matrix.Translation((0, 0, FLAME_Z)))
    return f

def build_key():
    KZ = .50; Y0 = RBAND(KZ) + .002
    parts = []
    parts.append(cyl('shaft', .0085, .06, 'BrassDark', loc=(0, Y0+.018, KZ), rot=(90, 0, 0), n=14, bv=.001))
    parts.append(cyl('collar', .015, .010, 'Brass', loc=(0, Y0+.012, KZ), rot=(90, 0, 0), n=20, bv=.002))
    parts.append(cyl('collar2', .012, .008, 'Brass', loc=(0, Y0+.036, KZ), rot=(90, 0, 0), n=20, bv=.002))
    parts.append(sphere('boss', 1, 'Gold', loc=(0, Y0+.056, KZ), scale=(.022, .018, .013), u=16, v=8))
    for sx in (-1, 1):
        parts.append(torus('lobe', .034, .0105, 'Brass', loc=(sx*.052, Y0+.080, KZ), n=24, k=7, scale=(1, 1, .72)))
        parts.append(sphere('web', 1, 'Brass', loc=(sx*.022, Y0+.066, KZ), scale=(.020, .014, .0075), u=14, v=7))
    k = join(parts, 'Key')
    return k, Vector((0, Y0, KZ))

def arm_parts():
    """Left arm built along -Z at the origin, then tilted outward ARM_TILT degrees and moved to the shoulder."""
    U = [sphere('shball', .036, 'Brass', u=16, v=9),
         tube('upper', [(0, 0, -.02), (0, 0, -.105)], .026, 'Wick_Tin', n=16),
         torus('ucuff', .0275, .0055, 'Brass', loc=(0, 0, -.103), n=16, k=5),
         torus('ucuff2', .0275, .0045, 'Brass', loc=(0, 0, -.03), n=16, k=5)]
    L1 = .118
    Lo = [sphere('elball', .031, 'Brass', loc=(0, 0, -L1), u=16, v=9),
          tube('lower', [(0, 0, -L1-.016), (0, 0, -L1-.092)], .024, 'Wick_Tin', n=20, radii=[.0245, .0225]),
          torus('lcuff', .025, .0055, 'Brass', loc=(0, 0, -L1-.090), n=16, k=5)]
    L2 = L1 + .100
    # mitten hand: palm faces the body (-X for the left hand), thumb forward
    hand_el = [('ell', (0, 0, -L2-.056), (.027, .040, .050)),
               ('ell', (0, -.002, -L2-.030), (.029, .037, .029)),
               ('cap', (-.005, -.027, -L2-.034), (-.008, -.043, -L2-.064), .0155, .0135)]
    H = [blob('mitt', hand_el, 'Wick_Cream', res=.0036, sm=4, decimate=.14),
         sphere('wrball', .019, 'Brass', loc=(0, 0, -L2+.002), u=12, v=8),
         torus('mcuff', .0225, .0062, 'Wick_Teal', loc=(0, 0, -L2-.014), n=16, k=6, scale=(1.05, 1.25, 1))]
    T = Matrix.Translation(SHOULDER) @ Matrix.Rotation(math.radians(-ARM_TILT), 4, 'Y')
    for o in U + Lo + H: tf(o, T)
    j_el = T @ Vector((0, 0, -L1)); j_wr = T @ Vector((0, 0, -L2))
    return join(U, 'ArmL_U'), join(Lo, 'ArmL_L'), join(H, 'HandL'), Vector(SHOULDER), j_el, j_wr

def leg_parts():
    X = HIP_X
    U = [sphere('hipball', .040, 'Iron_Cast', loc=(X, 0, HIP_Z), u=16, v=9),
         tube('thigh', [(X, 0, HIP_Z-.02), (X, 0, KNEE_Z+.012)], .035, 'Wick_Tin', n=22, radii=[.036, .033]),
         torus('tcuff', .0355, .006, 'Brass', loc=(X, 0, HIP_Z-.045), n=18, k=5),
         torus('tcuff2', .034, .006, 'Brass', loc=(X, 0, KNEE_Z+.018), n=18, k=5)]
    Lo = [sphere('kneeball', .036, 'Brass', loc=(X, 0, KNEE_Z), u=16, v=9),
          tube('shin', [(X, 0, KNEE_Z-.016), (X, 0, ANKLE_Z+.01)], .032, 'Wick_Tin', n=22, radii=[.032, .029]),
          torus('scuff', .0305, .0065, 'Brass', loc=(X, 0, ANKLE_Z+.014), n=18, k=5)]
    # round tin boot: domed upper, brass welt, rubber sole; toes splayed out a little
    S = (1.0, 1.42, 1.0); off = Vector((0, -.026, 0))
    F = [lathe('boot', [(.0, .092), (.026, .090), (.044, .083), (.056, .070), (.062, .052), (.063, .036), (.061, .028), (.0, .028)], 'Wick_Teal', n=30, scale=S, angle=35),
         torus('welt', .0625, .0058, 'Brass', loc=(0, 0, .029), n=26, k=5, scale=(1, 1.42, 1)),
         lathe('sole', [(.0, .0), (.058, .0), (.064, .004), (.066, .012), (.065, .024), (.0, .024)], 'Rubber', n=30, scale=S, angle=35),
         sphere('anklebal', .024, 'Brass', loc=(0, .026, ANKLE_Z+.002), u=12, v=8)]
    # cream toe-cap stripe and rivets on the boot
    riv = []
    for i in range(7):
        a = math.radians(-60 + i*20)
        p = Vector((.0615*math.sin(a), -.0615*math.cos(a)*1.42, .043)); n = Vector((math.sin(a), -math.cos(a)/1.42, .1))
        riv.append((p, n, .0045))
    F.append(domes('briv', riv, 'Brass'))
    rot = Matrix.Translation((X, 0, 0)) @ Matrix.Rotation(math.radians(9), 4, 'Z') @ Matrix.Translation(off)
    for o in F: tf(o, rot)
    return join(U, 'LegL_U'), join(Lo, 'LegL_L'), join(F, 'FootL')

def build_wick():
    body = build_body(); head, eyes = build_head(); flame = build_flame(); key, kpivot = build_key()
    aU, aL, hL, j_sh, j_el, j_wr = arm_parts()
    lU, lL, fL = leg_parts()
    joints = {'Body': Vector((0, 0, HIP_Z)), 'Head': Vector((0, 0, NECK_Z)), 'Flame': Vector((0, 0, FLAME_Z)), 'Key': kpivot,
              'ArmL_U': j_sh, 'ArmL_L': j_el, 'HandL': j_wr,
              'LegL_U': Vector((HIP_X, 0, HIP_Z)), 'LegL_L': Vector((HIP_X, 0, KNEE_Z)), 'FootL': Vector((HIP_X, 0, ANKLE_Z))}
    left = {'ArmL_U': aU, 'ArmL_L': aL, 'HandL': hL, 'LegL_U': lU, 'LegL_L': lL, 'FootL': fL}
    objs = {'Body': body, 'Head': head, 'Flame': flame, 'Key': key, **left}
    for n, (o, c) in eyes.items(): objs[n] = o; joints[n] = c
    for n, o in left.items():
        rn = n.replace('L_', 'R_').replace('HandL', 'HandR').replace('FootL', 'FootR')
        objs[rn] = mirror_copy(o, 0, rn); objs[rn].data.name = rn
        j = joints[n]; joints[rn] = Vector((-j.x, j.y, j.z))
    for n, o in objs.items(): set_origin(o, joints[n])
    order = ['Body', 'Head', 'Flame', 'Key', 'ArmL_U', 'ArmL_L', 'HandL', 'ArmR_U', 'ArmR_L', 'HandR', 'LegL_U', 'LegL_L', 'FootL', 'LegR_U', 'LegR_L', 'FootR', 'EyeL', 'EyeR']
    allo = [objs[n] for n in order]
    finish(allo)
    bake_ao(allo, dist=.12, rays=40)
    export('wick', allo, sub='shared')
    print('WICK tris', {n: tris([objs[n]]) for n in order}, 'total', tris(allo))
    json.dump({n: [round(c, 4) for c in objs[n].location] for n in order}, open(os.path.join(HERE, 'wick_joints.json'), 'w'), indent=1)
    lk = (0, 0, .5); glass_preview()
    if os.environ.get('NOPREV'): return
    preview(os.path.join(PREV, 'wick_front.png'), cam=(1.25, -2.15, 1.0), look=lk, lens=55)
    preview(os.path.join(PREV, 'wick_back.png'), cam=(-1.3, 2.1, 1.25), look=lk, lens=55)
    preview(os.path.join(PREV, 'wick_side.png'), cam=(2.5, -.05, .62), look=lk, lens=55)
    if os.environ.get('GAMECAM'): preview(os.environ['GAMECAM'], cam=(.6, 5.6, 2.4), look=(0, 0, .7), lens=50)

# ================================================================ BEACON
def oct_drum(name, r, z0, z1, m, ch=.012):
    """Octagonal drum via lathe (corners at angles 2*pi*i/8), chamfered top/bottom edges. r = corner radius."""
    return lathe(name, [(0, z0), (r-ch, z0), (r, z0+ch), (r, z1-ch), (r-ch, z1), (0, z1)], m, n=8, angle=30)

def build_beacon():
    parts = []
    random.seed(7)
    parts.append(oct_drum('step', .42, 0, .07, 'Shared_StoneDark', .02))
    z = .07
    for i, (r, h) in enumerate(((.35, .12), (.325, .11), (.305, .10))):
        parts.append(oct_drum('mortar', r-.02, z, z+h, 'Shared_StoneDark', .0))
        ap = r*math.cos(math.pi/8); fw = 2*ap*math.tan(math.pi/8)
        per = 1 if i % 2 == 0 else 2
        for f in range(8):
            fa = 2*math.pi*(f+.5)/8
            for k in range(per):
                w = fw/per - .012; off = (k - (per-1)/2)*fw/per
                d = .06 + random.uniform(-.004, .006)
                o = box('blk', (w, d, h-.012), 'Shared_Stone', loc=(off, -(ap - d/2) + random.uniform(-.004, .004), z+h/2),
                        rot=(random.uniform(-1.5, 1.5), random.uniform(-1.5, 1.5), random.uniform(-1.5, 1.5)), bv=.012, seg=2)
                tf(o, Matrix.Rotation(fa + math.pi/2, 4, 'Z')); parts.append(o)
        z += h
    parts.append(oct_drum('capstone', .33, z, z+.04, 'Shared_Stone', .012))
    z += .04
    # iron gallery deck with railing
    parts.append(cyl('deck', .29, .025, 'Iron_Cast', loc=(0, 0, z+.0125), n=40, bv=.006))
    dz = z + .025
    for i in range(16):
        a = 2*math.pi*i/16
        parts.append(cyl('rpost', .006, .11, 'Iron', loc=(.27*math.cos(a), .27*math.sin(a), dz+.055), n=8, bv=0))
    parts.append(torus('rail', .27, .009, 'Iron', loc=(0, 0, dz+.11), n=48, k=8))
    parts.append(torus('rail2', .27, .005, 'Iron', loc=(0, 0, dz+.055), n=48, k=6))
    # red-painted lantern base with brass trims and a little brass door
    parts.append(lathe('lbase', [(0, dz), (.17, dz), (.17, dz+.07), (.18, dz+.075), (.18, dz+.09), (0, dz+.09)], 'Shared_RedPaint', n=40, angle=30))
    parts.append(torus('trim', .172, .006, 'Brass', loc=(0, 0, dz+.005), n=40, k=8))
    dr = prism('ldoor', rrect(.07, .055, .01), .01, 'Brass', loc=(0, -.005, dz+.037), bv=.002); wrap(dr, lambda zz: .17, 0); parts.append(dr)
    G0 = dz + .09; G1 = G0 + .38
    # glass octagon housing with brass mullions on the corners and rails
    RG = .16
    parts.append(lathe('glass', [(0, G0), (RG, G0), (RG, G1), (0, G1)], 'Glass', n=8, angle=30))
    for i in range(8):
        o = box('mull', (.018, .018, G1-G0), 'Brass', loc=(RG, 0, (G0+G1)/2), bv=.005)
        tf(o, Matrix.Rotation(2*math.pi*i/8, 4, 'Z')); parts.append(o)
    for zz, hh in ((G0+.008, .016), (G0+.19, .008), (G1-.008, .016)):
        parts.append(oct_drum('grail', RG+.008, zz-hh/2, zz+hh/2, 'Brass', .003))
    # burner inside
    parts.append(lathe('burner', [(0, G0), (.05, G0), (.055, G0+.03), (.04, G0+.05), (.03, G0+.06), (0, G0+.06)], 'Brass', n=28))
    parts.append(cyl('wick', .008, .02, 'Iron', loc=(0, 0, G0+.068), n=10, bv=0))
    # cap: brass dome with a brim, vent ball and a finial
    C0 = G1
    parts.append(lathe('cap', [(0, C0), (.205, C0), (.21, C0+.008), (.20, C0+.018), (.17, C0+.035), (.145, C0+.08), (.115, C0+.13),
                                (.08, C0+.17), (.045, C0+.195), (0, C0+.205)], 'Brass', n=48, angle=30))
    parts.append(torus('capbead', .175, .006, 'BrassDark', loc=(0, 0, C0+.033), n=48, k=8))
    for i in range(8):  # standing seams on the dome
        a = 2*math.pi*(i+.5)/8
        sp = [((r+.003)*math.cos(a), (r+.003)*math.sin(a), C0+z) for r, z in ((.168, .038), (.145, .08), (.115, .13), (.08, .17), (.045, .195))]
        parts.append(tube('seam', sp, .0045, 'BrassDark', n=6, smooth_pts=3))
    parts.append(cyl('ventneck', .024, .03, 'BrassDark', loc=(0, 0, C0+.212), n=16, bv=.003))
    parts.append(sphere('vent', .05, 'Brass', loc=(0, 0, C0+.25), u=24, v=14))
    vents = [(Vector((.049*math.cos(2*math.pi*i/8), .049*math.sin(2*math.pi*i/8), C0+.25)), Vector((math.cos(2*math.pi*i/8), math.sin(2*math.pi*i/8), 0)), .01) for i in range(8)]
    parts.append(domes('vh', vents, 'Iron'))
    top = 1.4
    parts.append(lathe('finial', [(0, C0+.29), (.013, C0+.29), (.007, C0+.33), (.017, C0+.36), (.017, C0+.372), (.007, C0+.4),
                                  (.004, top-.025), (.008, top-.016), (0, top)], 'Brass', n=14, angle=50))
    beacon = join(parts, 'beacon')
    flame = lathe('beacon_Flame', [(.0, .0), (.02, .004), (.045, .03), (.05, .06), (.042, .1), (.028, .14), (.012, .175), (0, .2)], 'Wick_Flame', n=24, angle=80)
    for v in flame.data.vertices: t = v.co.z/.2; v.co.x += .015*t**3
    flame.data.update(); tf(flame, Matrix.Translation((0, 0, G0+.072)))
    set_origin(flame, (0, 0, G0+.072))
    objs = [beacon, flame]; finish(objs); bake_ao(objs, dist=.3)
    export('beacon', objs, sub='shared'); print('BEACON tris', tris(objs))
    glass_preview()
    preview(os.path.join(PREV, 'beacon.png'), cam=(1.9, -2.9, 1.6), look=(0, 0, .68), lens=50)

# ================================================================ EMBER
def build_ember():
    parts = []
    parts.append(lathe('foot', [(0, 0), (.075, 0), (.078, .008), (.07, .018), (.06, .024), (.055, .032), (0, .032)], 'Brass', n=32, angle=30))
    parts.append(torus('fring', .06, .006, 'BrassDark', loc=(0, 0, .03), n=32, k=8))
    T0, T1 = .032, .262
    for i in range(6):
        a = 2*math.pi*i/6
        pts = []
        for k in range(7):
            t = k/6; z = T0 + (T1-T0)*t; r = .052 + .03*math.sin(math.pi*t)
            pts.append((r*math.cos(a), r*math.sin(a), z))
        parts.append(tube('bar', pts, .0055, 'Brass', n=8, smooth_pts=3))
    parts.append(torus('midring', .082, .0045, 'Brass', loc=(0, 0, .147), n=36, k=6))
    parts.append(lathe('top', [(0, T1-.004), (.058, T1-.004), (.06, T1+.004), (.045, T1+.022), (.02, T1+.034), (0, T1+.036)], 'Brass', n=32, angle=30))
    parts.append(torus('loop', .022, .0055, 'Brass', loc=(0, 0, .35-.022-.0055), rot=(90, 0, 0), n=16, k=5))
    cage = join(parts, 'ember')
    gem = lathe('core', [(0, .045), (.036, .085), (.05, .14), (.045, .19), (0, .245)], 'Shared_Ember', n=6, angle=20)
    tf(gem, Matrix.Rotation(math.radians(8), 4, 'X'))
    shards = []
    for i, (a, s) in enumerate(((40, .55), (170, .5), (290, .45))):
        sh = lathe('sh', [(0, 0), (.018, .02), (.02, .045), (0, .075)], 'Shared_Ember', n=5, angle=20, scale=(s*1.5, s*1.5, s*1.5))
        tf(sh, Matrix.Rotation(math.radians(a), 4, 'Z') @ Matrix.Translation((.028, 0, .05)) @ Matrix.Rotation(math.radians(16), 4, 'Y')); shards.append(sh)
    gem = join([gem] + shards, 'ember_core')
    ember = join([cage, gem], 'ember')
    finish([ember]); bake_ao([ember], dist=.08)
    export('ember', [ember], sub='shared'); print('EMBER tris', tris([ember]))
    preview(os.path.join(PREV, 'ember.png'), cam=(.42, -.6, .36), look=(0, 0, .17), lens=50)

# ================================================================ GULL
def wing(side):
    """A raised wing: flat silhouette bent upward along its span (gull-wing curve), grey with black tips and white spots."""
    # outline in (span x, chord c) with c>0 = forward; built with prism (outline in XZ, extruded along Y) then rotated.
    span = .36
    out = [(0, .05), (.06, .058), (.14, .055), (.22, .04), (.29, .02), (.345, -.004), (span, -.03), (.33, -.05), (.30, -.062),
           (.26, -.07), (.2, -.075), (.12, -.08), (.05, -.08), (0, -.06)]
    gw = prism('w', out, .014, 'Shared_GullGrey', bv=.005, seg=2)
    tip = [(.215, .045), (.29, .024), (.345, -.002), (span+.003, -.03), (.33, -.052), (.30, -.064), (.26, -.072), (.215, -.074)]
    tw = prism('t', tip, .0165, 'Shared_GullTip', bv=.005, seg=2)
    spots = [sphere('sp', 1, 'Shared_GullWhite', loc=(.322, 0, -.026), scale=(.012, .0095, .009), u=12, v=8),
             sphere('sp', 1, 'Shared_GullWhite', loc=(.287, 0, -.046), scale=(.010, .0095, .008), u=12, v=8)]
    # trailing white edge
    te = prism('te', [(.0, -.058), (.2, -.073), (.2, -.083), (.05, -.086), (0, -.068)], .011, 'Shared_GullWhite', bv=.003, seg=2)
    parts = [gw, tw, te] + spots
    for o in parts: tf(o, Matrix.Rotation(math.radians(90), 4, 'X'))  # (x, c) -> (x, -c... ) see prism docs
    w = join(parts, 'wing')
    # bend upward along the span: angle grows from th0 at the root to th0+k*span at the tip
    th0, k = math.radians(18), math.radians(42)/span
    for v in w.data.vertices:
        s, y, t = v.co.x, v.co.y, v.co.z
        th = th0 + k*s
        x = (math.sin(th) - math.sin(th0))/k; z = (math.cos(th0) - math.cos(th))/k
        v.co = (x - math.sin(th)*t, y, z + math.cos(th)*t)
    w.data.update()
    # sweep the tip back a touch, then place at the shoulder
    tf(w, Matrix.Translation((.035, -.02, .175)) @ Matrix.Rotation(math.radians(-6), 4, 'Z'))
    if side < 0: w = mirror_copy(w, 0, 'wingR')
    return w

def build_gull():
    body = blob('gbody', [('ell', (0, .0, .13), (.062, .15, .068), (8, 0, 0)),
                          ('ell', (0, -.125, .19), (.048, .056, .05)),
                          ('cap', (0, -.08, .15), (0, -.12, .185), .05, .045),
                          ('ell', (0, .15, .14), (.04, .07, .018), (-12, 0, 0))], 'Shared_GullWhite', res=.006, sm=5, decimate=.5)
    parts = [body]
    # grey back mantle
    mant = sphere('mantle', 1, 'Shared_GullGrey', loc=(0, .03, .155), scale=(.055, .12, .045), rot=(6, 0, 0), u=24, v=14)
    parts.append(mant)
    tail = prism('tail', [(-.04, 0), (.04, 0), (.035, -.07), (0, -.06), (-.035, -.07)], .012, 'Shared_GullTip', bv=.004)
    tf(tail, Matrix.Translation((0, .17, .145)) @ Matrix.Rotation(math.radians(-80), 4, 'X')); parts.append(tail)
    # beak: yellow with a red spot near the tip
    bk = lathe('beak', [(.0, 0), (.016, 0), (.013, .03), (.008, .055), (.004, .07), (0, .075)], 'Beak', n=16, angle=50, scale=(.8, 1, 1))
    for v in bk.data.vertices:
        if v.co.z > .05: v.co.x -= 0  # keep
        v.co.y -= .00 if v.co.z < .06 else .0
    tf(bk, Matrix.Translation((0, -.165, .19)) @ Matrix.Rotation(math.radians(95), 4, 'X') @ Matrix.Diagonal((1, .9, 1, 1)))
    parts.append(bk)
    parts.append(sphere('spot', .006, 'Enamel_Coral', loc=(0, -.222, .181), u=10, v=6))
    for sx in (-1, 1):
        parts.append(sphere('eye', .0075, 'Eye_Pupil', loc=(sx*.036, -.142, .205), u=12, v=8))
        parts.append(sphere('eyering', .0095, 'Enamel_Mustard', loc=(sx*.034, -.141, .205), u=12, v=8, scale=(.5, 1, 1)))
    # legs and webbed feet (origin = between the feet)
    for sx in (-1, 1):
        parts.append(tube('leg', [(sx*.024, .01, .09), (sx*.026, .0, .045), (sx*.028, -.005, .008)], .0055, 'Shared_GullLeg', n=8))
        ft = prism('foot', [(-.022, 0), (.022, 0), (.016, .045), (.008, .036), (0, .05), (-.008, .036), (-.016, .045)], .005, 'Shared_GullLeg', bv=.0015)
        tf(ft, Matrix.Translation((sx*.028, -.004, .0025)) @ Matrix.Rotation(math.radians(-90), 4, 'X'))
        # prism outline (x, z) -> after X rotation -90: z -> +y? flip so toes point forward
        for v in ft.data.vertices: v.co.y = -abs(v.co.y) if False else v.co.y
        parts.append(ft)
    parts += [wing(1), wing(-1)]
    g = join(parts, 'gull')
    finish([g]); bake_ao([g], dist=.08)
    export('gull', [g], sub='shared'); print('GULL tris', tris([g]))
    preview(os.path.join(PREV, 'gull.png'), cam=(.75, -1.05, .55), look=(0, 0, .2), lens=50)

# ================================================================ main
import random
BUILDS = [('wick', build_wick), ('beacon', build_beacon), ('ember', build_ember), ('gull', build_gull)]
for name, fn in BUILDS:
    if want(name):
        reset(); fn()
contact_sheet([os.path.join(PREV, p) for p in ('wick_front.png', 'wick_back.png', 'wick_side.png', 'beacon.png', 'ember.png', 'gull.png')],
              os.path.join(ROOT, 'build', 'art_preview', 'shared.png'), cols=3)
print('SHARED DONE')
