"""z01_harbor: Saltlantern Harbor props (cool morning, sea-worn paint, rope, tar, brass).
blender -b --factory-startup -P art/blender/z01_harbor.py   (ONLY=barrel,crate_a to rebuild some)"""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from zkit_util import *

SUB = 'z01_harbor'
_box = box
def box(name, size, m, loc=(0, 0, 0), rot=(0, 0, 0), bv=.01, seg=2):
    return _box(name, size, m, loc, rot, bv=bv, seg=seg)


# ---------------------------------------------------------------- helpers

def label(text, size, m, loc, rot, depth=.012):
    cu = bpy.data.curves.new('txt', 'FONT'); cu.body = text; cu.size = size; cu.extrude = depth
    cu.align_x = 'CENTER'; cu.align_y = 'CENTER'; cu.resolution_u = 2
    t = bpy.data.objects.new('txt', cu); bpy.context.scene.collection.objects.link(t)
    dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(t.evaluated_get(dg)); bpy.data.objects.remove(t)
    o = link(me, 'label', m); xform(o, loc, rot); return smooth(o, 30)


def flat_prism(name, outline, thick, m, z, bv=.02, rot_z=0, loc=(0, 0), seg=2):
    """Outline in XY, extruded `thick` upward from z."""
    o = prism(name, outline, thick, m, bv=bv, seg=seg)
    return xform(o, (loc[0], loc[1], z + thick / 2), (-90, 0, rot_z))


def disc_planks(r, n, thick, m, z, gap=.025, mats=None, seed=0):
    """A round lid made of n parallel planks clipped to a circle (top surface flush at z+thick)."""
    out = []; w = 2 * r / n
    for i in range(n):
        x0 = -r + i * w + gap / 2; x1 = x0 + w - gap
        pts = []
        for k in range(7):
            x = x0 + (x1 - x0) * k / 6; pts.append((x, -math.sqrt(max(r * r - x * x, 1e-4))))
        for k in range(7):
            x = x1 - (x1 - x0) * k / 6; pts.append((x, math.sqrt(max(r * r - x * x, 1e-4))))
        mm = (mats or [m])[i % len(mats or [m])]
        out.append(flat_prism('lid', pts, thick, mm, z, bv=.012, seg=1))
    return out


def stave_vessel(prof, n, m, gap=.012, thick=.06, mats=None, sub=3):
    """Barrel-like vessel of n staves. prof: [(radius, z)] outer profile."""
    out = []; da = 2 * math.pi / n
    for i in range(n):
        a0 = i * da + gap / prof[0][0] / 2; a1 = (i + 1) * da - gap / prof[0][0] / 2
        rings = []
        for r, z in prof:
            outer = [(r * math.cos(a0 + (a1 - a0) * k / sub), r * math.sin(a0 + (a1 - a0) * k / sub), z) for k in range(sub + 1)]
            ri = r - thick
            inner = [(ri * math.cos(a1 - (a1 - a0) * k / sub), ri * math.sin(a1 - (a1 - a0) * k / sub), z) for k in range(sub + 1)]
            rings.append(outer + inner)
        mm = (mats or [m])[random.randrange(len(mats or [m]))]
        o = loft('stave', rings, mm, angle=40); out.append(o)
    return out


def hoop(R, z, m, w=.06, t=.025, n=40):
    return band('hoop', R, z, w, t, m, n=n)


def bolts_ring(R, z, count, m, r=.03, normal_out=True, a0=0):
    out = []
    for i in range(count):
        a = a0 + 2 * math.pi * i / count; p = Vector((R * math.cos(a), R * math.sin(a), z))
        out.append(stud('bolt', r, r * .8, m, p, (math.cos(a), math.sin(a), 0) if normal_out else (0, 0, 1), n=6))
    return out


def seaweed(name, base, length, m='Harbor_Moss', r=.05, seed=0):
    rr = random.Random(seed); pts = [Vector(base)]
    d = Vector((rr.uniform(-.3, .3), rr.uniform(-.3, .3), -1)).normalized()
    for i in range(5):
        pts.append(pts[-1] + d * length / 5 + Vector((rr.uniform(-.06, .06), rr.uniform(-.06, .06), 0)))
    return tube(name, [tuple(p) for p in pts], r, m, n=6, radii=[r * (1 - i / 6 * .8) for i in range(6)], smooth_pts=3)


def barnacles(o_surface_pts, m='Harbor_Barnacle', r=.05, seed=0):
    out = []; rr = random.Random(seed)
    for p, nrm in o_surface_pts:
        s = r * rr.uniform(.6, 1.3)
        out.append(lathe('barn', [(s, 0), (s * .9, s * .6), (s * .45, s * 1.1), (s * .3, s * .9), (0, s * .85)], m, n=7, angle=60))
        q = Vector(nrm).normalized().to_track_quat('Z', 'Y').to_matrix().to_4x4()
        out[-1].data.transform(Matrix.Translation(p) @ q)
    return out


# ---------------------------------------------------------------- crates & barrels

def crate(w, d, h, seed=0, frame='Harbor_Driftwood', slat=('Wood_Oak', 'Harbor_WoodDeck'), text='SALTLANTERN', sub2='No. 7  FRAGILE'):
    rr = random.Random(seed); P = []
    t = min(w, d, h) * .065
    P.append(box('in', (w - 2.4 * t, d - 2.4 * t, h - 2.4 * t), 'Harbor_WoodWet', (0, 0, h / 2), bv=.02, seg=1))
    for sx in (-1, 1):
        for sy in (-1, 1):
            P.append(box('post', (t * 1.5, t * 1.5, h), frame, (sx * (w / 2 - t * .75), sy * (d / 2 - t * .75), h / 2), bv=t * .25, seg=2))
    for z in (t * .75, h - t * .75):
        for sy in (-1, 1): P.append(box('rail', (w - t * 2.6, t * 1.2, t * 1.5), frame, (0, sy * (d / 2 - t * .6), z), bv=t * .22, seg=2))
        for sx in (-1, 1): P.append(box('rail', (t * 1.2, d - t * 2.6, t * 1.5), frame, (sx * (w / 2 - t * .6), 0, z), bv=t * .22, seg=2))
    # side slats (3 per side with dark gaps)
    ns = 3; span = h - 3 * t; sw = span / ns * .8
    for i in range(ns):
        z = 1.5 * t + span * (i + .5) / ns
        for sy in (-1, 1):
            o = box('slat', (w - t * 3.2, t * .7, sw), slat[rr.randrange(2)], (0, sy * (d / 2 - t * .55), z), bv=t * .18, seg=2); wobble(o, .012, rr.randrange(999)); P.append(o)
        for sx in (-1, 1):
            o = box('slat', (t * .7, d - t * 3.2, sw), slat[rr.randrange(2)], (sx * (w / 2 - t * .55), 0, z), bv=t * .18, seg=2); wobble(o, .012, rr.randrange(999)); P.append(o)
    # diagonal braces on front & back
    L = math.hypot(w - 3 * t, h - 3 * t); ang = math.degrees(math.atan2(h - 3 * t, w - 3 * t))
    L = math.hypot(d - 3 * t, h - 3 * t); ang = math.degrees(math.atan2(h - 3 * t, d - 3 * t))
    for sx in (-1, 1):
        P.append(box('brace', (t * .9, L, t * 1.1), frame, (sx * (w / 2 - t * .1), 0, h / 2), (ang * sx, 0, 0), bv=t * .2, seg=2))
    # top: tight slats (standable)
    nt = 5; tw = (w - 2.6 * t) / nt
    for i in range(nt):
        x = -w / 2 + 1.3 * t + tw * (i + .5)
        P.append(box('top', (tw - .02, d - t * 2.6, t * .8), slat[rr.randrange(2)], (x, 0, h - t * .45), bv=t * .16, seg=2))
    # nails on rails
    for z in (t * .75, h - t * .75):
        for x in (-w / 2 + t * .75, w / 2 - t * .75):
            P.append(stud('nail', t * .14, t * .1, 'Harbor_IronWet', (x, -d / 2, z), (0, -1, 0), n=6))
    # stencils
    if text:
        P.append(label(text, h * .085, 'Harbor_Stencil', (0, -d / 2 + t * .1 - .006, h * .5 + h * .04), (90, 0, 0), depth=.006))
        if sub2: P.append(label(sub2, h * .05, 'Harbor_Stencil', (0, -d / 2 + t * .1 - .006, h * .5 - h * .1), (90, 0, 0), depth=.006))
        P.append(label('THIS WAY UP', h * .045, 'Harbor_PaintRed', (0, -d / 2 + t * .1 - .006, h * .26), (90, 0, 0), depth=.006))
        P.append(label(text, h * .085, 'Harbor_Stencil', (0, d / 2 - t * .1 + .006, h * .5), (90, 0, 180), depth=.006))
    return P


