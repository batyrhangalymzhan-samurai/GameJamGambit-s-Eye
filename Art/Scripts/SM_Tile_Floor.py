"""
SM_Tile_Floor: stone floor tile. _00 is whole (the main tile, ~70% of the floor);
_01.._03 are the rarer cracked variants.

  blender -b -P Art/Scripts/SM_Tile_Floor.py [-- --theme crypt --no-render]
  (or open in Blender's Text Editor and press Run Script)

Output:
  Unity/Assets/_Project/Art/Models/SM_Tile_Floor_00.fbx .. _03.fbx
  Art/Source/SM_Tile_Floor.blend, Art/Source/SM_Tile_Floor_preview.png

Construction: the 1x1 m plate is split along jagged crack lines into stone pieces.
Each piece is a bevelled slab with a slightly tilted top. Chips are broken bevels.
A dark "crack floor" plane (M_StoneDark) sits inside the tile so cracks read
dark from above even without AO. Pivot = bottom centre, top surface at 0.3 m.
"""
import importlib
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

NAME = "SM_Tile_Floor"
BUDGET = (200, 500)

BASE_TOP = 0.17     # height of the dark crack floor inside the tile
GAP = 0.014         # crack width at the walls
BEVEL_OUT = 0.030   # bevel width on the tile's outer edges (gives the grout line)
BEVEL_CRACK = 0.012 # bevel width along cracks
DROP = 0.022        # bevel height
SEG = 0.125         # outline segment length (more points = more chip/wobble detail)
FLOOR_MIX_WHOLE = 0.7   # share of SM_Tile_Floor_00 in the preview patch (the intended in-game mix)
CHIP_SCALE = (1.3, 1.4)  # global multiplier for chip (inward pull, drop): one knob for all variants

SQUARE = [(-0.5, -0.5), (0.5, -0.5), (0.5, 0.5), (-0.5, 0.5)]

# Variant recipes. Cracks: (start, end, jag points, amplitude[, start_on_crack_index]).
# Chips: (centre, radius, inward pull, drop). sink / tilt (radians) per piece by index.
VARIANTS = {
    0: dict(  # "whole": the main floor tile (~70% of the floor), no cracks, a few soft chips
        seed=5, seg=0.085,  # denser edge: finer chips and bevel wobble on the most-seen tile
        cracks=[],
        chips=[((-0.5, 0.18), 0.10, 0.022, 0.022),
               ((0.5, -0.5), 0.11, 0.026, 0.026),
               ((0.12, 0.5), 0.09, 0.018, 0.020)],
        sink={}, tilt=0.004),
    1: dict(  # "worn": a corner cracked off, a couple of chips
        seed=11,
        cracks=[((0.5, 0.17), (0.15, 0.5), 3, 0.028)],
        chips=[((-0.5, -0.14), 0.15, 0.050, 0.050),
               ((0.22, -0.5), 0.12, 0.035, 0.040),
               ((-0.5, 0.5), 0.14, 0.045, 0.045)],
        sink={1: 0.008}, tilt=0.010),
    2: dict(  # "split": a crack right across, one big corner chip
        seed=23,
        cracks=[((-0.10, 0.5), (0.16, -0.5), 6, 0.045)],
        chips=[((0.5, 0.5), 0.18, 0.065, 0.060),
               ((-0.5, 0.24), 0.12, 0.035, 0.035),
               ((0.5, -0.30), 0.10, 0.030, 0.030)],
        sink={0: 0.004, 1: 0.010}, tilt=0.016),
    3: dict(  # "shattered": a crack across with two branches, sunken piece
        seed=37,
        cracks=[((-0.5, -0.06), (0.5, 0.10), 6, 0.040),
                (None, (0.06, 0.5), 3, 0.035, 2),      # branch up from crack 0, point #2
                (None, (-0.24, -0.5), 2, 0.030, 4)],   # branch down from crack 0, point #4
        chips=[((-0.5, 0.5), 0.16, 0.055, 0.055),
               ((0.5, -0.5), 0.15, 0.050, 0.050),
               ((0.30, 0.5), 0.10, 0.030, 0.030),
               ((-0.5, -0.30), 0.10, 0.030, 0.035)],
        sink={0: 0.004, 1: 0.022, 2: 0.006, 3: 0.012}, tilt=0.022),
}


def split_pieces(recipe, rng):
    pts, tags = H.subdivide_outline(SQUARE, ["outer"] * 4, recipe.get("seg", SEG), rng)
    pieces = [(pts, tags)]
    crack_lines = []
    for spec in recipe["cracks"]:
        start, end, count, amp = spec[:4]
        if start is None:  # branch starting on an earlier crack
            start = crack_lines[0][spec[4]]
        cut = H.jagged_line(start, end, count, amp, rng)
        crack_lines.append(cut)
        for k, (pp, tt) in enumerate(pieces):
            if H.on_boundary(pp, start) and H.on_boundary(pp, end):
                a, b = H.split_polygon(pp, tt, start, end, cut)
                pieces[k:k + 1] = [a, b]
                break
        else:
            raise RuntimeError("crack %s does not split any piece" % (spec,))
    return pieces


