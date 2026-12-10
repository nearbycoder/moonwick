"""The app icon: Wick's lantern head, lit from inside by his flame, against the night and the moon.

  blender -b --factory-startup -P art/blender/icon.py

Renders the head on its own (transparent, Cycles) to build/icon/head.png, then art/blender/icon_tiles.py lays it on the
night sky and writes the four textures Builder.cs uses: game/Assets/Art/AppIcon.png (1024, macOS tile with alpha),
AppIconSquare.png (1024, solid, for iOS), AppIconAndroidBack.png and AppIconAndroidFront.png (432, adaptive layers).
ICON_SAMPLES sets the Cycles samples (default 384)."""
import os, sys, subprocess, importlib.util, math
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
os.environ['ONLY'] = '__icon__'   # import the Wick builders from shared.py without building the kit
os.environ['NOPREV'] = '1'
spec = importlib.util.spec_from_file_location('shared', os.path.join(HERE, 'shared.py')); S = importlib.util.module_from_spec(spec); spec.loader.exec_module(S)
import bpy
from mathutils import Vector

ROOT = S.ROOT
OUT = os.path.join(ROOT, 'build', 'icon'); os.makedirs(OUT, exist_ok=True)

S.reset()
body = S.build_body(); head, eyes = S.build_head(); flame = S.build_flame()
aU, aL, hL, *_ = S.arm_parts()
arms = [aU, S.mirror_copy(aU, 0, 'ArmR_U')]
objs = [body, head, flame] + arms + [o for o, _ in eyes.values()]
S.finish(objs); S.bake_ao(objs, dist=.12, rays=40)

# Glass that transmits, so the flame reads through it, and a hot flame
g = bpy.data.materials['Glass']; b = g.node_tree.nodes['Principled BSDF']
b.inputs['Alpha'].default_value = 1
b.inputs['Transmission Weight'].default_value = 1; b.inputs['Roughness'].default_value = .04; b.inputs['IOR'].default_value = 1.2
b.inputs['Base Color'].default_value = (.92, 1, .95, 1)
# The flame: a white-gold core where it faces you, deep orange at its edges, bright enough to glow
fm = bpy.data.materials['Wick_Flame']; nt = fm.node_tree; nt.nodes.clear()
lw = nt.nodes.new('ShaderNodeLayerWeight'); lw.inputs['Blend'].default_value = .45
ramp = nt.nodes.new('ShaderNodeValToRGB'); cr = ramp.color_ramp
cr.elements[0].position = .0; cr.elements[0].color = (1, .82, .42, 1)
cr.elements[1].position = .75; cr.elements[1].color = (1, .16, .0, 1)
em = nt.nodes.new('ShaderNodeEmission'); em.inputs['Strength'].default_value = 2.2
out = nt.nodes.new('ShaderNodeOutputMaterial')
nt.links.new(lw.outputs['Facing'], ramp.inputs['Fac']); nt.links.new(ramp.outputs['Color'], em.inputs['Color']); nt.links.new(em.outputs[0], out.inputs['Surface'])

sc = bpy.context.scene
sc.render.engine = 'CYCLES'
try:
    prefs = bpy.context.preferences.addons['cycles'].preferences
    prefs.compute_device_type = 'METAL'; prefs.get_devices()
    for d in prefs.devices: d.use = True
    sc.cycles.device = 'GPU'
except Exception as e: print('ICON cpu render:', e)
sc.cycles.samples = int(os.environ.get('ICON_SAMPLES', 384)); sc.cycles.use_denoising = True
sc.cycles.max_bounces = 16; sc.cycles.transmission_bounces = 16; sc.cycles.transparent_max_bounces = 16
sc.render.film_transparent = True; sc.cycles.film_transparent_glass = False
sc.view_settings.view_transform = 'Standard'; sc.view_settings.look = 'None'; sc.view_settings.exposure = -.35
sc.render.resolution_x = sc.render.resolution_y = int(os.environ.get('ICON_SIZE', 1024))
sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'; sc.render.image_settings.color_depth = '16'

# the night around him: dark blue light from everywhere, without showing in the picture
w = bpy.data.worlds.new('night'); sc.world = w; w.use_nodes = True
w.node_tree.nodes['Background'].inputs[0].default_value = (.010, .018, .055, 1); w.node_tree.nodes['Background'].inputs[1].default_value = 1

def light(kind, loc, energy, colour, size=.2, look=(0, 0, .80)):
    l = bpy.data.lights.new(kind, kind); l.energy = energy; l.color = colour
    if kind == 'AREA': l.size = size
    else: l.shadow_soft_size = size
    o = bpy.data.objects.new(kind, l); sc.collection.objects.link(o); o.location = loc
    o.rotation_euler = (Vector(look) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); return o

FZ = S.FLAME_Z + .05
light('POINT', (0, 0, FZ), 45, (1, .52, .16), size=.02)                     # the flame
light('AREA', (.9, 1.3, 1.9), 240, (.62, .78, 1.0), size=.9)                # moonlight rim from behind
light('AREA', (-1.1, .9, 1.3), 110, (.55, .70, 1.0), size=.7)               # second rim
light('AREA', (-.7, -1.6, .9), 26, (.55, .66, 1.0), size=1.2)               # soft cool fill from the front
light('AREA', (.35, -1.0, .55), 30, (1, .62, .3), size=.5)                  # warm bounce from below, as if off his own glow

cam = bpy.data.cameras.new('cam'); cam.lens = 165; cam.clip_start = .01
co = bpy.data.objects.new('cam', cam); sc.collection.objects.link(co); sc.camera = co
look = Vector((0, 0, .785))   # the whole head, with the top of his body below it
yaw, pitch, dist = math.radians(-15), math.radians(7), 2.2
co.location = look + Vector((math.sin(yaw) * math.cos(pitch), -math.cos(yaw) * math.cos(pitch), math.sin(pitch))) * dist
co.rotation_euler = (look - co.location).to_track_quat('-Z', 'Y').to_euler()

sc.render.filepath = os.path.join(OUT, 'head.png')
bpy.ops.render.render(write_still=True)
print('ICON rendered', sc.render.filepath)
r = subprocess.run(['uv', 'run', '--no-project', '--with', 'pillow>=11', '--with', 'numpy', 'python', '-I', os.path.join(HERE, 'icon_tiles.py'),
                    sc.render.filepath], cwd=ROOT)
sys.exit(r.returncode)
