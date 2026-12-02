"""Build three low floating garden terraces for the Dream background."""
import importlib
import math
import os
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

NAME = "SM_Island"
BUDGET = (400, 1500)
# Width, depth, height to the lawn, and the groves in normalized plateau coordinates.
ISLANDS = {
    1: (8.7, 5.4, 2.0, [(-.47, .16, 1.40), (-.30, .25, .71), (.25, -.31, .57)]),
    2: (7.5, 4.9, 1.7, [(.35, .04, 1.32), (.55, .12, .77), (.43, -.15, .62)]),
    3: (9.4, 5.2, 2.2, [(-.49, -.02, .90), (-.32, .10, .66), (.47, .20, 1.31)]),
}


def build_island(index, coll=None, location=(0, 0, 0)):
    width, depth, height, grove = ISLANDS[index]
    mb = H.MeshBuilder()
    count = 40
    phase = 1.43 * index
    # A broad foot and eroded shelves. Every level shares the same bays and headlands.
    profile = [(.32, .00), (.57, .09), (.68, .26), (.85, .35), (.92, .51),
               (.87, .64), (.98, .77), (1., .88), (.98, .96), (.93, 1.), (.66, 1.01)]
    rings = []
    for level, (radius, z) in enumerate(profile):
        ring = []
        for i in range(count):
            a = math.tau * i / count
            coast = 1 + .13 * math.sin(3*a + phase) + .07 * math.cos(5*a - phase)
            coast += .047 * math.sin(8*a + phase)
            relief = math.sin(4*a - phase) + .5 * math.cos(7*a + phase)
            r = radius * coast + .035 * math.sin(math.pi*z) * relief
            x = width * .5 * (r * math.cos(a) + .09*(1-z))
            y = depth * .5 * (r * math.sin(a) + .16 * math.cos(2*a)*r)
            h = height * (z + .07 * math.sin(math.pi*z) * relief)
            ring.append(mb.vert((x, y, h)))
        if rings:
            prev = rings[-1]
            for i in range(count):
                j = (i+1) % count
                mb.face((prev[i], prev[j], ring[j], ring[i]),
                        "IslandTop" if level >= 9 else "IslandRock")
        rings.append(ring)
    mb.face(rings[-1], "IslandTop")
    mb.face(reversed(rings[0]), "IslandRock")

    # A low second lawn catches the light over its rounded escarpment.
    upper = []
    cx, cy = grove[0][:2]
    for radius, rise in ((1., -.012), (1., .08), (.90, .18), (.84, .21)):
        ring = []
        for i in range(28):
            a = math.tau*i/28
            r = radius*(1+.10*math.sin(3*a+phase))
            ring.append(mb.vert((width*(cx*.5 + r*.18*math.cos(a)),
                                 depth*(cy*.5 + r*.22*math.sin(a)), height*1.01 + rise)))
        if upper:
            for i in range(28):
                j = (i+1) % 28
                mb.face((upper[i], upper[j], ring[j], ring[i]),
                        "IslandRock" if rise < .1 else "IslandTop")
        upper = ring
    mb.face(upper, "IslandTop")

    # Wind-shaped cypresses give the terraces landscape scale at a distance.
    for x, y, h in grove:
        cx, cy, floor = x*width*.5, y*depth*.5, height*1.01
        gx, gy = grove[0][:2]
        if ((x-gx)/.36)**2 + ((y-gy)/.44)**2 < .65:
            floor += .21
        spine = [(cx + h*.10*t*t, cy, floor + h*t) for t in
                 (-.03, .16, .28, .49, .76, 1.)]
        H.add_tube(mb, spine, [h*v for v in (.038, .042, .16, .14, .085)],
                   9, "IslandRock", tip=True, cap_start="IslandRock")
    xs, ys = [v.x for v in mb.verts], [v.y for v in mb.verts]
    dx, dy = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2
    for v in mb.verts:
        v.x -= dx
        v.y -= dy
    return mb.build("%s_%02d" % (NAME, index), coll, location=location, smooth=True)


def main():
    opt = H.options(default_theme="dream")
    H.reset_scene(NAME, opt.theme)
    coll = H.collection("Export")
    islands = []
    x = 0.0
    for i in sorted(ISLANDS):
        o = build_island(i, coll)
        w = o.dimensions.x
        o.location = (-(x + w / 2), 0, 0)      # in-game view looks toward -Y: left-to-right 01..03
        x += w + 2.5
        islands.append(o)
        # less "perfect": low-frequency noise on the silhouette (the flat base stays flat), then AO
        H.roughen(o, 0.12, 0.8, seed=i, mask=lambda co: H.smoothstep(0.0, 0.4, co.z))
        H.recenter_xy(o)
        H.bake_ao(o, distance=1.2)
        H.report(o.name, [o], BUDGET)

    if opt.export:
        for o in islands:
            H.export_fbx([o], o.name + ".fbx")

    if opt.render:
        rig = H.preview_rig(opt.theme)

        def sky():
            rig.ground.hide_render = True

        H.render_panels(rig, [
            dict(objs=islands, show=islands, yaw=0, elev=60, res=(1300, 395), margin=1.04, before=sky),
            dict(objs=islands, show=islands, yaw=0, elev=12, res=(1300, 395), margin=1.04, before=sky),
        ], H.preview_path(NAME), vertical=True)
        rig.ground.hide_render = False

    if opt.save:
        H.save_blend(NAME)


if __name__ == "__main__":
    main()
