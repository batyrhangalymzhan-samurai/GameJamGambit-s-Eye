"""
SM_Tile_Rune: stone mark tile with a raised rune.

  blender -b -P Art/Scripts/SM_Tile_Rune.py [-- --theme crypt --no-render]

Output:
  Unity/Assets/_Project/Art/Models/SM_Tile_Rune.fbx
      SM_Tile_Rune            plate (M_Stone)
      +- SM_Tile_Rune_Glyph   the raised rune, a separate mesh with its own material
                              (M_Rune) so it can be highlighted or animated on its own
  Art/Source/SM_Tile_Rune.blend, Art/Source/SM_Tile_Rune_preview.png

The glyph is a diamond frame (it echoes the in-game gold diamond marks) around
Ehwaz, the runic letter for "horse". Glyph stands 2.5 cm proud of the plate top.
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

NAME = "SM_Tile_Rune"
BUDGET = (200, 500)

BEVEL = 0.030
DROP = 0.022
SEG = 0.125

GLYPH_Z0 = H.TILE_H - 0.004   # sunk slightly into the plate, no visible gap
GLYPH_TOP = H.TILE_H + 0.025
GLYPH_BEVEL = 0.009
GLYPH_DROP = 0.008

DIAMOND_R = 0.33              # half-diagonal of the frame
DIAMOND_W = 0.045             # frame stroke width
STROKE_W = 0.034
STAVE_X, STAVE_Y, V_Y = 0.072, 0.11, 0.01    # Ehwaz proportions
# The in-game camera looks toward -Y, so "up" on screen is -Y in Blender: the glyph is
# drawn with its top at -Y to read as an upright "M" from the player's view.


def build_plate(mb, rng):
    square = [(-0.5, -0.5), (0.5, -0.5), (0.5, 0.5), (-0.5, 0.5)]
    wall, _ = H.subdivide_outline(square, ["outer"] * 4, SEG, rng)
    top = H.offset_polygon(wall, [BEVEL] * len(wall))
    cen = H.centroid(top)
    for i, p in enumerate(top):
        top[i] = p + (cen - p).normalized() * rng.uniform(0.0, 0.005)
    ring = H.add_slab(mb, wall, top, 0.0, H.TILE_H, DROP, bottom="Stone")
    for wi in ring.W:
        mb.verts[wi].z += rng.uniform(-0.003, 0.002)
    # a single worn corner, so the mark tile still belongs to the floor set
    H.chip(mb, ring, (0.5, -0.5), 0.13, 0.04, 0.045)


def build_glyph(mb):
    outer = [(DIAMOND_R * math.cos(a), DIAMOND_R * math.sin(a))
             for a in (0, math.pi / 2, math.pi, 1.5 * math.pi)]
    ri = DIAMOND_R - DIAMOND_W * math.sqrt(2)
    inner = [(ri * math.cos(a), ri * math.sin(a))
             for a in (0, math.pi / 2, math.pi, 1.5 * math.pi)]
    H.add_ring_slab(mb, outer, inner, GLYPH_Z0, GLYPH_TOP, GLYPH_BEVEL, GLYPH_DROP, "Rune")

    e = STROKE_W / 2
    top = -STAVE_Y            # screen-top end of the staves
    strokes = [  # (start, end, end extension, start extension)
        ((-STAVE_X, STAVE_Y), (-STAVE_X, top), e, e),           # left stave
        ((STAVE_X, STAVE_Y), (STAVE_X, top), e, e),             # right stave
        ((-STAVE_X, top + e), (0.0, V_Y), e * 0.6, 0.0),        # the "M" diagonals start
        ((STAVE_X, top + e), (0.0, V_Y), e * 0.6, 0.0),         # inside the stave tops
    ]
    for p0, p1, ext, ext0 in strokes:
        H.bevel_slab(mb, H.stroke_outline(p0, p1, STROKE_W, ext, ext0), GLYPH_Z0, GLYPH_TOP,
                     GLYPH_BEVEL, GLYPH_DROP, roles=("Rune", "Rune", "Rune"))


def build_rune(coll=None, location=(0, 0, 0)):
    rng = random.Random(71)
    mb = H.MeshBuilder()
    build_plate(mb, rng)
    plate = mb.build(NAME, coll, location=location)
    gb = H.MeshBuilder()
    build_glyph(gb)
    glyph = gb.build(NAME + "_Glyph", coll, parent=plate)
    return plate, glyph


def main():
    opt = H.options()
    H.reset_scene(NAME, opt.theme)
    coll = H.collection("Export")
    plate, glyph = build_rune(coll)
    H.report(plate.name + " (plate)", [plate])
    H.report(glyph.name, [glyph])
    H.report(NAME + " total", [plate, glyph], BUDGET)
    for o in (plate, glyph):
        if H.flipped_faces(o):
            print("[horse_art] WARNING: %s has %d inconsistent normals" % (o.name, H.flipped_faces(o)))

    if opt.export:
        H.export_fbx([plate], NAME + ".fbx")

    if opt.render:
        rig = H.preview_rig(opt.theme)
        # Context panel: the rune tile in the middle of a 3x3 patch of floor tiles.
        import SM_Tile_Floor as F
        importlib.reload(F)
        ctx_coll = H.collection("PreviewContext", rig.coll)
        rng = random.Random(3)
        ctx = []
        for gx in (-1, 0, 1):
            for gy in (-1, 0, 1):
                if gx == 0 and gy == 0:
                    continue
                o = F.build_variant(rng.choice((1, 2, 3)), ctx_coll, location=(5.0 + gx, gy, 0))
                o.rotation_euler.z = rng.choice((0, 1, 2, 3)) * math.pi / 2
                ctx.append(o)
        ghost = bpy.data.objects.new("ctx_rune", plate.data)
        ghost_glyph = bpy.data.objects.new("ctx_rune_glyph", glyph.data)
        ghost.location = (5.0, 0, 0)
        ghost_glyph.parent = ghost
        for o in (ghost, ghost_glyph):
            ctx_coll.objects.link(o)
        ctx += [ghost, ghost_glyph]
        H.render_panels(rig, [
            dict(objs=[plate, glyph], show=[plate], res=(800, 700), margin=1.12),
            dict(objs=ctx, show=ctx, res=(800, 700), margin=1.02),
        ], H.preview_path(NAME))
        for o in ctx:
            me = o.data if o.data.users == 1 else None
            bpy.data.objects.remove(o)
            if me is not None:
                bpy.data.meshes.remove(me)
        bpy.data.collections.remove(ctx_coll)

    if opt.save:
        H.save_blend(NAME)


if __name__ == "__main__":
    main()
