"""
horse_art: shared toolkit for the Horse art build scripts (Blender 5.x, bpy).

Every Art/Scripts/SM_*.py script imports this module and then:
  1. wipes the open file and builds its asset from scratch (deterministic seeds),
  2. exports FBX to  Unity/Assets/_Project/Art/Models/,
  3. renders a preview (camera from above at 60 deg) to Art/Source/<asset>_preview.png,
  4. saves the source file to Art/Source/<asset>.blend.

Conventions (details in Art/Scripts/README.md):
  * metres; Blender Z-up; the model's front faces -Y (Unity +Z after export)
  * pivot at bottom centre, rotation/scale applied (identity transforms)
  * FBX: Apply Scalings = FBX Units Scale, Forward -Z, Up Y
  * materials are named by ROLE (M_Stone, M_Rune, ...). Their colour and roughness
    come from a THEME, so a different theme recolours everything
    (--theme crypt | frost, or apply_theme() inside an open .blend).
"""

import math
import os
import random
import sys
import tempfile
from types import SimpleNamespace

import bmesh
import bpy
from mathutils import Matrix, Vector

# ----------------------------------------------------------------------------- paths
SCRIPTS_DIR = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(SCRIPTS_DIR, os.pardir, os.pardir))
SOURCE_DIR = os.path.join(ROOT, "Art", "Source")
MODELS_DIR = os.path.join(ROOT, "Unity", "Assets", "_Project", "Art", "Models")

TILE = 1.0          # tile footprint, metres
TILE_H = 0.3        # tile thickness, metres

# ----------------------------------------------------------------------------- themes
# role -> (sRGB hex colour, roughness, extras). Roles map 1:1 to material names "M_<role>".
# "emit" is an emission strength (glowing runes / fire); "metal" is metallic.
THEMES = {
    # Cool teal dungeon stone, amber runes, cold turquoise fire (Art/Concept/Horse-concept.png).
    "dungeon": {
        "Stone":     ("#577479", 0.90),
        "StoneDark": ("#13212A", 1.00),
        "Rune":      ("#FFB146", 0.35, {"emit": 1.2}),
        "Flesh":     ("#B5333F", 0.45),
        "Throat":    ("#2E0A14", 0.85),
        "Teeth":     ("#FBDEA4", 0.40),
        "Eye":       ("#FFA93A", 0.25, {"emit": 1.5}),     # amber emission (higher clips to yellow)
        "Wood":      ("#6C4A2E", 0.85),
        "Metal":     ("#4C5459", 0.45, {"metal": 0.75}),
        "Cloth":     ("#3A2A20", 1.00),
        "Flame":     ("#3FE0C4", 1.00, {"emit": 2.5}),     # cold turquoise fire...
        "FlameCore": ("#EFFFFC", 1.00, {"emit": 4.0}),     # ...with a white-hot core
        "Glow":      ("#3FE0C4", 0.50, {"emit": 2.0}),     # light slits in columns
        "Trim":      ("#D9A441", 0.25, {"metal": 1.0}),    # gold bands, emblems, sconces
        "Wax":       ("#F2E6CC", 0.55),
        "CandleFlame": ("#FFB13B", 1.00, {"emit": 3.0}),
        "Knight_Body":   ("#F3E9D6", 0.12),                # glossy ivory (smoothness 0.88)
        "Knight_Accent": ("#E9B44C", 0.18, {"metal": 1.0}),  # polished gold
        "Jelly":     ("#F2EEE6", 0.22),                    # soft board tile (shader recolours)
        "Cloud":     ("#F4E4CC", 0.90),
        "IslandRock": ("#5C5670", 0.85),
        "IslandTop": ("#C9A55A", 0.80),
        "LevelPlate": ("#F3EBDD", 0.40),                  # level map: number plate
        "LevelTop":  ("#5E6E9E", 0.70),                    # level map: plateau round the plate
        "PathGlow":  ("#FFC86A", 0.50, {"emit": 2.0}),     # level map: glowing path
        "Star":      ("#F2C24E", 0.20, {"metal": 1.0}),    # reward star, polished gold
        "PreviewGround": ("#111F26", 1.00),
    },
    # Warm sandstone crypt, mint runes, ghost-green fire.
    "crypt": {
        "Stone":     ("#8F7C60", 0.90),
        "StoneDark": ("#241A12", 1.00),
        "Rune":      ("#83EFCA", 0.35, {"emit": 1.2}),
        "Flesh":     ("#8E2F4C", 0.45),
        "Throat":    ("#1E0A14", 0.85),
        "Teeth":     ("#EDE3C8", 0.40),
        "Eye":       ("#B6FF6A", 0.30, {"emit": 2.0}),
        "Wood":      ("#4E3420", 0.85),
        "Metal":     ("#5A524A", 0.45, {"metal": 0.75}),
        "Cloth":     ("#2A221C", 1.00),
        "Flame":     ("#4CF0A8", 1.00, {"emit": 2.5}),
        "FlameCore": ("#F0FFF6", 1.00, {"emit": 4.0}),
        "Glow":      ("#4CF0A8", 0.50, {"emit": 2.0}),
        "Trim":      ("#B89A62", 0.30, {"metal": 1.0}),
        "Wax":       ("#E8DCC0", 0.55),
        "CandleFlame": ("#9CFFD0", 1.00, {"emit": 3.0}),
        "Knight_Body":   ("#2F2A36", 0.12),
        "Knight_Accent": ("#83EFCA", 0.18, {"metal": 1.0}),
        "Jelly":     ("#EDE3C8", 0.22),
        "Cloud":     ("#E8DCC0", 0.90),
        "IslandRock": ("#6E5E48", 0.85),
        "IslandTop": ("#8FB07A", 0.80),
        "LevelPlate": ("#EDE3C8", 0.40),
        "LevelTop":  ("#6E5E48", 0.70),
        "PathGlow":  ("#9CFFD0", 0.50, {"emit": 2.0}),
        "Star":      ("#C9B27A", 0.22, {"metal": 1.0}),
        "PreviewGround": ("#1C1712", 1.00),
    },
    # Frozen vault: pale blue stone, violet runes, cold blue fire.
    "frost": {
        "Stone":     ("#9DB6C6", 0.80),
        "StoneDark": ("#1E2E44", 1.00),
        "Rune":      ("#D1A4FF", 0.30, {"emit": 1.2}),
        "Flesh":     ("#7A3A6E", 0.45),
        "Throat":    ("#1A1030", 0.85),
        "Teeth":     ("#F2F6FF", 0.35),
        "Eye":       ("#9FF0FF", 0.30, {"emit": 2.0}),
        "Wood":      ("#5B4A3E", 0.85),
        "Metal":     ("#6F7C88", 0.40, {"metal": 0.75}),
        "Cloth":     ("#2E3440", 1.00),
        "Flame":     ("#5CB8FF", 1.00, {"emit": 2.5}),
        "FlameCore": ("#F4FBFF", 1.00, {"emit": 4.0}),
        "Glow":      ("#5CB8FF", 0.50, {"emit": 2.0}),
        "Trim":      ("#C9D3DE", 0.22, {"metal": 1.0}),
        "Wax":       ("#EEF2F8", 0.55),
        "CandleFlame": ("#BFE6FF", 1.00, {"emit": 3.0}),
        "Knight_Body":   ("#F2F7FF", 0.12),
        "Knight_Accent": ("#9C7CFF", 0.18, {"metal": 1.0}),
        "Jelly":     ("#F2F7FF", 0.18),
        "Cloud":     ("#EEF4FF", 0.90),
        "IslandRock": ("#6C7A90", 0.85),
        "IslandTop": ("#DDE8F4", 0.80),
        "LevelPlate": ("#F2F7FF", 0.40),
        "LevelTop":  ("#6C7A90", 0.70),
        "PathGlow":  ("#BFE6FF", 0.50, {"emit": 2.0}),
        "Star":      ("#D7E0EA", 0.20, {"metal": 1.0}),
        "PreviewGround": ("#0E1724", 1.00),
    },
}
# "dream" (Docs/vision-v1.md): a surreal chess dream after Maxfield Parrish: deep cobalt
# world, warm gold light, an ivory/black jelly board. Starts from dungeon for older roles.
THEMES["dream"] = dict(THEMES["dungeon"])
THEMES["dream"].update({
    "Jelly":         ("#F3EBDD", 0.20),        # light board square; dark squares are tinted in-engine
    "Cloud":         ("#F6DDB8", 0.90),        # warm sunlit cumulus
    "Eye":           ("#EA902A", 0.23, {"emit": 0.35}),
    "Flesh":         ("#A04456", 0.32),
    "Throat":        ("#381526", 0.42),
    "IslandRock":    ("#3E4A86", 0.85),        # cobalt shadowed rock
    "IslandTop":     ("#D9A85A", 0.80),        # gold-lit plateau
    "PreviewGround": ("#14205A", 1.00),        # deep cobalt
    "LevelTop":      ("#7C8CC8", 0.70),        # light cobalt plateau: lets the gold rim read
    "PreviewJellyDark": ("#1C1A22", 0.20),     # preview only: dark board square
})
DEFAULT_THEME = "dungeon"
# survives importlib.reload() (scripts reload this module when re-run inside Blender)
_active_theme = globals().get("_active_theme", DEFAULT_THEME)


