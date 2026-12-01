"""
SM_Sarcophagus: crypt decor after Art/Concept/Horse-crypt.png. A stone sarcophagus on a
plinth with a closed gabled lid, a carved panel on each long side holding a gold diamond
with laurel strokes, and candles on the plinth ends.

  blender -b -P Art/Scripts/SM_Sarcophagus.py [-- --theme crypt --no-render]

Output:
  Unity/Assets/_Project/Art/Models/SM_Sarcophagus.fbx
      SM_Sarcophagus            stone + carving (M_Stone, M_StoneDark, M_Trim gold)
      +- SM_Sarcophagus_Candles candles (M_Wax, M_CandleFlame amber emission), a separate
                                object: switch it off or drop it on weak phones, and the
                                main mesh keeps only three materials
  Art/Source/SM_Sarcophagus.blend, Art/Source/SM_Sarcophagus_preview.png

Pivot bottom centre; 1.0 x 0.6 m footprint (fits one tile lengthwise along X), 0.78 m
tall. It stands on top of a floor tile, so place it at y = 0.3 in Unity.
"""
import importlib
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Vector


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

NAME = "SM_Sarcophagus"
BUDGET = (0, 1000)

PLINTH_X, PLINTH_Y = 0.50, 0.30
BODY_X, BODY_Y = 0.37, 0.25      # body half-extents (plinth ends left free for candles)
BODY_Z0, BODY_Z1 = 0.10, 0.56
LID_HALF = 0.40                  # half-length of the lid
# Lid cross-section (y, z above the body top): flat-topped gable, as in the concept.
LID_PROFILE = [(-0.28, 0.0), (0.28, 0.0), (0.28, 0.05), (0.14, 0.14), (-0.14, 0.14), (-0.28, 0.05)]
# Lid profile space -> world: local x -> world y, local y -> world z, local z -> world x.
LID_MATRIX = Matrix(((0, 0, 1, 0), (1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
# Candles: (x, y, height, radius) on the plinth ends.
CANDLES = [(0.44, -0.16, 0.16, 0.024), (0.445, 0.0, 0.11, 0.021), (0.435, 0.15, 0.07, 0.02),
           (-0.44, 0.13, 0.13, 0.023), (-0.445, -0.06, 0.08, 0.02)]


def rect(x0, x1, y0, y1):
    return [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]


def side_matrix(sign):
    """Local wall plane of a long side (x along the side, y up, z outward)."""
    if sign < 0:
        return H.wall_matrix(-BODY_Y)
    return Matrix.Rotation(math.pi, 4, 'Z') @ H.wall_matrix(-BODY_Y)


def side_panel(mb, sign):
    m = side_matrix(sign)
    cz = (BODY_Z0 + BODY_Z1) / 2
    hw, hh = 0.30, 0.17
    # Dark recess frame with a raised stone panel inside.
    H.bevel_slab(mb, rect(-hw, hw, cz - hh, cz + hh), -0.004, 0.006, 0.004, 0.004,
                 roles=("StoneDark",) * 3, matrix=m)
    H.bevel_slab(mb, rect(-hw + 0.025, hw - 0.025, cz - hh + 0.025, cz + hh - 0.025),
                 -0.004, 0.016, 0.008, 0.007, matrix=m)
    # Gold emblem: a diamond with three laurel leaves on either side.
    first = len(mb.verts)
    r, w = 0.09, 0.02
    outer = [(r * math.cos(a), cz + r * math.sin(a)) for a in (0, math.pi / 2, math.pi, 1.5 * math.pi)]
    ri = r - w * math.sqrt(2)
    inner = [(ri * math.cos(a), cz + ri * math.sin(a)) for a in (0, math.pi / 2, math.pi, 1.5 * math.pi)]
    H.add_ring_slab(mb, outer, inner, 0.012, 0.024, 0.004, 0.004, "Trim")
    for side in (-1, 1):
        for t in (-0.55, 0.0, 0.55):
            a = t + side * 0.25            # leaves follow an arc round the diamond
            cx, cy = side * 0.16 * math.cos(t * 0.6), cz + 0.095 * math.sin(t)
            d = Vector((-math.sin(a) * side, math.cos(a))).normalized() * 0.032
            leaf = H.stroke_outline((cx - d.x, cy - d.y), (cx + d.x, cy + d.y), 0.026, 0.006)
            H.bevel_slab(mb, leaf, 0.012, 0.022, 0.004, 0.003, roles=("Trim",) * 3)
    mb.transform(range(first, len(mb.verts)), m)


def candle(mb, x, y, h, r):
    base = Vector((x, y, BODY_Z0 - 0.002))
    top = base + Vector((0, 0, h))
    H.add_tube(mb, [base, base + Vector((0, 0, h * 0.6)), top], [r, r * 0.97, r * 0.92], 6, "Wax",
               end_cap="Wax", phase=0.3)
    f0 = top + Vector((0, 0, -0.004))
    H.add_tube(mb, [f0, f0 + Vector((0.002, 0, 0.022)), f0 + Vector((-0.002, 0, 0.05))],
               [r * 0.5, r * 0.55], 4, "CandleFlame", tip=True, cap_start="CandleFlame")


def build_sarcophagus(coll=None, location=(0, 0, 0), name=NAME, seed=17):
    rng = random.Random(seed)
    mb = H.MeshBuilder()
    # Plinth.
    pts, _ = H.subdivide_outline(rect(-PLINTH_X, PLINTH_X, -PLINTH_Y, PLINTH_Y), ["e"] * 4, 0.16, rng)
    ring = H.add_slab(mb, pts, H.offset_polygon(pts, [0.022] * len(pts)), 0.0, BODY_Z0, 0.018,
                      bottom="Stone")
    H.chip(mb, ring, (PLINTH_X, -PLINTH_Y), 0.12, 0.04, 0.04)
    # Body.
    pts, _ = H.subdivide_outline(rect(-BODY_X, BODY_X, -BODY_Y, BODY_Y), ["e"] * 4, 0.16, rng)
    ring = H.add_slab(mb, pts, H.offset_polygon(pts, [0.016] * len(pts)), BODY_Z0 - 0.01, BODY_Z1, 0.014)
    H.chip(mb, ring, (-BODY_X, BODY_Y), 0.1, 0.03, 0.03)
    for sign in (-1, 1):
        side_panel(mb, sign)
    # Closed gabled lid, slightly overhanging.
    first = len(mb.verts)
    H.add_profile_solid(mb, LID_PROFILE, lambda u, v: LID_HALF, bevel=0.015, rim_in=0.012,
                        role="Stone", matrix=LID_MATRIX)
    mb.transform(range(first, len(mb.verts)), Matrix.Translation((0, 0, BODY_Z1)))
    sarc = mb.build(name, coll, location=location)
    cb = H.MeshBuilder()
    for c in CANDLES:
        candle(cb, *c)
    candles = cb.build(name + "_Candles", coll, parent=sarc)
    return sarc, candles


def main():
    opt = H.options()
    H.reset_scene(NAME, opt.theme)
    coll = H.collection("Export")
    sarc, candles = build_sarcophagus(coll)
    H.report(NAME, [sarc])
    H.report(candles.name, [candles])
    H.report(NAME + " total", [sarc, candles], BUDGET)

    if opt.export:
        H.export_fbx([sarc], NAME + ".fbx")

    if opt.render:
        rig = H.preview_rig(opt.theme)
        import SM_Tile_Floor as F
        import SM_Wall as W
        importlib.reload(F)
        importlib.reload(W)
        ctx_coll = H.collection("PreviewContext", rig.coll)
        rng = random.Random(4)
        ctx = []
        # A crypt corner: floor, a wall behind, the sarcophagus standing on the tiles.
        for gx in (-1, 0, 1):
            for gy in (0, -1):
                v = 0 if rng.random() < 0.7 else rng.choice((1, 2, 3))
                t = F.build_variant(v, ctx_coll, location=(8.0 + gx, gy, 0))
                t.rotation_euler.z = rng.choice((0, 1, 2, 3)) * math.pi / 2
                ctx.append(t)
            w = W.build_wall(ctx_coll, location=(8.0 + gx, -1.5 - W.CAP_DEPTH, 0), seed=7 + gx,
                             name="ctx_wall")
            w.rotation_euler.z = math.pi        # brick face toward the camera / room
            ctx.append(w)
        o = bpy.data.objects.new("ctx_sarc", sarc.data)
        o.location = (8.0, -0.75, H.TILE_H)
        oc = bpy.data.objects.new("ctx_candles", candles.data)
        oc.parent = o
        for x in (o, oc):
            ctx_coll.objects.link(x)
            ctx.append(x)
        H.render_panels(rig, [
            dict(objs=[sarc, candles], show=[sarc], yaw=30, res=(700, 700), margin=1.1),
            dict(objs=[sarc, candles], show=[sarc], yaw=180 + 20, res=(700, 700), margin=1.1),
            dict(objs=ctx, show=ctx, yaw=0, res=(800, 700), margin=1.0),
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
