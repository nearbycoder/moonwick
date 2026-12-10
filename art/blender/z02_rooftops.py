"""z02_rooftops: Washday Rooftops props (bright noon, terracotta, whitewash, zinc, cloth).
blender -b --factory-startup -P art/blender/z02_rooftops.py   (ONLY=chimney,basket to rebuild some)"""
import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from zkit_util import *

SUB = 'z02_rooftops'
_box = box
def box(name, size, m, loc=(0, 0, 0), rot=(0, 0, 0), bv=.01, seg=1):
    return _box(name, size, m, loc, rot, bv=bv, seg=seg)

TILE_MATS = ['Roof_Terracotta', 'Roof_Terracotta', 'Roof_TerracottaPale', 'Roof_TerracottaDark', 'Roof_Terracotta']


def label(text, size, m, loc, rot, depth=.012):
    cu = bpy.data.curves.new('txt', 'FONT'); cu.body = text; cu.size = size; cu.extrude = depth
    cu.align_x = 'CENTER'; cu.align_y = 'CENTER'; cu.resolution_u = 2
    t = bpy.data.objects.new('txt', cu); bpy.context.scene.collection.objects.link(t)
    dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(t.evaluated_get(dg)); bpy.data.objects.remove(t)
    o = link(me, 'label', m); xform(o, loc, rot); return smooth(o, 30)


def barrel_tile(L, r, m, t=.04, k=7, taper=.82, concave=False):
    """Half-barrel clay tile along +Y (0..L), arching up in +Z (or down if concave). Narrow at y=0 (upslope)."""
    rings = []
    for j, (y, s) in enumerate(((0, taper), (L * .5, (1 + taper) / 2), (L, 1.0))):
        rr = r * s; pts = []
        for i in range(k):
            a = math.pi * i / (k - 1); pts.append((rr * math.cos(a), y, rr * math.sin(a) * (-1 if concave else 1) + (rr if concave else 0)))
        for i in range(k - 1, -1, -1):
            a = math.pi * i / (k - 1); ri = rr - t; pts.append((ri * math.cos(a), y, ri * math.sin(a) * (-1 if concave else 1) + (rr if concave else 0)))
        rings.append(pts)
    return loft('tile', rings, m, angle=50)


def slope_frame(origin, down, up):
    down = Vector(down).normalized(); up = Vector(up).normalized(); x = down.cross(up).normalized()
    return Matrix(((x.x, down.x, up.x, origin[0]), (x.y, down.y, up.y, origin[1]), (x.z, down.z, up.z, origin[2]), (0, 0, 0, 1)))


def tile_slope(M, width, length, r=.2, tl=.62, rr=None, broken=None, x0=None):
    """Columns of overlapping barrel tiles on a slope frame M (local X across, Y downslope, Z out of slope).
    broken(xc) -> number of tiles to drop from the bottom of that column."""
    rr = rr or random.Random(1); out = []
    pitch = 2 * r + .03; ncol = int(width / pitch)
    xs = [(-width / 2 + pitch * (i + .5)) for i in range(ncol)]
    n = int(math.ceil(length / (tl * .8)))
    for xc in xs:
        drop = broken(xc) if broken else 0
        for j in range(n - drop):
            y = j * tl * .8
            o = barrel_tile(tl, r, rr.choice(TILE_MATS))
            # each tile sits slightly raised at its lower end (overlap) & tiny random yaw
            tilt = Matrix.Rotation(-math.radians(4.5), 4, 'X')
            o.data.transform(M @ Matrix.Translation((xc + rr.uniform(-.015, .015), y, .02)) @ tilt @ Matrix.Rotation(rr.uniform(-.02, .02), 4, 'Z'))
            o.data.update(); out.append(o)
    return out


def gable(Lx, Dy, eave_z, pitch_deg, broken_x=None, seed=0, overhang=.35, mats=('Roof_TerracottaDark',)):
    """Gabled roof, ridge along X. Returns (parts, ridge_z)."""
    rr = random.Random(seed); P = []
    p = math.radians(pitch_deg); half = Dy / 2
    ridge_z = eave_z + half * math.tan(p); slope_len = half / math.cos(p) + overhang
    for sy in (-1, 1):
        down = Vector((0, sy * math.cos(p), -math.sin(p))); up = Vector((0, sy * math.sin(p), math.cos(p)))
        origin = Vector((0, 0, ridge_z))
        M = slope_frame(origin, down, up)
        if sy == 1:  # keep handedness: flip X so columns line up both sides
            M = M @ Matrix.Diagonal((-1, 1, 1, 1))
        # deck slab (underlayer)
        slab = box('slab', (Lx, slope_len, .16), mats[0], (0, 0, 0), bv=.03)
        slab.data.transform(M @ Matrix.Translation((0, slope_len / 2, -.08))); slab.data.update()
        if broken_x is not None:
            for v in slab.data.vertices: pass
        P.append(slab)
        brk = None
        if broken_x is not None:
            def brk(xc, sy=sy):
                wx = xc * (-1 if sy == 1 else 1)
                return 0 if wx < broken_x else int(1 + (wx - broken_x) * 3.2 + rr.randrange(2))
        P += tile_slope(M, Lx - .1, slope_len - .1, rr=rr, broken=brk)
        # fascia board + zinc gutter along the eave
        e = M @ Vector((0, slope_len, -.1))
        P.append(box('fascia', (Lx, .08, .3), 'Wood_Walnut', tuple(e + Vector((0, 0, -.05))), bv=.02))
        P.append(xform(tube('gutter', [(-Lx / 2, 0, 0), (Lx / 2, 0, 0)], .14, 'Roof_Zinc', n=10), tuple(e + Vector((0, sy * .14, -.2)))))
    # ridge cap tiles
    n = max(2, round(Lx / .55)); sp = Lx / n
    for i in range(n):
        x = -Lx / 2 + sp * (i + .5)
        o = barrel_tile(.62, .3, rr.choice(TILE_MATS), t=.05, k=9)
        o.data.transform(Matrix.Translation((x, 0, ridge_z + .02)) @ Matrix.Rotation(math.radians(-90), 4, 'Z') @ Matrix.Translation((0, -.31, 0)) @ Matrix.Rotation(math.radians(-3), 4, 'X'))
        o.data.update(); P.append(o)
    P.append(box('mortar', (Lx - .1, .5, .22), 'Roof_TerracottaDark', (0, 0, ridge_z - .02), bv=.06))
    return P, ridge_z


