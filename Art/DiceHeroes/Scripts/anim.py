"""Transformation: red die of the right shape -> chosen class. One .blend / FBX / frame sequence per class.
Frames (30 fps): 1-96 transform, 97-288 idle (the 96-frame loop twice, the liquid needs 192 frames to close its circle).
The FBX keeps 1-192, because the liquid is a material there."""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sheet import *
import random

END, IDLE0, LOOP = 288, 97, 96
YAW = math.radians(14)


def cl(t): return max(0.0, min(1.0, t))
def seg(f, a, b): return cl((f - a) / (b - a))
def smooth(t): return t * t * (3 - 2 * t)
def back(t, s=2.2): t -= 1; return t * t * ((s + 1) * t + s) + 1
EPS = .001


class Rig:
    def __init__(s, o):
        s.o = o
        s.l, s.s = o.location.copy(), V((1, 1, 1))
        o.rotation_mode = 'XYZ'
        s.off = 0          # shift of the key frames, used by walk.py
        s.last = None      # last pose that was set

    def put(s, f, d=(0, 0, 0), r=(0, 0, 0), k=(1, 1, 1)):
        if not isinstance(k, (tuple, list, V)):
            k = (k, k, k)
        s.last = (V(d), tuple(r), tuple(k))
        s.o.location = s.l + V(d)
        s.o.rotation_euler = r
        s.o.scale = [max(x, EPS) for x in k]
        f += s.off
        for c in ('location', 'rotation_euler', 'scale'):
            s.o.keyframe_insert(c, frame=f)


def fx(name, coll, build, loc=(0, 0, 0)):
    b = B('FX_' + name, (0, 0, 0), 0)
    build(b)
    o = b.done(coll=coll)
    o.location = loc
    return Rig(o)


APEX = 1.35


def hand_keys(o, f, wave, curl):
    """Bend of the wrist (-1..1) and closing of the fingers (0..1)."""
    sk = o.data.shape_keys
    if sk:
        for n, v in (('WaveIn', wave), ('WaveOut', -wave), ('Curl', curl)):
            b = sk.key_blocks[n]
            b.value = cl(v)
            b.keyframe_insert('value', frame=f)


def rise(f):
    return APEX * (1 - (1 - seg(f, 19, 35)) ** 2) if f <= 35 else APEX * (1 - seg(f, 35, 50) ** 2)


def pop_starts(H):
    n = max(len(H.pop) - 1, 1)
    return {k: 62 + 16 * i / n for i, k in enumerate(H.pop)}


