"""
Themes_Preview: renders the whole set in every theme of horse_art.THEMES, to check that
the role materials (M_Stone, M_Rune, ...) swap cleanly. No FBX and no .blend: preview only.

  blender -b -P Art/Scripts/Themes_Preview.py

Output: Art/Source/Themes_preview.png (one row per theme: dungeon, crypt, frost).
"""
import importlib
import math
import os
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
    for t in bpy.data.texts:
        if t.filepath:
            d = os.path.dirname(bpy.path.abspath(t.filepath))
            if os.path.isfile(os.path.join(d, "horse_art.py")):
                return d
    raise RuntimeError("Can't find Art/Scripts/horse_art.py: open this script from disk")


sys.dont_write_bytecode = True  # keep Art/Scripts free of __pycache__
sys.path.insert(0, _scripts_dir())
import horse_art as H  # noqa: E402
importlib.reload(H)

NAME = "Themes"


def main():
    opt = H.options()
    if not opt.render:
        return
    H.reset_scene(NAME + "_Preview", opt.theme)
    import SM_Tile_Floor as F
    import SM_Tile_Rune as R
    import SM_Tile_Mimic as M
    import SM_Wall as W
    import SM_Torch as T
    import SM_Knight as K
    import SM_Column as C
    for m in (F, R, M, W, T, K, C):
        importlib.reload(m)
    coll = H.collection("Showcase")
    # The camera looks toward -Y, so screen-right is -X; the wall is turned to face the camera.
    floor = F.build_variant(2, coll, location=(2.6, 0, 0))
    plate, glyph = R.build_rune(coll, location=(1.3, 0, 0))
    base, far, near, tongue = M.build_mimic(coll)
    M.animate(far, near, tongue)
    wall = W.build_wall(coll, location=(-1.5, -0.1, 0))
    wall.rotation_euler.z = math.pi
    torch, flame = T.build_torch(coll, location=(-1.5, -0.1 + 0.246, 0.66))
    torch.rotation_euler.z = math.pi
    k_root, knight = K.build_knight(coll, location=(3.9, 0, 0))
    column = C.build_column(coll, location=(-2.9, 0, 0))
    objs = [knight, floor, plate, glyph, base, far, near, tongue, wall, torch, flame, column]

    rig = H.preview_rig(opt.theme)
    bpy.context.view_layer.update()
    ld = bpy.data.lights.new("PreviewFlameLight", 'POINT')
    ld.energy, ld.shadow_soft_size = 18.0, 0.05
    lo = bpy.data.objects.new("PreviewFlameLight", ld)
    lo.location = flame.matrix_world.translation + Vector((0, 0.06, 0.12))
    rig.coll.objects.link(lo)

    def use(theme):
        def apply():
            H.apply_theme(theme)
            col = H.srgb_to_linear(H.THEMES[theme]["Flame"][0])
            ld.color = col[:3]
        return apply

    panels = [dict(objs=objs, frame=9, res=(1900, 600), margin=1.02, before=use(t)) for t in H.THEMES]
    H.render_panels(rig, panels, H.preview_path(NAME), vertical=True)
    H.apply_theme(opt.theme)


if __name__ == "__main__":
    main()