def wall_box(w, d, h, z0=0, m='Roof_Whitewash', jag=None, seed=0):
    o = box('wall', (w, d, h), m, (0, 0, z0 + h / 2), bv=.06)
    return o


def shutter_window(w, h, loc, facing=-1, open_ang=70, colour='Roof_Shutter', frame='Roof_Whitewash', box_flowers=False):
    """Window in a wall plane facing -Y (facing=-1) at loc (centre of window on the wall surface)."""
    P = []; x0, y0, z0 = loc
    P.append(box('frame', (w + .24, .18, h + .24), 'Wood_Walnut', (x0, y0, z0), bv=.03))
    P.append(box('glass', (w, .2, h), 'Roof_Glass', (x0, y0 + .02, z0), bv=0))
    P.append(box('mul', (.06, .24, h), 'Roof_Whitewash', (x0, y0, z0), bv=.01))
    P.append(box('mul', (w, .24, .06), 'Roof_Whitewash', (x0, y0, z0 + h * .1), bv=.01))
    P.append(box('sill', (w + .5, .4, .1), 'Roof_Plaster', (x0, y0 - .14, z0 - h / 2 - .1), bv=.03))
    for sx in (-1, 1):
        sw = w / 2 + .06; hinge = Vector((x0 + sx * (w / 2 + .12), y0 - .1, z0))
        sh = []
        sh.append(box('sfr', (sw, .07, h + .1), colour, (sx * sw / 2, 0, 0), bv=.02))
        for k in range(int(h / .16)):
            sh.append(box('louv', (sw - .1, .05, .1), colour, (sx * sw / 2, -.05, -h / 2 + .12 + k * .16), (25, 0, 0), bv=.01))
        R = Matrix.Translation(hinge) @ Matrix.Rotation(math.radians(-sx * open_ang), 4, 'Z')
        for o in sh: o.data.transform(R); o.data.update()
        P += sh
        P.append(stud('hinge', .04, .04, 'Iron', tuple(hinge + Vector((0, -.04, h * .3))), (0, -1, 0), n=6))
    return P


# ---------------------------------------------------------------- roofs

def build_roof_a():
    P = []
    Lx, Dy, ez = 6.0, 5.0, 1.75
    parts, rz = gable(Lx, Dy, ez, 33, broken_x=1.6, seed=3)
    P += parts
    # walls underneath (whitewash with brick showing where it broke)
    P.append(box('wall', (4.6, 4.0, ez), 'Roof_Whitewash', (-.5, 0, ez / 2), bv=.05))
    gab = prism('gable', [(-2.0, 0), (2.0, 0), (0, (rz - ez) * .96)], .3, 'Roof_Whitewash', bv=.03)
    xform(gab, (-2.65, 0, ez), (0, 0, 90)); P.append(gab)
    # broken end: stepped bricks and rubble
    rr = random.Random(9)
    for row in range(7):
        for k in range(10):
            y = -1.9 + k * .42 + (row % 2) * .21
            if abs(y) > 1.95: continue
            top = ez - row * .25
            ext = (1.95 - abs(y)) * .4 + rr.uniform(-.1, .25) - row * .02
            if ext < 0: continue
            P.append(box('brick', (.4, .4, .23), rr.choice(['Roof_Brick', 'Roof_BrickDark', 'Roof_Brick']), (1.78 + min(ext, .2), y, top - .12), (0, 0, rr.uniform(-4, 4)), bv=.03))
    # exposed rafters at the broken end
    for sy in (-1, 1):
        for x in (2.15, 2.75):
            p = math.radians(33); L = 2.9
            c = Vector((x, sy * 1.25, (rz + ez) / 2 - .25))
            P.append(box('rafter', (.16, L, .22), 'Wood_Walnut', tuple(c), (sy * -33, 0, 0), bv=.03))
    P.append(box('ridgebeam', (6.4, .2, .26), 'Wood_Walnut', (.2, 0, rz - .25), bv=.03))
    # windows on the long wall + a little vent
    P += shutter_window(.9, 1.0, (-1.4, -2.02, .95))
    P += shutter_window(.9, 1.0, (-1.4, 2.02, .95))
    for o in P[-12:]: pass
    # loose fallen tiles
    for i in range(4):
        o = barrel_tile(.62, .2, rr.choice(TILE_MATS)); xform(o, (2.4 + rr.uniform(-.3, .3), rr.uniform(-1.8, 1.8), ez + .1), (rr.uniform(-20, 20), 0, rr.uniform(0, 180))); P.append(o)
    o = finish(P, 'roof_a'); lo, hi = bbox([o]); xform(o, (-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z))
    return [o]


