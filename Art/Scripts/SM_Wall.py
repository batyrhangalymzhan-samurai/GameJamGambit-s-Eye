"""
SM_Wall: modular dungeon wall segment, 1 m wide (one tile), tiles seamlessly in X.

  blender -b -P Art/Scripts/SM_Wall.py [-- --theme crypt --no-render]

Output:
  Unity/Assets/_Project/Art/Models/SM_Wall.fbx
  Art/Source/SM_Wall.blend, Art/Source/SM_Wall_preview.png

Layout: pivot bottom centre; x in [-0.5, 0.5]; the brick face points to -Y (Unity +Z);
footprint y in [-0.26, 0.26], height 1.60 m. The plinth course is 0.42 m tall, so it
still shows above 0.3 m floor tiles standing next to the wall. Bricks are bevelled
slabs on a dark mortar core (M_StoneDark); the cap stones are visible from the
top-down camera. The back is a plain face (walls are seen from the front).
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

NAME = "SM_Wall"
BUDGET = (0, 1000)

WIDTH = 1.0
CORE_FRONT, CORE_BACK = -0.20, 0.25
PLINTH_H, CAP_Z, CAP_H = 0.42, 1.50, 0.10
COURSES = 4                      # brick courses between plinth and cap
GAP = 0.02                       # mortar joint
CAP_DEPTH = 0.26                 # cap and plinth overhang to |y| = 0.26
PLINTH_DEPTH = CAP_DEPTH + CORE_FRONT   # 0.06: plinth face flush with the cap overhang
BRICK_DEPTH = 0.05
MIN_BRICK = 0.16


def breaks(rng, offset, lo=0.30, hi=0.48):
    """Vertical joint positions across the module for one course (running bond)."""
    xs, x = [], -WIDTH / 2 + offset
    while x < WIDTH / 2:
        if -WIDTH / 2 + MIN_BRICK < x < WIDTH / 2 - MIN_BRICK and (not xs or x - xs[-1] >= MIN_BRICK):
            xs.append(x)
        x += rng.uniform(lo, hi)
    return [-WIDTH / 2] + xs + [WIDTH / 2]


def stone_outline(x0, x1, y0, y1, rng, seg=0.14, wobble=0.006):
    """Slightly irregular CCW rectangle (local 2D)."""
    rect = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
    pts, _ = H.subdivide_outline(rect, ["e"] * 4, seg, rng)
    cen = H.centroid(pts)
    out = []
    for p in pts:
        corner = any(abs(p.x - cx) < 1e-6 and abs(p.y - cy) < 1e-6 for cx, cy in rect)
        out.append(p if corner else p + (cen - p).normalized() * rng.uniform(-wobble * 0.3, wobble))
    return out


def face_stone(mb, rng, x0, x1, z0, z1, depth, bevel=0.018, drop=0.015, chip_chance=0.35):
    """A bevelled stone on the wall face, protruding `depth` in front of the mortar core."""
    outline = stone_outline(x0 + GAP / 2, x1 - GAP / 2, z0 + GAP / 2, z1 - GAP / 2, rng)
    top = H.offset_polygon(outline, [bevel] * len(outline))
    cen = H.centroid(top)
    ax, ay = rng.uniform(-0.03, 0.03), rng.uniform(-0.03, 0.03)
    d = depth + rng.uniform(-0.008, 0.008)

    def ztop(x, y):
        return d + ax * (x - cen.x) + ay * (y - cen.y)

    ring = H.add_slab(mb, outline, top, -0.02, ztop, drop)
    if rng.random() < chip_chance:
        corner = rng.choice([(x0, z0), (x1, z0), (x1, z1), (x0, z1)])
        H.chip(mb, ring, corner, 0.09, 0.03, 0.025)
    mb.transform(ring.B + ring.W + ring.T, H.wall_matrix(CORE_FRONT))


def build_wall(coll=None, location=(0, 0, 0), seed=7, name=NAME):
    rng = random.Random(seed)
    mb = H.MeshBuilder()
    hw = WIDTH / 2

    # Mortar core: front face dark (shows in the joints), sides/back stone, no top/bottom.
    core = [(-hw, CORE_FRONT), (hw, CORE_FRONT), (hw, CORE_BACK), (-hw, CORE_BACK)]
    B = [mb.vert((x, y, 0.0)) for x, y in core]
    T = [mb.vert((x, y, CAP_Z)) for x, y in core]
    for i, role in enumerate(("StoneDark", "Stone", "Stone", "Stone")):
        j = (i + 1) % 4
        mb.face((B[i], B[j], T[j], T[i]), role)

    # Plinth: big blocks, deeper overhang.
    xs = breaks(rng, rng.uniform(0.35, 0.6), 0.45, 0.6)
    for a, b in zip(xs, xs[1:]):
        face_stone(mb, rng, a, b, 0.0, PLINTH_H, PLINTH_DEPTH, bevel=0.022, drop=0.02)

    # Brick courses, running bond.
    ch = (CAP_Z - PLINTH_H) / COURSES
    for k in range(COURSES):
        z0 = PLINTH_H + k * ch
        off = rng.uniform(0.18, 0.30) if k % 2 == 0 else rng.uniform(0.38, 0.46)
        xs = breaks(rng, off)
        for a, b in zip(xs, xs[1:]):
            face_stone(mb, rng, a, b, z0, z0 + ch, BRICK_DEPTH)

    # Cap stones: full depth, seen from above.
    xs = breaks(rng, rng.uniform(0.25, 0.35), 0.3, 0.38)
    for a, b in zip(xs, xs[1:]):
        outline = stone_outline(a + GAP / 2, b - GAP / 2, -CAP_DEPTH, CAP_DEPTH, rng, seg=0.16)
        top = H.offset_polygon(outline, [0.025] * len(outline))
        cen = H.centroid(top)
        ax, ay = rng.uniform(-0.02, 0.02), rng.uniform(-0.02, 0.02)
        ring = H.add_slab(mb, outline, top, CAP_Z, lambda x, y: CAP_Z + CAP_H + ax * (x - cen.x)
                          + ay * (y - cen.y) - 0.004, 0.02, bottom="Stone")
        H.chip(mb, ring, outline[rng.randrange(len(outline))], 0.1, 0.03, 0.03)

    return mb.build(name, coll, location=location)


def main():
    opt = H.options()
    H.reset_scene(NAME, opt.theme)
    coll = H.collection("Export")
    wall = build_wall(coll)
    H.report(NAME, [wall], BUDGET)
    if H.flipped_faces(wall):
        print("[horse_art] WARNING: %s has %d inconsistent normals" % (NAME, H.flipped_faces(wall)))

    if opt.export:
        H.export_fbx([wall], NAME + ".fbx")

    if opt.render:
        rig = H.preview_rig(opt.theme)
        # Row of three modules (instances) + floor tiles in front: checks the X tiling.
        import SM_Tile_Floor as F
        importlib.reload(F)
        ctx_coll = H.collection("PreviewContext", rig.coll)
        rng = random.Random(4)
        row = []
        for gx in (-1, 0, 1):
            o = bpy.data.objects.new("row_%d" % gx, wall.data)
            o.location = (6.0 + gx, 0, 0)
            ctx_coll.objects.link(o)
            row.append(o)
            t = F.build_variant(rng.choice((1, 2, 3)), ctx_coll, location=(6.0 + gx, -CAP_DEPTH - 0.5, 0))
            t.rotation_euler.z = rng.choice((0, 1, 2, 3)) * math.pi / 2
            row.append(t)
        H.render_panels(rig, [
            dict(objs=[wall], show=[wall], res=(640, 800), yaw=180 + 30, margin=1.1),
            dict(objs=row, show=row, res=(1000, 800), yaw=180, margin=1.03),
        ], H.preview_path(NAME))
        for o in row:
            me = o.data if o.data != wall.data else None
            bpy.data.objects.remove(o)
            if me is not None:
                bpy.data.meshes.remove(me)
        bpy.data.collections.remove(ctx_coll)

    if opt.save:
        H.save_blend(NAME)


if __name__ == "__main__":
    main()
