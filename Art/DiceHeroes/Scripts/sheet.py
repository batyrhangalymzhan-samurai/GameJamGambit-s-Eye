import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, math
from mathutils import Vector as V
from dice_kit import *
from dice_heroes import *

args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
only = [a for a in args if a in NAMES] or NAMES
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'out')
os.makedirs(OUT, exist_ok=True)


def stage(sc, res=(900, 900), samples=32):
    sc.render.engine = 'BLENDER_EEVEE'
    sc.eevee.taa_render_samples = samples
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.view_settings.view_transform = 'Standard'
    w = bpy.data.worlds.new('W')
    sc.world = w
    w.use_nodes = True
    bg = w.node_tree.nodes.get('Background') or w.node_tree.nodes.new('ShaderNodeBackground')
    bg.inputs[0].default_value = (.055, .040, .075, 1)
    bg.inputs[1].default_value = 1
    for n, rotv, e in (('Key', (48, 0, -32), 3.0), ('Fill', (60, 0, 60), .5)):
        l = bpy.data.lights.new(n, 'SUN')
        l.energy = e
        l.angle = .02
        l.use_shadow = n == 'Key'
        o = bpy.data.objects.new(n, l)
        o.rotation_euler = [math.radians(a) for a in rotv]
        sc.collection.objects.link(o)


def camera(sc, loc, tgt, lens=70):
    c = bpy.data.cameras.new('Cam')
    c.lens = lens
    o = bpy.data.objects.new('Cam', c)
    o.location = loc
    o.rotation_euler = (V(tgt) - V(loc)).to_track_quat('-Z', 'Y').to_euler()
    sc.collection.objects.link(o)
    sc.camera = o
    return o


if __name__ == '__main__':
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    stage(sc)
    cols = 4 if len(only) > 1 else 1
    sp = 4.1
    for i, n in enumerate(only):
        h = BUILD[n]()
        h.root.location = ((i % cols) * sp, 0, -(i // cols) * 4.3)
        h.root.rotation_euler.z = math.radians(-14)
        tris = sum(len(p.vertices) - 2 for o in h.coll.objects if o.type == 'MESH' for p in o.data.polygons)
        print('HERO', n, 'objects', len(h.coll.objects), 'tris', tris)
    rows = math.ceil(len(only) / cols)
    W = cols * sp
    H = rows * 4.3
    cx, cz = (cols - 1) * sp / 2, 1.62 - (rows - 1) * 4.3 / 2
    c = camera(sc, (cx, -30, cz + 5), (cx, 0, cz), 70)
    c.data.type = 'ORTHO'
    c.data.ortho_scale = max(W, H)
    sc.render.resolution_x = int(500 * cols) if cols > 1 else 1000
    sc.render.resolution_y = int(sc.render.resolution_x * H / W)
    sc.render.filepath = os.path.join(OUT, 'sheet_%s.png' % ('all' if len(only) == len(NAMES) else '_'.join(only)))
    bpy.ops.render.render(write_still=True)
    print('SAVED', sc.render.filepath)