def build_crate_a():
    P = crate(1.6, 1.6, 1.6, seed=3)
    return [finish(P, 'crate_a')]


def build_crate_b():
    P = []
    sizes = [(1.6, 1.4, 1.25, 0, 0, 0), (1.25, 1.15, 1.0, .08, .05, 9), (.95, .85, .78, -.05, -.02, -14)]
    z = 0; tops = []
    for i, (w, d, h, x, y, rz) in enumerate(sizes):
        txt = ['SALTLANTERN', 'KIPPERS', 'TEA'][i]
        slat = [('Wood_Oak', 'Harbor_WoodDeck'), ('Harbor_PaintTeal', 'Harbor_PaintTeal'), ('Harbor_PaintRed', 'Harbor_PaintCream')][i]
        part = crate(w, d, h, seed=11 + i, slat=slat, text=txt, sub2=['No. 7  FRAGILE', 'SMOKED', ''][i])
        for o in part: xform(o, (x, y, z), (0, 0, rz))
        P += part; tops.append((z + h, w, d, x, y, rz)); z += h
    # rope tie: two lashings running over the stack in XZ, plus a knot on top
    for yoff in (-.22, .22):
        pts = []
        z0 = .55
        pts += [(.82, yoff, z0), (.82, yoff, 1.26), (.67, yoff, 1.3), (.67, yoff, 2.26), (.52, yoff, 2.3), (.5, yoff, 3.06), (0, yoff, 3.08),
                (-.5, yoff, 3.06), (-.52, yoff, 2.3), (-.59, yoff, 2.26), (-.6, yoff, 1.3), (-.82, yoff, 1.26), (-.82, yoff, z0)]
        P.append(rope('lash', pts, .045))
    P.append(rope('band', [(.83, -.75, .55), (.83, .75, .55)], .045))
    P.append(rope('band', [(-.83, -.75, .55), (-.83, .75, .55)], .045))
    P.append(rope('band', [(-.83, -.73, .55), (.83, -.73, .55)], .045))
    P.append(rope('band', [(-.83, .73, .55), (.83, .73, .55)], .045))
    P.append(sphere('knot', .11, 'Rope', (0, -.2, 3.1), (1.3, 1, .7), u=10, v=6))
    P.append(rope('tail', [(0, -.25, 3.1), (.15, -.45, 3.12), (.32, -.5, 3.1), (.5, -.52, 3.08)], .04))
    return [finish(P, 'crate_b')]


def build_barrel():
    H = 1.4; R = .5; bul = .07
    prof = [(R + bul * math.sin(math.pi * z / H), z) for z in [H * i / 8 for i in range(9)]]
    P = stave_vessel(prof, 16, 'Wood_Oak', mats=['Wood_Oak', 'Harbor_WoodDeck', 'Wood_Oak', 'Harbor_Driftwood'])
    Rz = lambda z: R + bul * math.sin(math.pi * z / H)
    # inner wall & floor so it reads solid
    P.append(cyl('core', R - .07, H - .02, 'Harbor_WoodWet', (0, 0, H / 2), bv=0, n=24))
    P += disc_planks(Rz(H - .08) - .065, 4, .05, 'Wood_Oak', H - .13, mats=['Wood_Oak', 'Harbor_WoodDeck'])
    for z in (.1, .36, H - .36, H - .1):
        P.append(hoop(Rz(z), z, 'Harbor_Rust', w=.075, t=.022))
        P += bolts_ring(Rz(z) + .04, z, 6, 'Harbor_IronWet', r=.018, a0=.3)
    # tar band at the bottom chime & a painted stencil
    P.append(label('SALT', .2, 'Harbor_PaintRed', (0, -Rz(.75) - .005, .78), (90, 0, 0), depth=.02))
    P.append(label('No. 12', .09, 'Harbor_Stencil', (0, -Rz(.62) - .002, .6), (90, 0, 0), depth=.02))
    # bung with brass plug
    P.append(cyl('bung', .05, .05, 'Brass', (Rz(.7) - .005, 0, .7), (0, 90, 0), n=10, bv=.008))
    o = finish(P, 'barrel'); return [o]


# ---------------------------------------------------------------- lobster pot, float, mooring post

def build_lobster_pot():
    P = []; L, W, H = 1.8, 1.2, 1.0
    # base frame: runners + floor slats
    for sy in (-1, 1): P.append(box('runner', (L, .12, .12), 'Harbor_WoodWet', (0, sy * (W / 2 - .06), .06), bv=.025))
    for sx in (-1, 1): P.append(box('end', (.12, W, .12), 'Harbor_WoodWet', (sx * (L / 2 - .06), 0, .06), bv=.025))
    for i in range(6):
        P.append(box('floor', (.2, W - .2, .05), 'Harbor_Driftwood', (-L / 2 + .25 + i * .26, 0, .12), bv=.012))
    # ballast bricks
    P.append(box('brick', (.4, .2, .12), 'Roof_Brick' if 'Roof_Brick' in PALETTE else 'Terracotta', (-.3, .2, .2), bv=.02))
    P.append(box('brick', (.4, .2, .12), 'Roof_Brick' if 'Roof_Brick' in PALETTE else 'Terracotta', (.3, -.22, .2), (0, 0, 8), bv=.02))
    # three bent bows (arches)
    Rb = W / 2 - .05; hz = H - .12 - Rb
    def arch_pt(a, r=Rb): return (r * math.cos(a), hz + r * math.sin(a))
    for x in (-L / 2 + .07, 0, L / 2 - .07):
        pts = [(x, *arch_pt(math.pi * i / 14)) for i in range(15)]
        pts = [(p[0], p[1], max(p[2], .1)) for p in pts]
        pts = [(x, pts[0][1], .1)] + [(x, p[1], p[2] + 0) for p in pts]
        P.append(tube('bow', [(x, Rb, .1)] + [(x, Rb * math.cos(math.pi * i / 14), hz + Rb * math.sin(math.pi * i / 14)) for i in range(15)] + [(x, -Rb, .1)], .05, 'Harbor_WoodDeck', n=8))
    # lengthwise slats on the arched top (standable-ish top)
    for i in range(9):
        a = math.pi * (.08 + .84 * i / 8); y, z = arch_pt(a, Rb + .06)
        o = box('tslat', (L + .04, .1, .035), 'Wood_Oak' if i % 2 else 'Harbor_Driftwood', (0, y, z), (math.degrees(a) - 90, 0, 0), bv=.012)
        wobble(o, .01, i); P.append(o)
    for sy in (-1, 1):
        P.append(box('sslat', (L, .035, .08), 'Harbor_Driftwood', (0, sy * (Rb + .04), hz * .55 + .05), bv=.012))
    # netting on the ends (rope grid) + funnel entrances on the sides
    for x in (-L / 2 + .07, L / 2 - .07):
        for k in range(1, 7):
            y = -Rb + 2 * Rb * k / 7; zt = hz + math.sqrt(max(Rb * Rb - y * y, 0))
            P.append(tube('net', [(x, y, .12), (x, y, zt)], .012, 'Harbor_Net', n=4))
        for k in range(1, 6):
            z = .12 + (H - .2) * k / 6; dy = math.sqrt(max(Rb * Rb - (z - hz) ** 2, 0)) if z > hz else Rb
            P.append(tube('net', [(x, -dy, z), (x, dy, z)], .012, 'Harbor_Net', n=4))
    for sy in (-1, 1):
        ring_c = Vector((0, sy * (Rb + .02), .48))
        P.append(torus('eye', .16, .025, 'Harbor_PaintYellow', loc=tuple(ring_c), rot=(90, 0, 0), n=20, k=6))
        for k in range(8):
            a = 2 * math.pi * k / 8
            p0 = ring_c + Vector((.16 * math.cos(a), 0, .16 * math.sin(a)))
            p1 = Vector((p0.x * 3.6, sy * (Rb + .02), .48 + (p0.z - .48) * 2.6))
            P.append(tube('fnet', [tuple(p0), tuple(p1)], .011, 'Harbor_Net', n=4))
    # rope bridle + little painted tag float
    P.append(rope('bridle', [(-L / 2 + .07, 0, H - .1), (-.4, 0, H + .25), (0, 0, H + .32), (.4, 0, H + .25), (L / 2 - .07, 0, H - .1)], .03))
    P.append(cyl('tag', .1, .22, 'Harbor_PaintRed', (.25, -.2, H + .02), (0, 90, 20), n=12, bv=.03))
    P.append(cyl('tagb', .101, .06, 'Harbor_PaintCream', (.25, -.2, H + .02), (0, 90, 20), n=12, bv=.0))
    P.append(rope('tagr', [(.12, -.15, H + .02), (0, 0, H + .3)], .02))
    return [finish(P, 'lobster_pot')]


