"""
SM_Torch: wall torch in an iron sconce.

  blender -b -P Art/Scripts/SM_Torch.py [-- --theme crypt --no-render]

Output:
  Unity/Assets/_Project/Art/Models/SM_Torch.fbx
      SM_Torch          gold sconce: plate + arm + rings (M_Trim), handle (M_Wood), wrap (M_Cloth)
      +- SM_Torch_Flame cold turquoise flame (M_Flame) round a white core (M_FlameCore), both
                        emissive. Separate object with its pivot
                        at the flame base, so it can be flickered or swapped for VFX.
  Art/Source/SM_Torch.blend, Art/Source/SM_Torch_preview.png

Pivot: bottom of the torch (z = 0), centred in X, and on the WALL PLANE in Y (y = 0 is
the back of the mounting plate; the torch sticks out toward -Y = Unity +Z).
To mount it on SM_Wall: torch.position = wall.position + (0, height, 0.25) in Unity
(brick face is 0.25 m in front of the wall pivot).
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

NAME = "SM_Torch"
BUDGET = (0, 1000)

TILT = math.radians(20)                                  # handle leans away from the wall
AXIS = Vector((0, -math.sin(TILT), math.cos(TILT)))
RING_C = Vector((0, -0.135, 0.24))


def build_torch_meshes():
    rng = random.Random(5)
    body, flame = H.MeshBuilder(), H.MeshBuilder()

    # Mounting plate on the wall (local XY slab -> wall plane, protruding toward -Y).
    plate = [(-0.05, 0.12), (0.05, 0.12), (0.05, 0.32), (-0.05, 0.32)]
    H.bevel_slab(body, plate, 0.0, 0.022, 0.007, 0.006, roles=("Trim", "Trim", "Trim"),
                 matrix=H.wall_matrix(0.0))
    for z in (0.15, 0.29):  # rivets
        H.add_tube(body, [(0, -0.021, z), (0, -0.033, z)], [0.011], 4, "Trim", tip=True,
                   phase=math.pi / 4)

    # Arm from the plate to the ring, square section.
    arm = [(0, -0.015, 0.22), (0, -0.06, 0.222), (0, -0.088, 0.232), (0, -0.103, 0.24)]
    H.add_tube(body, arm, [0.011, 0.011, 0.010, 0.010], 4, "Trim", phase=math.pi / 4,
               end_cap="Trim")
    H.add_torus(body, RING_C, AXIS, 0.036, 0.009, 10, 4, "Trim")
    H.add_torus(body, RING_C - AXIS * 0.07, AXIS, 0.030, 0.007, 8, 4, "Trim")  # lower collar
    H.add_tube(body, [RING_C - AXIS * 0.07 + Vector((0, 0.03, 0)), RING_C + Vector((0, 0.035, 0))],
               [0.006, 0.006], 4, "Trim", phase=math.pi / 4)                    # strut

    # Wooden handle, slightly tapered, flat bottom.
    bottom, top = RING_C - AXIS * 0.24, RING_C + AXIS * 0.16
    H.add_tube(body, [bottom, bottom.lerp(top, 0.5), top], [0.018, 0.021, 0.023], 8, "Wood",
               cap_start="Wood", phase=math.pi / 8)

    # Pitch-soaked cloth wrap, bulging and twisted.
    w0 = RING_C + AXIS * 0.13
    wrap = [w0 + AXIS * t for t in (0.0, 0.03, 0.065, 0.10, 0.12)]
    H.add_tube(body, wrap, [0.026, 0.040, 0.044, 0.040, 0.030], 8, "Cloth", twist=0.25,
               end_cap="Cloth", cap_start="Cloth")

    # Flame: a short white-hot core (M_FlameCore) ringed by twisted turquoise tongues
    # (M_Flame). The tongues stand round the core, not over it, so the core shows
    # between them from any angle, as in Art/Concept/Horse-concept.png.
    base = wrap[-1] + Vector((0, 0, -0.012))
    core = [base + Vector((0, 0, h)) for h in (0.0, 0.05, 0.11, 0.17)]
    H.add_tube(flame, core, [0.030, 0.036, 0.024], 6, "FlameCore", tip=True, twist=0.4)
    tall = [base + Vector((dx, 0.016 + dy, h)) for h, dx, dy in
            ((0.0, 0, 0), (0.08, 0.006, 0.004), (0.17, -0.008, 0.008), (0.24, 0.004, 0.006),
             (0.31, 0.012, 0.004))]
    H.add_tube(flame, tall, [0.026, 0.034, 0.026, 0.013], 6, "Flame", tip=True, twist=0.5)
    for k, (ang, height) in enumerate(((35, 0.22), (145, 0.19), (215, 0.16), (325, 0.20))):
        d = Vector((math.cos(math.radians(ang)), math.sin(math.radians(ang)), 0))
        lick = [base + d * 0.026 + Vector((0, 0, 0.005)),
                base + d * 0.040 + Vector((0, 0, height * 0.45)),
                base + d * 0.050 + Vector((0, 0, height * 0.8)),
                base + d * 0.046 + Vector((0, 0, height))]
        H.add_tube(flame, lick, [0.020, 0.022, 0.012], 5, "Flame", tip=True, twist=0.6,
                   phase=rng.uniform(0, 1))
    return body, flame, base


def build_torch(coll=None, location=(0, 0, 0)):
    body, flame, base = build_torch_meshes()
    # Pivot: the lowest point of the torch sits on z = 0.
    zmin = min(v.z for v in body.verts + flame.verts)
    shift = Vector((0, 0, -zmin))
    for mb in (body, flame):
        for i in range(len(mb.verts)):
            mb.verts[i] = mb.verts[i] + shift
    base = base + shift
    torch = body.build(NAME, coll, location=location)
    for i in range(len(flame.verts)):
        flame.verts[i] = flame.verts[i] - base
    fl = flame.build(NAME + "_Flame", coll, parent=torch, location=base)
    return torch, fl


def main():
    opt = H.options()
    H.reset_scene(NAME, opt.theme)
    coll = H.collection("Export")
    torch, flame = build_torch(coll)
    H.report(torch.name, [torch])
    H.report(flame.name, [flame])
    H.report(NAME + " total", [torch, flame], BUDGET)
    for o in (torch, flame):
        if H.flipped_faces(o):
            print("[horse_art] WARNING: %s has %d inconsistent normals" % (o.name, H.flipped_faces(o)))

    if opt.export:
        H.export_fbx([torch], NAME + ".fbx")

    if opt.render:
        rig = H.preview_rig(opt.theme)
        import SM_Tile_Floor as F
        import SM_Wall as W
        importlib.reload(F)
        importlib.reload(W)
        ctx_coll = H.collection("PreviewContext", rig.coll)
        rng = random.Random(8)
        ctx = []
        for gx in (-0.5, 0.5):
            ctx.append(W.build_wall(ctx_coll, location=(6.0 + gx, 0, 0), seed=7 if gx < 0 else 13,
                                    name="ctx_wall"))
            t = F.build_variant(rng.choice((1, 2, 3)), ctx_coll,
                                location=(6.0 + gx, -W.CAP_DEPTH - 0.5, 0))
            t.rotation_euler.z = rng.choice((0, 1, 2, 3)) * math.pi / 2
            ctx.append(t)
        mount = Vector((6.0, W.CORE_FRONT - W.BRICK_DEPTH + 0.004, 0.66))
        ghost = bpy.data.objects.new("ctx_torch", torch.data)
        ghost_fl = bpy.data.objects.new("ctx_flame", flame.data)
        ghost.location = mount
        ghost_fl.parent = ghost
        ghost_fl.location = flame.location
        for o in (ghost, ghost_fl):
            ctx_coll.objects.link(o)
        ctx += [ghost, ghost_fl]

        # Warm point lights at the flames (preview only).
        lights = []
        for name, pos in (("PreviewFlameLight", flame.matrix_world.translation),
                          ("PreviewFlameLight2", mount + flame.location)):
            ld = bpy.data.lights.new(name, 'POINT')
            ld.energy = 18.0
            ld.color = H.srgb_to_linear(H.THEMES[opt.theme]["Flame"][0])[:3]
            ld.shadow_soft_size = 0.05
            lo = bpy.data.objects.new(name, ld)
            lo.location = Vector(pos) + Vector((0, -0.06, 0.12))
            rig.coll.objects.link(lo)
            lights.append(lo)
        bpy.context.view_layer.update()
        H.render_panels(rig, [
            dict(objs=[torch, flame], show=[torch], res=(560, 760), yaw=180 + 40, margin=1.15),
            dict(objs=ctx, show=ctx, res=(980, 760), yaw=180, margin=1.03),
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