def srgb_to_linear(hexstr):
    hexstr = hexstr.lstrip("#")
    out = []
    for i in (0, 2, 4):
        c = int(hexstr[i:i + 2], 16) / 255.0
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return (out[0], out[1], out[2], 1.0)


def hex_to_srgb01(hexstr):
    hexstr = hexstr.lstrip("#")
    return tuple(int(hexstr[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


# ----------------------------------------------------------------------------- CLI
def options(default_theme=None, **defaults):
    """Read options after '--' on the Blender command line (or HORSE_THEME env var).

    blender -b -P Art/Scripts/SM_Tile_Floor.py -- --theme crypt --no-render
    """
    opts = dict(theme=os.environ.get("HORSE_THEME", default_theme or DEFAULT_THEME),
                render=True, export=True, save=True)
    opts.update(defaults)
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    it = iter(argv)
    for a in it:
        if a == "--theme":
            opts["theme"] = next(it)
        elif a == "--no-render":
            opts["render"] = False
        elif a == "--no-export":
            opts["export"] = False
        elif a == "--no-save":
            opts["save"] = False
    if opts["theme"] not in THEMES:
        raise SystemExit("Unknown theme '%s'. Available: %s" % (opts["theme"], ", ".join(THEMES)))
    return SimpleNamespace(**opts)


# ----------------------------------------------------------------------------- materials
def _principled(mat):
    if mat.node_tree is None:
        mat.use_nodes = True  # Blender < 5 needs this; 5.x materials always have nodes
    nt = mat.node_tree
    bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    out = next((n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'), None)
    if bsdf is None:
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    if out is None:
        out = nt.nodes.new("ShaderNodeOutputMaterial")
    if not out.inputs["Surface"].is_linked:
        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return bsdf


def _configure(mat, spec):
    hexcol, rough = spec[0], spec[1]
    extra = spec[2] if len(spec) > 2 else {}
    col = srgb_to_linear(hexcol)
    bsdf = _principled(mat)
    bsdf.inputs["Base Color"].default_value = col
    mix = mat.node_tree.nodes.get("HorseAO_Mix")
    if mix is not None:                      # preview AO multiply: its A input carries the colour
        _mix_socket(mix, "A").default_value = col
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = extra.get("metal", 0.0)
    emit = extra.get("emit", 0.0)
    if "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = col if emit > 0 else (0, 0, 0, 1)
    bsdf.inputs["Emission Strength"].default_value = emit
    mat.diffuse_color = col          # viewport colour (also what Solid mode shows)
    mat.roughness = rough
    mat.metallic = extra.get("metal", 0.0)


def material(role):
    """Get or create the role material "M_<role>" coloured from the active theme."""
    name = "M_" + role
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
        _configure(mat, THEMES[_active_theme][role])
    return mat


def apply_theme(theme):
    """Recolour every M_<role> material in the open file. Can be run inside any .blend:
       import horse_art; horse_art.apply_theme("crypt")"""
    global _active_theme
    if theme not in THEMES:
        raise ValueError("Unknown theme %r" % theme)
    _active_theme = theme
    for mat in bpy.data.materials:
        role = mat.name[2:] if mat.name.startswith("M_") else None
        if role in THEMES[theme]:
            _configure(mat, THEMES[theme][role])
    if bpy.context.scene.world:
        _set_world(bpy.context.scene.world, theme)


# ----------------------------------------------------------------------------- scene
def reset_scene(name, theme=DEFAULT_THEME, fps=30):
    """Delete everything in the open file so the asset is rebuilt from scratch."""
    global _active_theme
    _active_theme = theme
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.cameras, bpy.data.lights,
                 bpy.data.actions, bpy.data.curves, bpy.data.worlds):
        for item in list(coll):
            coll.remove(item)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    for im in list(bpy.data.images):
        if im.type == 'IMAGE':
            bpy.data.images.remove(im)
    sc = bpy.context.scene
    for other in [s for s in bpy.data.scenes if s != sc]:
        bpy.data.scenes.remove(other)
    sc.name = name
    us = sc.unit_settings
    us.system = 'METRIC'
    us.scale_length = 1.0
    us.length_unit = 'METERS'
    sc.render.fps = fps
    sc.render.fps_base = 1.0
    sc.frame_start = sc.frame_end = sc.frame_current = 0
    sc.world = bpy.data.worlds.new("World")
    _set_world(sc.world, theme)
    bpy.context.view_layer.update()
    return sc


def collection(name, parent=None):
    c = bpy.data.collections.get(name)
    if c is None:
        c = bpy.data.collections.new(name)
        (parent or bpy.context.scene.collection).children.link(c)
    return c


def _set_world(world, theme):
    col = srgb_to_linear(THEMES[theme]["PreviewGround"][0])
    world.color = col[:3]
    if world.node_tree is None:
        world.use_nodes = True
    bg = next((n for n in world.node_tree.nodes if n.type == 'BACKGROUND'), None)
    if bg is not None:
        bg.inputs["Color"].default_value = col
        bg.inputs["Strength"].default_value = 1.0


# ----------------------------------------------------------------------------- mesh building
class MeshBuilder:
    """Accumulates vertices and faces (with a material role per face), then builds one object."""

    def __init__(self):
        self.verts = []
        self.faces = []
        self.face_roles = []
        self.roles = []

    def vert(self, co):
        self.verts.append(Vector(co))
        return len(self.verts) - 1

    def face(self, idx, role):
        if role not in self.roles:
            self.roles.append(role)
        self.faces.append(tuple(idx))
        self.face_roles.append(self.roles.index(role))

    def transform(self, indices, matrix):
        for i in indices:
            self.verts[i] = matrix @ self.verts[i]

    def build(self, name, coll=None, parent=None, location=(0, 0, 0), smooth=False):
        me = bpy.data.meshes.new(name)
        me.from_pydata([v[:] for v in self.verts], [], self.faces)
        if me.validate(verbose=True):
            raise RuntimeError("Mesh %s had invalid geometry (see log above)" % name)
        for r in self.roles:
            me.materials.append(material(r))
        me.polygons.foreach_set("material_index", self.face_roles)
        for p in me.polygons:
            p.use_smooth = smooth  # faceted low-poly look unless smooth normals are asked for
        _box_uv(me)
        me.update()
        ob = bpy.data.objects.new(name, me)
        (coll or bpy.context.scene.collection).objects.link(ob)
        if parent is not None:
            ob.parent = parent
        ob.location = location
        return ob


def _box_uv(me):
    """Simple box projection, 1 UV unit = 1 m (handy for tiling detail textures later)."""
    uv = me.uv_layers.new(name="UVMap")
    verts, loops = me.vertices, me.loops
    for poly in me.polygons:
        n = poly.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for li in poly.loop_indices:
            co = verts[loops[li].vertex_index].co
            if ax == 2:
                uv.data[li].uv = (co.x, co.y)
            elif ax == 1:
                uv.data[li].uv = (co.x, co.z)
            else:
                uv.data[li].uv = (co.y, co.z)


# ----------------------------------------------------------------------------- 2D polygon helpers
def v2(p):
    return Vector((p[0], p[1]))


def signed_area(pts):
    return 0.5 * sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(pts, pts[1:] + pts[:1]))


def centroid(pts):
    s = Vector((0.0, 0.0))
    for p in pts:
        s += v2(p)
    return s / len(pts)


def smoothstep(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def point_in_polygon(p, pts):
    x, y = p[0], p[1]
    inside = False
    n = len(pts)
    for i in range(n):
        (x1, y1), (x2, y2) = pts[i][:2], pts[(i + 1) % n][:2]
        if (y1 > y) != (y2 > y) and x < x1 + (y - y1) * (x2 - x1) / (y2 - y1):
            inside = not inside
    return inside


def dist_to_polygon(p, pts):
    p = v2(p)
    best = 1e9
    n = len(pts)
    for i in range(n):
        a, b = v2(pts[i]), v2(pts[(i + 1) % n])
        ab = b - a
        t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-12)))
        best = min(best, (a + ab * t - p).length)
    return best


def smooth_outline(ctrl, seg_len):
    """Closed Catmull-Rom outline through ctrl = [(u, v, sharp)]; sharp points become corners.
    Returns (points, marks) where marks[i] is the index of control point i in points."""
    P = [Vector((c[0], c[1])) for c in ctrl]
    S = [c[2] for c in ctrl]
    n = len(P)
    out, marks = [], []
    for i in range(n):
        p0, p1, p2, p3 = P[i - 1], P[i], P[(i + 1) % n], P[(i + 2) % n]
        if S[i]:
            p0 = p1 - (p2 - p1)
        if S[(i + 1) % n]:
            p3 = p2 + (p2 - p1)
        k = max(1, round((p2 - p1).length / seg_len))
        marks.append(len(out))
        for step in range(k):
            t = step / k
            out.append(0.5 * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                              + (3 * p1 - p0 - 3 * p2 + p3) * t * t * t))
    return out, marks


