"""
SM_Tile_Mimic: a floor tile that splits into two stone jaws with teeth, plus the
A_Mimic_Bite animation (closed -> opens -> bite -> settles closed, 0.4 s).

  blender -b -P Art/Scripts/SM_Tile_Mimic.py [-- --theme crypt --no-render]

Output:
  Unity/Assets/_Project/Art/Models/SM_Tile_Mimic.fbx   (one take: "A_Mimic_Bite", 60 fps, 24 frames)
      SM_Tile_Mimic              frame + throat pit (pivot bottom centre, never animated)
      +- SM_Tile_Mimic_JawFar    stone lid + gums + teeth, pivot on its outer hinge edge
      +- SM_Tile_Mimic_JawNear   same, opposite side
      +- SM_Tile_Mimic_Tongue    pivot at the tongue root
  Art/Source/SM_Tile_Mimic.blend, Art/Source/SM_Tile_Mimic_preview.png

Far/near are relative to the in-game camera, which looks toward Blender -Y (Unity +Z):
JawFar is the -Y lid (Unity +Z side). It opens wider and shows its teeth to the camera.
Closed, the mimic is a normal 1x1x0.3 m floor tile with a seam across the middle.
Animation is rigid transform animation on the children (no skinning: cheap on mobile).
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

NAME = "SM_Tile_Mimic"
ANIM = "A_Mimic_Bite"
BUDGET = (1000, 2000)
FPS = 60                 # 24 frames = 0.4 s

RIM_TOP = 0.22           # top of the frame under the lids
PIT = 0.43               # half-size of the mouth opening
SEAM = 0.006             # half gap between the jaws
BEVEL, BEVEL_SEAM, DROP, SEG = 0.030, 0.012, 0.022, 0.1
GUM_Z = 0.196            # underside of the gum ridge
N_LOOP = 32              # points round the mouth loops
EYE_R = 0.045            # glowing eyes in the back of the throat

# Jaw opening angles (degrees) per frame. Interpolation applies to the segment after the key.
JAW_KEYS = {
    "far":  [(0, 0, 'BEZIER'), (8, 85, 'BEZIER'), (10, 88, 'LINEAR'), (13, 3, 'BEZIER'),
             (15, 12, 'BEZIER'), (18, 2, 'BEZIER'), (24, 0, 'BEZIER')],
    "near": [(0, 0, 'BEZIER'), (8, 70, 'BEZIER'), (10, 73, 'LINEAR'), (13, 3, 'BEZIER'),
             (15, 10, 'BEZIER'), (18, 2, 'BEZIER'), (24, 0, 'BEZIER')],
}
TONGUE_KEYS = [(0, 0, 'BEZIER'), (7, 22, 'BEZIER'), (9, 26, 'LINEAR'), (11, 0, 'BEZIER'),
               (16, 7, 'BEZIER'), (20, 0, 'BEZIER'), (24, 0, 'BEZIER')]


# ----------------------------------------------------------------------------- frame + pit
def square_loop(half, n, corner_pull=0.0):
    """n points (n divisible by 4) round a square, CCW from (-h, -h); corners pulled in to round it."""
    per = n // 4
    corners = [(-half, -half), (half, -half), (half, half), (-half, half)]
    pts = []
    for c in range(4):
        a, b = Vector(corners[c]), Vector(corners[(c + 1) % 4])
        for k in range(per):
            p = a.lerp(b, k / per)
            if k == 0:
                p *= 1.0 - corner_pull
            elif corner_pull and k in (1, per - 1):
                p *= 1.0 - corner_pull * 0.25
            pts.append(p)
    return pts


def build_base(coll):
    mb = H.MeshBuilder()
    outer = square_loop(0.5, N_LOOP)
    lip = square_loop(PIT, N_LOOP, 0.12)
    rings = [  # (scale vs lip, z, role of the band above this ring)
        (1.00, RIM_TOP, None),
        (1.04, 0.165, "Flesh"),
        (0.90, 0.085, "Throat"),
    ]
    Bo = [mb.vert((p.x, p.y, 0.0)) for p in outer]
    To = [mb.vert((p.x, p.y, RIM_TOP)) for p in outer]
    R = [[mb.vert((p.x * s, p.y * s, z)) for p in lip] for s, z, _ in rings]
    n = N_LOOP
    for i in range(n):
        j = (i + 1) % n
        mb.face((Bo[i], Bo[j], To[j], To[i]), "Stone")              # outer wall
        mb.face((To[i], To[j], R[0][j], R[0][i]), "Stone")          # rim top
        for k in range(1, len(rings)):                               # throat walls
            mb.face((R[k][j], R[k][i], R[k - 1][i], R[k - 1][j]), rings[k][2])
    centre = mb.vert((0, 0, 0.03))
    for i in range(n):
        mb.face((R[-1][i], R[-1][(i + 1) % n], centre), "Throat")   # throat floor
    mb.face(list(reversed(Bo)), "Stone")
    add_eyes(mb)
    return mb.build(NAME, coll)


# ----------------------------------------------------------------------------- jaws
def tooth(mb, base, length, radius, bend, rng):
    """Curved fang: three square rings and a point, leaning toward the seam."""
    lean = Vector((rng.uniform(-0.006, 0.006), bend, 0))
    spine = [base,
             base + Vector((0, 0, -0.40 * length)) + lean * 0.15,
             base + Vector((0, 0, -0.72 * length)) + lean * 0.5,
             base + Vector((0, 0, -length)) + lean]
    H.add_tube(mb, spine, [radius, radius * 0.78, radius * 0.45], 4, "Teeth",
               tip=True, phase=math.pi / 4, cap_start="Teeth")  # cap hidden in the gum


def build_jaw(coll, parent, side, seed):
    """side = -1 for the far (-Y) jaw, +1 for the near (+Y) jaw."""
    rng = random.Random(seed)
    mb = H.MeshBuilder()
    y_out, y_in = 0.5 * side, SEAM * side
    rect = [(-0.5, y_out), (0.5, y_out), (0.5, y_in), (-0.5, y_in)]
    if side > 0:
        rect = [(-0.5, y_in), (0.5, y_in), (0.5, y_out), (-0.5, y_out)]
    seam_edge = 2 if side < 0 else 0
    tags = ["seam" if i == seam_edge else "outer" for i in range(4)]
    pts, tg = H.subdivide_outline(rect, tags, SEG, rng)
    top = H.offset_polygon(pts, [BEVEL_SEAM if t == "seam" else BEVEL for t in tg])
    cen = H.centroid(top)
    for i, p in enumerate(top):
        top[i] = p + (cen - p).normalized() * rng.uniform(0.0, 0.006)
    ring = H.add_slab(mb, pts, top, RIM_TOP, H.TILE_H, DROP, bottom="Flesh")
    for wi in ring.W:
        mb.verts[wi].z += rng.uniform(-0.004, 0.003)
    H.chip(mb, ring, (0.5 * -side, y_out), 0.13, 0.04, 0.04)

    # Gum ridge under the seam edge: built bevel-down by flipping a slab 180 deg round X.
    gy0, gy1 = 0.012, 0.078
    flip = Matrix.Rotation(math.pi, 4, 'X')
    gum = [(-0.42, gy0), (0.42, gy0), (0.42, gy1), (-0.42, gy1)]
    if side > 0:  # local y is mirrored by the flip; keep the outline CCW
        gum = [(-0.42, -gy1), (0.42, -gy1), (0.42, -gy0), (-0.42, -gy0)]
    H.bevel_slab(mb, gum, -(RIM_TOP + 0.002), -GUM_Z, 0.010, 0.010,
                 roles=("Flesh", "Flesh", "Flesh"), bottom="Flesh", matrix=flip)

    # Teeth hang from the gum and lean toward the seam; the two rows interleave.
    # Closed, they hang inside the throat: outer fangs stay clear of the throat walls,
    # middle teeth clear the tongue.
    count, x0 = (7, -0.36) if side < 0 else (6, -0.30)
    for k in range(count):
        x = x0 + k * 0.12
        edge = min(k, count - 1 - k)
        length = (0.110, 0.095, 0.080, 0.085)[min(edge, 3)] * rng.uniform(0.95, 1.03)
        radius = (0.036, 0.032, 0.028, 0.030)[min(edge, 3)]
        tooth(mb, Vector((x, side * 0.045, GUM_Z + 0.008)), length, radius, -side * 0.024, rng)

    hinge = Vector((0, y_out, H.TILE_H))
    for i in range(len(mb.verts)):
        mb.verts[i] = mb.verts[i] - hinge
    name = NAME + ("_JawFar" if side < 0 else "_JawNear")
    return mb.build(name, coll, parent=parent, location=hinge)


def build_tongue(coll, parent):
    mb = H.MeshBuilder()
    # The throat floor is a funnel (z = 0.03 at the centre, 0.085 at r = 0.39), so the tongue
    # sags from its root in the far wall down the slope and curls up at the tip, resting
    # ~4 mm above the floor (check_exports.py verifies there is no overlap).
    root = Vector((0, -0.40, 0.11))
    spine = [root, Vector((0, -0.28, 0.101)), Vector((0.006, -0.17, 0.084)),
             Vector((0.012, -0.06, 0.067)), Vector((0.020, 0.04, 0.062)),
             Vector((0.028, 0.12, 0.068)), Vector((0.034, 0.185, 0.088))]
    radii = [(0.028, 0.088), (0.027, 0.086), (0.026, 0.080), (0.024, 0.072),
             (0.021, 0.060), (0.016, 0.040)]   # (thickness, half-width)
    H.add_tube(mb, spine, radii, 8, "Flesh", tip=True, cap_start="Flesh", ref=(0, 0, 1))
    for i in range(len(mb.verts)):
        mb.verts[i] = mb.verts[i] - root
    return mb.build(NAME + "_Tongue", coll, parent=parent, location=root)


def add_eyes(mb):
    """Two glowing domes with slit pupils on the back wall of the throat, looking up at
    the camera. Hidden under the far jaw while the tile is closed."""
    look = Vector((0, 0.55, 0.835)).normalized()
    up = Vector((0, -look.z, look.y))            # "up" on the eye, perpendicular to look
    for x in (-0.15, 0.15):
        c = Vector((x, -0.365, 0.118))
        spine = [c + look * (EYE_R * math.cos(math.radians(a))) for a in (90, 60, 30)]
        spine.append(c + look * EYE_R)
        radii = [EYE_R * math.sin(math.radians(a)) for a in (90, 60, 30)]
        H.add_tube(mb, spine, radii, 8, "Eye", tip=True, ref=up)
        slit = [c + (look * math.cos(t) + up * math.sin(t)) * (EYE_R + 0.002)
                for t in (math.radians(-38), 0.0, math.radians(38))]
        H.add_tube(mb, slit, [(0.010, 0.006)] * 3, 4, "Throat", cap_start="Throat",
                   end_cap="Throat", ref=look, phase=math.pi / 4)


def build_mimic(coll=None):
    base = build_base(coll)
    far = build_jaw(coll, base, -1, 101)
    near = build_jaw(coll, base, +1, 202)
    tongue = build_tongue(coll, base)
    return base, far, near, tongue


def animate(far, near, tongue):
    sc = bpy.context.scene
    sc.render.fps = FPS
    sc.frame_start, sc.frame_end = 0, 24
    H.key_rotation(far, 0, JAW_KEYS["far"], ANIM + "_JawFar")
    H.key_rotation(near, 0, [(f, -a, i) for f, a, i in JAW_KEYS["near"]], ANIM + "_JawNear")
    H.key_rotation(tongue, 0, TONGUE_KEYS, ANIM + "_Tongue")
    sc.frame_set(0)


def main():
    opt = H.options()
    H.reset_scene(NAME, opt.theme, fps=FPS)
    coll = H.collection("Export")
    base, far, near, tongue = build_mimic(coll)
    parts = [base, far, near, tongue]
    for o in parts:
        H.report(o.name, [o])
        if H.flipped_faces(o):
            print("[horse_art] WARNING: %s has %d inconsistent normals" % (o.name, H.flipped_faces(o)))
    H.report(NAME + " total", parts, BUDGET)
    animate(far, near, tongue)

    if opt.export:
        H.export_fbx([base], NAME + ".fbx", animated=True, take_name=ANIM)

    if opt.render:
        rig = H.preview_rig(opt.theme)
        import SM_Tile_Floor as F
        importlib.reload(F)
        ctx_coll = H.collection("PreviewContext", rig.coll)
        rng = random.Random(9)
        ctx = []
        for gx in (-1, 0, 1):
            for gy in (-1, 0, 1):
                if gx or gy:
                    o = F.build_variant(rng.choice((1, 2, 3)), ctx_coll, location=(gx, gy, 0))
                    o.rotation_euler.z = rng.choice((0, 1, 2, 3)) * math.pi / 2
                    ctx.append(o)
        frames = [(0, "closed"), (4, "opening"), (9, "open"), (12, "snap"), (15, "rebound")]
        panels = [dict(objs=ctx + parts, show=None, frame=0, res=(640, 640), margin=1.0)]
        for f, _ in frames[1:]:
            panels.append(dict(objs=parts, show=parts, frame=f, camera_frame=9,
                               res=(560, 640), margin=1.04))
        H.render_panels(rig, panels, H.preview_path(NAME))
        for o in ctx:
            me = o.data
            bpy.data.objects.remove(o)
            bpy.data.meshes.remove(me)
        bpy.data.collections.remove(ctx_coll)
        bpy.context.scene.frame_set(0)

    if opt.save:
        H.save_blend(NAME)


if __name__ == "__main__":
    main()