def hero_pose(cls, H, rH, start, f):
    """Pose of the class hero on frame f of the transformation (from 97 on it is the idle, a loop of 96 frames)."""
    up, ltH, extras = rise(f), CZ + H.die.zmin, H.pop
    # ------------- class hero
    on = 1 if f >= 35 else 0
    t = (f - IDLE0) / LOOP * 2 * math.pi       # idle phase, loops over 96 frames
    idle = smooth(seg(f, 86, IDLE0))
    land = (f - 50) / 30
    sq = 1.0
    if f >= 50:
        sq = 1 - .34 * math.exp(-6.5 * land) * math.cos(17 * land)
    elif f >= 40:
        sq = 1 + .12 * seg(f, 40, 47)
    hop = math.sin(math.pi * seg(f, 82, 94)) * .28
    hs = -.10 * math.sin(math.pi * seg(f, 78, 83)) - .10 * math.sin(math.pi * seg(f, 93, 97))
    sq *= 1 + hs + .022 * math.sin(2 * t) * idle
    xy = 1 / math.sqrt(sq)
    leg = back(seg(f, 53, 60), 2.6) if f >= 53 else 0
    base = -ltH * (1 - leg)
    kick = 1 + .25 * (1 - seg(f, 35, 41)) ** 2
    dsp = (1 - seg(f, 35, 50)) ** 1.6
    bodyz = up + base + hop + .025 * math.sin(2 * t) * idle - (1 - sq) * .45
    sway = .035 * math.sin(t) * idle
    rH['Body'].put(f, (0, 0, bodyz), (2 * math.pi * dsp, sway, -5 * math.pi * dsp if dsp else 0), (xy * kick * on, xy * kick * on, sq * kick * on))
    for k in ('LegL', 'LegR'):
        z0 = rH[k].l.z
        zz = bodyz
        rH[k].put(f, (0, 0, zz), (0, 0, 0), (cl(leg * 1.4) * on, cl(leg * 1.4) * on, max((z0 + zz - hop) / z0, 0) * on if leg > 0 else 0))
    eye = back(seg(f, 56, 62), 3) if f >= 56 else 0
    blink = 1 - .92 * sum(max(0, 1 - abs((f if f < IDLE0 else IDLE0 + (f - IDLE0) % LOOP) - x) / 2.2) for x in (72, 118, 125, 171))
    for k in ('EyeL', 'EyeR'):
        rH[k].put(f, (0, 0, 0), (0, 0, 0), (eye, eye, eye * max(blink, .08)))
    fc = back(seg(f, 58, 64), 2) if f >= 58 else 0
    rH['Face'].put(f, (0, 0, 0), (0, 0, 0), (1 if fc else 0, 1 if fc else 0, 1 if fc else 0) if fc < EPS else (.6 + .4 * fc, .9 + .1 * fc, .6 + .4 * fc))
    cheer = math.sin(math.pi * seg(f, 80, 96))
    for k, sx in (('ArmL', -1), ('ArmR', 1)):
        a = back(seg(f, 59, 66), 2.4) if f >= 59 else 0
        still = .25 if cls == 'Bard' else 1
        strum = .10 * math.sin(8 * t) * idle if cls == 'Bard' and sx < 0 else 0
        hello = smooth(cl(1.6 * math.sin(t))) * idle                    # the raised hand says hello during the first half of the loop
        o = H.parts[k]
        if H.raised.get(k):
            mv = .16 * math.sin(4 * t) * hello + .04 * math.sin(2 * t) * idle
            hand_keys(o, f + rH[k].off, (.95 * math.sin(4 * t - 1.0) * hello + .15 * math.sin(t + 1) * idle), .30 * (1 - hello) * idle + .12 * cheer)
        else:
            mv = .07 * math.sin(t + sx) * idle + .03 * math.sin(2 * t) * idle
            hand_keys(o, f + rH[k].off, .45 * math.sin(t + sx - .9) * idle + .8 * cheer, (.22 + .22 * math.sin(t + 1.5 * sx - 1.4)) * idle)
        rH[k].put(f, (0, 0, 0), (0, -sx * (.32 * cheer * still + mv * still) + strum, 0), a)
    for i, k in enumerate(extras):
        a = back(seg(f, start[k], start[k] + 8), 3.0) if f >= start[k] else 0
        d, r, s_ = V((0, 0, 0)), [0, 0, 0], V((a, a, a))
        q = t + i * 1.7
        if k[:4] in ('Note', 'Page', 'Embe', 'Bolt', 'Berr'):
            d.z = .09 * math.sin(q) * idle
            r[1] = .22 * math.sin(q + .6) * idle
        elif k == 'Fire':
            s_.z *= 1 + .10 * math.sin(8 * t) * idle
            s_.x *= 1 - .05 * math.sin(8 * t) * idle
        elif k == 'Hair':
            s_.z *= 1 + .10 * math.sin(6 * t) * idle
            r[1] = .05 * math.sin(4 * t) * idle
        elif k in ('AuraA', 'AuraB'):
            w = 1 if k == 'AuraA' else -1
            s_.z *= 1 + .05 * math.sin(6 * t + w) * idle
            s_.x *= 1 - .03 * math.sin(6 * t + w) * idle
        elif k in ('WingL', 'WingR'):
            sx = -1 if k == 'WingL' else 1
            r[2] = sx * (.30 * math.sin(4 * t) * idle + .5 * math.sin(math.pi * 3 * seg(f, 80, 96)))
        elif k == 'Tail':
            r[1] = .12 * math.sin(t) * idle
        elif k == 'Cape':
            r[0] = -(.08 + .06 * math.sin(3 * t)) * idle - .35 * cheer
        elif k in ('Hat', 'Helmet'):
            d.z = .16 * math.sin(math.pi * seg(f, 85, 96))
            r[1] = .03 * math.sin(t + 1) * idle
        elif k == 'Orb':
            d.z = .07 * math.sin(2 * t) * idle
            r[2] = t if f >= IDLE0 else 0
        rH[k].put(f, d, r, s_)