def offset_polygon(pts, dists, miter_limit=4.0):
    """Offset a CCW polygon inwards; dists[i] is the offset of edge i (pts[i] -> pts[i+1])."""
    n = len(pts)
    out = []
    for i in range(n):
        p0, p1, p2 = v2(pts[i - 1]), v2(pts[i]), v2(pts[(i + 1) % n])
        d0, d1 = dists[i - 1], dists[i]
        t0 = (p1 - p0).normalized()
        t1 = (p2 - p1).normalized()
        n0 = Vector((-t0.y, t0.x))
        n1 = Vector((-t1.y, t1.x))
        a = p1 + n0 * d0
        b = p1 + n1 * d1
        cross = t0.x * t1.y - t0.y * t1.x
        if abs(cross) < 1e-6:
            q = (a + b) * 0.5
        else:
            w = b - a
            s = (w.x * t1.y - w.y * t1.x) / cross
            q = a + t0 * s
        lim = max(abs(d0), abs(d1), 1e-9) * miter_limit
        off = q - p1
        if off.length > lim:
            q = p1 + off.normalized() * lim
        out.append(q)
    return out


def subdivide_outline(pts, tags, seg_len, rng=None, jitter=0.25):
    """Split long edges into ~seg_len pieces (points stay on the edge, optionally jittered along it)."""
    out_p, out_t = [], []
    n = len(pts)
    for i in range(n):
        a, b = v2(pts[i]), v2(pts[(i + 1) % n])
        k = max(1, round((b - a).length / seg_len))
        for s in range(k):
            t = s / k
            if s > 0 and rng is not None:
                t += rng.uniform(-jitter, jitter) / k
            out_p.append(a.lerp(b, t))
            out_t.append(tags[i])
    return out_p, out_t


def jagged_line(a, b, count, amp, rng):
    """Interior points of a zig-zag crack from a to b (endpoints excluded)."""
    a, b = v2(a), v2(b)
    d = b - a
    perp = Vector((-d.y, d.x)).normalized()
    pts = []
    sign = rng.choice((-1, 1))
    for k in range(1, count + 1):
        t = (k + rng.uniform(-0.3, 0.3)) / (count + 1)
        env = min(1.0, 4 * t * (1 - t) + 0.25)
        pts.append(a + d * t + perp * sign * rng.uniform(0.35, 1.0) * amp * env)
        sign = -sign
    return pts


def _same(p, q, eps=1e-7):
    return (v2(p) - v2(q)).length < eps


def insert_on_boundary(pts, tags, p):
    """Make point p (lying on the polygon boundary) a vertex; returns its index."""
    p = v2(p)
    n = len(pts)
    for i in range(n):
        if _same(pts[i], p):
            return i
    for i in range(n):
        a, b = v2(pts[i]), v2(pts[(i + 1) % n])
        ab = b - a
        t = (p - a).dot(ab) / ab.length_squared
        if 0 < t < 1 and (a + ab * t - p).length < 1e-6:
            pts.insert(i + 1, p)
            tags.insert(i + 1, tags[i])
            return i + 1
    raise ValueError("point %s is not on the polygon boundary" % (tuple(p),))


def index_of(pts, p):
    for i, q in enumerate(pts):
        if _same(q, p):
            return i
    return -1


def split_polygon(pts, tags, a, b, cut, cut_tag="crack"):
    """Split a CCW polygon along the polyline a -> cut... -> b (a and b on its boundary)."""
    pts, tags = list(pts), list(tags)
    insert_on_boundary(pts, tags, a)
    insert_on_boundary(pts, tags, b)
    ia, ib = index_of(pts, a), index_of(pts, b)
    n = len(pts)

    def walk(i0, i1, interior):
        P, T = [], []
        i = i0
        while True:
            P.append(pts[i])
            if i == i1:
                break
            T.append(tags[i])
            i = (i + 1) % n
        for c in interior:
            T.append(cut_tag)
            P.append(v2(c))
        T.append(cut_tag)
        return P, T

    return walk(ia, ib, list(reversed(cut))), walk(ib, ia, list(cut))


def on_boundary(pts, p, eps=1e-6):
    p = v2(p)
    n = len(pts)
    for i in range(n):
        a, b = v2(pts[i]), v2(pts[(i + 1) % n])
        ab = b - a
        t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
        if (a + ab * t - p).length < eps:
            return True
    return False