def build_roof_b():
    P = []; Lx, Dy, ez = 5.0, 5.0, 1.3
    parts, rz = gable(Lx, Dy, ez, 18, seed=5)
    p = math.radians(18)
    # cut tiles where the dormer sits (front slope, -Y): remove tiles overlapping the dormer footprint
    keep = []
    for o in parts:
        if o.name.startswith('tile'):
            c = sum((v.co for v in o.data.vertices), Vector()) / len(o.data.vertices)
            if abs(c.x) < 1.05 and -2.0 < c.y < -.2: bpy.data.objects.remove(o); continue
        keep.append(o)
    P += keep
    P.append(box('wall', (4.2, 4.2, ez), 'Roof_Plaster', (0, 0, ez / 2), bv=.05))
    for sx in (-1, 1):
        gab = prism('gable', [(-2.1, 0), (2.1, 0), (0, (rz - ez) * .95)], .3, 'Roof_Plaster', bv=.03)
        xform(gab, (sx * 2.0, 0, ez), (0, 0, 90)); P.append(gab)
    # dormer: box walls + its own little gable + window
    dy0 = -2.05; dz0 = ez + .05; dh = 1.55; dw = 1.9
    P.append(box('dwall', (dw, 1.9, dh), 'Roof_Whitewash', (0, dy0 + .95, dz0 + dh / 2), bv=.04))
    dparts, drz = gable(1.6, dw + .1, dz0 + dh, 40, seed=8, overhang=.2)
    drop = [o for o in dparts if o.name.split('.')[0] in ('gutter', 'fascia')]
    dparts = [o for o in dparts if o not in drop]
    for o in drop: bpy.data.objects.remove(o)
    for o in dparts: o.data.transform(Matrix.Translation((0, dy0 + .95, 0)) @ Matrix.Rotation(math.radians(90), 4, 'Z')); o.data.update()
    P += dparts
    gab = prism('dgable', [(-1.0, 0), (1.0, 0), (0, (drz - dz0 - dh) * .95)], .2, 'Roof_Whitewash', bv=.02)
    xform(gab, (0, dy0 - .02, dz0 + dh)); P.append(gab)
    P += shutter_window(.8, .95, (0, dy0 - .1, dz0 + .75), open_ang=60, colour='Roof_DoorBlue')
    # flower pot on the dormer sill
    P.append(lathe('pot', [(0, 0), (.16, 0), (.2, .26), (.23, .28), (.23, .32), (0, .32)], 'Roof_Terracotta', (-.32, dy0 - .32, dz0 + .18), n=14))
    for i in range(5):
        a = i * 1.26
        P.append(sphere('flw', .08, ['Roof_Flower', 'Roof_FlowerYellow'][i % 2], (-.32 + .1 * math.cos(a), dy0 - .32 + .1 * math.sin(a), dz0 + .55), u=8, v=6))
    P.append(sphere('leaf', .2, 'Leaf', (-.32, dy0 - .32, dz0 + .5), (1, 1, .6), u=10, v=6))
    # zinc vent pipe with a hat on the back slope
    P.append(cyl('vent', .14, 1.0, 'Roof_Zinc', (1.4, 1.1, rz - .1), n=14, bv=.01))
    P.append(cyl('hat', .28, .1, 'Roof_ZincDark', (1.4, 1.1, rz + .48), n=14, bv=.02, r2=.06))
    # TV-style iron ridge ornament: a little iron rooster? keep a simple finial
    P.append(sphere('finial', .16, 'Roof_Zinc', (-2.4, 0, rz + .45), u=12, v=8))
    P.append(cyl('fpost', .04, .4, 'Roof_ZincDark', (-2.4, 0, rz + .2), n=8))
    o = finish(P, 'roof_b'); lo, hi = bbox([o]); xform(o, (-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z))
    return [o]


# ---------------------------------------------------------------- chimney

def build_chimney():
    P = []; W = 1.6; H = 4.0; rr = random.Random(4)
    P.append(box('core', (W - .1, W - .1, H - .3), 'Roof_Plaster', (0, 0, (H - .3) / 2), bv=0))
    bh = .24; bl = .5; rows = int((H - .5) / bh)
    for r in range(rows):
        z = .12 + r * bh
        for side in range(4):
            off = (r + side) % 2 * bl / 2
            n = int(W / bl) + 1
            for k in range(n):
                x0 = -W / 2 + k * bl - off; x1 = min(x0 + bl, W / 2)
                x0 = max(x0, -W / 2)
                if x1 - x0 < .08: continue
                m = rr.choice(['Roof_Brick', 'Roof_Brick', 'Roof_BrickDark', 'Roof_TerracottaDark'])
                if z > H - 1.0 and rr.random() < (z - (H - 1.0)) * .8: m = 'Roof_BrickDark'
                if r == rows - 1: m = 'Roof_Soot' if rr.random() < .5 else 'Roof_BrickDark'
                o = box('brk', (x1 - x0 - .03, .1, bh - .03), m, ((x0 + x1) / 2, -W / 2 + .03, z + bh / 2), bv=.025)
                o.data.transform(Matrix.Rotation(side * math.pi / 2, 4, 'Z')); o.data.update(); P.append(o)
    # corbelled band + stone cap
    zt = .12 + rows * bh
    P.append(box('corbel', (W + .2, W + .2, .22), 'Roof_BrickDark', (0, 0, zt + .11), bv=.04))
    P.append(box('cap', (W + .36, W + .36, .18), 'Roof_Plaster', (0, 0, zt + .31), bv=.05))
    P.append(box('soot', (W + .1, W + .1, .04), 'Roof_Soot', (0, 0, zt + .41), bv=.02))
    # three clay pots
    for i, (x, y, h) in enumerate(((-.42, -.3, .75), (.42, -.3, .6), (0, .42, .9))):
        z = zt + .43
        prof = [(0, 0), (.24, 0), (.22, .1), (.17, h * .45), (.19, h * .85), (.24, h * .9), (.24, h), (.16, h), (.16, h * .3), (0, h * .3)]
        P.append(lathe('pot', prof, ['Roof_Terracotta', 'Roof_TerracottaPale', 'Roof_Terracotta'][i], (x, y, z), n=18, angle=35))
        P.append(torus('potsoot', .2, .03, 'Roof_Soot', (x, y, z + h - .01), n=16, k=5))
        P.append(torus('band', .19, .025, 'Roof_TerracottaDark', (x, y, z + h * .45), n=16, k=5))
    # zinc flashing skirt + a few roof tiles round the base
    P.append(box('flash', (W + .3, W + .3, .25), 'Roof_Zinc', (0, 0, .12), bv=.04))
    for k in range(5):
        o = barrel_tile(.62, .2, rr.choice(TILE_MATS)); xform(o, (-.9 + k * .45, -W / 2 - .05, .1), (-8, 0, 0)); P.append(o)
    # iron chimney-sweep ladder hooks on one side
    for z in (1.2, 1.9, 2.6, 3.3):
        P.append(tube('rung', [(-.3, -W / 2 + .02, z), (-.3, -W / 2 - .2, z + .02), (.3, -W / 2 - .2, z + .02), (.3, -W / 2 + .02, z)], .035, 'Iron', n=6))
    o = finish(P, 'chimney'); return [o]


