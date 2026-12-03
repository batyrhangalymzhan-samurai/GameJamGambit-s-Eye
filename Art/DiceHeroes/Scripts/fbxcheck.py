"""Re-import every exported FBX and print what is really inside."""
import bpy, os, glob
PW = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'outdir.txt')).read().strip()))
for p in sorted(glob.glob(os.path.join(PW, 'Unity_FBX', '*.fbx'))):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=p)
    ms = [o for o in bpy.data.objects if o.type == 'MESH']
    tris = sum(len(f.vertices) - 2 for o in ms for f in o.data.polygons)
    zs = [(o.matrix_world @ v.co).z for o in ms for v in o.data.vertices]
    ac = bpy.data.actions
    r = (min(a.frame_range[0] for a in ac), max(a.frame_range[1] for a in ac)) if len(ac) else None
    print('FBX', os.path.basename(p), round(os.path.getsize(p) / 1e6, 1), 'MB meshes', len(ms), 'tris', tris, 'z %.2f..%.2f' % (min(zs), max(zs)),
          'images', len([i for i in bpy.data.images if i.size[0]]), 'actions', len(ac), r)