# ----------------------------------------------------------------------------- solids
def add_slab(mb, wall_pts, top_pts, z0, ztop, drop, roles=("Stone", "Stone", "Stone"),
             bottom=None, matrix=None):
    """Bevelled slab: vertical walls on wall_pts from z0 up to (ztop - drop), then a bevel
    up to the (inset) top_pts ring at ztop, closed by a flat top polygon.
    ztop may be a number or a callable (x, y) -> z (tilted plane).
    roles = (walls, bevel, top). bottom = role for a bottom face, or None.
    Returns rings B (wall bottom), W (wall top) and T (top) as vertex index lists."""
    n = len(wall_pts)
    assert len(top_pts) == n
    zf = ztop if callable(ztop) else (lambda x, y, h=ztop: h)
    B = [mb.vert((p[0], p[1], z0)) for p in wall_pts]
    W = [mb.vert((p[0], p[1], zf(p[0], p[1]) - drop)) for p in wall_pts]
    T = [mb.vert((p[0], p[1], zf(p[0], p[1]))) for p in top_pts]
    side, bevel, top = roles
    for i in range(n):
        j = (i + 1) % n
        mb.face((B[i], B[j], W[j], W[i]), side)
        mb.face((W[i], W[j], T[j], T[i]), bevel)
    mb.face(T, top)
    if bottom:
        mb.face(list(reversed(B)), bottom)
    if matrix is not None:
        mb.transform(B + W + T, matrix)
    return SimpleNamespace(B=B, W=W, T=T)


def add_ring_slab(mb, outer, inner, z0, ztop, bevel, drop, role="Stone", bottom=None):
    """Bevelled ring (a slab with a hole). outer and inner are CCW loops with equal point
    counts; bevels run round both the outside and the hole."""
    n = len(outer)
    assert len(inner) == n
    outer = [v2(p) for p in outer]
    inner = [v2(p) for p in inner]
    to = offset_polygon(outer, [bevel] * n)
    ti = offset_polygon(inner, [-bevel] * n)
    Bo = [mb.vert((p.x, p.y, z0)) for p in outer]
    Wo = [mb.vert((p.x, p.y, ztop - drop)) for p in outer]
    To = [mb.vert((p.x, p.y, ztop)) for p in to]
    Bi = [mb.vert((p.x, p.y, z0)) for p in inner]
    Wi = [mb.vert((p.x, p.y, ztop - drop)) for p in inner]
    Ti = [mb.vert((p.x, p.y, ztop)) for p in ti]
    for i in range(n):
        j = (i + 1) % n
        mb.face((Bo[i], Bo[j], Wo[j], Wo[i]), role)
        mb.face((Wo[i], Wo[j], To[j], To[i]), role)
        mb.face((To[i], To[j], Ti[j], Ti[i]), role)
        mb.face((Wi[j], Wi[i], Ti[i], Ti[j]), role)
        mb.face((Bi[j], Bi[i], Wi[i], Wi[j]), role)
        if bottom:
            mb.face((Bo[j], Bo[i], Bi[i], Bi[j]), bottom)


def stroke_outline(p0, p1, width, extend=0.0, extend_start=None):
    """CCW rectangle around the segment p0-p1 (a glyph stroke), lengthened at the ends."""
    p0, p1 = v2(p0), v2(p1)
    d = (p1 - p0).normalized()
    n = Vector((-d.y, d.x)) * (width / 2)
    e0 = extend if extend_start is None else extend_start
    a, b = p0 - d * e0, p1 + d * extend
    return [a - n, b - n, b + n, a + n]


def bevel_slab(mb, outline, z0, ztop, bevel, drop, roles=("Stone", "Stone", "Stone"),
               bottom=None, matrix=None):
    """add_slab for a plain outline with a uniform bevel width."""
    pts = [v2(p) for p in outline]
    top = offset_polygon(pts, [bevel] * len(pts))
    return add_slab(mb, pts, top, z0, ztop, drop, roles, bottom, matrix)


def add_prism(mb, outline, z0, z1, side="Stone", top="Stone", bottom=None, matrix=None):
    """Plain vertical prism (no bevel)."""
    B = [mb.vert((p[0], p[1], z0)) for p in outline]
    T = [mb.vert((p[0], p[1], z1)) for p in outline]
    n = len(outline)
    for i in range(n):
        j = (i + 1) % n
        mb.face((B[i], B[j], T[j], T[i]), side)
    if top:
        mb.face(T, top)
    if bottom:
        mb.face(list(reversed(B)), bottom)
    if matrix is not None:
        mb.transform(B + T, matrix)
    return SimpleNamespace(B=B, T=T)


def chip(mb, ring, center, radius, inward, down):
    """Knock a chip out of a slab edge: pull the top ring in (keeps the top planar) and
    drop the wall-top ring, so the bevel turns into a broken facet."""
    c = v2(center)
    cen = centroid([mb.verts[i].xy for i in ring.T])
    for ti, wi in zip(ring.T, ring.W):
        t, w = mb.verts[ti], mb.verts[wi]
        d = (w.xy - c).length
        if d >= radius:
            continue
        f = 1.0 - d / radius
        f = f * f * (3 - 2 * f)
        dirv = (cen - t.xy).normalized()
        t.x += dirv.x * inward * f
        t.y += dirv.y * inward * f
        w.z -= down * f


def frame_from_axis(axis, ref=None):
    """Right-handed (u, w) basis perpendicular to axis, so u x w = axis."""
    axis = Vector(axis).normalized()
    ref = Vector(ref) if ref is not None else (Vector((0, 0, 1)) if abs(axis.z) < 0.9 else Vector((1, 0, 0)))
    u = (ref - axis * ref.dot(axis)).normalized()
    w = axis.cross(u)
    return u, w


def add_tube(mb, spine, radii, sides, role, cap_start=None, tip=False, twist=0.0,
             phase=0.0, ref=None, end_cap=None):
    """Generalised cylinder along a 3D spine (parallel-transport frames).
    radii[k] is r or (ru, rw) for ring k. With tip=True the last spine point is an apex
    (len(radii) == len(spine) - 1). cap_start / end_cap: role for flat caps or None."""
    spine = [Vector(p) for p in spine]
    nr = len(spine) - (1 if tip else 0)
    rings = []
    u = None
    for k in range(nr):
        if k == 0:
            T = (spine[1] - spine[0]).normalized()
        elif k == len(spine) - 1:
            T = (spine[k] - spine[k - 1]).normalized()
        else:
            T = (spine[k + 1] - spine[k - 1]).normalized()
        if u is None:
            u, _ = frame_from_axis(T, ref)
        else:
            u = (u - T * u.dot(T)).normalized()
        w = T.cross(u)
        r = radii[k]
        ru, rw = (r, r) if not isinstance(r, (tuple, list)) else r
        ring = []
        for i in range(sides):
            a = 2 * math.pi * i / sides + phase + twist * k
            ring.append(mb.vert(spine[k] + u * (ru * math.cos(a)) + w * (rw * math.sin(a))))
        rings.append(ring)
    for k in range(nr - 1):
        A, B = rings[k], rings[k + 1]
        for i in range(sides):
            j = (i + 1) % sides
            mb.face((A[i], A[j], B[j], B[i]), role)
    if tip:
        apex = mb.vert(spine[-1])
        last = rings[-1]
        for i in range(sides):
            mb.face((last[i], last[(i + 1) % sides], apex), role)
    elif end_cap:
        mb.face(rings[-1], end_cap)
    if cap_start:
        mb.face(list(reversed(rings[0])), cap_start)
    return rings


def add_lathe(mb, profile, seg, roles, phase=0.0):
    """Surface of revolution round Z. profile = [(r, z)] from bottom to top (r = 0 closes a pole);
    roles[i] is the material role of band profile[i] -> profile[i + 1]."""
    rings = []
    for r, z in profile:
        if r < 1e-9:
            rings.append([mb.vert((0, 0, z))])
        else:
            rings.append([mb.vert((r * math.cos(2 * math.pi * j / seg + phase),
                                   r * math.sin(2 * math.pi * j / seg + phase), z)) for j in range(seg)])
    for i in range(len(profile) - 1):
        A, B, role = rings[i], rings[i + 1], roles[i]
        for j in range(seg):
            k = (j + 1) % seg
            if len(A) == 1:
                mb.face((A[0], B[k], B[j]), role)
            elif len(B) == 1:
                mb.face((A[j], A[k], B[0]), role)
            else:
                mb.face((A[j], A[k], B[k], B[j]), role)


