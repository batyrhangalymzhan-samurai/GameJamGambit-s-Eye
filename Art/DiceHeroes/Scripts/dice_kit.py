"""Dice heroes: shared toolkit (bmesh primitives, toon materials, dice geometry)."""
import bpy, bmesh, math, random
import numpy as np
from mathutils import Vector as V, Matrix as M, Quaternion
from mathutils.bvhtree import BVHTree
from living import LIFE, MAKE, srgb

CZ = 1.42            # height of the body centre above the floor
MATS = {}
OUTLINE = 'Outline'


# ------------------------------------------------------------------ materials
def marble(name, dark, mid, light, seed, size=512):
    """Tileable pearl swirl, like the resin of the real dice."""
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[0:size, 0:size] / size * 2 * np.pi

    def noise(px, py, octs, amp):
        o = np.zeros_like(px)
        for _ in range(octs):
            fx, fy = rng.integers(-3, 4, 2)
            if fx == 0 and fy == 0:
                fx = 1
            o += np.sin(fx * px + fy * py + rng.uniform(0, 6.28))
        return o * amp / math.sqrt(octs)
    wx = x + noise(x, y, 5, .9)
    wy = y + noise(x, y, 5, .9)
    n = noise(wx, wy, 7, 1.0)
    n = (n - n.min()) / (n.max() - n.min())
    vein = np.clip(1 - np.abs(n - .62) * 9, 0, 1) ** 1.5
    d, m, l = (np.array([int(c.lstrip('#')[i:i + 2], 16) / 255 for i in (0, 2, 4)]) for c in (dark, mid, light))
    t = np.clip((n - .12) / .45, 0, 1)[..., None]
    rgb = d * (1 - t) + m * t
    rgb = rgb * (1 - vein[..., None] * .8) + l * vein[..., None] * .8
    img = bpy.data.images.new('T_' + name, size, size)
    img.pixels.foreach_set(np.dstack([rgb, np.ones((size, size))]).astype(np.float32).ravel())
    img.update()
    img.pack()
    return img