# ---------------------------------------------------------------- bedsheet trampoline

def build_bedsheet():
    P = []; span = 4.0; Hs = 3.4
    for sx in (-1, 1):
        x = sx * span / 2
        P.append(cyl('post', .12, 4.0, 'Wood_Oak', (x, 0, 2.0), n=12, bv=.03))
        P.append(sphere('knob', .16, 'Roof_Peg', (x, 0, 4.05), u=12, v=8))
        P.append(box('cross', (.18, 2.8, .18), 'Wood_Oak', (x, 0, Hs + .25), bv=.04))
        for sy in (-1, 1):
            P.append(tube('strut', [(x, 0, Hs - .6), (x, sy * .9, Hs + .2)], .05, 'Wood_Walnut', n=8))
        # feet
        for a in (0, 90):
            P.append(box('foot', (1.4, .18, .16), 'Wood_Walnut', (x, 0, .08), (0, 0, a), bv=.03))
        P.append(cyl('sandbag', .3, .3, 'Canvas', (x + sx * .45, .4, .15), n=12, bv=.08))
    # the sheet: taut cloth, slight sag + soft wrinkles, blue stripes; separate part with origin at its centre
    nx, ny = 30, 20; Lx, Ly = 3.5, 2.4
    bm = bmesh.new(); vs = []
    for j in range(ny + 1):
        row = []
        for i in range(nx + 1):
            u = i / nx; v = j / ny; x = (u - .5) * Lx; y = (v - .5) * Ly
            sag = -.22 * math.sin(math.pi * u) * math.sin(math.pi * v)
            wr = .025 * math.sin(u * 22 + v * 3) * math.sin(math.pi * u) + .015 * math.sin(v * 17) * math.sin(math.pi * v)
            row.append(bm.verts.new((x, y, Hs + sag + wr)))
        vs.append(row)
    for j in range(ny):
        for i in range(nx): bm.faces.new((vs[j][i], vs[j][i + 1], vs[j + 1][i + 1], vs[j + 1][i]))
    me = bpy.data.meshes.new('sheet'); bm.to_mesh(me); bm.free()
    sheet = link(me, 'bedsheet_Sheet', 'Roof_Sheet')
    sd = sheet.modifiers.new('sd', 'SOLIDIFY'); sd.thickness = .05; sd.offset = -1; apply_mods(sheet); smooth(sheet, 50)
    recolor_faces(sheet, 'Roof_SheetStripe', lambda c, n: (int((c.x + Lx / 2) / .35) % 3 == 1) or (abs(c.y) > Ly / 2 - .2))
    # hem rope along the edges, pegs and ties to the crossbars (the ties stay on the static frame)
    S = [sheet]
    for sx in (-1, 1):
        x = sx * Lx / 2
        for sy in (-1, 0, 1):
            y = sy * (Ly / 2 - .05)
            P.append(rope('tie', [(x, y, Hs + .02), (sx * (span / 2 - .05), y * 1.12, Hs + .28)], .035))
    # pegs on the sheet edges (part of the sheet so they move with it)
    pegs = []
    for i in range(8):
        x = -Lx / 2 + .25 + i * (Lx - .5) / 7
        for sy in (-1, 1):
            y = sy * (Ly / 2 - .02)
            pg = box('peg', (.08, .07, .3), 'Roof_Peg', (x, y, Hs + .02), bv=.02)
            pegs.append(pg); pegs.append(box('spring', (.09, .08, .04), 'Steel', (x, y, Hs + .06), bv=.01))
    sheet = join([sheet] + pegs, 'bedsheet_Sheet')
    set_origin(sheet, (0, 0, Hs))
    # a little laundry line underneath with socks and a shirt
    P.append(rope('line', [(-span / 2, .3, 2.4), (0, .3, 2.2), (span / 2, .3, 2.4)], .025))
    for i, (x, m) in enumerate(((-1.2, 'Roof_ClothPink'), (-.6, 'Roof_ClothYellow'), (.5, 'Roof_ClothGreen'))):
        sock = blob('sock', [('cap', (x, .3, 2.25), (x, .3, 1.8), .09, .09), ('cap', (x, .3, 1.8), (x + .18, .3, 1.72), .09, .1)], m, res=.05, sm=2)
        P.append(sock); P.append(box('peg', (.05, .05, .18), 'Roof_Peg', (x, .3, 2.3), bv=.015))
    shirt = prism('shirt', [(-.35, 0), (.35, 0), (.35, .5), (.6, .4), (.7, .58), (.3, .8), (.1, .75), (-.1, .75), (-.3, .8), (-.7, .58), (-.6, .4), (-.35, .5)], .06, 'Roof_SheetStripe', bv=.02)
    xform(shirt, (1.3, .3, 1.5)); P.append(shirt)
    frame = finish(P, 'bedsheet')
    return [frame, sheet]