def make(cls, text=True, die=None):
    D, H = BUILD[die or DIE_OF[cls]](), BUILD[cls]()
    coll = bpy.data.collections.new('FX')
    bpy.context.scene.collection.children.link(coll)
    glow = mat('Glow' + cls, GLOW[cls], emit=1.0)
    hot = mat('Hot', '#ffffff', emit=1.0)
    rD = {k: Rig(o) for k, o in D.parts.items()}
    rH = {k: Rig(o) for k, o in H.parts.items()}
    rnd = random.Random(5)
    flash = fx('Flash', coll, lambda b: b.poly(star(12, 1.9, .62), .04, glow, M.Rotation(YAW, 4, 'Z')), (0, 0, 0))
    flash2 = fx('FlashCore', coll, lambda b: b.sph((0, 0, 0), 1.0, hot, u=24, v=16))
    ring = fx('Ring', coll, lambda b: b.torus((0, 0, 0), 1.0, .035, glow, a=48, b=6))
    sigil = fx('Sigil', coll, lambda b: (b.torus((0, 0, 0), 1.42, .022, glow, a=56, b=4, scale=(1, 1, .4)), b.torus((0, 0, 0), 1.12, .014, glow, a=56, b=4, scale=(1, 1, .4)),
                                         [b.poly(star(5, .13), .01, glow, rot(z=i * 45) @ M.Translation((0, 1.27, 0)) @ rot(x=90)) for i in range(8)]), (0, 0, .03))
    sparks = []
    for i in range(16):
        g = fx('Spark%02d' % i, coll, lambda b: spark_shape(cls, b, glow if i % 3 else hot))
        a = 2 * math.pi * i / 16 + rnd.uniform(-.15, .15)
        sparks.append((g, V((math.cos(a) * rnd.uniform(2.2, 3.2), -.5 + rnd.uniform(-.5, .5), math.sin(a) * rnd.uniform(1.6, 2.6) + .5)), rnd.uniform(-9, 9), rnd.uniform(.8, 1.35)))
    dustm = mat('Dust', '#d8cbe0', spec=0)
    dust = []
    for i in range(10):
        g = fx('Dust%02d' % i, coll, lambda b: b.sph((0, 0, 0), .13, dustm, u=12, v=8))
        a = 2 * math.pi * i / 10
        dust.append((g, V((math.cos(a), math.sin(a) * .8, 0)), rnd.uniform(.7, 1.2)))
    title = None
    if text:
        c = bpy.data.curves.new('Title', 'FONT')
        c.body, c.size, c.align_x, c.align_y, c.extrude, c.offset = RU[cls], .48, 'CENTER', 'CENTER', .03, .008
        c.materials.append(glow)
        o = bpy.data.objects.new('Title', c)
        o.location = V((0, 0, 0))
        bpy.context.scene.collection.objects.link(o)
        o.location = M.Rotation(YAW, 3, 'Z') @ V((0, -2.3, .02))
        o.rotation_euler = (math.radians(80), 0, YAW)
        title = o

    start = pop_starts(H)

    for f in range(1, END + 1):
        # ------------- vertical travel shared by both dice
        up = rise(f)
        # ------------- default hero
        cr = smooth(seg(f, 9, 17)) * (1 - smooth(seg(f, 17, 20)))
        st = smooth(seg(f, 17, 21)) * (1 - smooth(seg(f, 22, 30)))
        sq = 1 - .24 * cr + .22 * st + .015 * math.sin(f / 8 * math.pi) * (f < 9)
        spin = seg(f, 20, 35) ** 1.7
        gone = 1 if f < 35 else 0
        shake = math.sin(f * 2.4) * .03 * cr
        xy = 1 / math.sqrt(sq)
        grow = (1 + .12 * seg(f, 31, 34)) * gone
        rD['Body'].put(f, (shake, 0, up - .26 * cr), (-2 * math.pi * spin, 0, 6 * math.pi * spin), (xy * grow, xy * grow, sq * grow))
        tuck = 1 - smooth(seg(f, 20, 25))
        for k, sx in (('ArmL', -1), ('ArmR', 1)):
            hand_keys(D.parts[k], f, (.9 * math.sin(f / 4 * math.pi - 1.0) if D.raised.get(k) and f < 12 else 0) * (1 - cr), .9 * cr)
            rD[k].put(f, (0, 0, 0), (0, sx * (.35 * cr - .7 * st) + (.12 * math.sin(f / 4 * math.pi) if sx > 0 and f < 10 else 0), 0), tuck)
        for k in ('LegL', 'LegR'):
            z0 = rD[k].l.z
            rD[k].put(f, (0, 0, up - .26 * cr), (0, 0, 0), (tuck, tuck, tuck * (z0 - .26 * cr) / z0))
        for k in ('EyeL', 'EyeR'):
            rD[k].put(f, (0, 0, 0), (0, 0, 0), (1, 1, 1 - .55 * cr + .15 * st))
        rD['Face'].put(f)

        hero_pose(cls, H, rH, start, f)

        # ------------- effects
        c = V((0, 0, CZ + up))
        g = seg(f, 32, 36) * (1 - smooth(seg(f, 36, 44)))
        flash.put(f, c + V((0, .55, 0)), (0, f * .05, 0), g * 1.25)
        flash2.put(f, c - V((0, 0, (CZ + H.die.zmin) * smooth(seg(f, 33, 36)))), (0, 0, 0), 1.85 * smooth(seg(f, 29, 33)) * (1 - smooth(seg(f, 36, 41))))
        rg = seg(f, 35, 50)
        ring.put(f, c, (.5, .25, 0), (.6 + 2.2 * rg, .6 + 2.2 * rg, 1.4 * (1 - rg)) if 35 <= f < 50 else 0)
        sg = back(seg(f, 6, 16), 1.6) * (1 - smooth(seg(f, 84, 94)))
        sigil.put(f, (0, 0, 0), (0, 0, f * .06), (sg, sg, 1) if sg > .01 else 0)
        for g_, v, w, s0 in sparks:
            u = (f - 35) / 30
            live = 35 <= f <= 62
            p = c + V((0, 0, 0)) if not live else V((0, 0, CZ + APEX)) + v * (1 - math.exp(-3.4 * u)) * 1.0 + V((0, 0, -2.4 * u * u))
            g_.put(f, p, (0, w * u if live else 0, 0), s0 * 1.5 * smooth(seg(f, 34, 37)) * (1 - smooth(seg(f, 50, 62))) if live else 0)
        for g_, v, s0 in dust:
            u = seg(f, 50, 66)
            e = 1 - (1 - u) ** 3
            g_.put(f, v * (.7 + 1.15 * e) + V((0, 0, .10 + .22 * u)), (0, 0, 0), s0 * (1.2 * smooth(seg(f, 49, 52)) * (1 - smooth(seg(f, 54, 66)))) if 50 <= f < 66 else 0)
        if title:
            k = back(seg(f, 64, 74), 2) if f >= 64 else 0
            title.scale = [max(k, EPS)] * 3
            title.keyframe_insert('scale', frame=f)
    return D, H, coll


