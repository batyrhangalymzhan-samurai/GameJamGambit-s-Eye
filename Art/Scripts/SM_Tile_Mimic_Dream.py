"""Two Dream takes on the Mimic. Both wear the actual SM_Tile_Soft surface at rest."""
import math
import os
import sys

import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import horse_art as H
import SM_Tile_Soft as soft

TAKE = "A_Mimic_Bite"
BUDGET = (1000, 2000)


def skin(builder, donor, part):
    """Partition the original exterior without cutting faces or changing its shading."""
    indices = {}
    normals, uvs = {}, []
    mesh = donor.data
    for face in mesh.polygons:
        top = all(mesh.vertices[i].co.z > .25 for i in face.vertices)
        section = (-1 if face.center.y < 0 else 1) if top else 0
        if section != part:
            continue
        verts = []
        for i in face.vertices:
            if i not in indices:
                v = mesh.vertices[i]
                indices[i] = builder.vert(v.co)
                normals[indices[i]] = v.normal.copy()
            verts.append(indices[i])
        builder.face(verts, "Jelly")
        uvs.append([mesh.uv_layers.active.data[i].uv.copy() for i in face.loop_indices])
    return normals, uvs


def finish_skin(ob, normals, uvs):
    mesh = ob.data
    loop_normals = [n.vector.copy() for n in mesh.corner_normals]
    for face, coords in zip(mesh.polygons, uvs):
        for li, uv in zip(face.loop_indices, coords):
            loop_normals[li] = normals[mesh.loops[li].vertex_index]
            mesh.uv_layers.active.data[li].uv = uv
    mesh.normals_split_custom_set(loop_normals)


def band(mb, outer, inner, role):
    for i in range(len(outer)):
        j = (i + 1) % len(outer)
        mb.face((outer[i], outer[j], inner[j], inner[i]), role)


def loop(mb, rx, ry, z, cy=0., exponent=1., cx=0., count=24, pointed=False):
    result = []
    for i in range(count):
        a = math.tau * i / count
        x, y = math.cos(a), math.sin(a)
        result.append(mb.vert((cx + rx * math.copysign(abs(x)**exponent, x),
                               cy + ry * math.copysign(abs(y)**exponent, y) * (1-.59*x*x if pointed else 1), z)))
    return result


def eye(mb, mouth):
    # A pointed socket around a round, domed iris. The off-centre catchlight and
    # individual bronze iris fibres keep the stare legible on a small tile.
    s, cy, base = (.68, -.04, .086) if mouth else (1., -.025, .115)
    def oval(x, y, z, cx=0., dy=0.):
        return loop(mb, x*s, y*s, base+z*s, cy+dy*s, cx=cx*s)
    socket = loop(mb, .427*s, .256*s, base+.015*s, cy, pointed=True)
    sclera = loop(mb, .413*s, .24*s, base+.033*s, cy, pointed=True)
    iris = oval(.251, .224, .057)
    amber = oval(.236, .212, .071)
    inner = oval(.132, .145, .100, -.010)
    pupil = oval(.054, .129, .109, -.013)
    band(mb, socket, sclera, "Knight_Accent")
    band(mb, sclera, iris, "Teeth")
    band(mb, iris, amber, "Throat")
    band(mb, amber, inner, "Eye")
    band(mb, inner, pupil, "Knight_Accent")
    mb.face(pupil, "StoneDark")
    for i in range(0, len(amber), 2):
        a = mb.verts[amber[i]]
        b = mb.verts[inner[i]]
        end = a.lerp(b, .50 + .22*math.sin(i*5))
        mid = a.lerp(mb.verts[amber[(i+1) % len(amber)]], .62)
        mb.face([mb.vert(p + Vector((0, 0, .001*s))) for p in (a, mid, end)], "Trim")
    for x, y, r in ((.018, -.063, .024), (.061, -.039, .010)):
        mb.face(oval(r, r*.88, .114, x, y), "Knight_Body")


def cavity(mb, mouth):
    if not mouth:
        # A soft socket under the skin: broad ivory cheeks roll toward a pointed
        # amber rim. The iris nearly touches the upper and lower folds.
        rings = [loop(mb, .483, .484, .218, exponent=.17),
                 loop(mb, .460, .372, .235, -.012, exponent=.69),
                 loop(mb, .439, .272, .182, -.025, pointed=True),
                 loop(mb, .417, .254, .132, -.025, pointed=True)]
        for i, role in enumerate(("Jelly", "Jelly", "Flesh")):
            band(mb, rings[i], rings[i+1], role)
        mb.face(rings[-1], "Throat")
        eye(mb, False)
        return
    rings = [loop(mb, r, r, z, exponent=e) for r, z, e in
             ((.481, .220, .19), (.453, .226, .23), (.422, .171, .41),
              (.392, .145, .62), (.365, .092, .86), (.31, .065, 1))]
    for i, role in enumerate(("Flesh", "Throat", "Flesh", "Throat", "Throat")):
        band(mb, rings[i], rings[i+1], role)
    mb.face(rings[-1], "Throat")
    eye(mb, mouth)