def build_net_float():
    P = []; R = .58; c = (0, 0, R + .02)
    P.append(sphere('glass', R, 'Harbor_FloatGlass', c, u=40, v=24))
    P.append(cyl('seal', .09, .06, 'Harbor_FloatGlass', (0, 0, 2 * R), n=12, bv=.02))
    # net: meridians + parallels
    for k in range(8):
        a = 2 * math.pi * k / 8
        pts = [(math.cos(a) * (R + .012) * math.sin(t), math.sin(a) * (R + .012) * math.sin(t), c[2] + (R + .012) * math.cos(t)) for t in [math.pi * i / 16 for i in range(17)]]
        P.append(tube('mer', pts, .018, 'Rope', n=5))
    for lat in (-.55, 0, .55):
        rr = (R + .012) * math.cos(lat); z = c[2] + (R + .012) * math.sin(lat)
        P.append(torus('par', rr, .02, 'Rope', loc=(0, 0, z), n=36, k=5))
    for k in range(8):  # knots where they cross
        a = 2 * math.pi * k / 8
        for lat in (-.55, 0, .55):
            rr = (R + .02) * math.cos(lat)
            P.append(sphere('kn', .035, 'Rope', (rr * math.cos(a), rr * math.sin(a), c[2] + (R + .02) * math.sin(lat)), u=6, v=4))
    P.append(torus('top', .1, .03, 'Rope', loc=(0, 0, 2 * R + .06), n=12, k=6))
    P.append(rope('loop', [(0, 0, 2 * R + .08), (.1, 0, 2 * R + .3), (0, 0, 2 * R + .42), (-.1, 0, 2 * R + .3), (0, 0, 2 * R + .08)], .025))
    return [finish(P, 'net_float')]


def build_mooring_post():
    P = []
    P.append(box('plate', (2.0, 1.1, .14), 'Harbor_IronWet', (0, 0, .07), bv=.05))
    for x in (-.55, .55):
        prof = [(.0, .14), (.36, .14), (.36, .2), (.3, .26), (.26, .5), (.24, .78), (.27, .88), (.4, .95), (.42, 1.06), (.36, 1.16), (.2, 1.2), (0, 1.2)]
        P.append(lathe('post', prof, 'Harbor_AnchorIron', (x, 0, 0), n=28, angle=35))
        P.append(torus('band', .26, .03, 'Harbor_Rust', loc=(x, 0, .52), n=24, k=6))
    for x in (-.85, -.25, .25, .85):
        for y in (-.4, .4): P.append(stud('bolt', .05, .05, 'Harbor_Rust', (x, y, .14), n=6))
    # figure-eight rope round both posts (two turns)
    def eight(z, rp):
        pts = []
        for i in range(17):
            th = math.radians(120 - 240 * i / 16); pts.append((.55 + rp * math.cos(th), rp * math.sin(th), z + .05 * i / 16))
        for i in range(17):
            th = math.radians(60 + 240 * i / 16); pts.append((-.55 + rp * math.cos(th), rp * math.sin(th), z + .1 + .05 * i / 16))
        return pts
    P.append(rope('eight', eight(.5, .3) + eight(.68, .31)[:-5], .07, n=9))
    for x in (-.55, .55): P.append(cyl('cap', .41, .05, 'Harbor_Whitewash', (x, 0, 1.08), n=28, bv=.015))
    # rope runs down to a coil on the plate
    P.append(rope('run', [(.79, .27, .78), (.95, .45, .5), (1.05, .6, .25), (.85, .8, .14)], .065))
    P.append(coil('coil', .32, .06, 2.2, loc=(1.05, .62, .02), shrink=.4, rise=.0))
    P.append(coil('coil2', .32, .06, 1.4, loc=(1.05, .62, .1), shrink=.25, rise=.0))
    return [finish(P, 'mooring_post')]


# ---------------------------------------------------------------- buoys

def build_buoy_a():
    P = []
    # hull: counterweight cone + drum with red/white bands
    P.append(lathe('keel', [(0, 0), (.25, 0), (.32, .08), (.7, .32), (.9, .38), (0, .38)], 'Harbor_IronWet', n=40, angle=30))
    bands = ['Harbor_PaintRed', 'Harbor_Whitewash', 'Harbor_PaintRed']
    zs = [.38, .58, .78, 1.0]
    for i, m in enumerate(bands):
        r0 = .95 - .04 * i; r1 = .95 - .04 * (i + 1)
        P.append(lathe('band', [(0, zs[i]), (r0, zs[i]), (r1, zs[i + 1]), (0, zs[i + 1])], m, n=40, angle=30))
    P.append(torus('fender', .97, .08, 'Harbor_Tar', loc=(0, 0, .48), n=48, k=10))
    P.append(cyl('deck', .9, .08, 'Harbor_IronWet', (0, 0, 1.04), n=40, bv=.025))
    P += bolts_ring(.8, 1.08, 16, 'Harbor_Rust', r=.035, normal_out=False)
    # cage: 4 legs, two rings, topmark cross and lamp
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        P.append(tube('leg', [(.68 * math.cos(a), .68 * math.sin(a), 1.08), (.28 * math.cos(a), .28 * math.sin(a), 1.82)], .045, 'Harbor_Whitewash', n=8))
    P.append(torus('r1', .5, .035, 'Harbor_PaintRed', loc=(0, 0, 1.42), n=32, k=6))
    P.append(torus('r2', .29, .04, 'Harbor_PaintRed', loc=(0, 0, 1.82), n=28, k=6))
    P.append(cyl('topdeck', .34, .06, 'Harbor_IronWet', (0, 0, 1.86), n=24, bv=.02))
    P.append(lathe('lamp', [(0, 1.89), (.12, 1.89), (.12, 1.92), (.1, 1.95), (.1, 2.08), (0, 2.12)], 'Glow_Coral', n=16))
    P.append(cyl('lampcap', .13, .04, 'Brass', (0, 0, 2.1), n=16, bv=.012))
    # lifting eyes + chain stub
    for a in (0, math.pi):
        P.append(torus('eye', .07, .02, 'Harbor_Rust', loc=(.84 * math.cos(a), .84 * math.sin(a), 1.13), rot=(90, 0, math.degrees(a) + 90), n=12, k=6))
    P.append(torus('ring', .12, .035, 'Harbor_Rust', loc=(0, 0, -.02), rot=(90, 0, 0), n=14, k=6))
    P.append(label('7', .32, 'Harbor_Whitewash', (0, -.93, .79), (90, 0, 0), depth=.03))
    P.append(label('7', .32, 'Harbor_Whitewash', (0, .93, .79), (90, 0, 180), depth=.03))
    P += barnacles([(Vector((.74 * math.cos(a), .74 * math.sin(a), .3)), (math.cos(a), math.sin(a), -.6)) for a in [i * .7 for i in range(9)]], seed=2, r=.05)
    return [finish(P, 'buoy_a')]