def mat(name, color='#ffffff', img=None, emit=0.0, spec=.35, metal=False, live=None):
    """Toon material for rendering plus an unlinked Principled node used for export."""
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new('M_' + name)
    m.use_nodes = True
    t = m.node_tree
    t.nodes.clear()
    N, L = t.nodes.new, t.links.new
    col = (*srgb(color), 1)
    m.diffuse_color = col
    out = N('ShaderNodeOutputMaterial')
    out.name = 'OUT'
    pbr = N('ShaderNodeBsdfPrincipled')
    pbr.name = 'PBR'
    pbr.inputs['Base Color'].default_value = col
    pbr.inputs['Roughness'].default_value = .3 if (metal or img) else .55
    pbr.inputs['Metallic'].default_value = .7 if metal else 0
    tx = None
    if img:
        tx = N('ShaderNodeTexImage')
        tx.image = img
        L(tx.outputs[0], pbr.inputs['Base Color'])
    if emit:
        pbr.inputs['Emission Color'].default_value = col
        pbr.inputs['Emission Strength'].default_value = emit
    em = N('ShaderNodeEmission')
    em.name = 'TOON'
    if emit:
        em.inputs[0].default_value = col
        em.inputs[1].default_value = emit
        L(em.outputs[0], out.inputs[0])
        return MATS.setdefault(name, m)

    def mix(kind, a, b, fac=1.0):
        n = N('ShaderNodeMixRGB')
        n.blend_type = kind
        n.inputs[0].default_value = fac
        for i, s in ((1, a), (2, b)):
            if hasattr(s, 'links'):
                L(s, n.inputs[i])
            else:
                n.inputs[i].default_value = s
        return n

    def ramp(src, stops):
        r = N('ShaderNodeValToRGB')
        r.color_ramp.interpolation = 'CONSTANT'
        e = r.color_ramp.elements
        while len(e) < len(stops):
            e.new(.5)
        for el, (p, c) in zip(e, stops):
            el.position = p
            el.color = (*c, 1) if isinstance(c, tuple) else (c, c, c, 1)
        L(src, r.inputs[0])
        return r.outputs[0]
    dif = N('ShaderNodeBsdfDiffuse')
    dif.inputs[0].default_value = (1, 1, 1, 1)
    s1 = N('ShaderNodeShaderToRGB')
    L(dif.outputs[0], s1.inputs[0])
    light = ramp(s1.outputs[0], [(0, (.30, .22, .38)), (.10, (.46, .38, .50)), (.30, (.72, .68, .74)),
                                 (.55, (.95, .95, .95)), (.80, (1.12, 1.1, 1.04))])
    lc = lg = lk = lh = None
    if live:
        live = dict(live)
        lc, lg, lk, lh = MAKE[live.pop('kind')](t, **live)
        if lh:                                   # relief of the crust changes the toon light
            bp = N('ShaderNodeBump')
            bp.inputs['Strength'].default_value, bp.inputs['Distance'].default_value = .9, .10
            L(lh, bp.inputs['Height'])
            L(bp.outputs[0], dif.inputs['Normal'])
    c = mix('MULTIPLY', lc or (tx.outputs[0] if tx else col), light)
    c.use_clamp = False
    if lk:
        c = mix('MIX', c.outputs[0], lg)
        L(lk, c.inputs[0])
    elif lg:
        c = mix('ADD', c.outputs[0], lg)
        c.use_clamp = False
    gl = N('ShaderNodeBsdfAnisotropic') if hasattr(bpy.types, 'ShaderNodeBsdfAnisotropic') else N('ShaderNodeBsdfGlossy')
    gl.inputs['Roughness'].default_value = .32 if metal else .22
    s2 = N('ShaderNodeShaderToRGB')
    L(gl.outputs[0], s2.inputs[0])
    hi = ramp(s2.outputs[0], [(0, 0.0), (.75 if not metal else .55, spec * (1.5 if metal else 1))])
    c2 = mix('ADD', c.outputs[0], hi)
    L(c2.outputs[0], em.inputs[0])
    L(em.outputs[0], out.inputs[0])
    return MATS.setdefault(name, m)


def outline_mat():
    if OUTLINE in MATS:
        return MATS[OUTLINE]
    m = mat(OUTLINE, '#1c0f14', emit=1.0)
    m.use_backface_culling = True
    try:
        m.use_backface_culling_shadow = True
    except Exception:
        pass
    return m


def use_pbr(on):
    for m in MATS.values():
        t = m.node_tree
        for l in list(t.nodes['OUT'].inputs[0].links):
            t.links.remove(l)
        t.links.new(t.nodes['PBR' if on else 'TOON'].outputs[0], t.nodes['OUT'].inputs[0])


