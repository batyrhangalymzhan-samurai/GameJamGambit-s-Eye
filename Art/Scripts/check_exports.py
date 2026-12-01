"""
check_exports: re-imports every FBX in Unity/Assets/_Project/Art/Models and checks it
against the art standard: hierarchy, triangle budget, materials, pivot (bottom centre),
identity root transforms, and for the mimic that the animation take
"A_Mimic_Bite" is 0.4 s long and matches the source .blend frame by frame.

  blender -b -P Art/Scripts/check_exports.py
Exit code 1 if any check fails.
"""
import math
import os
import sys

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.dont_write_bytecode = True
sys.path.insert(0, HERE)
import horse_art as H  # noqa: E402

# file -> (budget, expected object names, pivot rule)
EXPECT = {
    "SM_Tile_Floor_01.fbx": ((200, 500), ["SM_Tile_Floor_01"], "centre"),
    "SM_Tile_Floor_02.fbx": ((200, 500), ["SM_Tile_Floor_02"], "centre"),
    "SM_Tile_Floor_03.fbx": ((200, 500), ["SM_Tile_Floor_03"], "centre"),
    "SM_Tile_Rune.fbx": ((200, 500), ["SM_Tile_Rune", "SM_Tile_Rune_Glyph"], "centre"),
    "SM_Tile_Mimic.fbx": ((1000, 2000), ["SM_Tile_Mimic", "SM_Tile_Mimic_JawFar",
                                         "SM_Tile_Mimic_JawNear", "SM_Tile_Mimic_Tongue"], "centre"),
    "SM_Wall.fbx": ((0, 1000), ["SM_Wall"], "centre"),
    "SM_Torch.fbx": ((0, 1000), ["SM_Torch", "SM_Torch_Flame"], "wall"),
}
SAMPLE_FRAMES = (0, 4, 9, 12, 15, 24)
failures = []


def check(cond, msg):
    print(("  ok   " if cond else "  FAIL ") + msg)
    if not cond:
        failures.append(msg)


def clear():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.actions):
        for item in list(coll):
            coll.remove(item)


def world_points(objs):
    pts = []
    for o in objs:
        if o.type == 'MESH':
            pts.extend(o.matrix_world @ v.co for v in o.data.vertices)
    return pts


def sample_mimic(names, offset=0):
    """World position of each part's vertex 0 at the sample frames (+ offset)."""
    sc = bpy.context.scene
    out = {}
    for f in SAMPLE_FRAMES:
        sc.frame_set(f + offset)
        bpy.context.view_layer.update()
        for n in names:
            o = bpy.data.objects[n]
            out[(n, f)] = (o.matrix_world @ o.data.vertices[0].co).copy()
    return out


def main():
    # Reference poses from the source file.
    bpy.ops.wm.open_mainfile(filepath=os.path.join(H.SOURCE_DIR, "SM_Tile_Mimic.blend"))
    parts = EXPECT["SM_Tile_Mimic.fbx"][1]
    reference = sample_mimic(parts)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    for fname, (budget, names, pivot) in EXPECT.items():
        print("\n" + fname)
        path = os.path.join(H.MODELS_DIR, fname)
        check(os.path.isfile(path), "file exists")
        if not os.path.isfile(path):
            continue
        clear()
        sc = bpy.context.scene
        sc.render.fps = 60
        animated = fname == "SM_Tile_Mimic.fbx"
        # Exports bake the axis conversion into the data, so importing the same way must give
        # identity root transforms (what Unity will see).
        bpy.ops.import_scene.fbx(filepath=path, axis_forward='-Z', axis_up='Y', use_anim=True,
                                 bake_space_transform=True)
        objs = list(bpy.context.scene.objects)
        got = sorted(o.name for o in objs)
        check(got == sorted(names), "objects %s" % got)
        roots = [o for o in objs if o.parent is None]
        check(len(roots) == 1 and roots[0].name == names[0], "single root %s" % names[0])
        tris = H.tri_count(objs)
        check(budget[0] <= tris <= budget[1], "%d tris within %s" % (tris, budget))
        mats = sorted({s.material.name for o in objs if o.type == 'MESH'
                       for s in o.material_slots if s.material})
        check(all(m.startswith("M_") for m in mats), "role materials %s" % mats)

        sc.frame_set(0)
        bpy.context.view_layer.update()
        pts = world_points(objs)
        lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        size = hi - lo
        print("       bounds x[%.3f, %.3f] y[%.3f, %.3f] z[%.3f, %.3f]" % (lo.x, hi.x, lo.y, hi.y, lo.z, hi.z))
        check(abs(lo.z) < 1e-3, "pivot at the bottom (min z = %.4f)" % lo.z)
        check(abs(lo.x + hi.x) < 0.02, "centred in X")
        if pivot == "centre":
            check(abs(lo.y + hi.y) < 0.02, "centred in Y")
        else:
            check(abs(hi.y) < 1e-3, "back of the mounting plate on y = 0 (wall plane)")
        if fname.startswith("SM_Tile"):
            check(abs(size.x - 1) < 1e-3 and abs(size.y - 1) < 1e-3, "1 x 1 m footprint")
            check(abs(hi.z - H.TILE_H) < 0.03, "top at %.3f m (tile height 0.3)" % hi.z)

        root = roots[0]
        ident = (root.rotation_euler.to_quaternion().angle < 1e-4 and
                 (root.scale - Vector((1, 1, 1))).length < 1e-4)
        check(ident, "root has identity rotation/scale (rot %s, scale %s)"
              % (tuple(round(math.degrees(a), 2) for a in root.rotation_euler), tuple(root.scale)))
        if animated:
            animated_objs = [o for o in objs if o.animation_data and o.animation_data.action]
            acts = [o.animation_data.action for o in animated_objs]
            check(sorted(o.name for o in animated_objs) == sorted(parts[1:]),
                  "only jaws + tongue animated, root untouched: %s" % [a.name for a in acts])
            check(all(a.name.endswith("|A_Mimic_Bite") for a in acts), "take named A_Mimic_Bite")
            start = min(a.frame_range[0] for a in acts)   # the importer starts takes at frame 1
            end = max(a.frame_range[1] for a in acts)
            check(abs((end - start) / 60.0 - 0.4) < 1e-3, "clip length %.3f s" % ((end - start) / 60.0))
            imported = sample_mimic(parts, offset=int(round(start)))
            err = max((imported[k] - reference[k]).length for k in reference)
            check(err < 1e-3, "animated poses match the .blend (max error %.5f m)" % err)

    print("\n%d failure(s)" % len(failures))
    sys.exit(1 if failures else 0)


main()
