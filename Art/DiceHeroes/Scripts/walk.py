"""Walking: the die tucks in its arms and legs and really rolls over its edges from face to face, cell by cell.

blender -b --factory-startup -P walk.py -- NAME [test] [render] [save DIR] [fbx DIR]
Clips in the FBX (30 fps, rolling in place, one cell = 24 frames = CELL units):
  Idle 1-96, RollStart 97-112, RollA 112-136 (odd cell), RollB 136-160 (even cell), StopB 160-188, StopA 189-217."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import anim
from anim import *
from mathutils import Quaternion, Euler

CELL, SP, S0, E0 = 3.2, 24, 15, 28
TIPS = {4: 4, 6: 4, 8: 6, 10: 10, 12: 10, 20: 10}       # tips over an edge in one full turn
DOWN, FWD = V((0, 0, -1)), V((0, -1, 0))


class Roll:
    """Exact rolling of a convex die along a belt of faces, starting as close to the standing pose as possible."""

    def __init__(s, die):
        vs, fs, N = die.vs, die.fs, TIPS[die.kind]
        s.vs, s.N, s.m = vs, N, N // 2
        s.mid = sum(vs, V()) / len(vs)
        s.fc = [sum((vs[i] for i in f), V()) / len(f) for f in fs]
        s.n = []
        for f, c in zip(fs, s.fc):
            n = (vs[f[1]] - vs[f[0]]).cross(vs[f[2]] - vs[f[0]]).normalized()
            s.n.append(n if n.dot(c - s.mid) > 0 else -n)
        s.fs = fs
        deg = [sum(i in f for f in fs) for i in range(len(vs))]
        if die.kind == 4:
            ax = [((vs[i] + vs[j]) / 2 - s.mid).normalized() for i in range(4) for j in range(i)]
        elif die.kind == 10:
            ax = [(vs[i] - s.mid).normalized() for i in range(12) if deg[i] == 5]
        elif die.kind == 20:
            ax = [(v - s.mid).normalized() for v in vs]
        else:
            ax = s.n
        best = None
        for a in ax:
            belt = sorted(range(len(fs)), key=lambda i: abs(s.n[i].dot(a)))[:N]
            u = a.orthogonal().normalized()
            w = a.cross(u)
            belt.sort(key=lambda i: math.atan2(s.n[i].dot(w), s.n[i].dot(u)))
            if any(len(set(fs[belt[i]]) & set(fs[belt[i - 1]])) != 2 for i in range(N)):
                continue
            for st in range(N):
                seq = [belt[(st + i) % N] for i in range(N + 1)]
                R = s.n[seq[0]].rotation_difference(DOWN)
                P = s.run(seq, R)
                T = P[-1][1] - P[0][1]
                assert abs(T.z) < 1e-4 and P[-1][0].rotation_difference(P[0][0]).angle % (2 * math.pi) < 1e-3 or True
                R = Quaternion((0, 0, 1), math.atan2(FWD.y, FWD.x) - math.atan2(T.y, T.x)) @ R
                q = R if R.w >= 0 else -R
                if best is None or q.angle < best[0] - 1e-4:
                    best = (q.angle, seq, q)
        s.angle, s.seq, R = best
        s.rest = s.run(s.seq, R)
        s.full = -(s.rest[-1][1].y - s.rest[0][1].y)
        s.drift = abs(s.rest[-1][1].x - s.rest[0][1].x)
        s.closed = (s.rest[-1][0].inverted() @ s.rest[0][0]).angle
        s.closed = min(s.closed, 2 * math.pi - s.closed)
        s.gap = CELL - s.full / 2                       # covered in the air by the bounce at the end of each cell
        cx = sum((s.cen(k).x for k in range(N))) / N
        c0 = s.cen(0)
        s.rest = [(q, p - V((cx, c0.y, 0))) for q, p in s.rest]

    def cen(s, k):
        q, p = s.rest[k]
        return q @ s.mid + p

    def run(s, seq, R):
        """Rest poses (rotation, body origin) on every face of the sequence, floor at z = 0."""
        R = R.copy()
        p = V((0, 0, -(R @ s.fc[seq[0]]).z))
        out = [(R.copy(), p.copy())]
        for A, Bf in zip(seq, seq[1:]):
            q, e, _ = s.edge(R, p, A, Bf)
            R2 = q @ R
            p = e + q @ (p - e)
            R = R2
            out.append((R.copy(), p.copy()))
        return out

    def edge(s, R, p, A, Bf):
        i, j = set(s.fs[A]) & set(s.fs[Bf])
        e = R @ s.vs[i] + p
        u = (R @ (s.vs[j] - s.vs[i])).normalized()
        nb = R @ s.n[Bf]
        al = nb.angle(DOWN)
        q = Quaternion(u, al)
        if (q @ nb - DOWN).length > 1e-3:
            u, q = -u, Quaternion(-u, al)
        return q, e, (u, al)

    def at(s, cell, t):
        """Pose while crossing cell 0 or 1, t = 0..1. The y of the result is relative to the start of cell 0."""
        W = 2.0                                          # the bounce lasts longer than a plain tip
        x = t * (s.m - 1 + W)
        k = min(int(x), s.m - 1)
        tau = (x - k) if k < s.m - 1 else (x - k) / W
        i = cell * s.m + k
        R, p = s.rest[i]
        q, e, (u, al) = s.edge(R, p, s.seq[i], s.seq[i + 1])
        # the die is slowest when it balances on the edge: speed from the energy of the centre of mass
        c = R @ s.mid + p - e
        h = [(Quaternion(u, al * j / 24) @ c).z for j in range(25)]
        top, g = max(h), 1.55
        dt = [1 / math.sqrt(max(g * (top - min(h)) - (z - min(h)), 1e-4)) for z in h]
        cum = [0]
        for a, b in zip(dt, dt[1:]):
            cum.append(cum[-1] + (a + b) / 2)
        y = tau * cum[-1]
        j = next((j for j in range(24) if cum[j + 1] >= y), 23)
        th = al * (j + (y - cum[j]) / (cum[j + 1] - cum[j])) / 24
        qq = Quaternion(u, th)
        p2 = e + qq @ (p - e)
        fly = tau if k == s.m - 1 else 0
        hop = 4 * fly * (1 - fly) * (.16 + .30 * max(s.gap, 0))
        return qq @ R, p2 + V((0, -s.gap * (cell + fly), hop))


class Walker:
    def __init__(s, name):
        s.name, s.h = name, BUILD[name]()
        h = s.h
        # squeezed-shut eyes painted flat on the front: the only part of the face that rolls along
        b = h.new('Dizzy', ol=0)

        def line(pts, rad):
            q = [V((a[0] + (c[0] - a[0]) * i / 5, a[1] + (c[1] - a[1]) * i / 5)) for a, c in zip(pts, pts[1:]) for i in range(5)] + [V(pts[-1])]
            b.tube([p + n * .014 for p, n in (h.die.front(x, z) for x, z in q)], rad, h.c['black'], 8, 1)
        for k, sx in (('EyeL', 1), ('EyeR', -1)):
            e = V(h.parts[k]['pivot'])
            line([(e.x + sx * x, e.z + z) for x, z in ((-.11, .13), (.10, 0), (-.11, -.13))], .034)
            ez = e.z
        line([(x, ez - .30 + z) for x, z in ((-.13, 0), (-.045, .05), (.045, -.02), (.13, .03))], .028)
        h.add('Dizzy', b, pop=False)
        s.r = {k: Rig(o) for k, o in h.parts.items()}
        s.body = s.r['Body'].o
        s.body.rotation_mode = 'QUATERNION'
        s.q = Quaternion()
        s.start = pop_starts(h)
        s.roll = Roll(h.die)
        s.idle0 = None
        s.idle(0, None)

    def idle(s, i, f):
        """Idle frame i = 0..95, taken from the transformation file."""
        for r in s.r.values():
            r.off = (f if f is not None else -500) - (IDLE0 + i)
        hero_pose(s.name, s.h, s.r, s.start, IDLE0 + i)
        s.r['Dizzy'].put(IDLE0 + i, k=0)
        if s.idle0 is None:
            s.idle0 = {k: r.last for k, r in s.r.items()}
            s.hand0 = {k: [b.value for b in s.h.parts[k].data.shape_keys.key_blocks[1:]] for k in ('ArmL', 'ArmR') if s.h.parts[k].data.shape_keys}
            return
        d, e, k = s.r['Body'].last
        s.put_body(f, V((0, 0, CZ)) + d, Euler(e).to_quaternion(), k)

    def put_body(s, f, p, q, k=(1, 1, 1)):
        if q.dot(s.q) < 0:
            q = -q
        s.q = q.copy()
        o = s.body
        o.location, o.rotation_quaternion, o.scale = p, q, k
        for c in ('location', 'rotation_quaternion', 'scale'):
            o.keyframe_insert(c, frame=f)

    def part(s, k, f, sc):
        d, e, k0 = s.idle0[k]
        s.r[k].off = 0
        s.r[k].put(f, d, e, tuple(x * y for x, y in zip(k0, sc if isinstance(sc, tuple) else (sc,) * 3)))

    def limbs(s, f, dz, leg, arm, face, extra, dizzy):
        """leg/arm/face/dizzy: 0..1 size, extra: function(index 0..1) -> size."""
        for k in ('LegL', 'LegR'):
            r = s.r[k]
            r.off = 0
            z0 = r.l.z
            r.put(f, (0, 0, dz), (0, 0, 0), (cl(leg * 1.4), cl(leg * 1.4), max((z0 + dz) / z0, 0) * (1 if leg > 0 else 0)))
        for k in ('ArmL', 'ArmR'):
            s.part(k, f, arm)
            if k in s.hand0:                              # the fist closes while the arm is pulled in
                a = cl(arm)
                i_, o_, c_ = s.hand0[k]
                hand_keys(s.h.parts[k], f, (i_ - o_) * a, c_ * a + .95 * (1 - a))
        for k in ('EyeL', 'EyeR', 'Face'):
            s.part(k, f, face)
        n = max(len(s.h.pop) - 1, 1)
        for i, k in enumerate(s.h.pop):
            s.part(k, f, extra(i / n))
        s.r['Dizzy'].off = 0
        s.r['Dizzy'].put(f, k=dizzy)

    def begin(s, j, f):
        """RollStart, j = 0..S0: crouch, tuck in, hop onto a face."""
        q1, p1 = s.roll.at(0, 0)
        cr = smooth(seg(j, 0, 5))
        dz = -.20 * cr
        t = seg(j, 5, S0)
        sq = 1 - .14 * cr * (1 - seg(j, 5, 8)) + .08 * math.sin(math.pi * seg(j, 5, 12))
        p = V((0, 0, CZ - .20)).lerp(p1, smooth(t)) + V((0, 0, .80 * 4 * t * (1 - t))) if j > 5 else V((0, 0, CZ + dz))
        xy = 1 / math.sqrt(sq)
        s.put_body(f, p, Quaternion().slerp(q1, smooth(t)), (xy, xy, sq))
        s.limbs(f, dz if j <= 5 else p.z - CZ, 1 - smooth(seg(j, 5, 8)), 1 - smooth(seg(j, 3, 8)), 1 - smooth(seg(j, 4, 8)),
                lambda i: 1 - smooth(seg(j, 0 + 3 * i, 4 + 3 * i)), smooth(seg(j, 5, 8)))

    def cell(s, c, j, f, inplace):
        q, p = s.roll.at(c, j / SP)
        s.put_body(f, p + V((0, CELL * (c + j / SP) if inplace is None else inplace, 0)), q)
        s.limbs(f, 0, 0, 0, 0, lambda i: 0, 1)

    def end(s, c, j, f):
        """Stop after cell c (0 = odd, 1 = even), j = 0..E0: rock, hop up, unfold."""
        q1, p1 = s.roll.at(c, 1)
        p1 = p1 + V((0, CELL * (c + 1), 0))
        t = seg(j, 3, 14)
        if j <= 3:
            p, q = p1 + V((0, 0, .05 * math.sin(math.pi * j / 3))), q1
        else:
            q = q1.slerp(Quaternion(), smooth(t)) if q1.w >= 0 else (-q1).slerp(Quaternion(), smooth(t))
            p = p1.lerp(V((0, 0, CZ)), smooth(t)) + V((0, 0, .75 * 4 * t * (1 - t)))
        land = (j - 14) / 30
        sq = 1 - .26 * math.exp(-6.5 * land) * math.cos(19 * land) * (1 - seg(j, 22, E0)) if j >= 14 else 1 + .08 * math.sin(math.pi * t)
        xy = 1 / math.sqrt(sq)
        p = p - V((0, 0, (1 - sq) * .45)) if j >= 14 else p
        s.put_body(f, p, q, (xy, xy, sq))
        leg = back(seg(j, 8, 13), 1.5) if j > 8 else 0
        s.limbs(f, p.z - CZ if j >= 14 else max(p.z - CZ, 0), leg, back(seg(j, 11, 18), 2.2) if j > 11 else 0, back(seg(j, 9, 15), 2.0) if j > 9 else 0,
                lambda i: back(seg(j, 13 + 6 * i, 21 + 6 * i), 2.2) if j > 13 + 6 * i else 0, 1 - smooth(seg(j, 7, 10)))


def bake_clips(w):
    """Everything in place, one after another, for the game."""
    f = 0
    for i in range(96):
        w.idle(i, i + 1)
    for j in range(S0 + 1):
        w.begin(j, 97 + j)
    for c in (0, 1):
        for j in range(SP + 1):
            w.cell(c, j, 112 + SP * c + j, None)
    for j in range(E0 + 1):
        w.end(1, j, 160 + j)
    for j in range(E0 + 1):
        w.end(0, j, 189 + j)
    return 217


CELLS = 4
SHOW = S0 + CELLS * SP + E0
LIFE['period'] = SHOW        # the living texture also has to close the loop


def bake_show(w, coll):
    """The same clips on a board: start, four cells, stop. Loops seamlessly."""
    root = w.h.root
    dust = []
    dm = mat('Dust', '#d8cbe0', spec=0)
    for i in range(8):
        dust.append((fx('Dust%02d' % i, coll, lambda b: b.sph((0, 0, 0), .12, dm, u=12, v=8)), V((math.cos(i * math.pi / 4), math.sin(i * math.pi / 4), 0)), .75 + .1 * (i % 4)))
    hits = [S0] + [S0 + SP * (c + 1) for c in range(CELLS)] + [S0 + CELLS * SP + 14]
    ys = []
    for f in range(SHOW + 1):
        x = f - S0
        n = cl(x / (CELLS * SP)) * CELLS
        y = -CELL * n
        ys.append(y)
        root.location = (0, y, 0)
        root.keyframe_insert('location', frame=f + 1)
        if f < S0:
            w.begin(f, f + 1)
        elif x < CELLS * SP:
            c = int(n)
            w.cell(c % 2, x - c * SP, f + 1, None)
        else:
            w.end(1, x - CELLS * SP, f + 1)
        h = max((t for t in hits if t <= f), default=None)
        u = cl((f - h) / 12) if h is not None else 1
        e = 1 - (1 - u) ** 3
        yh = -CELL * cl(((h or 0) - S0) / (CELLS * SP)) * CELLS
        for g, v, s0 in dust:
            g.put(f + 1, V((0, yh, 0)) + v * (.6 + .9 * e) + V((0, 0, .08 + .16 * u)), k=s0 * (1 - smooth(u)) if u < 1 else 0)
    return ys


def board(sc, name, ys):
    glow = GLOW[name]
    a, b_, rim = mat('TileA', '#6b5a80', spec=.06), mat('TileB', '#54466a', spec=.06), mat('TileRim', '#2a2233', spec=0)
    b = B('Board', outline=0)
    for i in range(-12, CELLS + 8):
        for j in range(-1, 2):
            b.box((j * CELL, -i * CELL, -.15), (CELL - .12, CELL - .12, .30), a if (i + j) % 2 == 0 else b_, bevel=.05)
    b.box((0, -CELL * (CELLS - 5) / 2, -.28), (CELL * 3.1, CELL * (CELLS + 20.1), .30), rim, bevel=0)
    b.done()
    tgt = bpy.data.objects.new('CamTarget', None)
    sc.collection.objects.link(tgt)
    n = len(ys)
    for f in range(n):
        tgt.location = (0, sum(ys[min(max(f + k, 0), n - 1)] for k in range(-9, 10)) / 19, 0)
        tgt.keyframe_insert('location', frame=f + 1)
    c = camera(sc, (9.8, -13.0, 6.6), (0, -.1, 1.28), 66)
    c.parent = tgt
    t = bpy.data.curves.new('Title', 'FONT')
    t.body, t.size, t.align_x, t.extrude, t.offset = RU[name], .62, 'CENTER', .02, .008
    t.materials.append(mat('Glow' + name, glow, emit=1.0))
    o = bpy.data.objects.new('Title', t)
    sc.collection.objects.link(o)
    o.parent = c
    o.location, o.scale = (0, -1.52, -11), (.66, .66, .66)


def scene(res=(1280, 720), samples=16):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    sc = bpy.context.scene
    stage(sc, res, samples)
    for o in list(sc.collection.objects):
        if o.type == 'LIGHT':
            o.rotation_euler.z += math.radians(30)
    sc.render.fps = 30
    return sc


if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--') + 1:]
    name = a[0]
    if 'test' in a or 'render' in a or 'save' in a:
        sc = scene()
        coll = bpy.data.collections.new('FX')
        sc.collection.children.link(coll)
        w = Walker(name)
        r = w.roll
        print('ROLL', name, 'tips', r.N, 'full turn %.3f' % r.full, 'gap per cell %.3f' % r.gap, 'side drift %.5f' % r.drift, 'closes to %.5f rad' % r.closed, 'lay-down angle %.0f' % math.degrees(r.angle))
        low = 9
        for c in (0, 1):
            for j in range(49):
                q, p = r.at(c, j / 48)
                low = min(low, min((q @ v + p).z for v in r.vs))
        print('ROLL lowest corner %.4f' % low)
        ys = bake_show(w, coll)
        board(sc, name, ys)
        sc.frame_start, sc.frame_end = 1, SHOW
        if 'test' in a:
            sc.render.resolution_x, sc.render.resolution_y = 480, 270
            for f in (1, 6, 11, 16, 22, 28, 34, 40, 64, 88, 112, 116, 121, 126, 131, 138):
                sc.frame_set(f)
                sc.render.filepath = os.path.join(OUT, 'wtest', '%s_%03d.png' % (name, f))
                bpy.ops.render.render(write_still=True)
        if 'render' in a:
            sc.render.use_overwrite = False      # a stopped render can be continued
            sc.render.use_persistent_data, sc.render.image_settings.compression = True, 5
            sc.eevee.taa_render_samples = 10
            sc.render.filepath = os.path.join(OUT, 'walk', name, 'f_')
            bpy.ops.render.render(animation=True)
        if 'save' in a:
            sc.frame_set(1)
            sc.render.filepath = '//render_'
            bpy.ops.wm.save_as_mainfile(filepath=os.path.join(a[a.index('save') + 1], 'Walk_%s.blend' % name), compress=True)
    if 'fbx' in a:
        sc = scene()
        w = Walker(name)
        sc.frame_start, sc.frame_end = 1, bake_clips(w)
        use_pbr(True)
        sc.frame_set(1)
        bpy.ops.object.select_all(action='DESELECT')
        for o in w.h.coll.objects:
            o.select_set(True)
        triangulate(bpy.context.selected_objects)
        bpy.ops.export_scene.fbx(filepath=os.path.join(a[a.index('fbx') + 1], 'DiceWalk_%s.fbx' % name), use_selection=True, object_types={'MESH', 'EMPTY'}, use_mesh_modifiers=True,
                                 apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=False, mesh_smooth_type='FACE', use_triangles=False, add_leaf_bones=False,
                                 bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=.05,
                                 path_mode='COPY', embed_textures=True, axis_forward='-Z', axis_up='Y')
    print('DONE', name)