def lining(mb, side, mouth):
    # Rolled jelly edges follow the original straight centre seam when closed.
    xvals = [i*.073 for i in range(-6, 7)]
    spine = [(x, side*(.034 + .048*(x/.44)**2), .257 - .018*(x/.44)**2) for x in xvals]
    H.add_tube(mb, spine, [.023 + .012*(1-(x/.44)**2) for x in xvals],
               5, "Flesh", cap_start="Flesh", end_cap="Flesh")
    # Underside narrows inside the curved exterior. A ribbed, oxblood palate is
    # visible on the far lid during the reveal.
    outline = [(-.438, .02), (.438, .02), (.454, .36), (.385, .445),
               (-.385, .445), (-.454, .36)]
    verts = [mb.vert((x, side*y, .271 - .023*(abs(x)/.46)**3)) for x,y in outline]
    centre = mb.vert((0, side*.235, .247))
    for i, v in enumerate(verts):
        j = verts[(i+1) % len(verts)]
        mb.face((centre, j, v) if side > 0 else (centre, v, j), "Throat")
    for i in (-2, 0, 2):
        x = i*.13
        H.add_tube(mb, [(x, side*.071, .245), (x*.84, side*.18, .239),
                        (x*.71, side*.32, .249), (x*.63, side*.395, .26)],
                   [.009, .012, .007], 5, "Flesh", tip=True, cap_start="Flesh")
    if mouth:
        for i in range(-3, 4):
            x = i*.111 + (.023 if side > 0 else -.023)
            length = .09 + .075 * (abs(i) == 2) + .010*(i % 2)
            start = Vector((x, side*(.039+.039*(x/.44)**2), .259))
            H.add_tube(mb, [start, start+Vector((0, side*.022, -.049)),
                            start+Vector((-.009*i, side*length*.91, -length))],
                       [(.043, .039), (.032, .028)], 6, "Knight_Accent",
                       tip=True, cap_start="Knight_Accent")


def build(name, mouth, coll):
    donor = soft.build_tile(coll)
    body = H.MeshBuilder()
    shading = skin(body, donor, 0)
    cavity(body, mouth)
    root = body.build(name, coll, smooth=True)
    finish_skin(root, *shading)
    for side, suffix in ((-1, "_LidFar"), (1, "_LidNear")):
        lid = H.MeshBuilder()
        shading = skin(lid, donor, side)
        lining(lid, side, mouth)
        hinge = Vector((0, side*.44, .251))
        ob = lid.build(name + suffix, coll, parent=root, smooth=True)
        finish_skin(ob, *shading)
        # The near lip retracts into a narrow fold so the player can see the well.
        angle = (99 if mouth else 64) if side < 0 else (45 if mouth else 22)
        folded = (.80 if mouth else .25) if side < 0 else .27
        timing = [(0, 0), (3, .10), (8, .96), (10, 1), (15, .06),
                  (18, .18 if mouth else .10), (24, 0)]
        H.key_rotation(ob, 0, [(f, -side*angle*v, 'BEZIER') for f,v in timing], TAKE+suffix)
        H.key_scale(ob, [(f, (1 - (.09 if mouth else .22)*v, 1-(1-folded)*v, 1), 'BEZIER') for f,v in timing], TAKE+suffix)
        # Keep rest vertices in tile space for the same object-space wobble as
        # SM_Tile_Soft. Rotate about the virtual hinge by compensating translation.
        scene = bpy.context.scene
        for frame in range(25):
            scene.frame_set(frame)
            rotation = ob.rotation_euler.to_matrix()
            ob.location = hinge - rotation @ (ob.scale * hinge)
            if not mouth:
                opening = ob.rotation_euler.x / math.radians(-side * angle)
                ob.location.z -= (.128 if side < 0 else .096) * opening
            ob.keyframe_insert("location", frame=frame)
        scene.frame_set(0)
    mesh = donor.data
    bpy.data.objects.remove(donor, do_unlink=True)
    bpy.data.meshes.remove(mesh)
    return root


def main():
    opt = H.options(default_theme="dream")
    for variant in ("Eyelid", "Maw"):
        name = "SM_Tile_Mimic_Dream_" + variant
        sc = H.reset_scene(name, opt.theme, fps=60)
        sc.frame_end = 24
        coll = H.collection("Export")
        root = build(name, variant == "Maw", coll)
        parts = list(H.descendants(root))
        sc.frame_set(0)
        H.report(name, parts, BUDGET)
        # AO (vertex colour "Col"): body baked with the lids open, each lid against itself
        sc.frame_set(10)
        H.bake_ao(root, parts, distance=0.25)
        sc.frame_set(0)
        for lid in parts[1:]:
            H.bake_ao(lid, distance=0.2)
        if opt.export:
            H.export_fbx([root], name+".fbx", animated=True, take_name=TAKE)
        if opt.render:
            rig = H.preview_rig(opt.theme)
            panels = [dict(objs=parts, show=parts, frame=f, camera_frame=10,
                           elev=60, res=(540, 540), margin=1.17) for f in (0, 6, 10)]
            H.render_panels(rig, panels, H.preview_path(name))
        sc.frame_set(0)
        if opt.save:
            H.save_blend(name)


if __name__ == "__main__":
    main()