# ---------------------------------------------------------------- washtub, basket

def build_washtub():
    P = []; R = 1.0; H = .85
    prof = [(0, .06), (.82, .06), (.86, .1), (R - .02, H - .05), (R + .06, H), (R + .06, H + .05), (R - .03, H + .07), (R - .08, H - .03), (.8, .14), (0, .14)]
    P.append(lathe('tub', prof, 'Roof_Zinc', n=48, angle=35))
    for z in (.25, .5):
        P.append(band('rib', .86 + (R - .88) * (z - .1) / (H - .15), z, .07, .03, 'Roof_ZincDark', n=48))
    P.append(cyl('base', .84, .08, 'Roof_ZincDark', (0, 0, .04), n=40, bv=.02))
    # water + suds (flat standable surface)
    P.append(cyl('water', R - .1, .05, 'Roof_Glass', (0, 0, H - .2), n=40, bv=0))
    rr = random.Random(3)
    for i in range(16):
        a = rr.uniform(0, 6.28); d = rr.uniform(.1, .8)
        P.append(sphere('suds', rr.uniform(.06, .16), 'Roof_Sheet', (d * math.cos(a), d * math.sin(a), H - .17), (1, 1, .6), u=10, v=6))
    # handles
    for sx in (-1, 1):
        P.append(tube('handle', [(sx * (R + .02), -.25, H - .12), (sx * (R + .22), -.15, H - .2), (sx * (R + .24), .15, H - .2), (sx * (R + .02), .25, H - .12)], .035, 'Roof_ZincDark', n=8, smooth_pts=4))
        P.append(box('lug', (.08, .5, .14), 'Roof_ZincDark', (sx * (R + .02), 0, H - .12), bv=.02))
    # washboard leaning in the tub
    wb = []
    wb.append(box('wbl', (.1, .1, 1.5), 'Wood_Oak', (-.4, 0, .75), bv=.03)); wb.append(box('wbr', (.1, .1, 1.5), 'Wood_Oak', (.4, 0, .75), bv=.03))
    wb.append(box('wbt', (.92, .14, .22), 'Wood_Oak', (0, 0, 1.4), bv=.04))
    wb.append(box('wbb', (.7, .06, .1), 'Wood_Oak', (0, 0, .1), bv=.02))
    for k in range(14): wb.append(cyl('wbr', .03, .7, 'Roof_Zinc', (0, .02, .3 + k * .065), (0, 90, 0), n=8))
    wb.append(box('wbp', (.7, .03, .95), 'Roof_ZincDark', (0, -.02, .75), bv=.01))
    for o in wb: o.data.transform(Matrix.Translation((.2, .45, .15)) @ Matrix.Rotation(math.radians(-24), 4, 'X') @ Matrix.Rotation(math.radians(10), 4, 'Z')); o.data.update()
    P += wb
    # soap bar on the rim
    P.append(box('soap', (.28, .16, .1), 'Roof_ClothPink', (-.75, -.55, H + .1), (0, 0, 30), bv=.04, seg=2))
    o = finish(P, 'washtub'); return [o]


def build_basket():
    P = []; Rx, Ry, H = .75, .55, .8
    def ell(rx, ry, a): return rx * math.cos(a), ry * math.sin(a)
    sc = lambda z: .82 + .18 * z / H
    P.append(lathe('core', [(0, .04), (1.0, .04), (1.0, H - .04), (0, H - .04)], 'Roof_WickerDark', scale=(Rx * .94 * .95, Ry * .94 * .95, 1), n=32))
    # woven rows: wavy rings
    rows = 10; n = 72
    for r in range(rows):
        z = .08 + (H - .16) * r / (rows - 1)
        pts = []
        for i in range(n):
            a = 2 * math.pi * i / n; w = 1 + .025 * math.sin(i * math.pi / 3 + r * math.pi)
            x, y = ell(Rx * sc(z) * w, Ry * sc(z) * w, a); pts.append((x, y, z))
        P.append(tube('weave', pts, .045, 'Roof_Wicker' if r % 3 else 'Roof_WickerDark', n=5, closed=True))
    # stakes
    for i in range(24):
        a = 2 * math.pi * i / 24
        p0 = ell(Rx * sc(0) + .02, Ry * sc(0) + .02, a); p1 = ell(Rx * sc(H) + .02, Ry * sc(H) + .02, a)
        P.append(tube('stake', [(p0[0], p0[1], .02), (p1[0], p1[1], H)], .022, 'Roof_WickerDark', n=5))
    # rim roll
    pts = [(*ell(Rx + .02, Ry + .02, 2 * math.pi * i / 48), H + .02) for i in range(48)]
    P.append(rope('rim', pts, .06, 'Roof_Wicker', closed=True, n=7))
    P.append(cyl('bottom', 1.0, .06, 'Roof_WickerDark', (0, 0, .03), n=32, bv=.01))
    xform(P[-1], (0, 0, 0)); P[-1].data.transform(Matrix.Diagonal((Rx * .82, Ry * .82, 1, 1))); P[-1].data.update()
    # handles
    for sx in (-1, 1):
        P.append(rope('handle', [(sx * (Rx * .98), -.22, H - .1), (sx * (Rx + .14), -.12, H + .12), (sx * (Rx + .14), .12, H + .12), (sx * (Rx * .98), .22, H - .1)], .045, 'Roof_WickerDark'))
    # folded clothes piled on top (standable stack)
    stack = [('Roof_Sheet', 1.1, .8, .14, 0), ('Roof_ClothPink', 1.0, .7, .13, 6), ('Roof_ClothYellow', .9, .66, .12, -5), ('Roof_SheetStripe', .8, .6, .12, 9), ('Roof_ClothGreen', .62, .5, .11, -12)]
    z = H - .12
    for m, w, d, h, rz in stack:
        o = box('fold', (w, d, h), m, (0, 0, 0), bv=h * .45, seg=3)
        jitter(o, .015, int(w * 10), 3); xform(o, (.03 * rz / 10, 0, z + h / 2), (0, 0, rz)); P.append(o)
        P.append(box('fold2', (w * .98, .03, h * .3), m, (0, -d / 2, z + h * .5), (0, 0, rz), bv=.01))
        z += h * .92
    P.append(sphere('sock', .12, 'Roof_ClothPink', (.55, -.3, H + .1), (1.6, .8, .7), u=10, v=6))
    o = finish(P, 'basket'); return [o]


