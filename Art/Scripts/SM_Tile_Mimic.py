"""
SM_Tile_Mimic: a floor tile that splits into two stone jaws with teeth, plus the
A_Mimic_Bite animation (closed -> opens -> bite -> settles closed, 0.4 s).

  blender -b -P Art/Scripts/SM_Tile_Mimic.py [-- --theme crypt --no-render]

Output:
  Unity/Assets/_Project/Art/Models/SM_Tile_Mimic.fbx   (one take: "A_Mimic_Bite", 60 fps, 24 frames)
      SM_Tile_Mimic              frame + throat pit (pivot bottom centre, never animated)
      +- SM_Tile_Mimic_JawFar    stone lid + gums + teeth, pivot on its outer hinge edge
      +- SM_Tile_Mimic_JawNear   same, opposite side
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
# The single amber eye in the throat: a wide almond like the HUD "Oko", with a slit pupil.
EYE_HALF_W, EYE_HALF_H = 0.17, 0.075     # almond half-width / half-height
EYE_CENTER = (0.0, -0.30, 0.108)        # back half of the throat: what the 60-degree camera sees
EYE_LOOK = (0.0, 0.5, 0.866)            # faces up toward the camera behind the player

# Jaw opening angles (degrees) per frame. Interpolation applies to the segment after the key.
JAW_KEYS = {
    "far":  [(0, 0, 'BEZIER'), (8, 85, 'BEZIER'), (10, 88, 'LINEAR'), (13, 3, 'BEZIER'),
             (15, 12, 'BEZIER'), (18, 2, 'BEZIER'), (24, 0, 'BEZIER')],
    "near": [(0, 0, 'BEZIER'), (8, 70, 'BEZIER'), (10, 73, 'LINEAR'), (13, 3, 'BEZIER'),
             (15, 10, 'BEZIER'), (18, 2, 'BEZIER'), (24, 0, 'BEZIER')],
}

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
    add_eye(mb)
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
    # middle teeth clear the eye.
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


def almond(half_w, half_h, n=12):
    """Pointed almond made of two circular arcs, CCW, centred on the origin."""
    if half_w < half_h:  # a tall almond (the pupil) is a wide one turned 90 degrees
        return [(-y, x) for x, y in almond(half_h, half_w, n)]
    r = (half_w * half_w + half_h * half_h) / (2 * half_h)   # arc through (+-w, 0), (0, -h)
    a0 = math.asin(half_w / r)
    lower = [(r * math.sin(a), (r - half_h) - r * math.cos(a))
             for a in (-a0 + 2 * a0 * k / n for k in range(n))]   # left to right
    return lower + [(-x, -y) for x, y in lower]                   # then the upper arc back


def add_eye(mb):
    """One large amber eye in the throat (M_Eye), in a flesh lid rim, with a vertical slit
    pupil (M_Throat). Built in its own plane, then turned to face the camera."""
    look = Vector(EYE_LOOK).normalized()
    up = Vector((0, -look.z, look.y))                  # eye's "up", across the throat
    side = up.cross(look)                              # completes a right-handed frame
    to_world = Matrix((side.to_4d(), up.to_4d(), look.to_4d(), (0, 0, 0, 1))).transposed()
    to_world.translation = EYE_CENTER
    first = len(mb.verts)
    H.add_profile_solid(mb, almond(EYE_HALF_W + 0.035, EYE_HALF_H + 0.03), lambda u, v: 0.012,
                        bevel=0.008, rim_in=0.006, role="Flesh")              # lid rim
    first_eye = len(mb.verts)
    H.add_profile_solid(mb, almond(EYE_HALF_W, EYE_HALF_H, 14), lambda u, v: 0.016, bevel=0.006,
                        rim_in=0.004, role="Eye", spacing=0.035, bulge=0.02, reach=0.06)
    # push the lens forward so it sits on the rim
    for i in range(first_eye, len(mb.verts)):
        mb.verts[i].z += 0.012
    # Slit pupil, bent over the domed lens so it stays one unbroken slit.
    lens_cap = H.offset_polygon(almond(EYE_HALF_W, EYE_HALF_H, 14), [0.006] * 28)

    def lens_surface(x, y):
        d = H.dist_to_polygon((x, y), lens_cap) if H.point_in_polygon((x, y), lens_cap) else 0.0
        return 0.012 + 0.016 + 0.02 * H.smoothstep(0.0, 0.06, d)

    first_pupil = len(mb.verts)
    H.add_profile_solid(mb, almond(0.020, EYE_HALF_H * 0.92, 8), lambda u, v: 0.004, bevel=0.002,
                        rim_in=0.0015, role="Throat")
    for i in range(first_pupil, len(mb.verts)):
        v = mb.verts[i]
        v.z += lens_surface(v.x, v.y) + 0.002
    mb.transform(range(first, len(mb.verts)), to_world)


def build_mimic(coll=None):
    base = build_base(coll)
    far = build_jaw(coll, base, -1, 101)
    near = build_jaw(coll, base, +1, 202)
    return base, far, near


def animate(far, near):
    sc = bpy.context.scene
    sc.render.fps = FPS
    sc.frame_start, sc.frame_end = 0, 24
    H.key_rotation(far, 0, JAW_KEYS["far"], ANIM + "_JawFar")
    H.key_rotation(near, 0, [(f, -a, i) for f, a, i in JAW_KEYS["near"]], ANIM + "_JawNear")
    sc.frame_set(0)


def main():
    opt = H.options()
    H.reset_scene(NAME, opt.theme, fps=FPS)
    coll = H.collection("Export")
    base, far, near = build_mimic(coll)
    parts = [base, far, near]
    for o in parts:
        H.report(o.name, [o])
        if H.flipped_faces(o):
            print("[horse_art] WARNING: %s has %d inconsistent normals" % (o.name, H.flipped_faces(o)))
    H.report(NAME + " total", parts, BUDGET)
    animate(far, near)
    # AO: the frame/throat is baked with the jaws open (so it isn't shadowed by closed lids);
    # each jaw only against itself, so its underside doesn't go black when it opens.
    bpy.context.scene.frame_set(9)
    print("[horse_art] AO %s min %.2f mean %.2f" % ((base.name,) + H.bake_ao(base, parts, distance=0.25)))
    bpy.context.scene.frame_set(0)
    for jaw in (far, near):
        print("[horse_art] AO %s min %.2f mean %.2f" % ((jaw.name,) + H.bake_ao(jaw, distance=0.2)))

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