def build_buoy_b():
    P = []
    P.append(lathe('keel', [(0, 0), (.3, 0), (.38, .1), (.85, .38), (1.05, .45), (0, .45)], 'Harbor_IronWet', n=40, angle=30))
    P.append(lathe('body', [(0, .45), (1.08, .45), (1.08, .85), (1.0, .95), (0, .95)], 'Harbor_PaintTeal', n=40, angle=30))
    P.append(lathe('stripe', [(0, .58), (1.095, .58), (1.095, .72), (0, .72)], 'Harbor_PaintYellow', n=40, angle=30))
    P.append(torus('fender', 1.1, .07, 'Harbor_Tar', loc=(0, 0, .48), n=48, k=10))
    P.append(cyl('deck', 1.0, .07, 'Harbor_IronWet', (0, 0, .98), n=40, bv=.02))
    P += bolts_ring(.92, 1.02, 18, 'Harbor_Rust', r=.035, normal_out=False)
    # tapered tower frame (4 legs) with cross braces
    top = 2.25; rb = .78; rt = .42
    legs = []
    for k in range(4):
        a = math.pi / 4 + k * math.pi / 2
        p0 = (rb * math.cos(a), rb * math.sin(a), 1.0); p1 = (rt * math.cos(a), rt * math.sin(a), top)
        legs.append((p0, p1)); P.append(tube('leg', [p0, p1], .055, 'Harbor_PaintTeal', n=8))
    for k in range(4):
        a, b = legs[k], legs[(k + 1) % 4]
        for f in (.08, .55):
            pa = Vector(a[0]).lerp(Vector(a[1]), f); pb = Vector(b[0]).lerp(Vector(b[1]), f)
            P.append(tube('rail', [tuple(pa), tuple(pb)], .035, 'Harbor_PaintYellow', n=6))
        pa = Vector(a[0]).lerp(Vector(a[1]), .08); pb = Vector(b[0]).lerp(Vector(b[1]), .55)
        P.append(tube('x', [tuple(pa), tuple(pb)], .028, 'Harbor_PaintTeal', n=6))
    # platform on top (standable), lamp housing
    P.append(cyl('plat', .62, .1, 'Harbor_IronWet', (0, 0, top + .05), n=28, bv=.03))
    P.append(torus('platrim', .62, .04, 'Harbor_PaintYellow', loc=(0, 0, top + .1), n=32, k=6))
    P.append(lathe('lamp', [(0, top + .1), (.14, top + .1), (.14, top + .14), (.11, top + .17), (.11, top + .32), (0, top + .36)], 'Glow_Mint', n=16))
    P.append(cyl('lampcap', .15, .04, 'Brass', (0, 0, top + .34), n=16, bv=.012))
    # the bell (hanging from the platform underside)
    bz = top - .08
    P.append(cyl('hanger', .04, .2, 'Harbor_IronWet', (0, 0, bz - .05), n=8))
    P.append(lathe('bell', [(0, bz - .1), (.12, bz - .12), (.2, bz - .22), (.24, bz - .45), (.33, bz - .66), (.38, bz - .72), (.36, bz - .75), (.28, bz - .7), (.2, bz - .45), (.15, bz - .25), (.0, bz - .2)], 'Bronze', n=28, angle=50))
    # clappers on short chains outside
    for k in range(4):
        a = k * math.pi / 2
        p = Vector((.38 * math.cos(a), .38 * math.sin(a), bz - .55))
        P.append(tube('chain', [(.3 * math.cos(a), .3 * math.sin(a), bz - .05), tuple(p)], .015, 'Harbor_IronWet', n=5))
        P.append(sphere('clap', .06, 'Harbor_IronWet', tuple(p), u=10, v=6))
    P.append(label('BELL', .22, 'Harbor_Whitewash', (0, -1.09, .79), (90, 0, 0), depth=.03))
    P += barnacles([(Vector((.85 * math.cos(a), .85 * math.sin(a), .36)), (math.cos(a), math.sin(a), -.5)) for a in [i * .55 for i in range(11)]], seed=4, r=.055)
    for i in range(5):
        a = i * 1.3
        P.append(seaweed('weed', (.5 * math.cos(a), .5 * math.sin(a), .25), .55, seed=i))
    return [finish(P, 'buoy_b')]


# ---------------------------------------------------------------- anchor

def build_anchor():
    P = []; IR = 'Harbor_AnchorIron'
    # Laid along X: ring end at +X, crown at -X (raised on the lower fluke). Arms in the XZ plane, wooden stock across Y on the ground.
    zc = 2.45; crown = Vector((-2.45, 0, zc)); send = Vector((2.25, 0, 1.0))
    n = 12
    P.append(tube('shank', [tuple(crown.lerp(send, i / n)) for i in range(n + 1)], .3, IR, n=12, radii=[.36 - .1 * i / n for i in range(n + 1)]))
    P.append(sphere('crown', .5, IR, tuple(crown), (1.05, .85, 1.0), u=20, v=12))
    Ra = 2.0; C = crown + Vector((Ra, 0, 0))
    def arm(sign):
        pts, rad = [], []
        for i in range(13):
            a = math.pi + sign * math.radians(4 + 72 * i / 12)
            pts.append((C.x + Ra * math.cos(a), 0, C.z + Ra * math.sin(a))); rad.append(.36 - .16 * i / 12)
        return pts, rad
    for sign in (1, -1):
        pts, rad = arm(sign)
        P.append(tube('arm', pts, .3, IR, n=12, radii=rad))
        tip = Vector(pts[-1]); d = (tip - Vector(pts[-3])).normalized()
        out = Vector((0, 1, 0)); nrm = d.cross(out).normalized()
        o = prism('fluke', [(-.8, -.25), (0, -.85), (.8, -.25), (.72, .5), (0, 1.2), (-.72, .5)], .2, IR, bv=.06)
        M = Matrix(((out.x, nrm.x, d.x, 0), (out.y, nrm.y, d.y, 0), (out.z, nrm.z, d.z, 0), (0, 0, 0, 1)))
        o.data.transform(Matrix.Translation(tip - d * .65) @ M); o.data.update(); P.append(o)
        P.append(sphere('bill', .16, IR, tuple(tip + d * .55), u=10, v=8))
        # rust streaks on the palms
        r = prism('rust', [(-.45, -.1), (0, -.5), (.45, -.1), (0, .7)], .21, 'Harbor_Rust', bv=.03)
        r.data.transform(Matrix.Translation(tip - d * .65) @ M); r.data.update(); P.append(r)
    for f in (.15, .5, .85):
        p = crown.lerp(send, f); P.append(torus('rb', .33 - .08 * f, .05, 'Harbor_Rust', tuple(p), (0, 90 - 7, 0), n=18, k=6))
    # barnacles + weed on the crown and lower arm
    pts = []
    for i in range(22):
        a = math.pi * 1.05 + i * .055; pts.append((Vector((C.x + (Ra + .3) * math.cos(a), random.uniform(-.2, .2), C.z + (Ra + .3) * math.sin(a))), (math.cos(a), random.uniform(-.5, .5), math.sin(a))))
    P += barnacles(pts, seed=3, r=.09)
    for i in range(5): P.append(seaweed('weed', (-2.2 + i * .55, .2 * (-1) ** i, zc - .25 - i * .25), .9, r=.07, seed=i + 2))
    # wooden stock with iron bands across Y, resting on the ground; collar + ring
    sx = 2.05
    st = box('stock', (.62, 5.4, .62), 'Harbor_WoodWet', (sx, 0, .31), bv=.09); jitter(st, .03, 5, 2); P.append(st)
    for y in (-2.25, -1.35, -.45, .45, 1.35, 2.25):
        P.append(box('sband', (.68, .16, .68), 'Harbor_Rust', (sx, y, .31), bv=.05))
        for zz in (.14, .48): P.append(stud('rv', .04, .035, 'Harbor_AnchorIron', (sx - .34, y, zz), (-1, 0, 0), n=6))
    for y in (-2.72, 2.72): P.append(sphere('knob', .24, 'Harbor_Rust', (sx, y, .31), (1, .5, 1), u=12, v=8))
    P.append(box('collar', (.42, .72, .62), IR, (sx, 0, .9), bv=.08))
    P.append(torus('ring', .62, .13, 'Harbor_Rust', loc=(2.95, 0, 1.05), rot=(90, 0, 0), n=32, k=10))
    P.append(rope('hawser', [(2.95, 0, 1.7), (3.35, -.2, 1.35), (3.55, -.4, .75), (3.45, -.95, .16), (2.75, -1.55, .14), (1.4, -1.7, .14), (.6, -1.3, .14)], .1))
    o = finish(P, 'anchor')
    lo, hi = bbox([o]); xform(o, (-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z))
    return [o]


