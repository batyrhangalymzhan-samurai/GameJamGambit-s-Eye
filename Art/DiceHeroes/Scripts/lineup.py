"""All 14 characters in one file, static FBX per hero, line-up picture and portraits."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sheet import *
PW = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'outdir.txt')).read().strip()))
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
stage(sc, (2400, 1250), 48)
H = {n: BUILD[n]() for n in NAMES}
# static exports at the origin, facing forward
use_pbr(True)
for n, h in H.items():
    bpy.ops.object.select_all(action='DESELECT')
    for o in h.coll.objects:
        o.select_set(True)
    triangulate(bpy.context.selected_objects)
    bpy.ops.export_scene.fbx(filepath=os.path.join(PW, 'Unity_FBX', 'DiceHero_%s.fbx' % n), use_selection=True, object_types={'MESH', 'EMPTY'}, use_mesh_modifiers=True,
                             apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=False, mesh_smooth_type='FACE', use_triangles=False, bake_anim=False,
                             path_mode='COPY', embed_textures=True, axis_forward='-Z', axis_up='Y')
use_pbr(False)
# portraits with a transparent background
sc.render.film_transparent = True
sc.render.resolution_x = sc.render.resolution_y = 1024
cam = camera(sc, (0, -30, 6.2), (0, 0, 1.75), 70)
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 4.6
for n, h in H.items():
    h.root.rotation_euler.z = math.radians(-14)
    for m, g in H.items():
        g.coll.hide_render = m != n
    sc.render.filepath = os.path.join(PW, 'Portraits', n + '.png')
    bpy.ops.render.render(write_still=True)
sc.render.film_transparent = False
# line-up with names
for i, n in enumerate(DICE + ['Wizard', 'Sorcerer', 'Bard', 'Druid', 'Warlock', 'Fighter', 'Ranger']):
    H[n].coll.hide_render = False
    r, c = divmod(i, 7)
    p = V((c * 4.3, 0, -r * 5.5))
    H[n].root.location = p
    m = mat('Name' + n, GLOW[n], emit=1.0)
    t = bpy.data.curves.new('Name_' + n, 'FONT')
    t.body, t.size, t.align_x, t.extrude = RU[n], .5, 'CENTER', .01
    t.materials.append(m)
    o = bpy.data.objects.new('Name_' + n, t)
    o.location = p + V((0, -1.5, -.75))
    o.rotation_euler.x = math.radians(90)
    sc.collection.objects.link(o)
cam.location = (12.9, -40, 4.85)
cam.rotation_euler = (V((12.9, 0, -1.35)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
cam.data.ortho_scale = 31.0
sc.render.resolution_x, sc.render.resolution_y = 3100, 1140
sc.render.filepath = os.path.join(PW, 'All_heroes.png')
bpy.ops.render.render(write_still=True)
sc.render.filepath = '//render_'
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(PW, 'Blender', 'DiceHeroes_All.blend'), compress=True)
print('DONE lineup')
