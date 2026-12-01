"""
SM_Column: hall column after Art/Concept/Horse-column-hall.png. Stepped square base,
a square shaft (chamfered corners) of three stacked blocks, gold trim bands at the
foot and under the capital, and glowing turquoise slits on the four faces.

  blender -b -P Art/Scripts/SM_Column.py [-- --theme crypt --no-render]

Output:
  Unity/Assets/_Project/Art/Models/SM_Column.fbx   (M_Stone, M_StoneDark, M_Glow, M_Trim)
  Art/Source/SM_Column.blend, Art/Source/SM_Column_preview.png

Pivot bottom centre; base 0.9 x 0.9 m so it fits one tile; 2.45 m tall.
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

NAME = "SM_Column"
BUDGET = (0, 1000)

SHAFT_HALF = 0.25                    # half-width of the square shaft
SHAFT_CHAMFER = 0.045                # corner chamfer
DRUMS = [(0.28, 0.95), (0.95, 1.62), (1.62, 2.20)]
SLIT = (1.00, 1.56, 0.045)           # glow slit z range and width (on the middle drum)


def square(half):
    return [(-half, -half), (half, -half), (half, half), (-half, half)]


def stone_block(mb, rng, half, z0, z1, bevel, drop, chips=1, bottom=None):
    pts, _ = H.subdivide_outline(square(half), ["e"] * 4, 0.15, rng)
    top = H.offset_polygon(pts, [bevel] * len(pts))
    ring = H.add_slab(mb, pts, top, z0, z1, drop, bottom=bottom)
    for wi in ring.W:
        mb.verts[wi].z += rng.uniform(-0.004, 0.003)
    for _ in range(chips):
        c = rng.choice(square(half))
        H.chip(mb, ring, c, 0.12, 0.035, 0.035)


def shaft_outline(rng, wobble=0.005, twist=0.0):
    """Square with chamfered corners, edges split so blocks can be chipped (CCW)."""
    h, c = SHAFT_HALF, SHAFT_CHAMFER
    base = [(h - c, -h), (h, -h + c), (h, h - c), (h - c, h), (-h + c, h), (-h, h - c),
            (-h, -h + c), (-h + c, -h)]
    pts, _ = H.subdivide_outline(base, ["e"] * 8, 0.14, rng)
    cs, sn = math.cos(twist), math.sin(twist)
    out = []
    for p in pts:
        jit = 1.0 + rng.uniform(-wobble, wobble * 0.5) / h
        out.append((p.x * jit * cs - p.y * jit * sn, p.x * jit * sn + p.y * jit * cs))
    return out


def trim_band(mb, half, z0, z1):
    """Gold band (M_Trim) wrapped round the shaft."""
    h, c = half, SHAFT_CHAMFER + (half - SHAFT_HALF)
    ring = [(h - c, -h), (h, -h + c), (h, h - c), (h - c, h), (-h + c, h), (-h, h - c),
            (-h, -h + c), (-h + c, -h)]
    H.bevel_slab(mb, ring, z0, z1, 0.006, 0.006, roles=("Trim",) * 3, bottom="Trim")


def build_column(coll=None, location=(0, 0, 0), name=NAME, seed=21):
    rng = random.Random(seed)
    mb = H.MeshBuilder()
    stone_block(mb, rng, 0.45, 0.0, 0.16, 0.025, 0.02, chips=2, bottom="Stone")
    stone_block(mb, rng, 0.37, 0.16, 0.28, 0.02, 0.016)
    for z0, z1 in DRUMS:
        pts = shaft_outline(rng, twist=math.radians(rng.uniform(-1.5, 1.5)))
        top = H.offset_polygon(pts, [0.02] * len(pts))
        ring = H.add_slab(mb, pts, top, z0, z1, 0.018)
        if rng.random() < 0.7:
            H.chip(mb, ring, pts[rng.randrange(len(pts))], 0.1, 0.03, 0.03)
    trim_band(mb, SHAFT_HALF + 0.018, 0.28, 0.36)       # gold foot band
    trim_band(mb, SHAFT_HALF + 0.018, 2.10, 2.18)       # gold band under the capital
    stone_block(mb, rng, 0.31, 2.20, 2.31, 0.02, 0.016)          # capital: kept slim so the
    stone_block(mb, rng, 0.36, 2.31, 2.45, 0.022, 0.018, chips=2, bottom="Stone")  # shaft reads from above

    # Glow slits: a dark recessed frame with the turquoise strip inside, on each face.
    face = SHAFT_HALF
    z0, z1, w = SLIT
    for k in range(4):
        rot = k * math.pi / 2
        c, s = math.cos(rot), math.sin(rot)
        for half_w, d0, d1, role in ((w, -0.01, 0.006, "StoneDark"), (w * 0.45, -0.01, 0.012, "Glow")):
            lo, hi = (z0, z1) if role == "StoneDark" else (z0 + 0.03, z1 - 0.03)
            # local rectangle on the +Y face, rotated round Z
            rect = [(-half_w, face + d0), (half_w, face + d0), (half_w, face + d1), (-half_w, face + d1)]
            rect = [(x * c - y * s, x * s + y * c) for x, y in rect]
            H.add_prism(mb, rect, lo, hi, side=role, top=role, bottom=role)
    return mb.build(name, coll, location=location)


def main():
    opt = H.options()
    H.reset_scene(NAME, opt.theme)
    coll = H.collection("Export")
    col = build_column(coll)
    H.report(NAME, [col], BUDGET)
    if H.flipped_faces(col):
        print("[horse_art] WARNING: %s has %d inconsistent normals" % (NAME, H.flipped_faces(col)))

    if opt.export:
        H.export_fbx([col], NAME + ".fbx")

    if opt.render:
        rig = H.preview_rig(opt.theme)
        import SM_Tile_Floor as F
        importlib.reload(F)
        ctx_coll = H.collection("PreviewContext", rig.coll)
        rng = random.Random(6)
        ctx = []
        # A hall: a 3-wide floor run flanked by columns every second row.
        for gx in (-1, 0, 1):
            for gy in range(-2, 2):
                v = 0 if rng.random() < 0.7 else rng.choice((1, 2, 3))
                t = F.build_variant(v, ctx_coll, location=(8.0 + gx, gy, 0))
                t.rotation_euler.z = rng.choice((0, 1, 2, 3)) * math.pi / 2
                ctx.append(t)
        for gx in (-2, 2):
            for gy in (-2, 0):
                o = bpy.data.objects.new("hall_col", col.data)
                o.location = (8.0 + gx, gy, H.TILE_H)   # standing on a floor tile
                ctx_coll.objects.link(o)
                ctx.append(o)
                t = F.build_variant(0, ctx_coll, location=(8.0 + gx, gy, 0))
                ctx.append(t)
        H.render_panels(rig, [
            dict(objs=[col], show=[col], yaw=30, res=(520, 800), margin=1.08),
            dict(objs=ctx, show=ctx, yaw=0, res=(900, 800), margin=1.0),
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