# ---------------------------------------------------------------- pier & lighthouse

def pier(L, W, z_top, post_len, seed=0, loose=True, detail=True):
    rr = random.Random(seed); P = []
    pw = .26; n = int(L / pw)
    for i in range(n):
        x = -L / 2 + pw * (i + .5)
        if loose and i in (3, n - 5): continue  # gaps
        lw = W + rr.uniform(-.08, .1); yo = rr.uniform(-.06, .06)
        m = rr.choice(['Harbor_Driftwood', 'Harbor_WoodDeck', 'Harbor_Driftwood', 'Wood_Oak'])
        o = box('plank', (pw - .03, lw, .1), m, (x, yo, z_top - .05), (rr.uniform(-1, 1), 0, rr.uniform(-1.2, 1.2)), bv=.025, seg=2)
        P.append(o)
        for y in ((-W / 2 + .2, W / 2 - .2) if detail else ()):
            for dx in (-.06, .06): P.append(stud('nail', .018, .012, 'Harbor_IronWet', (x + dx, y + yo, z_top), n=5))
    for y in (-W / 2 + .2, W / 2 - .2):
        P.append(box('stringer', (L - .1, .2, .3), 'Harbor_WoodWet', (0, y, z_top - .25), bv=.03))
    for x in (-L / 2 + .45, L / 2 - .45):
        P.append(box('cap', (.25, W + .2, .25), 'Harbor_WoodWet', (x, 0, z_top - .52), bv=.03))
    for x in (-L / 2 + .45, L / 2 - .45):
        for y in (-W / 2 + .2, W / 2 - .2):
            P.append(cyl('post', .17, post_len, 'Harbor_WoodWet', (x, y, z_top - .4 - post_len / 2), n=14, bv=.03))
            P.append(cyl('tar', .175, post_len * .4, 'Harbor_Tar', (x, y, z_top - .4 - post_len * .8), n=14, bv=.0))
            P.append(cyl('ptop', .18, .06, 'Harbor_Rust', (x, y, z_top - .45), n=14, bv=.01))
            if detail: P += barnacles([(Vector((x + .18 * math.cos(a), y + .18 * math.sin(a), z_top - .4 - post_len * rr.uniform(.6, .95))), (math.cos(a), math.sin(a), 0)) for a in [rr.uniform(0, 6.3) for _ in range(5)]], seed=int(x * 10 + y), r=.045)
            P.append(seaweed('weed', (x + .12, y - .1, z_top - .4 - post_len * .7), .5, seed=int(abs(x) * 7 + y)))
    # cross bracing between posts on long sides
    for y in (-W / 2 + .2, W / 2 - .2):
        a = (-L / 2 + .45, y, z_top - .6); b = (L / 2 - .45, y, z_top - .4 - post_len * .6)
        P.append(box('brace', ((Vector(b) - Vector(a)).length, .1, .18), 'Harbor_WoodWet', tuple((Vector(a) + Vector(b)) / 2), (0, math.degrees(math.atan2(a[2] - b[2], b[0] - a[0])), 0), bv=.02))
    return P


def build_pier_plank():
    PL = 3.0
    P = pier(6, 2, PL, 2.6, seed=7)
    # loose planks: one hanging off the end on a rope, one lifted up
    o = box('loose', (.24, 2.05, .1), 'Harbor_Driftwood', (0, 0, 0), bv=.025); xform(o, (-6 / 2 + .26 * 3.5, .45, PL - .35), (18, 0, 0)); P.append(o)
    o = box('loose', (.24, 1.9, .1), 'Harbor_WoodDeck', (0, 0, 0), bv=.025); xform(o, (6 / 2 + .25, .1, PL - .7), (0, 58, 6)); P.append(o)
    P.append(rope('hang', [(2.9, .4, PL - .05), (3.15, .35, PL - .35), (3.28, .3, PL - .5)], .035))
    # cleat, rope coil, little lantern post, bucket
    P.append(box('cleatb', (.5, .12, .08), 'Harbor_IronWet', (1.8, -.8, PL + .04), bv=.03))
    P.append(box('cleat', (.7, .1, .08), 'Harbor_IronWet', (1.8, -.8, PL + .16), bv=.04))
    P.append(coil('coil', .38, .055, 3, loc=(-1.9, .45, PL), shrink=.35, rise=.06))
    P.append(cyl('lpost', .08, 1.6, 'Harbor_WoodWet', (2.7, .85, PL + .8), n=10, bv=.02))
    P.append(tube('arm', [(2.7, .85, PL + 1.55), (2.7, .6, PL + 1.62), (2.7, .4, PL + 1.55)], .03, 'Harbor_IronWet', n=6))
    P.append(cyl('lcap', .14, .1, 'Brass', (2.7, .4, PL + 1.42), n=10, bv=.02, r2=.06))
    P.append(cyl('lglass', .1, .22, 'Glow_Warm', (2.7, .4, PL + 1.25), n=10, bv=0))
    P.append(cyl('lbase', .12, .05, 'Brass', (2.7, .4, PL + 1.12), n=10, bv=.01))
    P.append(cyl('bucket', .22, .36, 'Harbor_PaintBlue', (-.9, -.55, PL + .18), n=16, bv=.02, r2=.26))
    P.append(torus('bh', .25, .018, 'Harbor_IronWet', (-.9, -.55, PL + .33), n=16, k=5))
    o = finish(P, 'pier_plank'); lo, hi = bbox([o]); xform(o, (0, 0, -lo.z))
    return [o]