def backdrop(cls):
    sc = bpy.context.scene
    stone, top, rim = mat('StageSide', '#4a3d5c', spec=.1), mat('StageTop', '#6b5a80', spec=.1), mat('StageRim', '#e0a52c', metal=True)
    b = B('Stage', outline=.02)
    b.lathe([(.0, -.42), (2.05, -.42), (2.05, -.30), (1.9, -.26), (1.9, -.10), (.0, -.10)], stone, None, 48)
    b.lathe([(.0, -.10), (1.80, -.10), (1.80, -.0), (.0, -.0)], top, None, 48)
    b.torus((0, 0, -.08), 1.83, .05, rim, a=48)
    b.done()
    g = [x / 255 for x in (int(GLOW[cls][i:i + 2], 16) for i in (1, 3, 5))]
    for i, (r, k) in enumerate(((3.6, .16), (2.75, .24), (1.95, .33))):
        h = '#%02x%02x%02x' % tuple(int(255 * (c * k + b_ * (1 - k) * .9)) for c, b_ in zip(g, (.20, .16, .27)))
        m = mat('Back%d%s' % (i, cls), h, emit=1.0)
        b = B('Back%d' % i, outline=0)
        n = 64
        b.poly([(r * math.sin(2 * math.pi * j / n), r * math.cos(2 * math.pi * j / n)) for j in range(n)], .01, m, M.Rotation(YAW, 4, 'Z') @ M.Translation((0, 4 - i * .1, 2.3)))
        b.done()