def triangulate(objects):
    """Before the FBX export. The exporter's own option copies the meshes and loses the animation of the shape keys (the moving hands)."""
    for me in {o.data for o in objects if o.type == 'MESH'}:
        bm = bmesh.new()
        bm.from_mesh(me)
        bmesh.ops.triangulate(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()


# ------------------------------------------------------------------ geometry
def smooth_path(pts, sub):
    pts = [V(p) for p in pts]
    if sub <= 1 or len(pts) < 3:
        return pts
    out = []
    for i in range(len(pts) - 1):
        p0, p1, p2, p3 = pts[max(i - 1, 0)], pts[i], pts[i + 1], pts[min(i + 2, len(pts) - 1)]
        for k in range(sub):
            t = k / sub
            out.append(.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                             + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    out.append(pts[-1])
    return out


def lerp_list(vals, n):
    if not isinstance(vals, (list, tuple)):
        return [vals] * n
    out = []
    for i in range(n):
        f = i / (n - 1) * (len(vals) - 1)
        a = min(int(f), len(vals) - 2)
        out.append(vals[a] + (vals[a + 1] - vals[a]) * (f - a))
    return out


def rot(x=0, y=0, z=0):
    return (M.Rotation(math.radians(z), 4, 'Z') @ M.Rotation(math.radians(y), 4, 'Y') @ M.Rotation(math.radians(x), 4, 'X'))


def at(p, r=None, s=1):
    sc = M.Diagonal((s, s, s, 1)) if not isinstance(s, (tuple, list)) else M.Diagonal((*s, 1))
    return M.Translation(V(p)) @ (r or M.Identity(4)) @ sc


class B:
    """Collects primitives (in body space: body centre = 0) into one mesh object with its own pivot."""

    def __init__(s, name, origin=(0, 0, 0), outline=.022):
        s.name, s.o, s.ol = name, V(origin), outline
        s.bm = bmesh.new()
        s.mats = []
        s.noline = False

    def mi(s, m):
        if m not in s.mats:
            s.mats.append(m)
        return s.mats.index(m)

    def _tag(s, faces, m, smooth=True):
        i = s.mi(m)
        for f in faces:
            f.material_index = i
            f.smooth = smooth

    def _faces(s, verts):
        return {f for v in verts for f in v.link_faces}

    def sph(s, c, r, m, scale=(1, 1, 1), R=None, u=18, v=12):
        g = bmesh.ops.create_uvsphere(s.bm, u_segments=u, v_segments=v, radius=r, matrix=at(c, R, scale))
        s._tag(s._faces(g['verts']), m)
        return g['verts']

    def box(s, c, size, m, R=None, bevel=.02):
        g = bmesh.ops.create_cube(s.bm, size=1, matrix=at(c, R, size))
        vs = g['verts']
        if bevel:
            es = {e for v in vs for e in v.link_edges}
            r = bmesh.ops.bevel(s.bm, geom=list(es), offset=bevel, segments=2, affect='EDGES', profile=.6)
            s._tag(r['faces'], m, False)
            vs = [v for v in r['verts']]
        s._tag(s._faces(vs), m, False)

    def torus(s, c, R0, r, m, R=None, scale=(1, 1, 1), a=28, b=8):
        T = at(c, R, scale)
        ring = [[s.bm.verts.new(T @ V(((R0 + r * math.cos(q)) * math.cos(p), (R0 + r * math.cos(q)) * math.sin(p), r * math.sin(q))))
                 for q in (2 * math.pi * j / b for j in range(b))] for p in (2 * math.pi * i / a for i in range(a))]
        fs = [s.bm.faces.new((ring[i][j], ring[(i + 1) % a][j], ring[(i + 1) % a][(j + 1) % b], ring[i][(j + 1) % b]))
              for i in range(a) for j in range(b)]
        s._tag(fs, m)

    def tube(s, pts, radii, m, seg=10, sub=5, flat=1.0, up=None):
        p = smooth_path(pts, sub)
        n = len(p)
        rr = lerp_list(radii, n)
        rings = []
        prev = None
        for i in range(n):
            t = (p[min(i + 1, n - 1)] - p[max(i - 1, 0)]).normalized()
            if prev is None:
                ref = V(up) if up else (V((0, 1, 0)) if abs(t.y) < .9 else V((1, 0, 0)))
                a = (ref - t * ref.dot(t)).normalized()
            else:
                a = (prev - t * prev.dot(t)).normalized()
            prev = a
            b = t.cross(a)
            r = max(rr[i], .0015)
            rings.append([s.bm.verts.new(p[i] + a * (r * flat * math.cos(q)) + b * (r * math.sin(q)))
                          for q in (2 * math.pi * j / seg for j in range(seg))])
        fs = [s.bm.faces.new((rings[i][j], rings[i][(j + 1) % seg], rings[i + 1][(j + 1) % seg], rings[i + 1][j]))
              for i in range(n - 1) for j in range(seg)]
        fs.append(s.bm.faces.new(rings[0][::-1]))
        fs.append(s.bm.faces.new(rings[-1]))
        s._tag(fs, m)

    def lathe(s, prof, m, T=None, seg=24):
        T = T or M.Identity(4)
        rings = [[s.bm.verts.new(T @ V((max(r, .001) * math.cos(q), max(r, .001) * math.sin(q), z)))
                  for q in (2 * math.pi * j / seg for j in range(seg))] for r, z in prof]
        fs = [s.bm.faces.new((rings[i][j], rings[i][(j + 1) % seg], rings[i + 1][(j + 1) % seg], rings[i + 1][j]))
              for i in range(len(prof) - 1) for j in range(seg)]
        fs.append(s.bm.faces.new(rings[0][::-1]))
        fs.append(s.bm.faces.new(rings[-1]))
        s._tag(fs, m)

    def poly(s, pts, depth, m, T=None, sub=1):
        """Outline given in the XZ plane (as seen from the front), extruded along Y."""
        T = T or M.Identity(4)
        if sub > 1:
            q = smooth_path([(x, 0, z) for x, z in list(pts) + [pts[0]]], sub)[:-1]
            pts = [(v.x, v.z) for v in q]
        area = sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(pts, list(pts[1:]) + [pts[0]]))
        if area < 0:
            pts = list(pts)[::-1]
        f = [s.bm.verts.new(T @ V((x, -depth / 2, z))) for x, z in pts]
        b = [s.bm.verts.new(T @ V((x, depth / 2, z))) for x, z in pts]
        n = len(pts)
        fs = [s.bm.faces.new(f), s.bm.faces.new(b[::-1])]
        fs += [s.bm.faces.new((f[(i + 1) % n], f[i], b[i], b[(i + 1) % n])) for i in range(n)]
        s._tag(fs, m, False)

    def text(s, txt, size, m, T, depth=.012, bold=.007):
        c = bpy.data.curves.new('txt', 'FONT')
        c.body, c.size = txt, size
        c.align_x, c.align_y = 'CENTER', 'CENTER'
        c.extrude, c.offset, c.resolution_u = depth, bold, 4
        o = bpy.data.objects.new('txt', c)
        bpy.context.scene.collection.objects.link(o)
        bpy.context.view_layer.update()
        me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        bpy.data.objects.remove(o)
        # recentre on the real bounds, so numbers sit in the middle of the face
        xs = [v.co.x for v in me.vertices]
        ys = [v.co.y for v in me.vertices]
        me.transform(T @ M.Translation((-(min(xs) + max(xs)) / 2, -(min(ys) + max(ys)) / 2, 0)))
        old = set(s.bm.verts)
        s.bm.from_mesh(me)
        new = [v for v in s.bm.verts if v not in old]
        fs = s._faces(new)
        s._tag(fs, m, False)
        bmesh.ops.remove_doubles(s.bm, verts=list(new), dist=.0005)
        bpy.data.meshes.remove(me)

    def blob(s, build, m, voxel=.0095, smooth=8, faces=2400):
        """Melt several primitives into one smooth skin (arms with hands)."""
        t = B('tmp', outline=0)
        build(t)
        o = t.done()
        r = o.modifiers.new('R', 'REMESH')
        r.mode, r.voxel_size = 'VOXEL', voxel
        k = o.modifiers.new('S', 'SMOOTH')
        k.factor, k.iterations = .5, smooth
        bpy.context.view_layer.update()
        n = len(o.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.polygons)
        c = o.modifiers.new('D', 'DECIMATE')
        c.ratio = min(1, faces / max(n * 2, 1))
        bpy.context.view_layer.update()
        me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        me.validate()
        old = set(s.bm.faces)
        for p in me.polygons:
            p.material_index = 0
        s.bm.from_mesh(me)
        s._tag([f for f in s.bm.faces if f not in old], m)
        tm = o.data
        bpy.data.objects.remove(o)
        bpy.data.meshes.remove(me)
        bpy.data.meshes.remove(tm)

    def done(s, parent=None, coll=None, weighted=False):
        bm = s.bm
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
        if s.ol:
            oi = s.mi(outline_mat())
            bm.normal_update()
            skip = {i for i, m in enumerate(s.mats) if m.name.startswith('M_Ink')} if s.noline else set()
            src = [f for f in bm.faces if f.material_index not in skip]
            vm = {}
            for v in {v for f in src for v in f.verts}:
                vm[v] = v.co + v.normal * (s.ol * min(v.calc_shell_factor(), 1.6))
            nv = {v: bm.verts.new(c) for v, c in vm.items()}
            for f in src:
                try:
                    h = bm.faces.new([nv[v] for v in reversed(f.verts)])
                except ValueError:                # a folded pair left by the decimation
                    continue
                h.material_index = oi
                h.smooth = True
        for v in bm.verts:
            v.co -= s.o
        me = bpy.data.meshes.new(s.name)
        bm.to_mesh(me)
        bm.free()
        for m in s.mats:
            me.materials.append(m)
        ob = bpy.data.objects.new(s.name, me)
        (coll or bpy.context.scene.collection).objects.link(ob)
        ob['pivot'] = tuple(s.o)
        if parent:
            ob.parent = parent
            ob.location = s.o - V(parent.get('pivot', (0, 0, 0)))
        else:
            ob.location = s.o
        if weighted:
            w = ob.modifiers.new('WN', 'WEIGHTED_NORMAL')
            w.weight = 100
        return ob


# ------------------------------------------------------------------ dice
def orient(vs, faces, fi, upv, elev=0.0):
    """Rotate so that face fi looks at -Y (raised by elev degrees) and vertex upv of it points up/down."""
    c = sum((vs[i] for i in faces[fi]), V()) / len(faces[fi])
    n = c.normalized()
    u = (vs[upv] - c)
    u = (u - n * u.dot(n)).normalized()
    S = M((u.cross(n), u, n)).transposed()
    e = math.radians(elev)
    Nn = V((0, -math.cos(e), math.sin(e)))
    Uu = V((0, math.sin(e), math.cos(e)))
    T = M((Uu.cross(Nn), Uu, Nn)).transposed()
    R = T @ S.transposed()
    return [R @ v for v in vs]


def die_geo(kind):
    if kind == 4:
        r = 1.42
        q = r * 2 * math.sqrt(2) / 3
        vs = [V((0, 0, r))] + [V((q * math.cos(math.radians(a)), q * math.sin(math.radians(a)), -r / 3)) for a in (-30, 90, 210)]
    elif kind == 12:
        p = (1 + 5 ** .5) / 2
        k = 1.12 / 3 ** .5
        vs = [V((x, y, z)) * k for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]
        vs += [V(a) * k for s1 in (-1, 1) for s2 in (-1, 1) for a in ((0, s1 / p, s2 * p), (s1 / p, s2 * p, 0), (s2 * p, 0, s1 / p))]
    elif kind == 6:
        h = .76
        vs = [V((x, y, z)) * h for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]
    elif kind == 8:
        r = 1.22
        vs = [V(a) * r for a in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1))]
    elif kind == 10:
        H, R0 = 1.22, 1.06
        h = H * math.tan(math.pi / 10) ** 2
        vs = [V((R0 * math.cos(math.radians(36 * i - 90)), R0 * math.sin(math.radians(36 * i - 90)), -h if i % 2 == 0 else h))
              for i in range(10)] + [V((0, 0, H)), V((0, 0, -H))]
    else:
        p = (1 + 5 ** .5) / 2
        k = 1.10 / math.hypot(1, p)
        vs = [V(a) * k for s1 in (-1, 1) for s2 in (-1, 1) for a in ((0, s1, s2 * p), (s1, s2 * p, 0), (s2 * p, 0, s1))]
    bm = bmesh.new()
    bv = [bm.verts.new(v) for v in vs]
    bmesh.ops.convex_hull(bm, input=bv)
    bmesh.ops.dissolve_limit(bm, angle_limit=.02, verts=bm.verts[:], edges=bm.edges[:])
    bm.verts.ensure_lookup_table()
    bm.verts.index_update()
    vs = [v.co.copy() for v in bm.verts]
    fs = [[v.index for v in f.verts] for f in bm.faces]
    bm.free()
    cen = [sum((vs[i] for i in f), V()) / len(f) for f in fs]
    if kind == 4:
        vs = [v + V((0, 0, -.33)) for v in vs]
    elif kind == 6:
        pass
    elif kind == 10:
        vs = [M.Rotation(math.radians(20), 3, 'X') @ v for v in vs]
    else:
        fi = min(range(len(fs)), key=lambda i: cen[i].y)
        if kind == 8:
            vs = orient(vs, fs, fi, fs[fi][0], 4)
        else:  # d20: triangle points down, the face above is the forehead
            vs = orient(vs, fs, fi, fs[fi][0], 0)
            vs = [V((-v.x, v.y, -v.z)) for v in vs]
            vs = [M.Rotation(math.radians(6 if kind == 20 else 14), 3, 'X') @ v for v in vs]
    return vs, fs


