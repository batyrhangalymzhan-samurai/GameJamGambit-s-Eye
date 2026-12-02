"""
SM_LevelMap: pieces for the level map (Docs/vision-v1.md).

  blender -b -P Art/Scripts/SM_LevelMap.py [-- --theme dream --no-render]

Output (Unity/Assets/_Project/Art/Models/):
  SM_LevelIsland.fbx       small floating island node: rounded rock cone, flat plateau with an
                           ivory plate for the level number (M_LevelPlate), gold rim (M_Trim)
                           and 3 gold star sockets on the side facing the camera
      +- SM_LevelIsland_Socket_Number      empty: where the level number goes
      +- SM_LevelIsland_Socket_Star_1..3   empties: where SM_Star sits (1 = left, 3 = right
                                           as seen from the in-game camera)
  SM_LevelIsland_Boss.fbx  the big node for a boss level: same layout scaled up, plus a gold
                           crown ring round the rock and two small rocks floating beside it
      +- SM_LevelIsland_Boss_Socket_Number, ..._Socket_Star_1..3
  SM_LevelPath.fbx         flat glowing path segment between islands: gold edging (M_Trim) with
                           a glowing strip (M_PathGlow). 1 m long from y = 0 toward -Y (Unity +Z):
                           the pivot is at its start, so scale it along its length to fit a gap.
  SM_Star.fbx              chunky faceted reward star (M_Star), upright, faces -Y (Unity +Z),
                           pivot under its lower points; fits a socket at scale 1.
  Art/Source/SM_LevelMap.blend, Art/Source/SM_LevelMap_preview.png

Islands: pivot bottom centre (the rock tip). Plateau heights: normal 1.25 m, boss 1.9 m.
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

NAME = "SM_LevelMap"
ISLAND_BUDGET = (300, 1000)
PATH_BUDGET = (10, 200)
STAR_BUDGET = (20, 200)

# name: (plateau radius, plateau height, seed, boss?)
ISLANDS = {
    "SM_LevelIsland": (0.9, 1.25, 41, False),
    "SM_LevelIsland_Boss": (1.45, 1.9, 43, True),
}
SEG = 20
STAR_R, STAR_r = 0.15, 0.065          # star outer / inner radius
# degrees round Z; 90 = +Y = the side facing the camera. The game camera looks toward -Y, so
# +X is screen-left: socket 1 (58 deg) is the left star as the player sees it.
SOCKET_ANGLES = (58.0, 90.0, 122.0)
PATH_LEN, PATH_HALF_W = 1.0, 0.16


def connect_rings(mb, rings, roles):
    """Join loops of equal size (or a single pole vertex) bottom to top, outward-facing."""
    for i in range(len(rings) - 1):
        A, B, role = rings[i], rings[i + 1], roles[i]
        n = max(len(A), len(B))
        for j in range(n):
            k = (j + 1) % n
            if len(A) == 1:
                mb.face((A[0], B[k], B[j]), role)
            elif len(B) == 1:
                mb.face((A[j], A[k], B[0]), role)
            else:
                mb.face((A[j], A[k], B[k], B[j]), role)


def ring(mb, r, z, rng=None, jitter=0.0, zjit=0.0, phase=0.0, seg=SEG, centre=(0, 0)):
    out = []
    for j in range(seg):
        a = 2 * math.pi * j / seg + phase
        rr = r * (1 + (rng.uniform(-jitter, jitter) if rng else 0.0))
        zz = z + (rng.uniform(-zjit, zjit) if rng else 0.0)
        out.append(mb.vert((centre[0] + rr * math.cos(a), centre[1] + rr * math.sin(a), zz)))
    return out


def rock(mb, R, top, rng, seg=SEG, centre=(0, 0), base_z=0.0, lumpy=0.08):
    """Rounded rock cone from a point at base_z up to a lip just under `top`; returns lip ring."""
    rings = [[mb.vert((centre[0], centre[1], base_z))]]
    height = top - base_z
    for rf, zf in ((0.16, 0.12), (0.4, 0.36), (0.66, 0.62), (0.86, 0.84), (1.0, 0.955)):
        rings.append(ring(mb, R * rf, base_z + height * zf, rng, lumpy, 0.03 * height * (1 - zf),
                          seg=seg, centre=centre))
    connect_rings(mb, rings, ["IslandRock"] * (len(rings) - 1))
    return rings[-1]


def socket_positions(R, top):
    return [Vector((0.72 * R * math.cos(math.radians(a)), 0.72 * R * math.sin(math.radians(a)), top))
            for a in SOCKET_ANGLES]


def build_island(name, coll=None, location=(0, 0, 0)):
    R, top, seed, boss = ISLANDS[name]
    rng = random.Random(seed)
    mb = H.MeshBuilder()
    lip = rock(mb, R, top, rng, seg=SEG if not boss else 18)
    seg = SEG if not boss else 18
    # grassy/gold-lit top band and the plateau, with the raised number plate in the middle
    edge = ring(mb, R * 0.97, top, seg=seg)
    inner = ring(mb, R * 0.5, top, seg=seg)
    plate_rim = ring(mb, R * 0.47, top + 0.018, seg=seg)
    centre = mb.vert((0, 0, top + 0.02))
    connect_rings(mb, [lip, edge, inner, plate_rim, [centre]],
                  ["LevelTop", "LevelTop", "LevelPlate", "LevelPlate"])
    # gold rim round the plateau edge (triangular section: reads round with smooth normals)
    H.add_torus(mb, (0, 0, top + 0.006), (0, 0, 1), R * 0.97, 0.035 * R / 0.9, 24, 3, "Trim")
    # star sockets: a gold ring round a dark cup, on the camera side
    sr = STAR_R * 0.85 * (1.0 if not boss else 1.25)
    for p in socket_positions(R, top):
        H.add_torus(mb, (p.x, p.y, top + 0.012), (0, 0, 1), sr, 0.016, 10, 3, "Trim")
        cup = ring(mb, sr * 0.92, top + 0.004, seg=10, centre=(p.x, p.y))
        mb.face(cup, "StoneDark")
    if boss:
        # a gold crown ring round the rock, and two small rocks floating beside the island
        H.add_torus(mb, (0, 0, top * 0.86), (0, 0, 1), R * 0.9, 0.05, 20, 3, "Trim")
        for side in (-1, 1):
            c = (side * (R + 0.75), 0.35 * side, 0)
            r_s = 0.32 if side < 0 else 0.24
            t_s = top * (0.62 if side < 0 else 0.48)
            lip_s = rock(mb, r_s, t_s, rng, seg=8, centre=c, base_z=t_s - 0.75 * r_s * 3)
            cap = ring(mb, r_s * 0.6, t_s + 0.05, seg=8, centre=c)
            connect_rings(mb, [lip_s, cap, [mb.vert((c[0], c[1], t_s + 0.08))]],
                          ["IslandTop", "IslandTop"])
    ob = mb.build(name, coll, location=location, smooth=True)

    # attach points for the engine: number and the three stars
    def empty(suffix, co):
        e = bpy.data.objects.new("%s_%s" % (name, suffix), None)
        e.empty_display_type = 'PLAIN_AXES'
        e.empty_display_size = 0.15
        (coll or bpy.context.scene.collection).objects.link(e)
        e.parent = ob
        e.location = co
        return e

    empty("Socket_Number", (0, 0, top + 0.02))
    for k, p in enumerate(socket_positions(R, top), 1):
        empty("Socket_Star_%d" % k, (p.x, p.y, top + 0.004))
    return ob


def build_path(coll=None, location=(0, 0, 0)):
    mb = H.MeshBuilder()
    rect = [(-PATH_HALF_W, -PATH_LEN), (PATH_HALF_W, -PATH_LEN), (PATH_HALF_W, 0.0), (-PATH_HALF_W, 0.0)]
    H.bevel_slab(mb, rect, 0.0, 0.05, 0.012, 0.01, roles=("Trim", "Trim", "Trim"), bottom="Trim")
    glow = [(-PATH_HALF_W * 0.62, -PATH_LEN), (PATH_HALF_W * 0.62, -PATH_LEN),
            (PATH_HALF_W * 0.62, 0.0), (-PATH_HALF_W * 0.62, 0.0)]
    H.add_prism(mb, glow, 0.045, 0.058, side="PathGlow", top="PathGlow")
    return mb.build("SM_LevelPath", coll, location=location)


def build_star(coll=None, location=(0, 0, 0)):
    """Five-point star in the XZ plane, faceted: a ridge from the centre to every point on both
    faces (front apex toward -Y). Pivot under the two lower points."""
    mb = H.MeshBuilder()
    rim = 0.016
    apex = 0.05
    outline = []
    for k in range(10):
        a = math.pi / 2 + k * math.pi / 5
        r = STAR_R if k % 2 == 0 else STAR_r
        outline.append((r * math.cos(a), r * math.sin(a)))
    zmin = min(y for _, y in outline)
    front = [mb.vert((x, -rim, y - zmin)) for x, y in outline]
    back = [mb.vert((x, rim, y - zmin)) for x, y in outline]
    cf = mb.vert((0, -apex, -zmin))
    cb = mb.vert((0, apex, -zmin))
    n = len(outline)
    for i in range(n):
        j = (i + 1) % n
        mb.face((front[i], front[j], cf), "Star")     # front facets (normal toward -Y)
        mb.face((back[j], back[i], cb), "Star")       # back facets (normal toward +Y)
        mb.face((front[j], front[i], back[i], back[j]), "Star")   # rim
    return mb.build("SM_Star", coll, location=location)


def main():
    opt = H.options(default_theme="dream")
    H.reset_scene(NAME, opt.theme)
    coll = H.collection("Export")
    island = build_island("SM_LevelIsland", coll, location=(3.2, 0, 0))
    boss = build_island("SM_LevelIsland_Boss", coll, location=(0, 0, 0))
    path = build_path(coll, location=(-2.6, 0.5, 0))
    star = build_star(coll, location=(-3.4, 0, 0))
    for o, dist in ((island, 0.45), (boss, 0.6), (path, 0.08), (star, 0.06)):
        H.bake_ao(o, distance=dist)
    H.report(island.name, [island], ISLAND_BUDGET)
    H.report(boss.name, [boss], ISLAND_BUDGET)
    H.report(path.name, [path], PATH_BUDGET)
    H.report(star.name, [star], STAR_BUDGET)
    for o in (island, boss, path, star):
        if H.flipped_faces(o):
            print("[horse_art] WARNING: %s has %d inconsistent normals" % (o.name, H.flipped_faces(o)))

    if opt.export:
        for o in (island, boss, path, star):
            H.export_fbx([o], o.name + ".fbx")

    if opt.render:
        rig = H.preview_rig(opt.theme)
        ctx_coll = H.collection("PreviewContext", rig.coll)
        # A stretch of the map: island -> boss -> island, plateaus level, paths between them.
        map_z = 2.0
        nodes = []
        for name, src, xy, stars in (("n1", island, (9.0, 3.0), 3), ("b", boss, (12.4, 0.6), 2),
                                     ("n2", island, (16.0, 2.6), 1)):
            R, top, _, _ = ISLANDS[src.name]
            o = bpy.data.objects.new("map_" + name, src.data)
            o.location = (xy[0], xy[1], map_z - top)
            ctx_coll.objects.link(o)
            nodes.append((o, R, top, stars))
        bpy.context.view_layer.update()
        ctx = [o for o, *_ in nodes]
        for (a, ra, ta, _), (b, rb, tb, _) in zip(nodes, nodes[1:]):
            pa = Vector((a.location.x, a.location.y, map_z))
            pb = Vector((b.location.x, b.location.y, map_z))
            d = (pb - pa).normalized()
            start, end = pa + d * ra * 0.97, pb - d * rb * 0.97
            seg = bpy.data.objects.new("map_path", path.data)
            seg.location = start - Vector((0, 0, 0.03))
            seg.rotation_euler.z = math.atan2(d.x, -d.y)
            seg.scale.y = (end - start).length / PATH_LEN
            ctx_coll.objects.link(seg)
            ctx.append(seg)
        for o, R, top, stars in nodes:
            boss_scale = 1.25 if R > 1 else 1.0
            for k, p in enumerate(socket_positions(R, top)):
                if k >= stars:
                    continue
                s = bpy.data.objects.new("map_star", star.data)
                s.location = o.location + p + Vector((0, 0, 0.004))
                s.scale = (boss_scale,) * 3
                s.rotation_euler.x = math.radians(60)   # preview only: face the 60-degree camera
                ctx_coll.objects.link(s)
                ctx.append(s)

        def sky():
            rig.ground.hide_render = True

        H.render_panels(rig, [
            dict(objs=ctx, show=ctx, yaw=0, res=(1300, 700), margin=1.04, before=sky),
            dict(objs=[island], show=[island], yaw=25, res=(620, 700), margin=1.1, before=sky),
            dict(objs=[star], show=[star], yaw=180, elev=20, res=(420, 700), margin=1.3, before=sky),
        ], H.preview_path(NAME))
        rig.ground.hide_render = False
        for o in ctx:
            bpy.data.objects.remove(o)
        bpy.data.collections.remove(ctx_coll)

    if opt.save:
        H.save_blend(NAME)


if __name__ == "__main__":
    main()
