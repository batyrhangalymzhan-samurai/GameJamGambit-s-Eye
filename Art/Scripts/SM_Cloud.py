"""
SM_Cloud: background clouds for the dream sky (Docs/vision-v1.md): big, rounded,
stylised cumulus after Maxfield Parrish (towering lobes, a calm flattened base).
Four shapes, low-poly with smooth normals and one material (M_Cloud) so the sky
shader can paint them.

  blender -b -P Art/Scripts/SM_Cloud.py [-- --theme dream --no-render]

Output:
  Unity/Assets/_Project/Art/Models/SM_Cloud_01.fbx .. SM_Cloud_04.fbx
  Art/Source/SM_Cloud.blend, Art/Source/SM_Cloud_preview.png

Construction: each cloud is a cluster of metaballs (a broad base row plus rising billows),
polygonised, sliced flat at the base and decimated to ~900 triangles. Sizes are in
metres (8-18 m wide): place them far behind the board. Pivot bottom centre.
"""
import importlib
import math
import os
import random
import sys

import bpy
from mathutils import Vector


def _scripts_dir():
    try:
        d = os.path.dirname(os.path.abspath(__file__))
        if os.path.isfile(os.path.join(d, "horse_art.py")):
            return d
    except NameError:
        pass
    for t in bpy.data.texts:  # run from Blender's Text Editor
        if t.filepath:
            d = os.path.dirname(bpy.path.abspath(t.filepath))
            if os.path.isfile(os.path.join(d, "horse_art.py")):
                return d
    raise RuntimeError("Can't find Art/Scripts/horse_art.py: open this script from disk")


sys.dont_write_bytecode = True  # keep Art/Scripts free of __pycache__
sys.path.insert(0, _scripts_dir())
import horse_art as H  # noqa: E402
importlib.reload(H)

NAME = "SM_Cloud"
BUDGET = (400, 1500)
TARGET_TRIS = 1000

# Per cloud: (seed, width, height, number of billows, depth, base cut height).
CLOUDS = {
    1: (3, 12.0, 6.0, 6, 5.0, 0.7),    # classic towering cumulus
    2: (8, 16.0, 4.5, 8, 5.5, 0.7),    # long low bank
    3: (15, 8.0, 7.5, 5, 5.0, 2.1),    # tall tower: sliced at its widest, no stem
    4: (21, 10.0, 3.5, 5, 4.0, 0.7),   # small puff
}


def cloud_elements(seed, width, height, billows, depth):
    rng = random.Random(seed)
    # a flat base kept inside the body's footprint (a wider base reads as a shaded "skirt")
    els = [('ELLIPSOID', (0.0, 0.0, 1.4), 1.0, (width * 0.34, depth * 0.24, 1.1))]
    # a central body ties the base to the billows (tall clouds would otherwise float off it)
    els.append(('ELLIPSOID', (0.0, 0.0, 1.6 + height * 0.25), 1.0,
                (width * 0.26, depth * 0.28, max(1.3, height * 0.33))))
    for side in (-1, 1):                                   # rounded ends
        els.append(('BALL', (side * width * 0.36, rng.uniform(-0.3, 0.3), 2.0), rng.uniform(1.5, 1.8),
                    (1, 1, 1)))
    # billows in two staggered rows (front/back) so the cloud has volume seen from above
    for row, (y0, scale) in enumerate(((-depth * 0.18, 1.0), (depth * 0.2, 0.85))):
        for k in range(billows):
            t = (k + 0.5 + 0.5 * row) / (billows + 0.5 * row)
            x = (t - 0.5) * width * 0.7 + rng.uniform(-0.5, 0.5)
            centre = max(0.0, 1.0 - abs(t - 0.5) * 1.6)
            r = (1.4 + 1.4 * centre) * rng.uniform(0.9, 1.1) * scale
            z = 2.0 + max(0.0, height - 2.0 - r) * centre * rng.uniform(0.7, 1.0) * scale
            els.append(('BALL', (x, y0 + rng.uniform(-0.3, 0.3), z), r, (1, 1, 1)))
            if row == 0 and centre > 0.55:                 # crown puffs on the tallest billows
                els.append(('BALL', (x + rng.uniform(-0.8, 0.8), y0 * 0.5, z + r * 0.55),
                            r * 0.78, (1, 1, 1)))
    return els


def build_cloud(index, coll=None, location=(0, 0, 0)):
    seed, width, height, billows, depth, cut = CLOUDS[index]   # Parrish clouds sit on a flat base
    return H.metaball_mesh("%s_%02d" % (NAME, index), cloud_elements(seed, width, height, billows, depth),
                           resolution=0.35, target_tris=TARGET_TRIS, threshold=0.6, cut_below=cut, relax=2,
                           rough=(0.18, 0.3, seed, lambda co, c=cut: H.smoothstep(c, c + 1.2, co.z)),
                           roles=["Cloud"], coll=coll, location=location)


def main():
    opt = H.options(default_theme="dream")
    H.reset_scene(NAME, opt.theme)
    coll = H.collection("Export")
    clouds = []
    x = 0.0
    for i in sorted(CLOUDS):
        c = build_cloud(i, coll)
        w = c.dimensions.x
        c.location = (-(x + w / 2), 0, 0)      # in-game view looks toward -Y: left-to-right 01..04
        x += w + 2.0
        clouds.append(c)
        H.bake_ao(c, distance=2.5, strength=1.2, floor=0.45)   # soft creases between billows
        H.report(c.name, [c], BUDGET)

    if opt.export:
        for c in clouds:
            H.export_fbx([c], c.name + ".fbx")

    if opt.render:
        rig = H.preview_rig(opt.theme)

        def sky():
            rig.ground.hide_render = True

        H.render_panels(rig, [
            dict(objs=clouds, show=clouds, yaw=0, elev=60, res=(1400, 600), margin=1.04, before=sky),
            dict(objs=clouds, show=clouds, yaw=0, elev=12, res=(1400, 600), margin=1.04, before=sky),
        ], H.preview_path(NAME), vertical=True)
        rig.ground.hide_render = False

    if opt.save:
        H.save_blend(NAME)


if __name__ == "__main__":
    main()