def build_variant(index, coll=None, location=(0, 0, 0)):
    recipe = VARIANTS[index]
    rng = random.Random(recipe["seed"])
    mb = H.MeshBuilder()
    pieces = split_pieces(recipe, rng)
    pieces.sort(key=lambda p: (round(H.centroid(p[0]).y, 3), round(H.centroid(p[0]).x, 3)))

    for k, (pts, tags) in enumerate(pieces):
        wall_d = [0.0 if t == "outer" else GAP / 2 for t in tags]
        top_d = [BEVEL_OUT if t == "outer" else GAP / 2 + BEVEL_CRACK for t in tags]
        wall = H.offset_polygon(pts, wall_d)
        top = H.offset_polygon(pts, top_d)
        cen = H.centroid(top)
        for i, p in enumerate(top):  # hand-cut wobble, keeps the top planar
            top[i] = p + (cen - p).normalized() * rng.uniform(0.0, 0.007)

        tilt = recipe["tilt"]
        ax, ay = rng.uniform(-tilt, tilt), rng.uniform(-tilt, tilt)
        sink = recipe["sink"].get(k, 0.0)
        peak = max(ax * (p.x - cen.x) + ay * (p.y - cen.y) for p in wall)
        h0 = H.TILE_H - sink - max(0.0, peak)

        def ztop(x, y, h0=h0, ax=ax, ay=ay, cen=cen):
            return h0 + ax * (x - cen.x) + ay * (y - cen.y)

        ring = H.add_slab(mb, wall, top, 0.0, ztop, DROP)
        for wi in ring.W:  # uneven bevel line
            mb.verts[wi].z += rng.uniform(-0.004, 0.003)
        for c, r, inward, down in recipe["chips"]:
            H.chip(mb, ring, c, r, inward * CHIP_SCALE[0], down * CHIP_SCALE[1])

    # Dark crack floor (inside the stone, only visible through the cracks) + bottom face.
    # A whole tile has no cracks: it skips it and keeps a single material (one submesh).
    if len(pieces) > 1:
        floor = [mb.vert((x, y, BASE_TOP)) for x, y in SQUARE]
        mb.face(floor, "StoneDark")
    bottom = [mb.vert((x, y, 0.0)) for x, y in reversed(SQUARE)]
    mb.face(bottom, "Stone")

    return mb.build("%s_%02d" % (NAME, index), coll, location=location)


def main():
    opt = H.options()
    H.reset_scene(NAME, opt.theme)
    coll = H.collection("Export")
    # Laid out so the in-game camera (looking toward -Y) reads them 00..03 left to right.
    tiles = [build_variant(i, coll, location=((1.5 - i) * 1.25, 0, 0)) for i in sorted(VARIANTS)]
    for t in tiles:
        H.report(t.name, [t], BUDGET)
        if H.flipped_faces(t):
            print("[horse_art] WARNING: %s has %d inconsistent normals" % (t.name, H.flipped_faces(t)))

    if opt.export:
        for t in tiles:
            H.export_fbx([t], t.name + ".fbx")

    if opt.render:
        rig = H.preview_rig(opt.theme)
        # Panel 2: a 5x5 patch with the intended mix (70% whole tiles, cracks rare) and random
        # 90-degree rotations, to check how the floor tiles.
        patch_coll = H.collection("PreviewPatch", rig.coll)
        rng = random.Random(5)
        patch = []
        for gx in range(5):
            for gy in range(5):
                src = tiles[0] if rng.random() < FLOOR_MIX_WHOLE else rng.choice(tiles[1:])
                o = bpy.data.objects.new("patch_%d_%d" % (gx, gy), src.data)
                o.location = (7.0 + gx - 2.0, gy - 2.0, 0)
                o.rotation_euler.z = rng.choice((0, 1, 2, 3)) * 1.5707963
                patch_coll.objects.link(o)
                patch.append(o)
        H.render_panels(rig, [
            dict(objs=tiles, show=tiles + [rig.ground], res=(1400, 700), margin=1.05),
            dict(objs=patch, show=patch + [rig.ground], res=(800, 700), margin=1.02),
        ], H.preview_path(NAME))
        for o in patch:
            bpy.data.objects.remove(o)
        bpy.data.collections.remove(patch_coll)

    if opt.save:
        H.save_blend(NAME)


if __name__ == "__main__":
    main()