def add_profile_solid(mb, outline, half_width, bevel=0.02, rim_in=0.016, role="Stone",
                      bevel_role=None, spacing=None, bulge=0.0, reach=0.12, rng=None, matrix=None,
                      chisel=0.0):
    """Extrude a 2D profile (local XY) symmetrically along local Z with bevelled edges.
    half_width(x, y) gives the half-thickness. With `spacing`, interior points are scattered
    over the side faces (constrained Delaunay) and pushed out by up to `bulge` toward the
    middle, so the sides read as carved, faceted volume instead of flat slabs."""
    from mathutils.geometry import delaunay_2d_cdt
    out = [v2(p) for p in outline]
    if signed_area(out) < 0:
        out.reverse()
    n = len(out)
    cap = offset_polygon(out, [bevel] * n)
    interior = []
    if spacing:
        rng = rng or random.Random(0)
        xs, ys = [p.x for p in cap], [p.y for p in cap]
        y = min(ys) + spacing * 0.5
        row = 0
        while y < max(ys):
            x = min(xs) + spacing * (0.25 + 0.5 * (row % 2))
            while x < max(xs):
                q = Vector((x + rng.uniform(-0.2, 0.2) * spacing, y + rng.uniform(-0.2, 0.2) * spacing))
                if point_in_polygon(q, cap) and dist_to_polygon(q, cap) > spacing * 0.55:
                    interior.append(q)
                x += spacing
            y += spacing * 0.866
            row += 1
    vco, _, tris, orig, _, _ = delaunay_2d_cdt(cap + interior, [], [list(range(n))], 1, 1e-7, True)

    first = len(mb.verts)
    Rp = [mb.vert((p.x, p.y, half_width(p.x, p.y) - rim_in)) for p in out]
    Rn = [mb.vert((p.x, p.y, -(half_width(p.x, p.y) - rim_in))) for p in out]
    Tp = [mb.vert((p.x, p.y, half_width(p.x, p.y))) for p in cap]
    Tn = [mb.vert((p.x, p.y, -half_width(p.x, p.y))) for p in cap]
    top, bot = {}, {}
    for k, co in enumerate(vco):
        src = [i for i in orig[k] if i < n]
        if src:
            top[k], bot[k] = Tp[src[0]], Tn[src[0]]
        else:
            z = half_width(co.x, co.y) + bulge * smoothstep(0.0, reach, dist_to_polygon(co, cap))
            zt = z + (rng.uniform(-chisel, chisel) if chisel else 0.0)   # carved, hand-cut facets
            zb = z + (rng.uniform(-chisel, chisel) if chisel else 0.0)
            top[k], bot[k] = mb.vert((co.x, co.y, zt)), mb.vert((co.x, co.y, -zb))
    bevel_role = bevel_role or role
    for i in range(n):
        j = (i + 1) % n
        mb.face((Rn[i], Rn[j], Rp[j], Rp[i]), role)
        mb.face((Rp[i], Rp[j], Tp[j], Tp[i]), bevel_role)
        mb.face((Tn[i], Tn[j], Rn[j], Rn[i]), bevel_role)
    for a, b, c in tris:
        pa, pb, pc = vco[a], vco[b], vco[c]
        if (pb - pa).cross(pc - pa) < 0:
            b, c = c, b
        mb.face((top[a], top[b], top[c]), role)
        mb.face((bot[a], bot[c], bot[b]), role)
    if matrix is not None:
        mb.transform(range(first, len(mb.verts)), matrix)
    return SimpleNamespace(outline=out, cap=cap)


def add_torus(mb, center, axis, R, r, seg, sides, role):
    u, w = frame_from_axis(axis)
    ax = Vector(axis).normalized()
    c = Vector(center)
    grid = []
    for i in range(seg):
        a = 2 * math.pi * i / seg
        radial = u * math.cos(a) + w * math.sin(a)
        row = []
        for j in range(sides):
            b = 2 * math.pi * j / sides + math.pi / sides
            row.append(mb.vert(c + radial * (R + r * math.cos(b)) + ax * (r * math.sin(b))))
        grid.append(row)
    for i in range(seg):
        i2 = (i + 1) % seg
        for j in range(sides):
            j2 = (j + 1) % sides
            mb.face((grid[i][j], grid[i2][j], grid[i2][j2], grid[i][j2]), role)


# Local XY slab -> wall plane: local x -> world x, local y -> world z, local z -> world -y.
def wall_matrix(y_front, x=0.0, z=0.0):
    return Matrix(((1, 0, 0, x),
                   (0, 0, -1, y_front),
                   (0, 1, 0, z),
                   (0, 0, 0, 1)))