def setup(cls, res=(1280, 720), samples=16):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    MATS.clear()
    sc = bpy.context.scene
    stage(sc, res, samples)
    for o in list(sc.collection.objects):
        if o.type == 'LIGHT':
            o.rotation_euler.z += YAW
    sc.render.fps = 30
    sc.frame_start, sc.frame_end = 1, END
    r = make(cls)
    backdrop(cls)
    camera(sc, M.Rotation(YAW, 3, 'Z') @ V((0, -17, 4.6)), (0, 0, 1.62), 66)
    for n_, a, b_ in (('Transform', 1, 96), ('Idle (loop)', IDLE0, END)):
        sc.timeline_markers.new(n_, frame=a)
    return r


if __name__ == '__main__':
    a = sys.argv[sys.argv.index('--') + 1:]
    cls = a[0]
    D, H, FX = setup(cls)
    sc = bpy.context.scene
    if 'test' in a:
        sc.render.resolution_x, sc.render.resolution_y = 640, 360
        for f in (5, 33, 37, 54, 76, 120):
            sc.frame_set(f)
            sc.render.filepath = os.path.join(OUT, 'test', '%s_%03d.png' % (cls, f))
            bpy.ops.render.render(write_still=True)
    if 'render' in a:
        sc.render.use_overwrite = False      # a stopped render can be continued
        sc.render.use_persistent_data, sc.render.image_settings.compression = True, 5
        sc.eevee.taa_render_samples = 8
        sc.render.filepath = os.path.join(OUT, 'frames', cls, 'f_')
        bpy.ops.render.render(animation=True)
    if 'save' in a:
        sc.frame_set(1)
        p = a[a.index('save') + 1]
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(p, 'Transform_%s.blend' % cls), compress=True)
    if 'fbx' in a:
        p = a[a.index('fbx') + 1]
        use_pbr(True)
        sc.frame_end = IDLE0 + LOOP - 1
        sc.frame_set(1)
        bpy.ops.object.select_all(action='DESELECT')
        for c in (D.coll, H.coll, FX):
            for o in c.objects:
                o.select_set(True)
        triangulate(bpy.context.selected_objects)
        bpy.ops.export_scene.fbx(filepath=os.path.join(p, 'DiceTransform_%s.fbx' % cls), use_selection=True, object_types={'MESH', 'EMPTY'}, use_mesh_modifiers=True,
                                 apply_scale_options='FBX_SCALE_UNITS', bake_space_transform=False,
                                 mesh_smooth_type='FACE', use_triangles=False, add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=False,
                                 bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=.1,
                                 path_mode='COPY', embed_textures=True, axis_forward='-Z', axis_up='Y')
    print('DONE', cls)