# ---------------------------------------------------------------- drainpipe, weathercock, window, door

def build_drainpipe():
    P = []; L = 6.0
    # wooden fascia board behind (wall-side), U-gutter on brackets, round pipe beneath
    P.append(box('fascia', (L, .16, .7), 'Wood_Walnut', (0, .55, 1.15), bv=.03))
    prof = []
    k = 12
    for i in range(k + 1):
        a = math.pi + math.pi * i / k; prof.append((.42 * math.cos(a), .42 * math.sin(a)))
    inner = [(.36 * math.cos(math.pi + math.pi * i / k), .36 * math.sin(math.pi + math.pi * i / k)) for i in range(k, -1, -1)]
    outline = [(-.48, .04), (-.48, 0)] + prof + [(.48, 0), (.48, .04), (.36, .04)] + inner + [(-.36, .04)]
    g = prism('gutter', outline, L, 'Roof_Zinc', bv=.01, seg=1)
    xform(g, (0, 0, 1.38), (0, 0, 90)); P.append(g)
    P.append(box('water', (L - .1, .55, .04), 'Roof_Glass', (0, 0, 1.12), bv=0))
    for i in range(5):
        x = -L / 2 + .3 + i * 1.35
        P.append(tube('brk', [(x, .5, 1.45), (x, .1, 1.45), (x, -.42, 1.42), (x, -.47, 1.0), (x, 0, .95), (x, .47, 1.1)], .04, 'Iron', n=6))
        P.append(stud('bolt', .06, .05, 'Iron', (x, .45, 1.3), (0, -1, 0), n=6))
    for x in (-L / 2 + .2, L / 2 - .2):
        P.append(box('endcap', (.06, .9, .5), 'Roof_ZincDark', (x, 0, 1.15), bv=.02))
    # pipe below with collars, and an elbow turning down at one end
    P.append(tube('pipe', [(-L / 2 + .3, .05, .4), (L / 2 - .7, .05, .4)], .3, 'Roof_ZincDark', n=16))
    P.append(tube('elbow', [(L / 2 - .75, .05, .4), (L / 2 - .4, .05, .38), (L / 2 - .25, .05, .2), (L / 2 - .22, .05, 0.0)], .3, 'Roof_ZincDark', n=16, smooth_pts=4))
    for x in (-2.2, -.6, 1.0, 2.2):
        P.append(torus('collar', .31, .05, 'Roof_Zinc', (x, .05, .4), (0, 90, 0), n=20, k=6))
        P.append(tube('strap', [(x, .05, .73), (x, .05, .95)], .04, 'Iron', n=6))
    P.append(tube('drop', [(1.5, 0, .9), (1.5, .03, .72)], .12, 'Roof_Zinc', n=12))
    # leaves & a toy boat in the gutter
    rr = random.Random(2)
    for i in range(6):
        P.append(sphere('leaf', .14, rr.choice(['Leaf', 'Leaf_Dark', 'Roof_FlowerYellow']), (rr.uniform(-2.6, 2.6), rr.uniform(-.2, .2), 1.15), (1.4, .7, .15), (0, 0, rr.uniform(0, 180)), u=8, v=4))
    P.append(box('boat', (.5, .22, .14), 'Roof_ClothYellow', (-1.2, 0, 1.2), bv=.06, seg=2))
    P.append(prism('sail', [(0, 0), (.3, 0), (0, .4)], .02, 'Roof_Sheet', loc=(-1.25, 0, 1.27)))
    o = finish(P, 'drainpipe'); lo, hi = bbox([o]); xform(o, (0, -(lo.y + hi.y) / 2, -lo.z)); return [o]


ROOSTER = [(-.2, .02), (.15, .02), (.32, .12), (.45, .3), (.52, .5), (.58, .62), (.66, .7), (.78, .7), (.72, .78), (.7, .88), (.62, .95), (.52, .94), (.45, .86),
           (.4, .72), (.32, .58), (.15, .5), (-.05, .48), (-.2, .55), (-.32, .75), (-.4, .98), (-.55, 1.08), (-.72, 1.06), (-.86, .95), (-.92, .78), (-.82, .84), (-.72, .9),
           (-.62, .88), (-.7, .72), (-.85, .62), (-.95, .48), (-.82, .5), (-.68, .52), (-.6, .4), (-.72, .3), (-.82, .2), (-.6, .22), (-.45, .14), (-.35, .06)]


def smooth_outline(pts, sub=3):
    out = []; N = len(pts); P = [Vector(p) for p in pts]
    for i in range(N):
        p0, p1, p2, p3 = P[i - 1], P[i], P[(i + 1) % N], P[(i + 2) % N]
        for s in range(sub):
            t = s / sub; q = .5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)
            out.append((q.x, q.y))
    return out