# ----------------------------------------------------------------------------- soft organic shapes
def metaball_mesh(name, elements, resolution=0.12, target_tris=900, threshold=0.6,
                  shape=None, roles=None, coll=None, location=(0, 0, 0), cut_below=None,
                  rough=None, relax=0):
    """Rounded blob from metaballs, polygonised, decimated to ~target_tris, smooth-shaded.
    elements: [(type, (x, y, z), radius, (size_x, size_y, size_z))] with type 'BALL' or
    'ELLIPSOID'. shape(v) may move vertices afterwards (e.g. flatten a cloud's base).
    roles(face_center, normal) -> role name for each face (default: roles[0] / "Cloud")."""
    mb_data = bpy.data.metaballs.new(name + "_meta")
    mb_data.resolution = resolution
    mb_data.render_resolution = resolution
    mb_data.threshold = threshold
    for kind, co, radius, size in elements:
        el = mb_data.elements.new(type=kind)
        el.co = co
        el.radius = radius
        if kind == 'ELLIPSOID':
            el.size_x, el.size_y, el.size_z = size
    meta = bpy.data.objects.new(name + "_meta", mb_data)
    bpy.context.scene.collection.objects.link(meta)
    dg = bpy.context.evaluated_depsgraph_get()
    dense = bpy.data.meshes.new_from_object(meta.evaluated_get(dg))
    bpy.data.objects.remove(meta)
    bpy.data.metaballs.remove(mb_data)
    if cut_below is not None:  # slice off everything under z = cut_below and cap it flat
        bm = bmesh.new()
        bm.from_mesh(dense)
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        res = bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-5, plane_co=(0, 0, cut_below),
                                     plane_no=(0, 0, 1), clear_inner=True)
        cut_edges = [e for e in res["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]
        if cut_edges:
            bmesh.ops.holes_fill(bm, edges=cut_edges, sides=0)
            bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        # drop small loose pieces the cut may leave behind (keep the main body)
        seen, islands = set(), []
        for f in bm.faces:
            if f in seen:
                continue
            stack, island = [f], []
            seen.add(f)
            while stack:
                g = stack.pop()
                island.append(g)
                for e in g.edges:
                    for h in e.link_faces:
                        if h not in seen:
                            seen.add(h)
                            stack.append(h)
            islands.append(island)
        biggest = max(len(i) for i in islands)
        doomed = [f for i in islands if len(i) < biggest * 0.05 for f in i]
        if doomed:
            bmesh.ops.delete(bm, geom=doomed, context='FACES')
        bm.to_mesh(dense)
        bm.free()

    tmp = bpy.data.objects.new(name + "_tmp", dense)
    bpy.context.scene.collection.objects.link(tmp)
    dense_tris = sum(len(p.vertices) - 2 for p in dense.polygons)
    dec = tmp.modifiers.new("decimate", 'DECIMATE')
    dec.decimate_type = 'COLLAPSE'
    dec.ratio = min(1.0, target_tris / max(dense_tris, 1))
    dec.use_collapse_triangulate = True
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg))
    bpy.data.objects.remove(tmp)
    bpy.data.meshes.remove(dense)
    me.name = name

    if relax:  # Laplacian passes: irons out pinched vertices left by decimation (flat base kept)
        bm = bmesh.new()
        bm.from_mesh(me)
        base_z = min(v.co.z for v in bm.verts) + 0.05
        movable = [v for v in bm.verts if v.co.z > base_z]
        for _ in range(relax):
            bmesh.ops.smooth_vert(bm, verts=movable, factor=0.5,
                                  use_axis_x=True, use_axis_y=True, use_axis_z=True)
        bm.to_mesh(me)
        bm.free()

    if shape:
        for v in me.vertices:
            v.co = shape(v.co.copy())
    if rough:  # (amount, scale, seed, mask): irregular silhouette, applied before the pivot
        tmp_ob = bpy.data.objects.new(name + "_rough", me)
        me.update()
        roughen(tmp_ob, *rough)
        bpy.data.objects.remove(tmp_ob)
    # pivot: bottom centre
    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    zmin = min(v.co.z for v in me.vertices)
    off = Vector(((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, zmin))
    for v in me.vertices:
        v.co -= off
    me.update()

    role_fn = roles if callable(roles) else (lambda c, n, r=(roles or ["Cloud"])[0]: r)
    used = []
    idx = []
    for p in me.polygons:
        r = role_fn(p.center, p.normal)
        if r not in used:
            used.append(r)
        idx.append(used.index(r))
    me.materials.clear()
    for r in used:
        me.materials.append(material(r))
    me.polygons.foreach_set("material_index", idx)
    for p in me.polygons:
        p.use_smooth = True
    if me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    _box_uv(me)
    me.update()
    ob = bpy.data.objects.new(name, me)
    (coll or bpy.context.scene.collection).objects.link(ob)
    ob.location = location
    return ob


# ----------------------------------------------------------------------------- ambient occlusion
AO_ATTR = "Col"   # vertex colour that carries the baked AO (RGB = AO, linear 0..1; A = 1)


def _hemisphere_dirs(n):
    """Deterministic cosine-weighted hemisphere directions (Fibonacci spiral), z up."""
    golden = math.pi * (3 - math.sqrt(5))
    out = []
    for i in range(n):
        u = (i + 0.5) / n
        r = math.sqrt(u)
        out.append((r * math.cos(i * golden), r * math.sin(i * golden), math.sqrt(1 - u)))
    return out


def bake_ao(target, occluders=None, distance=0.3, samples=48, ground_z=None, strength=1.4,
            floor=0.3, smooth_passes=1):
    """Bake ambient occlusion into the vertex colour AO_ATTR of `target` (world space, at the
    current frame). occluders: meshes that cast occlusion (default: the target alone).
    ground_z: also occlude with an infinite floor at that height (contact shadow).
    Rays use a linear falloff over `distance`, so the result stays soft and shader-friendly."""
    from mathutils.bvhtree import BVHTree
    bpy.context.view_layer.update()
    verts, polys = [], []
    for o in (occluders or [target]):
        base = len(verts)
        verts.extend(o.matrix_world @ v.co for v in o.data.vertices)
        polys.extend([base + i for i in p.vertices] for p in o.data.polygons)
    bvh = BVHTree.FromPolygons(verts, polys)
    mw = target.matrix_world
    nm = mw.to_3x3().inverted_safe().transposed()
    dirs = _hemisphere_dirs(samples)
    eps = max(distance * 0.004, 1e-4)
    values = []
    for v in target.data.vertices:
        p = mw @ v.co
        n = (nm @ v.normal).normalized()
        t1 = n.orthogonal().normalized()
        t2 = n.cross(t1)
        origin = p + n * eps
        occl = 0.0
        for dx, dy, dz in dirs:
            d = t1 * dx + t2 * dy + n * dz
            hit = bvh.ray_cast(origin, d, distance)
            dist = hit[3] if hit[0] is not None else None
            if ground_z is not None and d.z < -1e-6:
                tg = (ground_z - origin.z) / d.z
                if 0.0 < tg < distance and (dist is None or tg < dist):
                    dist = tg
            if dist is not None:
                occl += 1.0 - dist / distance
        values.append(max(floor, 1.0 - strength * occl / samples))
    me = target.data
    # soften: blend each vertex with its neighbours (removes single-vertex spikes in dimples)
    links = [[] for _ in me.vertices]
    for e in me.edges:
        a, b = e.vertices
        links[a].append(b)
        links[b].append(a)
    for _ in range(smooth_passes):
        values = [0.5 * values[i] + 0.5 * (sum(values[j] for j in nb) / len(nb)) if nb else values[i]
                  for i, nb in enumerate(links)]
    attr = me.color_attributes.get(AO_ATTR) or me.color_attributes.new(AO_ATTR, 'FLOAT_COLOR', 'POINT')
    for i, a in enumerate(values):
        attr.data[i].color = (a, a, a, 1.0)
    me.color_attributes.active_color = attr
    me.color_attributes.render_color_index = me.color_attributes.active_color_index
    return min(values), sum(values) / len(values)


def roughen(target, amount, scale, seed=0, mask=None):
    """Break the 'perfect' look: push vertices along their normals by low-frequency noise.
    amount in metres, scale = noise frequency per metre, mask(co) -> 0..1 (e.g. keep a flat
    base untouched)."""
    from mathutils import noise
    offset = Vector((seed * 17.31, seed * 5.77, seed * 11.13))
    me = target.data
    moves = []
    for v in me.vertices:
        w = 1.0 if mask is None else mask(v.co)
        n = noise.noise(v.co * scale + offset) + 0.5 * noise.noise(v.co * scale * 2.3 + offset * 1.7)
        moves.append(v.normal * (amount * w * n))
    for v, d in zip(me.vertices, moves):
        v.co += d
    me.update()


def recenter_xy(target):
    """Put the bounding-box centre back on the pivot in X/Y (after roughen moved the silhouette)."""
    me = target.data
    xs = [v.co.x for v in me.vertices]
    ys = [v.co.y for v in me.vertices]
    dx, dy = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2
    for v in me.vertices:
        v.co.x -= dx
        v.co.y -= dy
    me.update()


def _mix_socket(node, name):
    return next(s for s in node.inputs if s.name == name and s.type == 'RGBA')


def show_vertex_ao(mat):
    """Preview only: multiply the base colour by the AO vertex colour (render_panels gives
    meshes without baked AO a white one first)."""
    if mat.node_tree is None or mat.node_tree.nodes.get("HorseAO_Mix") is not None:
        return
    nt = mat.node_tree
    bsdf = _principled(mat)
    attr = nt.nodes.new("ShaderNodeAttribute")
    attr.name = "HorseAO_Attr"
    attr.attribute_name = AO_ATTR
    mix = nt.nodes.new("ShaderNodeMix")
    mix.name = "HorseAO_Mix"
    mix.data_type = 'RGBA'
    mix.blend_type = 'MULTIPLY'
    _mix_socket(mix, "A").default_value = bsdf.inputs["Base Color"].default_value[:]
    nt.links.new(attr.outputs["Color"], _mix_socket(mix, "B"))
    nt.links.new(attr.outputs["Alpha"], mix.inputs[0])
    result = next(s for s in mix.outputs if s.name == "Result" and s.type == 'RGBA')
    nt.links.new(result, bsdf.inputs["Base Color"])


# ----------------------------------------------------------------------------- checks / stats
def tri_count(objs):
    total = 0
    for o in objs:
        if o.type == 'MESH':
            o.data.calc_loop_triangles()
            total += len(o.data.loop_triangles)
    return total


def flipped_faces(ob):
    """Faces whose winding disagrees with bmesh's outward recalculation (0 = consistent)."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    before = [f.normal.copy() for f in bm.faces]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # a face standing alone (every edge open, e.g. a socket's dark disc) has no neighbours to
    # agree with: recalc picks a side at random, so it is not counted
    flipped = sum(1 for f, n in zip(bm.faces, before)
                  if f.normal.dot(n) < 0 and not all(e.is_boundary for e in f.edges))
    bm.free()
    return flipped


def report(name, objs, budget=None):
    tris = tri_count(objs)
    msg = "[horse_art] %-22s %5d tris" % (name, tris)
    if budget:
        lo, hi = budget
        msg += "  (budget %d-%d%s)" % (lo, hi, "" if lo <= tris <= hi else "  <-- OUT OF BUDGET")
    print(msg)
    return tris


def descendants(ob):
    yield ob
    for c in ob.children:
        yield from descendants(c)


# ----------------------------------------------------------------------------- export / save
def export_fbx(roots, filename, animated=False, take_name=None, all_actions=False):
    """Export roots (+ children) to MODELS_DIR/filename with the project FBX settings.
    Roots are moved to the origin for the export (pivot = bottom centre)."""
    os.makedirs(MODELS_DIR, exist_ok=True)
    path = os.path.join(MODELS_DIR, filename)
    vl = bpy.context.view_layer
    vl.update()
    for o in bpy.context.scene.objects:
        o.select_set(False)
    saved = {r: r.location.copy() for r in roots}
    sc = bpy.context.scene
    old_name = sc.name
    try:
        for r in roots:
            r.location = (0, 0, 0)
            for o in descendants(r):
                o.hide_set(False)
                o.select_set(True)
        vl.objects.active = roots[0]
        if take_name:
            sc.name = take_name  # the FBX exporter names the baked take after the scene
        bpy.ops.export_scene.fbx(
            filepath=path, check_existing=False,
            use_selection=True, object_types={'EMPTY', 'MESH'},
            global_scale=1.0, apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
            axis_forward='-Z', axis_up='Y',
            # Bake the Z-up -> Y-up conversion into the data: identity transforms in Unity (no -90).
            # Blender flags this as experimental for armatures; the mimic's rigid object animation
            # round-trips exactly (Art/Scripts/check_exports.py verifies it).
            bake_space_transform=True,
            use_mesh_modifiers=True, mesh_smooth_type='FACE', use_triangles=True,
            use_tspace=False, colors_type='LINEAR', use_custom_props=False,
            add_leaf_bones=False,
            bake_anim=animated, bake_anim_use_all_bones=False,
            bake_anim_use_nla_strips=False, bake_anim_use_all_actions=all_actions,
            bake_anim_force_startend_keying=True, bake_anim_step=1.0,
            # > 0 so constant channels (e.g. the never-animated root) are dropped: a root curve
            # would pin the tile's position in Unity. Small, so the moving keys stay exact.
            bake_anim_simplify_factor=0.1,
            path_mode='AUTO', embed_textures=False, use_metadata=True)
    finally:
        sc.name = old_name
        for r, loc in saved.items():
            r.location = loc
        for o in bpy.context.scene.objects:
            o.select_set(False)
    print("[horse_art] exported", os.path.relpath(path, ROOT))
    return path


def save_blend(name):
    os.makedirs(SOURCE_DIR, exist_ok=True)
    path = os.path.join(SOURCE_DIR, name + ".blend")
    bpy.ops.wm.save_as_mainfile(filepath=path, check_existing=False, compress=True)
    if os.path.isfile(path + "1"):  # Blender's "save versions" backup: rebuildable, not wanted
        os.remove(path + "1")
    print("[horse_art] saved", os.path.relpath(path, ROOT))
    return path


# ----------------------------------------------------------------------------- preview rendering
# In-game light (ThemeData.lightAngles = (51, -32, 0)) expressed relative to the camera:
# it travels left, down and away from the camera, i.e. the sun sits up and behind-right.
_KEY = (-0.333, 0.533, -0.777)   # (right, forward, up) components of the travel direction
_FILL = (0.55, -0.35, -0.55)


def preview_rig(theme):
    coll = collection("Preview")
    sc = bpy.context.scene
    cam = bpy.data.objects.new("PreviewCam", bpy.data.cameras.new("PreviewCam"))
    coll.objects.link(cam)
    sc.camera = cam
    cam.data.lens = 50
    cam.data.sensor_width = 36
    cam.data.sensor_fit = 'AUTO'
    cam.data.clip_start = 0.05
    cam.data.clip_end = 200

    def sun(name, energy, color, shadow):
        ld = bpy.data.lights.new(name, 'SUN')
        ld.energy = energy
        ld.color = color
        ld.use_shadow = shadow
        ld.angle = math.radians(2.5)
        ob = bpy.data.objects.new(name, ld)
        coll.objects.link(ob)
        return ob

    key = sun("PreviewKey", 3.6, (1.0, 0.95, 0.85), True)
    fill = sun("PreviewFill", 0.7, (0.62, 0.78, 1.0), False)

    gm = MeshBuilder()
    s = 40
    gm.face([gm.vert((-s, -s, -0.0005)), gm.vert((s, -s, -0.0005)),
             gm.vert((s, s, -0.0005)), gm.vert((-s, s, -0.0005))], "PreviewGround")
    ground = gm.build("PreviewGround", coll)

    _reflection_world(sc.world, theme)

    r = sc.render
    r.engine = 'BLENDER_EEVEE'
    r.film_transparent = False
    r.image_settings.file_format = 'PNG'
    r.image_settings.color_mode = 'RGB'
    r.resolution_percentage = 100
    ee = sc.eevee
    ee.taa_render_samples = 64
    for attr, val in (("use_shadows", True), ("use_raytracing", True), ("use_fast_gi", True),
                      ("shadow_ray_count", 2), ("shadow_step_count", 8)):
        if hasattr(ee, attr):
            setattr(ee, attr, val)
    sc.view_settings.view_transform = 'Standard'
    sc.view_settings.look = 'None'
    sc.view_settings.exposure = 0.0
    sc.view_settings.gamma = 1.0
    return SimpleNamespace(coll=coll, cam=cam, key=key, fill=fill, ground=ground, theme=theme)


def _reflection_world(world, theme):
    """Preview only: glossy rays see a soft studio gradient (bright above, dark below), so
    polished gold and glossy ivory read as PBR. Camera and diffuse rays keep the flat theme
    background, so the look of matte assets doesn't change."""
    nt = world.node_tree
    bg = next(n for n in nt.nodes if n.type == 'BACKGROUND')
    out = next(n for n in nt.nodes if n.type == 'OUTPUT_WORLD')
    coord = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    studio = nt.nodes.new("ShaderNodeBackground")
    path = nt.nodes.new("ShaderNodeLightPath")
    mix = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(coord.outputs["Generated"], sep.inputs["Vector"])
    nt.links.new(sep.outputs["Z"], ramp.inputs["Fac"])
    els = ramp.color_ramp.elements
    els[0].position, els[0].color = 0.45, (0.01, 0.012, 0.015, 1)
    els[1].position, els[1].color = 0.85, (1.0, 0.97, 0.92, 1)
    mid = els.new(0.55)
    mid.color = (0.12, 0.13, 0.14, 1)
    nt.links.new(ramp.outputs["Color"], studio.inputs["Color"])
    studio.inputs["Strength"].default_value = 1.6
    nt.links.new(path.outputs["Is Glossy Ray"], mix.inputs["Fac"])
    nt.links.new(bg.outputs["Background"], mix.inputs[1])
    nt.links.new(studio.outputs["Background"], mix.inputs[2])
    nt.links.new(mix.outputs["Shader"], out.inputs["Surface"])


def _world_bounds(objs):
    pts = []
    for o in objs:
        if o.type != 'MESH':
            continue
        mw = o.matrix_world
        pts.extend(mw @ Vector(c) for c in o.bound_box)
    return pts


def frame_camera(rig, objs, res, yaw=0.0, elev=60.0, margin=1.08, look_offset=(0, 0, 0)):
    """Place the preview camera looking down at `elev` degrees; yaw=0 is the in-game view
    (camera behind the player at +Y looking toward -Y = Unity +Z). Lights follow the yaw."""
    bpy.context.view_layer.update()
    pts = _world_bounds(objs)
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    center = (lo + hi) * 0.5 + Vector(look_offset)
    yr, er = math.radians(yaw), math.radians(elev)
    back = Vector((math.sin(yr) * math.cos(er), math.cos(yr) * math.cos(er), math.sin(er)))
    rot = (-back).to_track_quat('-Z', 'Y')
    right = rot @ Vector((1, 0, 0))
    up = rot @ Vector((0, 1, 0))
    w, h = res
    half = 18.0 / rig.cam.data.lens
    tx, ty = (half, half * h / w) if w >= h else (half * w / h, half)
    dist = 0.0
    for p in pts:
        d = p - center
        x, y, z = d.dot(right), d.dot(up), d.dot(back)
        dist = max(dist, z + abs(x) * margin / tx, z + abs(y) * margin / ty)
    rig.cam.location = center + back * dist
    rig.cam.rotation_euler = rot.to_euler()

    fwd_h = Vector((-math.sin(yr), -math.cos(yr), 0.0))
    right_h = fwd_h.cross(Vector((0, 0, 1)))
    for ob, (a, b, c) in ((rig.key, _KEY), (rig.fill, _FILL)):
        d = (right_h * a + fwd_h * b + Vector((0, 0, c))).normalized()
        ob.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = w, h


def render_still(path):
    sc = bpy.context.scene
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    return path


def render_panels(rig, panels, out_path, gap=8, vertical=False):
    """Render several panels and stitch them side by side into one PNG.
    Each panel: dict(objs=[framed objects], show=[objects visible] or None (= all),
                     res=(w, h), yaw=0, elev=60, frame=None, camera_frame=None,
                     margin=1.08, before=callable)."""
    for me in bpy.data.meshes:          # meshes without baked AO count as fully lit (AO = 1)
        if me.color_attributes.get(AO_ATTR) is None and len(me.vertices):
            attr = me.color_attributes.new(AO_ATTR, 'FLOAT_COLOR', 'POINT')
            for d in attr.data:
                d.color = (1.0, 1.0, 1.0, 1.0)
    for mat in bpy.data.materials:
        if mat.name.startswith("M_"):
            show_vertex_ao(mat)
    tmp = tempfile.mkdtemp(prefix="horse_preview_")
    scene_objs = [o for o in bpy.context.scene.objects if o.name not in rig.coll.objects]
    paths = []
    for i, p in enumerate(panels):
        show = p.get("show")
        visible = None if show is None else {o.name for s in show for o in descendants(s)}
        for o in scene_objs:
            o.hide_render = visible is not None and o.name not in visible
        if p.get("before"):
            p["before"]()
        sc = bpy.context.scene
        if p.get("camera_frame") is not None:  # frame the camera on a fixed pose
            sc.frame_set(p["camera_frame"])
        elif p.get("frame") is not None:
            sc.frame_set(p["frame"])
        frame_camera(rig, p["objs"], p.get("res", (900, 700)), p.get("yaw", 0.0),
                     p.get("elev", 60.0), p.get("margin", 1.08), p.get("look_offset", (0, 0, 0)))
        if p.get("frame") is not None:
            sc.frame_set(p["frame"])
        paths.append(render_still(os.path.join(tmp, "panel_%02d.png" % i)))
    for o in scene_objs:
        o.hide_render = False
    bg = hex_to_srgb01(THEMES[rig.theme]["PreviewGround"][0])
    stitch(paths, out_path, gap, bg, vertical)
    print("[horse_art] preview", os.path.relpath(out_path, ROOT))
    return out_path


def stitch(paths, out_path, gap, bg, vertical=False):
    import numpy as np
    arrays = []
    for p in paths:
        im = bpy.data.images.load(p, check_existing=False)
        w, h = im.size
        a = np.empty(w * h * 4, dtype=np.float32)
        im.pixels.foreach_get(a)
        arrays.append(a.reshape(h, w, 4))
        bpy.data.images.remove(im)
    if vertical:  # first panel on top (pixel rows run bottom-up)
        H = sum(a.shape[0] for a in arrays) + gap * (len(arrays) - 1)
        W = max(a.shape[1] for a in arrays)
    else:
        H = max(a.shape[0] for a in arrays)
        W = sum(a.shape[1] for a in arrays) + gap * (len(arrays) - 1)
    canvas = np.ones((H, W, 4), dtype=np.float32)
    canvas[:, :, 0], canvas[:, :, 1], canvas[:, :, 2] = bg
    pos = 0
    for a in arrays:
        h, w = a.shape[:2]
        if vertical:
            canvas[H - pos - h:H - pos, 0:w, :] = a
            pos += h + gap
        else:
            canvas[H - h:H, pos:pos + w, :] = a
            pos += w + gap
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    out = bpy.data.images.new("horse_preview_stitch", W, H, alpha=False)
    out.pixels.foreach_set(canvas.ravel())
    out.filepath_raw = out_path
    out.file_format = 'PNG'
    out.save()
    bpy.data.images.remove(out)


def preview_path(name):
    return os.path.join(SOURCE_DIR, name + "_preview.png")


# ----------------------------------------------------------------------------- animation
def fcurves_of(ob):
    """FCurves of an object's action (Blender 4.4+ slotted actions, with legacy fallback)."""
    ad = ob.animation_data
    if ad is None or ad.action is None:
        return []
    act = ad.action
    try:
        from bpy_extras.anim_utils import action_get_channelbag_for_slot
        bag = action_get_channelbag_for_slot(act, ad.action_slot)
        return list(bag.fcurves) if bag else []
    except ImportError:
        return list(act.fcurves)


def key_scale(ob, keys, action_name):
    """keys: [(frame, (sx, sy, sz), interpolation)] on scale."""
    for frame, sc, _ in keys:
        ob.scale = sc
        ob.keyframe_insert("scale", frame=frame)
    ob.animation_data.action.name = action_name
    lookup = {f: interp for f, _, interp in keys}
    for fc in fcurves_of(ob):
        if fc.data_path == "scale":
            for kp in fc.keyframe_points:
                kp.interpolation = lookup.get(int(round(kp.co.x)), 'BEZIER')
                kp.handle_left_type = kp.handle_right_type = 'AUTO_CLAMPED'
            fc.update()
    ob.scale = (1, 1, 1)


def key_rotation(ob, axis, keys, action_name):
    """keys: [(frame, degrees, interpolation)] on rotation_euler[axis]."""
    for frame, deg, _ in keys:
        ob.rotation_euler[axis] = math.radians(deg)
        ob.keyframe_insert("rotation_euler", index=axis, frame=frame)
    ob.animation_data.action.name = action_name
    lookup = {f: interp for f, _, interp in keys}
    for fc in fcurves_of(ob):
        if fc.data_path == "rotation_euler" and fc.array_index == axis:
            for kp in fc.keyframe_points:
                kp.interpolation = lookup.get(int(round(kp.co.x)), 'BEZIER')
                kp.handle_left_type = kp.handle_right_type = 'AUTO_CLAMPED'
            fc.update()
