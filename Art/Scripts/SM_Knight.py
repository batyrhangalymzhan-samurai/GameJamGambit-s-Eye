"""
SM_Knight: the hero, a stylised chess knight in the same low-poly style as the tiles,
plus A_Knight_Land (a short squash on landing).

  blender -b -P Art/Scripts/SM_Knight.py [-- --theme crypt --no-render]

Output:
  Unity/Assets/_Project/Art/Models/SM_Knight.fbx   (one take: "A_Knight_Land", 60 fps, 0.15 s)
      SM_Knight            empty root: game code moves/jumps this; never animated
      +- SM_Knight_Body    the whole piece (M_Knight_Body + M_Knight_Accent); the landing
                           squash scales this child round its base (pivot at its bottom)
  Art/Source/SM_Knight.blend, Art/Source/SM_Knight_preview.png

Construction: a side profile of the horse head and neck (spline outline) is extruded
symmetrically with bevelled edges. The flanks are scattered with points and bulged out, so
they read as carved facets, not a flat slab. The muzzle is narrower than the neck. On top:
two ears, an accent mane along the crest (what the camera sees from behind) and accent
eyes, all on a turned pedestal with an accent collar. Height 1.2 m. The head faces -Y
(Unity +Z, the run direction). Pivot at the centre of the pedestal base.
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

NAME = "SM_Knight"
ANIM = "A_Knight_Land"
BUDGET = (3000, 5000)
FPS = 60
BODY, ACCENT = "Knight_Body", "Knight_Accent"

# Profile space: u = forward (Blender -Y), v = up (Z), t = thickness (Blender -X).
PROFILE_TO_WORLD = Matrix(((0, 0, -1, 0),
                           (-1, 0, 0, 0),
                           (0, 1, 0, 0),
                           (0, 0, 0, 1)))
U_SHIFT = -0.075   # slides the head back so the nose stays over the tile

# Head + neck side profile, counter-clockwise, (u, v, sharp corner?).
PROFILE = [
    (-0.25, 0.28, True), (0.23, 0.28, True),                 # sunk into the pedestal top
    (0.27, 0.40, False), (0.26, 0.50, False),                # chest
    (0.21, 0.585, False), (0.15, 0.635, False),              # throat
    (0.19, 0.695, False), (0.30, 0.715, False),              # round cheek (jowl)
    (0.44, 0.725, True),                                     # chin
    (0.53, 0.735, True), (0.55, 0.795, True),                # square lower lip
    (0.45, 0.818, True),                                     # mouth corner (open mouth)
    (0.555, 0.835, True), (0.575, 0.90, True),               # upper lip, square nose
    (0.535, 0.95, False), (0.42, 0.995, False),              # nose top, bridge
    (0.30, 1.05, False), (0.18, 1.10, False),                # forehead, brow
    (0.05, 1.11, False),                                     # poll (top of the head)
    (-0.08, 1.07, False), (-0.18, 0.99, False),              # back of the head
    (-0.25, 0.88, False), (-0.295, 0.76, False),             # crest of the neck
    (-0.31, 0.63, False), (-0.30, 0.50, False), (-0.275, 0.38, False),
]
POLL, MANE_END = 17, 24       # control points where the mane starts / ends

# Pedestal (radius, height) from the bottom centre up; role per band.
PEDESTAL = [(0.0, 0.0), (0.40, 0.0), (0.42, 0.025), (0.42, 0.075), (0.40, 0.095),
            (0.355, 0.105), (0.345, 0.125), (0.31, 0.16), (0.295, 0.195), (0.30, 0.215),
            (0.325, 0.235), (0.325, 0.265), (0.30, 0.285), (0.27, 0.30), (0.0, 0.30)]
PEDESTAL_ROLES = [BODY] * 8 + [ACCENT] * 4 + [BODY] * 2
PEDESTAL_SEG = 40

# A_Knight_Land: squash on impact, small rebound, settle. 9 frames at 60 fps = 0.15 s.
LAND_KEYS = [(0, (1.0, 1.0, 1.0), 'BEZIER'), (2, (1.14, 1.14, 0.78), 'BEZIER'),
             (5, (0.95, 0.95, 1.07), 'BEZIER'), (7, (1.02, 1.02, 0.985), 'BEZIER'),
             (9, (1.0, 1.0, 1.0), 'BEZIER')]


def half_width(u, v):
    """Half-thickness of the head/neck: a broad neck, a flared base, a narrower muzzle."""
    u -= U_SHIFT
    neck = 0.165 + 0.03 * H.smoothstep(0.46, 0.30, v)
    head = 0.150 - 0.035 * H.smoothstep(0.15, 0.52, u)
    return neck + (head - neck) * H.smoothstep(0.55, 0.78, v)


def outline():
    ctrl = [(u + U_SHIFT, v, s) for u, v, s in PROFILE]
    return H.smooth_outline(ctrl, 0.03)


def mane_polygon(out, marks, tufts=9, rng=None):
    """Saw-toothed crest following the back of the head and neck (profile space)."""
    back = out[marks[POLL]:marks[MANE_END] + 1]
    seglen = [(b - a).length for a, b in zip(back, back[1:])]
    total = sum(seglen)

    def at(s):
        for a, b, l in zip(back, back[1:], seglen):
            if s <= l:
                return a.lerp(b, s / l), (b - a).normalized()
            s -= l
        return back[-1], (back[-1] - back[-2]).normalized()

    inner, outer = [], []
    for k in range(2 * tufts + 1):
        t = k / (2 * tufts)
        p, tan = at(t * total)
        nrm = Vector((tan.y, -tan.x))            # outward (right of travel on a CCW loop)
        inner.append(p - nrm * 0.05)
        if k % 2:
            size = (0.055 + 0.05 * math.sin(math.pi * t)) * (rng.uniform(0.78, 1.18) if rng else 1)
            sweep = 0.05 * (rng.uniform(0.6, 1.35) if rng else 1)   # uneven, hand-carved tufts
            outer.append(p + nrm * size + tan * sweep)       # tuft tips swept down the neck
        else:
            outer.append(p + nrm * 0.015)
    return inner + outer[::-1]


def top_of_head(out, u):
    return max(p.y for p in out if abs(p.x - u) < 0.03)


def build_body(coll, parent):
    rng = random.Random(42)
    mb = H.MeshBuilder()
    H.add_lathe(mb, PEDESTAL, PEDESTAL_SEG, PEDESTAL_ROLES)

    out, marks = outline()
    prof = H.add_profile_solid(mb, out, half_width, bevel=0.02, rim_in=0.016, role=BODY,
                               spacing=0.04, bulge=0.035, reach=0.12, rng=rng, chisel=0.0035,
                               matrix=PROFILE_TO_WORLD)

    mane_first = len(mb.verts)
    H.add_profile_solid(mb, mane_polygon(prof.outline, marks, rng=random.Random(7)), lambda u, v: 0.036,
                        bevel=0.010, rim_in=0.008, role=ACCENT, matrix=PROFILE_TO_WORLD)
    # slight asymmetry: the mane leans a little to the knight's left as it rises
    for k in range(mane_first, len(mb.verts)):
        v = mb.verts[k]
        v.x += 0.022 * H.smoothstep(0.45, 1.1, v.z)

    first = len(mb.verts)
    # Ears: up and a little forward and outward, thin across, wide front to back.
    ear_u = 0.09 + U_SHIFT
    v0 = top_of_head(prof.outline, ear_u) - 0.04
    for side in (-1, 1):
        base = Vector((ear_u, v0, side * 0.08))
        axis = Vector((0.18, 1.0, side * 0.25)).normalized()
        spine = [base + axis * d for d in (0.0, 0.07, 0.13, 0.18)]
        H.add_tube(mb, spine, [(0.032, 0.058), (0.029, 0.052), (0.017, 0.030)], 4, BODY,
                   tip=True, cap_start=BODY, ref=(0, 0, 1))
    # Eyes: small accent domes sitting on the bulged flanks.
    eu, ev = 0.27 + U_SHIFT, 0.975
    surf = half_width(eu, ev) + 0.035 * H.smoothstep(0.0, 0.12, H.dist_to_polygon((eu, ev), prof.cap))
    for side in (-1, 1):
        look = Vector((0.25, 0.1, side)).normalized()
        c = Vector((eu, ev, side * (surf - 0.008)))
        r = 0.032
        spine = [c + look * (r * math.cos(math.radians(a))) for a in (90, 55, 25)] + [c + look * r]
        H.add_tube(mb, spine, [r * math.sin(math.radians(a)) for a in (90, 55, 25)], 8, ACCENT,
                   tip=True, cap_start=ACCENT)
    mb.transform(range(first, len(mb.verts)), PROFILE_TO_WORLD)
    return mb.build(NAME + "_Body", coll, parent=parent)


def build_knight(coll=None, location=(0, 0, 0)):
    root = bpy.data.objects.new(NAME, None)
    root.empty_display_type = 'PLAIN_AXES'
    root.empty_display_size = 0.3
    (coll or bpy.context.scene.collection).objects.link(root)
    root.location = location
    body = build_body(coll, root)
    return root, body


def animate(body):
    sc = bpy.context.scene
    sc.render.fps = FPS
    sc.frame_start, sc.frame_end = 0, LAND_KEYS[-1][0]
    H.key_scale(body, LAND_KEYS, ANIM + "_Body")
    sc.frame_set(0)


def main():
    opt = H.options()
    H.reset_scene(NAME, opt.theme, fps=FPS)
    coll = H.collection("Export")
    root, body = build_knight(coll)
    H.report(NAME, [body], BUDGET)
    lo, mean = H.bake_ao(body, distance=0.3, ground_z=0.0)   # self + floor contact
    print("[horse_art] %s AO min %.2f mean %.2f" % (body.name, lo, mean))
    if H.flipped_faces(body):
        print("[horse_art] WARNING: %s has %d inconsistent normals" % (body.name, H.flipped_faces(body)))
    animate(body)

    if opt.export:
        H.export_fbx([root], NAME + ".fbx", animated=True, take_name=ANIM)

    if opt.render:
        rig = H.preview_rig(opt.theme)
        import SM_Tile_Floor as F
        import SM_Tile_Rune as R
        importlib.reload(F)
        importlib.reload(R)
        ctx_coll = H.collection("PreviewContext", rig.coll)
        rng = random.Random(12)
        ctx = []
        for gx in (-1, 0, 1):
            for gy in (-1, 0, 1):
                if (gx, gy) == (0, -1):          # a rune tile right ahead of the knight
                    plate, glyph = R.build_rune(ctx_coll, location=(6.0, -1.0, 0))
                    ctx += [plate, glyph]
                    continue
                t = F.build_variant(rng.choice((1, 2, 3)), ctx_coll, location=(6.0 + gx, gy, 0))
                t.rotation_euler.z = rng.choice((0, 1, 2, 3)) * math.pi / 2
                ctx.append(t)
        hero = bpy.data.objects.new("ctx_knight", body.data)
        hero.location = (6.0, 0, H.TILE_H)       # standing on the centre tile
        ctx_coll.objects.link(hero)
        ctx.append(hero)
        side = dict(objs=[body], show=[root], yaw=270, res=(560, 700), margin=1.12, camera_frame=0)
        H.render_panels(rig, [
            dict(objs=ctx, show=ctx, yaw=0, res=(760, 700), margin=1.0),       # in-game view
            dict(objs=[body], show=[root], yaw=0, res=(560, 700), margin=1.12),  # from behind
            dict(objs=[body], show=[root], yaw=215, res=(560, 700), margin=1.12),  # 3/4 front
            dict(side, frame=0),
            dict(side, frame=2),                                              # landing squash
            dict(side, frame=5),                                              # rebound
        ], H.preview_path(NAME))
        for o in ctx:
            me = o.data if o.data.users == 1 else None
            bpy.data.objects.remove(o)
            if me is not None:
                bpy.data.meshes.remove(me)
        bpy.data.collections.remove(ctx_coll)
        bpy.context.scene.frame_set(0)

    if opt.save:
        H.save_blend(NAME)


if __name__ == "__main__":
    main()