def build_lighthouse_base():
    P = []
    R0, R1 = 3.7, 3.3     # tower outer radius at base and at 9 m
    Rz = lambda z: R0 + (R1 - R0) * z / 9
    Z0 = .7; CH = .64; FL = Z0 + CH * 10   # floor at 7.1
    door_a = -math.pi / 2; door_hw = .34
    wins = [(math.radians(-20), 3.4), (math.radians(150), 4.6), (math.radians(60), 2.4), (math.radians(-145), 5.6)]
    # mortar core
    P.append(lathe('core', [(0, Z0), (Rz(Z0) - .06, Z0), (Rz(FL) - .06, FL - .2), (0, FL - .2)], 'Harbor_Mortar', n=48))
    # plinth: big stone ring + rubble boulders
    nb = 22
    for i in range(nb):
        a0 = 2 * math.pi * i / nb + .01; a1 = 2 * math.pi * (i + 1) / nb - .01
        o = sector('plinth', 0 if False else 2.6, 4.6, a0, a1, 0, Z0, 'Harbor_GraniteDark', bv=.06, seg=1); jitter(o, .04, i, 1.5); P.append(o)
    P.append(cyl('plinthfill', 2.7, Z0 - .02, 'Harbor_GraniteDark', (0, 0, Z0 / 2), n=24, bv=0))
    rr = random.Random(5)
    for i in range(16):
        a = 2 * math.pi * i / 16 + rr.uniform(-.1, .1)
        if abs(math.atan2(math.sin(a - door_a), math.cos(a - door_a))) < .5: continue
        if abs(math.atan2(math.sin(a - math.radians(-40)), math.cos(a - math.radians(-40)))) < .35: continue
        rad = rr.uniform(.45, .75); d = 4.65 + rr.uniform(-.1, .2)
        o = sphere('rock', rad, rr.choice(['Harbor_GraniteDark', 'Harbor_Granite']), (d * math.cos(a), d * math.sin(a), rad * .45), (1.3, 1.0, .8), (0, 0, math.degrees(a)), u=12, v=8)
        jitter(o, .12, i, 1.6); P.append(o)
    # tower courses
    blocks = 0
    def htop(a):
        v = .6 * math.sin(a - .9) + .35 * math.sin(4 * a + 2.0) + .25 * math.sin(9 * a)
        return FL + max(0, (v + .3)) * 2.9
    for k in range(15):
        z0 = Z0 + k * CH; z1 = z0 + CH - .03
        nblk = 20; off = (k % 2) * .5
        for i in range(nblk):
            a0 = 2 * math.pi * (i + off) / nblk + .012; a1 = 2 * math.pi * (i + 1 + off) / nblk - .012
            ac = (a0 + a1) / 2
            if z0 >= FL - .01 and htop(ac) < z1: continue
            dd = abs(math.atan2(math.sin(ac - door_a), math.cos(ac - door_a)))
            if dd < door_hw and z0 < Z0 + 2.9: continue
            skip = False
            for wa, wz in wins:
                if abs(math.atan2(math.sin(ac - wa), math.cos(ac - wa))) < .14 and wz - .7 < z0 + CH / 2 < wz + .75: skip = True
            if skip: continue
            if z0 < 2.6: m = 'Harbor_GraniteDark' if k == 0 else 'Harbor_Granite'
            elif 5.1 < z0 < 6.4: m = 'Harbor_PaintRed'
            else: m = 'Harbor_Whitewash'
            if m != 'Harbor_GraniteDark' and rr.random() < .1: m = 'Harbor_Granite'
            ro = Rz(z0) + rr.uniform(-.02, .04); ri = ro - (.55 if z0 >= FL - CH else .3)
            top = z1
            if z0 >= FL - .01 and htop(ac) < z1 + CH: top = z1 - rr.uniform(0, .2)
            o = sector('blk', ri, ro, a0, a1, z0, top, m, n=2, bv=.045, seg=1)
            if z0 >= FL - .01: jitter(o, .05, i + k * 40, 1.3)
            P.append(o); blocks += 1
    # broken rubble on the top edge
    for i in range(7):
        a = rr.uniform(0, 6.28); r = Rz(FL) - .3
        o = box('rub', (rr.uniform(.4, .7), rr.uniform(.3, .5), rr.uniform(.25, .4)), 'Harbor_Whitewash', (r * math.cos(a), r * math.sin(a), htop(a) + .1), (rr.uniform(-20, 20), rr.uniform(-20, 20), math.degrees(a)), bv=.05)
        if htop(a) > FL + .3: P.append(o)
        else: bpy.data.objects.remove(o)
    # interior plank floor and outer walkway ring (wooden)
    Ri = Rz(FL) - .5
    P += disc_planks(Ri + .02, 14, .14, 'Harbor_WoodDeck', FL - .14, mats=['Harbor_WoodDeck', 'Harbor_Driftwood', 'Wood_Oak'], gap=.03)
    Rw0 = Rz(FL) + .02; Rw1 = Rw0 + 1.15; nw = 48
    for i in range(nw):
        a0 = 2 * math.pi * i / nw; a1 = 2 * math.pi * (i + 1) / nw - .012
        if i in (9, 29): continue
        m = rr.choice(['Harbor_WoodDeck', 'Harbor_Driftwood', 'Wood_Oak'])
        o = sector('walk', Rw0, Rw1 + rr.uniform(-.05, .05), a0, a1, FL - .16, FL - .02, m, n=2, bv=.025, seg=1); P.append(o)
    P.append(torus('rim', Rw1 + .05, .09, 'Harbor_WoodWet', loc=(0, 0, FL - .1), n=64, k=6))
    P.append(torus('rim2', Rw0 + .35, .08, 'Harbor_WoodWet', loc=(0, 0, FL - .24), n=64, k=6))
    # iron brackets under the walkway
    for i in range(12):
        a = 2 * math.pi * (i + .5) / 12
        c, s = math.cos(a), math.sin(a)
        P.append(tube('brk', [(Rz(FL - 1.6) * c, Rz(FL - 1.6) * s, FL - 1.6), ((Rw1 - .15) * c, (Rw1 - .15) * s, FL - .2)], .07, 'Harbor_IronWet', n=8))
        P.append(tube('brk2', [((Rw0 - .05) * c, (Rw0 - .05) * s, FL - .22), ((Rw1 - .1) * c, (Rw1 - .1) * s, FL - .22)], .06, 'Harbor_IronWet', n=8))
    # rope railing posts (with gaps)
    posts = []
    for i in range(24):
        if i in (3, 4, 11, 17, 18): continue
        a = 2 * math.pi * i / 24; c, s = math.cos(a), math.sin(a)
        p = ((Rw1 - .12) * c, (Rw1 - .12) * s); posts.append((i, p))
        P.append(cyl('rp', .07, 1.0, 'Harbor_WoodWet', (p[0], p[1], FL + .48), n=10, bv=.02, seg=1))
        P.append(sphere('rpk', .09, 'Brass', (p[0], p[1], FL + 1.0), u=8, v=5))
    for (i, p), (j, q) in zip(posts, posts[1:] + posts[:1]):
        if (j - i) % 24 != 1: continue
        mid = ((p[0] + q[0]) / 2, (p[1] + q[1]) / 2)
        P.append(rope('rail', [(p[0], p[1], FL + .9), (mid[0] * 1.0, mid[1] * 1.0, FL + .74), (q[0], q[1], FL + .9)], .04))
    # door: stone arch frame + plank door with iron straps + steps
    dc = Vector((math.cos(door_a), math.sin(door_a), 0)); rd = Rz(Z0)
    for i in range(9):
        a = math.pi * i / 8; r = .95
        p = dc * (rd + .05) + Vector((r * math.cos(a), 0, Z0 + 2.0 + r * .8 * math.sin(a)))
        P.append(box('vous', (.38, .55, .34), 'Harbor_Granite', tuple(p), (0, -math.degrees(a) + 90, 0), bv=.05, seg=1))
    for sx in (-1, 1):
        for j in range(4):
            P.append(box('jamb', (.4, .55, .48), 'Harbor_Granite', (sx * 1.0, dc.y * (rd + .05), Z0 + .25 + j * .5), bv=.05, seg=1))
    door = []
    for j in range(6):
        door.append(box('dp', (.29, .12, 2.6), ['Harbor_PaintBlue', 'Harbor_PaintTeal'][j % 2] if j != 4 else 'Harbor_PaintBlue', (-.75 + .3 * j, dc.y * (rd - .15), Z0 + 1.3), bv=.03, seg=1))
    for z in (.5, 1.9):
        door.append(box('strap', (1.75, .05, .12), 'Harbor_IronWet', (0, dc.y * (rd - .07), Z0 + z), bv=.02, seg=1))
        for x in (-.7, -.35, 0, .35, .7): door.append(stud('dn', .035, .03, 'Harbor_Rust', (x, dc.y * (rd - .04), Z0 + z), (0, -1, 0), n=6))
    door.append(torus('knock', .12, .025, 'Brass', (.45, dc.y * (rd - .02), Z0 + 1.25), (90, 0, 0), n=14, k=6))
    # door arch head (fill)
    head = prism('dhead', [(-.9 + 1.8 * i / 10, 0) for i in range(11)][::-1] + [(.9 * math.cos(math.pi * i / 10), .75 * math.sin(math.pi * i / 10)) for i in range(11)], .12, 'Harbor_PaintBlue', bv=.02, seg=1)
    xform(head, (0, dc.y * (rd - .15), Z0 + 2.58)); door.append(head)
    P += door
    for j in range(3):
        P.append(box('step', (2.2 - j * .2, .55, .25), 'Harbor_Granite', (0, dc.y * (4.75 + .5 - j * .5), .12 + j * .25 + (Z0 - .75) * 0), bv=.04, seg=1))
    # windows: stone frame + glowing pane + sill
    for wa, wz in wins:
        c = Vector((math.cos(wa), math.sin(wa), 0)); r = Rz(wz)
        rot = (90, 0, math.degrees(wa) + 90)
        f = prism('wfr', rrect(.9, 1.4, .42, 5), .4, 'Harbor_Granite', bv=.04, seg=1, holes=[rrect(.6, 1.1, .29, 5)])
        xform(f, (0, 0, 0), (0, 0, 0)); f.data.transform(Matrix.Translation(c * (r + .02) + Vector((0, 0, wz))) @ Matrix.Rotation(wa + math.pi / 2, 4, 'Z')); P.append(f)
        g = prism('wgl', rrect(.62, 1.12, .3, 6), .1, 'Harbor_Window', bv=0)
        g.data.transform(Matrix.Translation(c * (r - .12) + Vector((0, 0, wz))) @ Matrix.Rotation(wa + math.pi / 2, 4, 'Z')); P.append(g)
        mul = box('mull', (.05, .1, 1.1), 'Harbor_WoodWet', (0, 0, 0), bv=.01, seg=1); mul.data.transform(Matrix.Translation(c * (r - .05) + Vector((0, 0, wz))) @ Matrix.Rotation(wa + math.pi / 2, 4, 'Z')); P.append(mul)
        mul = box('mull', (.6, .1, .05), 'Harbor_WoodWet', (0, 0, 0), bv=.01, seg=1); mul.data.transform(Matrix.Translation(c * (r - .05) + Vector((0, 0, wz))) @ Matrix.Rotation(wa + math.pi / 2, 4, 'Z')); P.append(mul)
        s = box('sill', (1.1, .5, .14), 'Harbor_Granite', (0, 0, 0), bv=.04, seg=1); s.data.transform(Matrix.Translation(c * (r + .12) + Vector((0, 0, wz - .76))) @ Matrix.Rotation(wa + math.pi / 2, 4, 'Z')); P.append(s)
    # the dock at the base (front-right), a bollard, ladder, lantern
    dock_a = math.radians(-40)
    D = pier(3.2, 1.6, Z0 + .05, .9, seed=2, loose=False, detail=False)
    M = Matrix.Translation((6.0 * math.cos(dock_a), 6.0 * math.sin(dock_a), 0)) @ Matrix.Rotation(dock_a, 4, 'Z')
    for o in D: o.data.transform(M); o.data.update()
    P += D
    bp = M @ Vector((1.2, .5, Z0 + .05))
    P.append(lathe('bollard', [(0, 0), (.2, 0), (.16, .1), (.14, .4), (.22, .48), (.2, .56), (0, .58)], 'Harbor_IronWet', tuple(bp), n=16))
    P.append(coil('dcoil', .3, .05, 2.5, loc=tuple(M @ Vector((.4, -.3, Z0 + .05))), shrink=.4, rise=.05))
    for o in [box('crate', (.7, .7, .7), 'Harbor_PaintTeal', (0, 0, 0), bv=.04, seg=1)]:
        o.data.transform(Matrix.Translation(M @ Vector((-.5, .35, Z0 + .4))) @ Matrix.Rotation(dock_a + .3, 4, 'Z')); P.append(o)
    # moss at the waterline
    for i in range(8):
        a = rr.uniform(0, 6.28)
        o = sphere('moss', rr.uniform(.4, .7), 'Harbor_Moss', ((Rz(.8) + .05) * math.cos(a), (Rz(.8) + .05) * math.sin(a), Z0 + .1), (1.4, .5, .35), (0, 0, math.degrees(a) + 90), u=10, v=6)
        P.append(o)
    # wreck of the lantern room: bent iron glazing bars, a fallen copper dome shard and a cracked lens
    for i, a in enumerate((math.radians(100), math.radians(118), math.radians(300))):
        base = Vector(((Rz(FL) - .25) * math.cos(a), (Rz(FL) - .25) * math.sin(a), htop(a) - .1))
        lean = Vector((math.cos(a + .6), math.sin(a + .6), 0)) * (.6 + .3 * i)
        pts = [base, base + Vector((0, 0, 1.0)), base + Vector((0, 0, 1.8)) + lean * .5, base + Vector((0, 0, 2.2)) + lean]
        P.append(tube('bar', [tuple(p) for p in pts], .07, 'Harbor_AnchorIron', n=8, smooth_pts=4))
    P.append(tube('hbar', [tuple(Vector(((Rz(FL) - .25) * math.cos(a), (Rz(FL) - .25) * math.sin(a), htop(a) + .95))) for a in (math.radians(96), math.radians(108), math.radians(122))], .06, 'Harbor_AnchorIron', n=8))
    dome = lathe('dome', [(0, 1.5), (.6, 1.4), (1.1, 1.05), (1.35, .55), (1.42, 0), (1.32, 0), (1.25, .5), (1.0, .98), (.55, 1.3), (0, 1.38)], 'Harbor_Copper', n=24)
    cut = box('cut', (4, 4, 4), 'Harbor_Copper', (2.2, 0, 0), bv=0); boolean(dome, cut)
    xform(dome, (-1.2, -1.1, FL + .45), (0, -62, 35)); P.append(dome)
    P.append(sphere('vent', .25, 'Brass', tuple(Vector((-1.2, -1.1, FL + .45))), u=10, v=6))
    lens = lathe('lens', [(0, 0), (.75, 0), (.8, .1), (.7, .2), (.72, .35), (.6, .45), (.62, .6), (.45, .7), (.4, .85), (0, .9)], 'Glass', n=20)
    cut = box('cut', (3, 3, 3), 'Glass', (0, 1.5, 0), bv=0); boolean(lens, cut)
    xform(lens, (1.2, .9, FL), (0, 0, 40)); P.append(lens)
    for z in (.02, .3, .6): P.append(torus('lr', .76 - z * .4, .04, 'Brass', (1.2, .9, FL + z), n=20, k=5))
    print('lighthouse blocks', blocks)
    return [finish(P, 'lighthouse_base')]