def build_weathercock():
    P = []
    # roof-ridge saddle base
    P.append(box('saddle', (1.0, .9, .35), 'Roof_TerracottaDark', (0, 0, .175), bv=.08))
    P.append(box('plate', (.7, .7, .1), 'Roof_ZincDark', (0, 0, .4), bv=.03))
    P.append(cyl('post', .07, 2.6, 'Iron', (0, 0, 1.6), n=10))
    P.append(lathe('cone', [(0, .45), (.25, .45), (.12, .7), (.07, .85), (0, .85)], 'Iron', n=16))
    P.append(sphere('ball', .2, 'Copper', (0, 0, 1.15), u=16, v=10))
    P.append(sphere('ball2', .13, 'Copper', (0, 0, 2.35), u=14, v=8))
    # compass arms + letters
    for a, t in ((0, 'E'), (90, 'N'), (180, 'W'), (270, 'S')):
        r = math.radians(a)
        P.append(tube('arm', [(0, 0, 1.5), (.75 * math.cos(r), .75 * math.sin(r), 1.5)], .03, 'Iron', n=6))
        P.append(label(t, .3, 'Gold', (.9 * math.cos(r), .9 * math.sin(r), 1.55), (90, 0, a + 90), depth=.04))
    # arrow + rooster (gilded)
    P.append(tube('shaft', [(-1.1, 0, 2.6), (1.1, 0, 2.6)], .035, 'Iron', n=6))
    P.append(prism('head', [(0, -.15), (.3, 0), (0, .15)], .05, 'Copper', loc=(1.1, 0, 2.6), bv=.01))
    P.append(prism('tail', [(0, -.25), (.35, -.25), (.35, .25), (0, .25), (.12, 0)], .05, 'Copper', loc=(-1.3, 0, 2.6), bv=.01))
    P.append(prism('rooster', smooth_outline(ROOSTER), .08, 'Copper', loc=(.0, 0, 2.62), bv=.02))
    P.append(prism('wing', smooth_outline([(-.3, .3), (.1, .25), (.25, .4), (.05, .45), (-.2, .45)]), .1, 'Gold', loc=(0, 0, 2.62), bv=.015))
    P.append(prism('legs', [(-.05, -.02), (.05, -.02), (.1, .1), (-.1, .1)], .06, 'Iron', loc=(0, 0, 2.62), bv=.01))
    P.append(prism('comb', smooth_outline([(.5, .9), (.54, 1.02), (.6, .96), (.66, 1.05), (.71, .96), (.74, .9), (.62, .86)], 2), .09, 'Roof_Flower', loc=(.0, 0, 2.62), bv=.01))
    P.append(prism('wattle', smooth_outline([(.7, .72), (.76, .64), (.72, .58), (.66, .66)], 2), .09, 'Roof_Flower', loc=(0, 0, 2.62), bv=.01))
    P.append(sphere('eye', .035, 'Iron', (.62, -.05, 2.62 + .84), u=6, v=4))
    o = finish(P, 'weathercock'); return [o]


def build_window_box():
    P = []; W, D, H = 3.0, 1.0, 2.5; rr = random.Random(7)
    # broken wall chunk (plaster over brick), window opening
    wy = .1
    outline = [(-1.5, 0), (1.5, 0), (1.5, 1.9), (1.35, 2.1), (1.2, 2.0), (.9, 2.45), (.4, 2.3), (0, 2.5), (-.5, 2.38), (-.9, 2.48), (-1.25, 2.2), (-1.5, 2.3)]
    hole = rrect(1.3, 1.25, .05, 1, 0, 1.38)
    wall = prism('wall', outline, .5, 'Roof_Plaster', bv=.04, holes=[hole]); xform(wall, (0, wy, 0)); P.append(wall)
    # exposed bricks on the broken top
    for i in range(9):
        x = -1.35 + i * .33
        P.append(box('brk', (.3, .52, .14), rr.choice(['Roof_Brick', 'Roof_BrickDark']), (x, wy, 2.1 + rr.uniform(.0, .3)), (0, rr.uniform(-6, 6), 0), bv=.02))
    # window frame + panes
    P.append(prism('frame', rrect(1.5, 1.45, .03, 1, 0, 1.38), .3, 'Roof_Whitewash', bv=.02, holes=[rrect(1.3, 1.25, .02, 1, 0, 1.38)], loc=(0, wy - .12, 0)))
    P.append(box('glass', (1.3, .04, 1.25), 'Roof_Glass', (0, wy, 1.38), bv=0))
    P.append(box('mv', (.06, .12, 1.25), 'Roof_Whitewash', (0, wy, 1.38), bv=.01))
    P.append(box('mh', (1.3, .12, .06), 'Roof_Whitewash', (0, wy, 1.5), bv=.01))
    # lace curtain inside
    P.append(box('curtain', (1.2, .03, .4), 'Roof_Sheet', (0, wy + .08, 1.8), bv=.01))
    # shutters
    for sx in (-1, 1):
        hinge = Vector((sx * .78, wy - .28, 1.38)); sw = .7; h = 1.4; sh = []
        sh.append(box('sfr', (sw, .07, h), 'Roof_Shutter', (sx * sw / 2, 0, 0), bv=.02))
        for k in range(8): sh.append(box('louv', (sw - .12, .05, .12), 'Roof_Shutter', (sx * sw / 2, -.05, -h / 2 + .15 + k * .16), (25, 0, 0), bv=.01))
        sh.append(box('hinge', (.12, .09, .05), 'Iron', (0, -.01, .45), bv=.01)); sh.append(box('hinge', (.12, .09, .05), 'Iron', (0, -.01, -.45), bv=.01))
        R = Matrix.Translation(hinge) @ Matrix.Rotation(math.radians(-sx * 110), 4, 'Z')
        for o in sh: o.data.transform(R); o.data.update()
        P += sh
    # sill + flower box on brackets
    P.append(box('sill', (1.8, .55, .12), 'Roof_Whitewash', (0, wy - .35, .7), bv=.03))
    fb_y = wy - .65
    P.append(box('fbox', (1.9, .55, .45), 'Wood_Oak', (0, fb_y, .38), bv=.04))
    for x in (-.6, 0, .6): P.append(box('fslat', (.04, .57, .44), 'Wood_Walnut', (x, fb_y, .38), bv=.01))
    P.append(box('soil', (1.8, .46, .06), 'Soil', (0, fb_y, .61), bv=.01))
    for x in (-.7, .7): P.append(tube('brkt', [(x, wy - .26, .1), (x, fb_y + .1, .14), (x, fb_y - .1, .16)], .03, 'Iron', n=6))
    for i in range(12):
        x = -.82 + i * .15; y = fb_y + rr.uniform(-.12, .12)
        h = rr.uniform(.18, .4)
        P.append(tube('stem', [(x, y, .62), (x + rr.uniform(-.05, .05), y, .62 + h)], .018, 'Leaf_Dark', n=5))
        m = rr.choice(['Roof_Flower', 'Roof_FlowerYellow', 'Roof_ClothPink', 'Roof_Flower'])
        for k in range(5):
            a = 2 * math.pi * k / 5
            P.append(sphere('pet', .05, m, (x + .05 * math.cos(a), y + .05 * math.sin(a), .62 + h), (1, 1, .5), u=6, v=4))
        P.append(sphere('ctr', .035, 'Roof_FlowerYellow' if m != 'Roof_FlowerYellow' else 'Wood_Walnut', (x, y, .64 + h), u=6, v=4))
        P.append(sphere('lf', .1, rr.choice(['Leaf', 'Leaf_Dark']), (x, y + .05, .68), (1.3, .7, .4), (0, 0, rr.uniform(0, 180)), u=6, v=4))
    o = finish(P, 'window_box'); lo, hi = bbox([o]); xform(o, (-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z)); return [o]