class Die:
    def __init__(s, kind):
        s.kind = kind
        s.vs, s.fs = die_geo(kind)
        s.bvh = BVHTree.FromPolygons(s.vs, s.fs)
        s.zmin, s.zmax = min(v.z for v in s.vs), max(v.z for v in s.vs)

    def ray(s, o, d):
        h = s.bvh.ray_cast(V(o), V(d).normalized())
        if h[0] is None:
            h = s.bvh.find_nearest(V(o))
        n = h[1] if h[1].dot(h[0]) > 0 else -h[1]
        return h[0], n

    def front(s, x, z):
        return s.ray((x, -4, z), (0, 1, 0))

    def top(s, x, y):
        return s.ray((x, y, 4), (0, 0, -1))

    def side(s, sx, z, y=0):
        return s.ray((4 * sx, y, z), (-sx, 0, 0))

    def facing(s, x, z, off=0.0, flat=.5):
        """Matrix on the front surface: local X right, Z up, -Y out of the face."""
        p, n = s.front(x, z)
        n = (n.normalized() * flat + V((0, -1, 0)) * (1 - flat)).normalized()
        Y = -n
        X = V((0, 0, 1)).cross(Y) * -1
        X = Y.cross(V((0, 0, 1))).normalized()
        Z = X.cross(Y)
        R = M((X, Y, Z)).transposed().to_4x4()
        return M.Translation(p + n * off) @ R

    def body(s, name, skin, ink, numbers, size, coll, fore=None):
        b = B(name, outline=.028)
        b.noline = True
        bm = b.bm
        rim = mat('InkRim', '#2a0a10', spec=0)

        def num(txt, sz, m, T):
            """A number with a dark rim, so that it reads on the moving liquid."""
            b.text(txt, sz, rim, T @ M.Translation((0, 0, -.004)), .008, .030 if sz > .33 else .022)
            b.text(txt, sz, m, T @ M.Translation((0, 0, .004)))
        bv = [bm.verts.new(v) for v in s.vs]
        for f in s.fs:
            bm.faces.new([bv[i] for i in f])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=.055 if s.kind != 20 else .035, segments=3, affect='EDGES', profile=.55)
        b._tag(bm.faces, skin, True)
        uv = bm.loops.layers.uv.new('UVMap')
        for f in bm.faces:
            n = f.normal
            a = (V((0, 0, 1)) if abs(n.z) < .9 else V((0, 1, 0)))
            u = a.cross(n).normalized()
            w = n.cross(u)
            for l in f.loops:
                l[uv].uv = (l.vert.co.dot(u) * .33 + n.x * .37 + .5, l.vert.co.dot(w) * .33 + n.z * .41 + n.y * .23 + .5)
        # numbers: every flat face except the front one
        cen = [sum((s.vs[i] for i in f), V()) / len(f) for f in s.fs]
        fi = min(range(len(s.fs)), key=lambda i: (cen[i].normalized().y + (abs(cen[i].x) * .5)) if s.kind != 10
                 else (cen[i].normalized().y + (0 if cen[i].z > 0 else 1) + abs(cen[i].x)))
        order = sorted((i for i in range(len(s.fs)) if i != fi), key=lambda i: (round(cen[i].y, 2), -round(cen[i].z, 2), cen[i].x))
        if s.kind == 4:   # a real d4 carries three numbers on every face, one at each corner
            mid = sum(s.vs, V()) / 4
            for f in s.fs:
                c = sum((s.vs[i] for i in f), V()) / 3
                n = (c - mid).normalized()
                for i in f:
                    u = (s.vs[i] - c).normalized()
                    num(numbers[i], size, ink, M.Translation(c + u * 1.32 * .52 + n * .006) @ M((u.cross(n), u, n)).transposed().to_4x4())
            return b.done(coll=coll, weighted=True)
        it = iter(numbers)
        fn = s.front(0, fore[1])[1].normalized() if fore else None
        for i in order:
            c, f = cen[i], s.fs[i]
            n = (s.vs[f[1]] - s.vs[f[0]]).cross(s.vs[f[2]] - s.vs[f[0]]).normalized()
            if n.dot(c) < 0:
                n = -n
            if fn and abs(n.dot(fn)) > .995 and n.y * fn.y > 0:
                next(it)  # this face already carries the big front number
                continue
            if s.kind == 6:
                upd = V((0, 0, 1)) if abs(n.z) < .5 else V((0, 1, 0))
            else:
                far = max(f, key=lambda k: ((s.vs[k] - c).length, s.vs[k].z))
                if s.kind == 10:
                    upd = s.vs[far] - c
                else:
                    upd = max((s.vs[k] - c for k in f), key=lambda d: d.z)
            upd = (upd - n * upd.dot(n)).normalized()
            R = M((upd.cross(n), upd, n)).transposed().to_4x4()
            num(next(it), size, ink, M.Translation(c + n * .006) @ R)
        if fore:
            txt, z, sz = fore
            p, n = s.front(0, z)
            n = n.normalized()
            u = (V((0, 0, 1)) - n * n.z).normalized()
            num(txt, sz, ink, M.Translation(p + n * .006) @ M((u.cross(n), u, n)).transposed().to_4x4())
        return b.done(coll=coll, weighted=True)

    def strap(s, b, N, d, w, m, thick=.075, seg=96, q=None):
        """Belt around the body: ring where plane (N, d) meets the die."""
        N = V(N).normalized()
        a = N.cross(V((0, 1, 0)) if abs(N.y) < .9 else V((1, 0, 0))).normalized()
        c = N.cross(a)
        rows = []
        for i in range(seg):
            t = 2 * math.pi * i / seg
            dr = a * math.cos(t) + c * math.sin(t)
            r = []
            for k in (-1, 1):
                o = N * (d + k * w / 2)
                h, _ = s.ray(o + dr * 4, -dr)
                r.append((h - dr * .05, h + dr * thick))
            rows.append([b.bm.verts.new(x) for x in (r[0][1], r[1][1], r[1][0], r[0][0])])
        fs = [b.bm.faces.new((rows[i][j], rows[(i + 1) % seg][j], rows[(i + 1) % seg][(j + 1) % 4], rows[i][(j + 1) % 4]))
              for i in range(seg) for j in range(4)]
        b._tag(fs, m, False)

    def strap_point(s, N, d, x):
        """Front point of a strap at the given x."""
        N = V(N).normalized()
        z = (d - N.x * x) / N.z
        for _ in range(8):
            p, _n = s.front(x, z)
            z = (d - N.x * x - N.y * p.y) / N.z
        return s.front(x, z)