# ---------------------------------------------------------------- rowboats

def hull_pt(s, t, L, B, D):
    """s in [-1 (bow), 1 (stern)], t in [0 keel, 1 gunwale]. Returns (halfwidth, y, z)."""
    if s < 0: b = B / 2 * max(0, (1 - s * s)) ** .55
    else: b = B / 2 * (1 - .55 * s * s)
    zk = .06 + .22 * max(0, -s) ** 3 + .1 * max(0, s) ** 3
    zs = D + .2 * s * s + .1 * max(0, -s) ** 2
    th = t * math.pi / 2
    hw = b * math.sin(th) ** .55
    z = zk + (zs - zk) * (1 - math.cos(th)) ** 1.05
    return hw, s * L / 2, z


def rowboat(paint, top, rail, inside='Harbor_WoodDeck', seed=0, name='rowboat', ns_=5, oar_out=False):
    L, B, D = 5.5, 1.8, .82; P = []
    S = [-.985 + 1.985 * (i / 26) ** 1.0 for i in range(27)]
    def sec(s, t, off):
        hw, y, z = hull_pt(s, t, L, B, D)
        e = .002
        h2, _, z2 = hull_pt(s, min(1, t + e), L, B, D); h1, _, z1 = hull_pt(s, max(0, t - e), L, B, D)
        tx, tz = h2 - h1, z2 - z1; ln = math.hypot(tx, tz) or 1; nx, nz = tz / ln, -tx / ln
        return hw + nx * off, y, z + nz * off
    # clinker strakes (each overlaps the one below)
    for side in (-1, 1):
        for k in range(ns_):
            t0 = k / ns_ - (.03 if k else 0); t1 = (k + 1) / ns_
            rings = []
            for s in S:
                pts = []; T = [t0 + (t1 - t0) * j / 3 for j in range(4)]
                for j, t in enumerate(T):
                    u = j / 3; off = .05 * (1 - u) + .008
                    hw, y, z = sec(s, t, off); pts.append((side * hw, y, z))
                for t in T[::-1]:
                    hw, y, z = sec(s, t, -.035); pts.append((side * hw, y, z))
                rings.append(pts)
            m = top if k == ns_ - 1 else paint
            P.append(loft('strake', rings, m, angle=60))
    # inner shell (wood)
    rings = []
    for s in S:
        pts = []
        for j in range(13):
            t = 1 - j / 12; hw, y, z = sec(s, t, -.04); pts.append((-hw, y, z))
        for j in range(1, 13):
            t = j / 12; hw, y, z = sec(s, t, -.04); pts.append((hw, y, z))
        for j in range(12, -1, -1):
            t = j / 12; hw, y, z = sec(s, t, -.09); pts.append((hw, y, z))
        for j in range(1, 12):
            t = 1 - j / 12; hw, y, z = sec(s, t, -.09); pts.append((-hw, y, z))
        # ensure ring sizes equal: (13 + 12 + 13 + 11) = 49
        rings.append(pts)
    P.append(loft('inner', rings, inside, angle=60))
    # keel + stem + gunwales
    kp = [(0, s * L / 2, hull_pt(s, 0, L, B, D)[2] - .04) for s in S]
    P.append(tube('keel', kp, .07, 'Harbor_WoodWet', n=8))
    stem = [(0, -L / 2 * .985 - .02 + .03 * (1 - t), hull_pt(-.985, 0, L, B, D)[2] + (D + .32 - hull_pt(-.985, 0, L, B, D)[2]) * t) for t in [i / 6 for i in range(7)]]
    stem = [(0, -2.75 + .12 * (1 - t) ** 2 - .03, .3 + .85 * t) for t in [i / 6 for i in range(7)]]
    P.append(tube('stem', stem, .075, 'Harbor_WoodWet', n=8))
    for side in (-1, 1):
        gp = []
        for s in S:
            hw, y, z = sec(s, 1, .0); gp.append((side * hw, y, z + .02))
        P.append(tube('gunwale', gp, .06, rail, n=8))
    # transom
    tp = []
    for j in range(13):
        t = 1 - j / 12; hw, y, z = sec(S[-1], t, .02); tp.append((-hw, z))
    for j in range(1, 13):
        t = j / 12; hw, y, z = sec(S[-1], t, .02); tp.append((hw, z))
    tr = prism('transom', tp, .08, top, bv=.02); xform(tr, (0, L / 2 * S[-1] + .02, 0)); P.append(tr)
    # ribs (frames) inside
    for s in [-.7 + .14 * i for i in range(11)]:
        rp = []
        for j in range(11):
            t = 1 - j / 10; hw, y, z = sec(s, t, -.1); rp.append((-hw, y, z))
        for j in range(1, 11):
            t = j / 10; hw, y, z = sec(s, t, -.1); rp.append((hw, y, z))
        P.append(tube('rib', rp, .035, 'Harbor_WoodWet', n=6))
    # floorboards (flat standable)
    for s0, s1 in ((-.62, .78),):
        for i in range(5):
            x = -.42 + .21 * i
            P.append(box('floor', (.18, (s1 - s0) * L / 2, .04), 'Harbor_Driftwood', (x, (s0 + s1) / 2 * L / 2, .24), bv=.01))
    # thwarts
    for s in (-.5, .05, .62):
        hw, y, z = sec(s, .78, -.06)
        P.append(box('thwart', (2 * hw, .32, .07), 'Wood_Oak', (0, y, z), bv=.02))
        P.append(box('knee', (.08, .26, .35), 'Harbor_WoodWet', (0, y, z - .2), bv=.015))
    sw = sec(.9, .78, -.06); P.append(box('stern_seat', (2 * sw[0] * .95, .5, .07), 'Wood_Oak', (0, sw[1] - .05, sw[2] + .02), bv=.02))
    # oarlocks
    for side in (-1, 1):
        hw, y, z = sec(.05, 1, 0)
        P.append(cyl('olk', .035, .18, 'Brass', (side * hw, y + .25, z + .12), n=8))
        P.append(torus('olkr', .07, .02, 'Brass', (side * hw, y + .25, z + .2), (0, 90, 0), n=12, k=5))
    # oars
    def oar(p0, p1):
        p0, p1 = Vector(p0), Vector(p1); d = (p1 - p0).normalized(); out = []
        out.append(tube('shaft', [tuple(p0), tuple(p1 - d * .8)], .045, 'Harbor_Driftwood', n=8))
        bl = box('blade', (.22, .9, .03), top, (0, 0, 0), bv=.012)
        yaw = math.atan2(d.y, d.x) - math.pi / 2; pitch = math.asin(max(-1, min(1, d.z)))
        bl.data.transform(Matrix.Translation(p1 - d * .4) @ Matrix.Rotation(yaw, 4, 'Z') @ Matrix.Rotation(pitch, 4, 'X')); out.append(bl)
        out.append(tube('grip', [tuple(p0 - d * .2), tuple(p0)], .04, 'Harbor_WoodWet', n=8))
        return out
    if oar_out:
        P += oar((-.2, .2, .9), (2.6, .9, .55))
        P += oar((.3, -1.0, .92), (.55, 2.2, .7))
    else:
        P += oar((-.55, -1.6, .7), (.45, 1.9, .72))
        P += oar((.5, -1.5, .74), (-.3, 2.0, .76))
    # bow ring, bow name
    P.append(torus('bring', .08, .02, 'Brass', (0, -2.72, 1.0), (0, 90, 0), n=12, k=5))
    return P