def build_door_slab():
    P = []; L, W, T = 3.0, 1.6, .22
    # lying flat; front face up. Stiles + rails + raised panels
    P.append(box('core', (L - .1, W - .1, .12), 'Wood_Walnut', (0, 0, .07), bv=.02))
    m = 'Roof_DoorBlue'
    for sy in (-1, 1): P.append(box('stile', (L, .26, T), m, (0, sy * (W / 2 - .13), T / 2), bv=.04, seg=2))
    for x in (-L / 2 + .13, -.35, .55, L / 2 - .13): P.append(box('rail', (.26 if abs(x) > 1 else .22, W - .5, T), m, (x, 0, T / 2), bv=.04, seg=2))
    P.append(box('muntin', (2.6, .16, T), m, (0, 0, T / 2), bv=.04, seg=2))
    for x0, x1 in ((-L / 2 + .26, -.46), (-.24, .44), (.66, L / 2 - .26)):
        for sy in (-1, 1):
            w = x1 - x0; yc = sy * .34
            P.append(box('panel', (w - .16, .4, T - .04), m, ((x0 + x1) / 2, yc, (T - .04) / 2), bv=.06, seg=2))
            P.append(box('mould', (w - .02, .52, T - .07), 'Roof_Whitewash', ((x0 + x1) / 2, yc, (T - .07) / 2), bv=.03, seg=2))
    # brass furniture: knocker, knob, letterbox, number, hinges on the side
    P.append(box('kplate', (.34, .2, .04), 'Brass', (-.75, 0, T + .02), bv=.015))
    P.append(torus('knock', .16, .035, 'Brass', (-.92, 0, T + .05), (0, 0, 0), n=18, k=6, scale=(1, 1, .6)))
    P.append(cyl('knob', .08, .1, 'Brass', (.05, -.55, T + .05), n=14, bv=.02))
    P.append(sphere('knobh', .1, 'Brass', (.05, -.55, T + .14), (1, 1, .7), u=12, v=8))
    P.append(box('letter', (.14, .5, .04), 'Brass', (.55, 0, T + .02), bv=.015))
    P.append(box('slot', (.05, .38, .02), 'Iron', (.55, 0, T + .04), bv=.005))
    P.append(label('12', .26, 'Gold', (-1.15, 0, T + .005), (0, 0, 90), depth=.03))
    for x in (-1.1, 1.1):
        P.append(box('hinge', (.3, .06, .16), 'Iron', (x, W / 2 + .02, T / 2), bv=.015))
        P.append(cyl('pin', .045, .34, 'Iron', (x, W / 2 + .06, T / 2), (0, 90, 0), n=8))
    o = finish(P, 'door_slab'); return [o]


PROPS = [
    ('roof_a', build_roof_a, dict(ao=1.2)),
    ('roof_b', build_roof_b, dict(ao=1.2)),
    ('chimney', build_chimney, dict(ao=.8, dist=3.5)),
    ('bedsheet', build_bedsheet, dict(ao=1.0)),
    ('washtub', build_washtub, dict(ao=.6)),
    ('basket', build_basket, dict(ao=.5)),
    ('drainpipe', build_drainpipe, dict(ao=.6, dir=(.6, -1.6, .9))),
    ('weathercock', build_weathercock, dict(ao=.4, dir=(.4, -1.6, .5))),
    ('window_box', build_window_box, dict(ao=.6, dir=(.7, -1.6, .7))),
    ('door_slab', build_door_slab, dict(ao=.5)),
]

if __name__ == '__main__':
    run_kit(SUB, PROPS, bg='#7FA6C4')
