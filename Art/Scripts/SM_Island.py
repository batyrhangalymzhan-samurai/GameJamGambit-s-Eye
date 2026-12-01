"""
SM_Island: floating rock islands for depth, far from the board (Docs/vision-v1.md).
Stylised and rounded: a softly domed plateau on top (M_IslandTop, catches the warm gold
light) over a lumpy rock cone tapering to a point underneath (M_IslandRock, cobalt).
Three shapes, low-poly with smooth normals.

  blender -b -P Art/Scripts/SM_Island.py [-- --theme dream --no-render]

Output:
  Unity/Assets/_Project/Art/Models/SM_Island_01.fbx .. SM_Island_03.fbx
  Art/Source/SM_Island.blend, Art/Source/SM_Island_preview.png

Construction: metaball clusters (plateau ellipsoid + a descending chain of shrinking
rocks + side lumps), polygonised and decimated to ~900 triangles; the plateau top is
pressed flatter. Sizes in metres (4-7 m wide, 6-9 m tall). Pivot bottom centre (the tip).
"""
import importlib
import math
import os
import random
import sys

import bpy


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

NAME = "SM_Island"
BUDGET = (400, 1500)
TARGET_TRIS = 900

# Per island: (seed, plateau width, plateau depth, height of plateau, extra plateaus)
ISLANDS = {
    1: (4, 6.5, 5.0, 6.0, []),                              # wide plateau
    2: (9, 3.8, 3.4, 8.5, []),                              # tall spire
    3: (13, 4.8, 4.0, 6.5, [(2.0, 0.3, -1.0, 0.65)]),       # twin-lobed: (dx, dy, dz, scale)
}


def island_elements(seed, width, depth, top, extras):
    rng = random.Random(seed)
    els = []

    def plateau(cx, cy, cz, s):
        els.append(('ELLIPSOID', (cx, cy, cz), 1.0, (width * 0.5 * s, depth * 0.5 * s, 1.15 * s)))
        # underside: a chain of shrinking rocks starting right under the plateau, drifting a little
        steps = 7
        x, y = cx, cy
        for k in range(steps):
            t = k / (steps - 1)
            z = cz - 0.3 * s - (cz - 1.1) * s * t ** 0.9
            r = (width * 0.44 * (1 - t) ** 0.8 + 0.4) * s
            x += rng.uniform(-0.22, 0.22) * s
            y += rng.uniform(-0.18, 0.18) * s
            els.append(('BALL', (x, y, z), r, (1, 1, 1)))
            if 1 <= k <= 3:                                # lumps on the upper flanks
                a = rng.uniform(0, 2 * math.pi)
                els.append(('BALL', (x + math.cos(a) * r * 0.65, y + math.sin(a) * r * 0.55,
                                     z + rng.uniform(-0.2, 0.3)), r * 0.55, (1, 1, 1)))

    plateau(0.0, 0.0, top, 1.0)
    for dx, dy, dz, s in extras:
        plateau(dx, dy, top + dz, s)
    return els


def make_shape(top):
    def flatten_top(v):
        lid = top + 0.35
        if v.z > lid:
            v.z = lid + (v.z - lid) * 0.55          # softly domed, not a hard cap
        return v
    return flatten_top


def roles_for(top):
    def role(center, normal):
        # upward-facing faces in the upper part = plateau (works for every lobe)
        return "IslandTop" if normal.z > 0.72 and center.z > top * 0.6 else "IslandRock"
    return role


def build_island(index, coll=None, location=(0, 0, 0)):
    seed, width, depth, top, extras = ISLANDS[index]
    return H.metaball_mesh("%s_%02d" % (NAME, index), island_elements(seed, width, depth, top, extras),
                           resolution=0.3, target_tris=TARGET_TRIS, threshold=0.6,
                           shape=make_shape(top), roles=roles_for(top), coll=coll, location=location)


def main():
    opt = H.options(default_theme="dream")
    H.reset_scene(NAME, opt.theme)
    coll = H.collection("Export")
    islands = []
    x = 0.0
    for i in sorted(ISLANDS):
        o = build_island(i, coll)
        w = o.dimensions.x
        o.location = (-(x + w / 2), 0, 0)      # in-game view looks toward -Y: left-to-right 01..03
        x += w + 2.5
        islands.append(o)
        H.report(o.name, [o], BUDGET)

    if opt.export:
        for o in islands:
            H.export_fbx([o], o.name + ".fbx")

    if opt.render:
        rig = H.preview_rig(opt.theme)

        def sky():
            rig.ground.hide_render = True

        H.render_panels(rig, [
            dict(objs=islands, show=islands, yaw=0, elev=60, res=(1300, 650), margin=1.04, before=sky),
            dict(objs=islands, show=islands, yaw=0, elev=12, res=(1300, 650), margin=1.04, before=sky),
        ], H.preview_path(NAME), vertical=True)
        rig.ground.hide_render = False

    if opt.save:
        H.save_blend(NAME)


if __name__ == "__main__":
    main()