def build_rowboat_a():
    P = rowboat('Harbor_PaintBlue', 'Harbor_PaintCream', 'Harbor_PaintRed', seed=1)
    P.append(coil('coil', .28, .045, 2.5, loc=(.15, 1.6, .26), shrink=.4, rise=.04))
    P.append(cyl('bucket', .17, .3, 'Harbor_PaintYellow', (-.35, -.9, .41), n=14, bv=.02, r2=.2))
    o = finish(P, 'rowboat_a'); lo, hi = bbox([o]); xform(o, (0, -(lo.y + hi.y) / 2, -lo.z)); return [o]


def build_rowboat_b():
    P = rowboat('Harbor_PaintRed', 'Harbor_Whitewash', 'Harbor_PaintTeal', seed=2, oar_out=True)
    P.append(box('crate', (.6, .5, .4), 'Harbor_Driftwood', (-.1, -1.2, .46), (0, 0, 12), bv=.03))
    P.append(sphere('flt', .2, 'Harbor_PaintYellow', (.3, 1.65, .45), (1, 1, 1.25), u=12, v=8))
    o = finish(P, 'rowboat_b'); lo, hi = bbox([o]); xform(o, (0, -(lo.y + hi.y) / 2, -lo.z)); return [o]


PROPS = [
    ('lighthouse_base', build_lighthouse_base, dict(dist=2.3, ao=1.6)),
    ('rowboat_a', build_rowboat_a, dict(dir=(1.2, -1.1, 1.0))),
    ('rowboat_b', build_rowboat_b, dict(dir=(1.2, -1.1, 1.0))),
    ('buoy_a', build_buoy_a, {}),
    ('buoy_b', build_buoy_b, {}),
    ('crate_a', build_crate_a, {}),
    ('crate_b', build_crate_b, {}),
    ('barrel', build_barrel, dict(ao=.6)),
    ('lobster_pot', build_lobster_pot, dict(ao=.6)),
    ('anchor', build_anchor, {}),
    ('pier_plank', build_pier_plank, {}),
    ('mooring_post', build_mooring_post, dict(ao=.6)),
    ('net_float', build_net_float, dict(ao=.5)),
]

if __name__ == '__main__':
    run_kit(SUB, PROPS, bg='#6F8494')
