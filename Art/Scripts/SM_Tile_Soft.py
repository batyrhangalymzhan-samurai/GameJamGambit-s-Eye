"""
SM_Tile_Soft: the jelly board tile (Docs/vision-v1.md). A 1 x 1 x 0.3 m rounded cube with
a strong bevel and an even 8 x 8 grid on top, so a vertex shader can sag and wobble it
softly. No cracks. Smooth normals; one material (M_Jelly). The black/white board colour
is set in-engine.

  blender -b -P Art/Scripts/SM_Tile_Soft.py [-- --theme dream --no-render]

Output:
  Unity/Assets/_Project/Art/Models/SM_Tile_Soft.fbx
  Art/Source/SM_Tile_Soft.blend, Art/Source/SM_Tile_Soft_preview.png

Construction: a subdivided cube projected onto a rounded box (radius ROUND), so the top
grid, the rounded edges and the sides share one seamless set of vertices. The bottom is a
single polygon (never seen). Pivot bottom centre; top at 0.3 m like every tile.
For the shader: object-space z runs 0 (bottom) to 0.3 (top), so z / 0.3 makes a good
"softness" mask that keeps the base planted while the top moves.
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

NAME = "SM_Tile_Soft"
BUDGET = (300, 600)

HALF = 0.5
HEIGHT = H.TILE_H
ROUND = 0.10            # bevel radius: strong, jelly-like
TOP_CELLS = 8           # flat top grid is TOP_CELLS x TOP_CELLS (plus the rounded ring)
TOP_WOBBLE = 0.002      # amplitude of the barely uneven top (peaks ~3 mm)


def axis_samples():
    inner = [-HALF + ROUND + (2 * (HALF - ROUND)) * k / TOP_CELLS for k in range(TOP_CELLS + 1)]
    return [-HALF] + inner + [HALF]


def round_box(p):
    """Project a point of the box surface onto the rounded box."""
    lo = Vector((-HALF + ROUND, -HALF + ROUND, ROUND))
    hi = Vector((HALF - ROUND, HALF - ROUND, HEIGHT - ROUND))
    q = Vector((min(max(p.x, lo.x), hi.x), min(max(p.y, lo.y), hi.y), min(max(p.z, lo.z), hi.z)))
    d = p - q
    return q + d.normalized() * ROUND if d.length > 1e-9 else p


def build_tile(coll=None, location=(0, 0, 0), name=NAME):
    mb = H.MeshBuilder()
    xs = axis_samples()
    zs = [0.0, ROUND, HEIGHT - ROUND, HEIGHT]
    cache = {}

    def v(x, y, z):
        key = (round(x, 6), round(y, 6), round(z, 6))
        if key not in cache:
            cache[key] = mb.vert(round_box(Vector((x, y, z))))
        return cache[key]

    n = len(xs)
    for i in range(n - 1):                                # top grid (normal +Z)
        for j in range(n - 1):
            mb.face((v(xs[i], xs[j], HEIGHT), v(xs[i + 1], xs[j], HEIGHT),
                     v(xs[i + 1], xs[j + 1], HEIGHT), v(xs[i], xs[j + 1], HEIGHT)), "Jelly")
    for i in range(n - 1):                                # four sides
        for k in range(len(zs) - 1):
            a, b, z0, z1 = xs[i], xs[i + 1], zs[k], zs[k + 1]
            mb.face((v(a, -HALF, z0), v(b, -HALF, z0), v(b, -HALF, z1), v(a, -HALF, z1)), "Jelly")
            mb.face((v(b, HALF, z0), v(a, HALF, z0), v(a, HALF, z1), v(b, HALF, z1)), "Jelly")
            mb.face((v(HALF, a, z0), v(HALF, b, z0), v(HALF, b, z1), v(HALF, a, z1)), "Jelly")
            mb.face((v(-HALF, b, z0), v(-HALF, a, z0), v(-HALF, a, z1), v(-HALF, b, z1)), "Jelly")
    ring = ([v(x, -HALF, 0) for x in xs[:-1]] + [v(HALF, y, 0) for y in xs[:-1]] +
            [v(x, HALF, 0) for x in reversed(xs[1:])] + [v(-HALF, y, 0) for y in reversed(xs[1:])])
    mb.face(list(reversed(ring)), "Jelly")               # bottom (normal -Z)
    for i in set(ring):        # the ring sits on the 45-degree point of the arc: drop it to the
        mb.verts[i].z = 0.0    # floor so the base is flat and the pivot is exactly at z = 0
    for v in mb.verts:         # a barely uneven top (+-3 mm, soft and low-frequency): not machined
        if v.z > HEIGHT - 1e-4:
            v.z += TOP_WOBBLE * (math.sin(6.1 * v.x + 0.7) * math.cos(4.7 * v.y - 0.3)
                                 + 0.5 * math.sin(9.3 * (v.x + v.y) + 1.9))
    return mb.build(name, coll, location=location, smooth=True)


def sag(ob, depth=0.07, radius=0.42):
    """Preview only: push the top down like a landing, to show the grid bends smoothly."""
    for vtx in ob.data.vertices:
        c = vtx.co
        r = math.hypot(c.x, c.y)
        f = H.smoothstep(radius, 0.0, r) * (c.z / HEIGHT) ** 2
        c.z -= depth * f
    ob.data.update()


def main():
    opt = H.options(default_theme="dream")
    H.reset_scene(NAME, opt.theme)
    coll = H.collection("Export")
    tile = build_tile(coll)
    H.report(NAME, [tile], BUDGET)
    lo, mean = H.bake_ao(tile, distance=0.25, ground_z=0.0)  # self + floor contact
    print("[horse_art] %s AO min %.2f mean %.2f" % (tile.name, lo, mean))
    if H.flipped_faces(tile):
        print("[horse_art] WARNING: %s has %d inconsistent normals" % (NAME, H.flipped_faces(tile)))

    if opt.export:
        H.export_fbx([tile], NAME + ".fbx")

    if opt.render:
        rig = H.preview_rig(opt.theme)
        ctx_coll = H.collection("PreviewContext", rig.coll)
        dark = H.material("PreviewJellyDark")
        board = []
        for gx in range(-2, 2):
            for gy in range(-2, 2):
                o = bpy.data.objects.new("board", tile.data)
                o.location = (8.5 + gx, gy + 0.5, 0)
                ctx_coll.objects.link(o)
                if (gx + gy) % 2:
                    o.material_slots[0].link = 'OBJECT'
                    o.material_slots[0].material = dark
                board.append(o)
        landed = board[5]                                  # one tile mid-landing
        landed.data = tile.data.copy()
        sag(landed)
        squash = bpy.data.objects.new("squash", landed.data)
        squash.location = (-1.6, 0, 0)
        ctx_coll.objects.link(squash)
        H.render_panels(rig, [
            dict(objs=[tile], show=[tile], yaw=30, res=(620, 620), margin=1.15),
            dict(objs=[squash], show=[squash], yaw=30, res=(620, 620), margin=1.15),
            dict(objs=board, show=board, yaw=0, res=(760, 620), margin=1.02),
        ], H.preview_path(NAME))
        me_sag = landed.data
        for o in board + [squash]:
            bpy.data.objects.remove(o)
        bpy.data.meshes.remove(me_sag)
        bpy.data.collections.remove(ctx_coll)
        bpy.data.materials.remove(dark)

    if opt.save:
        H.save_blend(NAME)


if __name__ == "__main__":
    main()
