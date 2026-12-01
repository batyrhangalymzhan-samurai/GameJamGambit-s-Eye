"""
SM_Bridge_Edge: edge module for the bridge over the abyss, after
Art/Concept/Horse-chasm-bridge.png. A 1 m stone deck strip whose railing is a stone
parapet (a low curb with one merlon block per module); under it the rock breaks off
into a jagged drop. Tiles seamlessly in X.

  blender -b -P Art/Scripts/SM_Bridge_Edge.py [-- --theme crypt --no-render]

Output:
  Unity/Assets/_Project/Art/Models/SM_Bridge_Edge.fbx   (M_Stone, M_StoneDark)
  Art/Source/SM_Bridge_Edge.blend, Art/Source/SM_Bridge_Edge_preview.png

Layout: x in [-0.5, 0.5]; the track side faces -Y (like SM_Wall's front), the abyss is
on +Y. The deck top is at z = 0.3, flush with the floor tiles. PIVOT: z = 0 is the tile
base level (not the bottom of the rock, which hangs to z = -1.6), centred in X and on
the 0.6 m deck in Y; the rock bulges up to ~0.3 m further out on the abyss side. Placed beside a track tile it lines up like the tiles do: deck
centre 0.8 m from the tile centre, rotated so +Y points away from the track.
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

NAME = "SM_Bridge_Edge"
BUDGET = (0, 1000)

DECK_Y = 0.30           # deck half-depth
DECK_BOTTOM = -0.35
RAIL_Y = 0.15           # parapet line (toward the abyss side)
MERLON_HALF = 0.21      # half-width of the merlon block: 0.58 m gaps between blocks
DROP_RINGS = [          # (z, scale x, scale y, shift toward the abyss, role of the band above)
    (-0.55, 1.00, 1.05, 0.20, "Stone"),     # bulges out past the cornice so the broken
    (-0.92, 0.88, 0.85, 0.28, "Stone"),     # rock shows from the 60-degree camera
    (-1.30, 0.62, 0.55, 0.22, "StoneDark"),
]
TIP_Z = -1.6


def box(mb, x0, x1, y0, y1, z0, z1, bevel=0.012, drop=0.012, role="Stone"):
    rect = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
    H.bevel_slab(mb, rect, z0, z1, bevel, drop, roles=(role, role, role), bottom=role)


def build_edge(coll=None, location=(0, 0, 0), name=NAME, seed=31):
    rng = random.Random(seed)
    mb = H.MeshBuilder()
    rect = [(-0.5, -DECK_Y), (0.5, -DECK_Y), (0.5, DECK_Y), (-0.5, DECK_Y)]

    # Deck slab: bevelled like a floor tile so the seam with the track matches.
    pts, _ = H.subdivide_outline(rect, ["e"] * 4, 0.125, rng)
    top = H.offset_polygon(pts, [0.03] * len(pts))
    ring = H.add_slab(mb, pts, top, DECK_BOTTOM, H.TILE_H, 0.022)
    for wi in ring.W:
        mb.verts[wi].z += rng.uniform(-0.004, 0.003)
    H.chip(mb, ring, (0.35, DECK_Y), 0.12, 0.04, 0.05)
    H.chip(mb, ring, (-0.5, DECK_Y), 0.1, 0.03, 0.04)

    # Cornice band along the abyss face.
    box(mb, -0.5, 0.5, DECK_Y - 0.02, DECK_Y + 0.06, 0.06, 0.20, bevel=0.015, drop=0.015)

    # Parapet: a low curb along the whole module + one chunky merlon in the middle.
    curb = H.TILE_H + 0.16
    pts, _ = H.subdivide_outline([(-0.5, RAIL_Y - 0.11), (0.5, RAIL_Y - 0.11), (0.5, RAIL_Y + 0.11),
                                  (-0.5, RAIL_Y + 0.11)], ["e"] * 4, 0.2, rng)
    ring = H.add_slab(mb, pts, H.offset_polygon(pts, [0.018] * len(pts)), H.TILE_H - 0.02, curb, 0.016)
    H.chip(mb, ring, (0.5, RAIL_Y + 0.11), 0.1, 0.03, 0.03)
    m = [(-MERLON_HALF, RAIL_Y - 0.12), (MERLON_HALF, RAIL_Y - 0.12), (MERLON_HALF, RAIL_Y + 0.12),
         (-MERLON_HALF, RAIL_Y + 0.12)]
    pts, _ = H.subdivide_outline(m, ["e"] * 4, 0.12, rng)
    ring = H.add_slab(mb, pts, H.offset_polygon(pts, [0.022] * len(pts)), curb - 0.02,
                      lambda x, y: 0.74 + 0.03 * x, 0.02)
    H.chip(mb, ring, (MERLON_HALF, RAIL_Y - 0.12), 0.09, 0.03, 0.04)
    H.chip(mb, ring, (-MERLON_HALF, RAIL_Y + 0.12), 0.08, 0.025, 0.03)

    # The drop: the deck's underside breaks into a tapering, jagged rock mass.
    loop, _ = H.subdivide_outline(rect, ["e"] * 4, 0.15, rng)
    n = len(loop)
    rings = [[mb.vert((p.x, p.y, DECK_BOTTOM + 0.002)) for p in loop]]
    for z, sx, sy, shift, _ in DROP_RINGS:
        rings.append([mb.vert((p.x * sx + rng.uniform(-0.03, 0.03),
                               p.y * sy + shift + rng.uniform(-0.04, 0.04),
                               z + rng.uniform(-0.07, 0.07))) for p in loop])
    roles = ["Stone"] + [r[4] for r in DROP_RINGS[1:]]
    for k in range(len(rings) - 1):
        A, B = rings[k], rings[k + 1]
        for i in range(n):
            j = (i + 1) % n
            mb.face((B[i], B[j], A[j], A[i]), roles[k])
    tip = mb.vert((rng.uniform(-0.05, 0.05), 0.10, TIP_Z))
    last = rings[-1]
    for i in range(n):
        mb.face((tip, last[(i + 1) % n], last[i]), "StoneDark")
    return mb.build(name, coll, location=location)


def main():
    opt = H.options()
    H.reset_scene(NAME, opt.theme)
    coll = H.collection("Export")
    edge = build_edge(coll)
    H.report(NAME, [edge], BUDGET)
    if H.flipped_faces(edge):
        print("[horse_art] WARNING: %s has %d inconsistent normals" % (NAME, H.flipped_faces(edge)))

    if opt.export:
        H.export_fbx([edge], NAME + ".fbx")

    if opt.render:
        rig = H.preview_rig(opt.theme)
        import SM_Tile_Floor as F
        importlib.reload(F)
        ctx_coll = H.collection("PreviewContext", rig.coll)
        rng = random.Random(2)
        ctx = []
        # A 1-tile-wide bridge: track tiles with edge modules on both sides, over the void.
        for gy in range(-2, 2):
            v = 0 if rng.random() < 0.7 else rng.choice((1, 2, 3))
            ctx.append(F.build_variant(v, ctx_coll, location=(8.0, gy, 0)))
            for side in (-1, 1):
                o = bpy.data.objects.new("bridge_edge", edge.data)
                o.location = (8.0 + side * (0.5 + DECK_Y), gy, 0)
                o.rotation_euler.z = -side * math.pi / 2   # +Y (abyss) points away from the track
                ctx_coll.objects.link(o)
                ctx.append(o)

        def abyss(z):
            def f():
                rig.ground.location.z = z
            return f

        H.render_panels(rig, [
            dict(objs=[edge], show=[edge], yaw=35, res=(620, 800), margin=1.08, before=abyss(-6)),
            dict(objs=ctx, show=ctx, yaw=0, res=(800, 800), margin=1.0, before=abyss(-6)),
        ], H.preview_path(NAME))
        rig.ground.location.z = 0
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
