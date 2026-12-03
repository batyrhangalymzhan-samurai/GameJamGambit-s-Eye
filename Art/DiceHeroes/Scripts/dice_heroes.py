"""Dice heroes: the default d20 and seven class skins."""
import bpy, bmesh, math
from functools import partial
from mathutils import Vector as V, Matrix as M
from dice_kit import *
import dice_kit as K

DICE = ['D4', 'D6', 'D8', 'D10', 'D100', 'D12', 'D20']          # the red and gold set from the photo
CLASSES = ['Fighter', 'Bard', 'Wizard', 'Druid', 'Warlock', 'Ranger', 'Sorcerer']
NAMES = DICE + CLASSES
DIE_OF = dict(Fighter='D10', Bard='D8', Wizard='D6', Druid='D8', Warlock='D8', Ranger='D100', Sorcerer='D6')   # which die turns into which class
RU = dict(D4='d4', D6='d6', D8='d8', D10='d10', D100='d%', D12='d12', D20='d20', Fighter='Воин', Bard='Бард', Wizard='Волшебник', Druid='Друид',
          Warlock='Колдун', Ranger='Следопыт', Sorcerer='Чародей')
GLOW = dict({d: '#ffc93c' for d in DICE}, Fighter='#ffd9b0', Bard='#ffe14a', Wizard='#ff9d7a', Druid='#b6f06a',
            Warlock='#ff9a1f', Ranger='#d8f08a', Sorcerer='#7df4ff')
KIND = dict(D4=4, D6=6, D8=8, D10=10, D100=10, D12=12, D20=20, Fighter=10, Bard=8, Wizard=6, Druid=8, Warlock=8, Ranger=10, Sorcerer=6)


# what every body is made of (see living.py)
RED = ('#b5140a', '#ee4410', '#ff8a1c', '#ffc95a')
LIMB = dict(Fighter=('#8e4a38', '#b9654a'), Warlock=('#c4420c', '#ee6a18'))
LIVE = dict(
    dice=dict(kind='lava', crust=('#5f0c0f', '#a31a1a'), melt=RED, size=.90),
    Fighter=dict(kind='lava', crust=('#4a2320', '#80402f'), melt=('#9c2a10', '#dc5c20', '#f59a44', '#ffcf8c'), width=.55, size=.95),
    Warlock=dict(kind='lava', crust=('#9a2a08', '#de5410'), melt=('#dc3e06', '#fa740e', '#ffac22', '#ffdc70'), width=1.1, speed=1.2, size=.92),
    Bard=dict(kind='liquid', cols=('#b86204', '#f0a010', '#ffcf2e', '#fff0a0'), line=.60, size=1.45),
    Wizard=dict(kind='liquid', cols=('#6e1c40', '#c8413e', '#f4805e', '#ffcfa8'), line=.40, stars=1.0, star='#fff2c8', size=1.4),
    Druid=dict(kind='liquid', cols=('#5f9a52', '#a9cf94', '#e6efdc', '#ffffff'), line=.35, size=1.45, speed=.9),
    Ranger=dict(kind='liquid', cols=('#26391a', '#50702c', '#8fae4c', '#dbe48e'), line=.40, size=1.6, speed=.9),
    Sorcerer=dict(kind='liquid', cols=('#053f7a', '#0a7cc0', '#14c0e8', '#9af6ff'), line=.7, speed=1.2, stars=.9, size=1.15),
)


def common():
    return dict(white=mat('White', '#fffdf5'), black=mat('Black', '#231018', spec=.1), mouth=mat('MouthDark', '#5a1020', spec=.05),
                tongue=mat('Tongue', '#ff6f7d'), gold=mat('Gold', '#ffc22e', metal=True), steel=mat('Steel', '#b4c0ce', metal=True),
                dsteel=mat('SteelDark', '#78869a', metal=True), wood=mat('Wood', '#9a5a2c'), dwood=mat('WoodDark', '#6a3a1e'),
                leather=mat('Leather', '#7a4423'), cream=mat('Cream', '#f7e9c4'), glint=mat('Glint', '#ffffff', emit=1.0),
                shut=mat('LidLine', '#231018', spec=0))


class Hero:
    def __init__(s, name):
        s.name = name
        s.coll = bpy.data.collections.new('HERO_' + name)
        bpy.context.scene.collection.children.link(s.coll)
        s.root = bpy.data.objects.new('Root_' + name, None)
        s.root.empty_display_size = .3
        s.root['pivot'] = (0, 0, -CZ)
        s.coll.objects.link(s.root)
        s.die = Die(KIND[name])
        s.parts = {}       # key -> object
        s.pop = []         # order in which extras pop out
        s.c = common()

    def set_body(s, pal, ink, numbers, size, fore=None, lid=None):
        k = NAMES.index(s.name) - 3 if s.name in CLASSES else 3 + DICE.index(s.name) * 11
        live = dict(seed=k % 17 + .5, **LIVE.get(s.name, LIVE['dice']))
        s.skin = mat(s.name + 'Skin', pal[1], img=marble(s.name, *pal, seed=k), spec=.10 if live['kind'] == 'liquid' else 0, live=live)
        if live['kind'] == 'lava':                           # arms and legs: warm crust without cracks, so that the hands read well
            cr = live['crust']
            s.armm = mat(s.name + 'Arm', cr[1], spec=0, live=dict(live, width=0, size=1.6, crust=LIMB.get(s.name, ('#a81c14', '#d63322'))))
        else:
            s.armm = mat(s.name + 'Arm', pal[1], spec=.05)
        s.lidm = mat(s.name + 'Limb', pal[1])
        s.eyelid = mat(s.name + 'Lid', lid or pal[1])
        s.darkm = mat(s.name + 'Dark', pal[0])
        s.ink = ink
        s.body = s.die.body('Body_' + s.name, s.skin, ink, numbers, size, s.coll, fore)
        s.body.parent = s.root
        s.body['pivot'] = (0, 0, 0)
        s.body.location = (0, 0, CZ)
        s.parts['Body'] = s.body

    def new(s, key, origin=(0, 0, 0), ol=.022):
        return B(key + '_' + s.name, origin, ol)

    def add(s, key, b, parent=None, pop=True):
        o = b.done(parent=parent or s.body, coll=s.coll)
        s.parts[key] = o
        if pop:
            s.pop.append(key)
        return o

    # ---- face
    def eyes(s, dx=.27, z=0.0, r=.2, iris=None, pupil=.55, lid=None, tilt=0, look=(0, 0), glow=None, wink=False, flat=.5):
        for k, sx in (('EyeL', -1), ('EyeR', 1)):
            T = s.die.facing(sx * dx, z, off=-.02, flat=flat)
            b = s.new(k, T.translation, .018)
            if wink and sx == 1:
                b.tube([T @ V((-r, -.04, -.03)), T @ V((0, -.07, r * .45)), T @ V((r, -.04, -.03))], [.02, .032, .02], s.c['shut'], 8)
                s.add(k, b, pop=False)
                continue
            b.sph((0, 0, 0), 1, glow or s.c['white'], R=T, scale=(1, 1, 1), u=20, v=14) if False else None
            g = bmesh.ops.create_uvsphere(b.bm, u_segments=20, v_segments=14, radius=r, matrix=T @ M.Diagonal((1, .55, 1.15, 1)))
            b._tag(b._faces(g['verts']), glow or s.c['white'])
            lx, lz = look[0] * r * .3, look[1] * r * .3
            if pupil:
                if iris:
                    g = bmesh.ops.create_uvsphere(b.bm, u_segments=16, v_segments=10, radius=r * pupil * 1.25,
                                                  matrix=T @ M.Translation((lx, -r * .36, lz)) @ M.Diagonal((1, .38, 1.1, 1)))
                    b._tag(b._faces(g['verts']), iris)
                g = bmesh.ops.create_uvsphere(b.bm, u_segments=16, v_segments=10, radius=r * pupil,
                                              matrix=T @ M.Translation((lx, -r * (.42 if iris else .38), lz)) @ M.Diagonal((1 if not iris else .62, .36, 1.1, 1)))
                b._tag(b._faces(g['verts']), s.c['black'])
                g = bmesh.ops.create_uvsphere(b.bm, u_segments=10, v_segments=8, radius=r * .2,
                                              matrix=T @ M.Translation((lx - r * .2, -r * .62, lz + r * .28)) @ M.Diagonal((1, .4, 1, 1)))
                b._tag(b._faces(g['verts']), s.c['glint'])
            if lid is not None:
                L = T @ M.Diagonal((1, .62, 1.15, 1))
                g = bmesh.ops.create_uvsphere(b.bm, u_segments=20, v_segments=14, radius=r * 1.07, matrix=L)
                vs = set(g['verts'])
                fs = b._faces(vs)
                es = {e for v in vs for e in v.link_edges}
                b._tag(fs, s.eyelid)
                a = math.radians(tilt * sx)
                n = (T.to_3x3() @ V((math.sin(a), 0, -math.cos(a)))).normalized()
                bmesh.ops.bisect_plane(b.bm, geom=list(vs) + list(es) + list(fs), plane_co=T @ V((0, 0, lid * r)), plane_no=n, clear_outer=True)
            s.add(k, b, pop=False)

    def brows(s, b, dx=.27, z=.3, w=.17, inner=0, outer=0, th=.045, m=None, off=.06, flat=.5):
        for sx in (-1, 1):
            T = lambda x, zz: s.die.facing(sx * x, zz, off=off, flat=flat).translation
            b.tube([T(dx - w, z + inner), T(dx, z + (inner + outer) / 2 + .035), T(dx + w, z + outer)],
                   [th * .75, th, th * .4], m or s.c['black'], 8, flat=.6)

    def mouth(s, b, kind, z=-.3, w=.2, h=.16, off=.015, flat=.5, x=0):
        T = s.die.facing(x, z, off=off, flat=flat)
        c = s.c
        if kind == 'smile':
            b.tube([T @ V((-w, -.01, .04)), T @ V((-w * .5, -.02, -.03)), T @ V((0, -.02, -.055)), T @ V((w * .5, -.02, -.03)), T @ V((w, -.01, .04))],
                   [.016, .026, .028, .026, .016], c['black'], 8)
        elif kind == 'smirk':
            b.tube([T @ V((-w, -.01, -.03)), T @ V((0, -.02, -.03)), T @ V((w, -.01, .06))], [.016, .028, .02], c['black'], 8)
        elif kind == 'flat':
            b.tube([T @ V((-w, -.01, 0)), T @ V((0, -.02, .012)), T @ V((w, -.01, -.012))], [.016, .028, .016], c['black'], 8)
        elif kind in ('open', 'fang', 'grit'):
            top = h * .28
            D = [(-w, top), (-w * .6, top * .72), (0, top * .55), (w * .6, top * .72), (w, top), (w * .8, -h * .4), (w * .4, -h * .85), (0, -h),
                 (-w * .4, -h * .85), (-w * .8, -h * .4)]
            b.poly(D, .03, c['mouth'], T @ M.Translation((0, -.012, 0)))
            if kind == 'open':
                b.poly([(-w * .42, -h * .55), (0, -h * .3), (w * .42, -h * .55), (w * .28, -h * .8), (0, -h * .92), (-w * .28, -h * .8)], .02, c['tongue'],
                       T @ M.Translation((0, -.028, 0)), sub=3)
                b.poly([(-w * .8, top * .80), (-w * .4, top * .6), (0, top * .5), (w * .4, top * .6), (w * .8, top * .80), (w * .66, -h * .1), (0, -h * .2), (-w * .66, -h * .1)],
                       .02, c['white'], T @ M.Translation((0, -.03, 0)))
            else:
                for i in range(5):
                    cx = (i - 2) * w * .36
                    L = h * (.75 if i in (1, 3) and kind == 'fang' else .38)
                    zt = top * (.55 + .3 * abs(i - 2) / 2)
                    b.poly([(cx - w * .16, zt), (cx + w * .16, zt), (cx + w * .02, zt - L), (cx - w * .02, zt - L)], .02, c['white'], T @ M.Translation((0, -.03, 0)))

    # ---- limbs
    def arm(s, sx, hand, bend=(0, 0, 0), m=None, pose='open', z=-.2, cuff=None, y=-.05, k=1.12, sleeve=None, up=None, skin=None, roll=0):
        """Soft arm that flows into a small bare hand. pose: open, relax, grip (around an upright item), cup (palm up), fist, thumb.
        sleeve: cloth or armour over the arm, cuff: ring at the wrist, up: direction of the fingers / of the gripped item, roll: turn of an open hand."""
        p, n = s.die.side(sx, z, y)
        sh = p - n * .08
        h = V(hand)
        mid = (sh + h) / 2 + V(bend)
        key = 'ArmL' if sx < 0 else 'ArmR'
        b = s.new(key, sh, .017)
        d = (h - mid).normalized()
        S, F = V((sx, 0, 0)), V((0, -1, 0))
        wr = h - d * .085 * k
        w = s.c['white']
        loose = pose in ('open', 'relax')
        U = V(up).normalized() if up else (d if loose else V((0, 0, 1)))
        X = (S - U * S.dot(U)).normalized()
        Fw = U.cross(X) if U.cross(X).dot(F) > 0 else X.cross(U)
        if loose and roll:
            R = M.Rotation(math.radians(roll), 3, U)
            X, Fw = R @ X, R @ Fw

        def at_(x, u, f=0.0):
            return h + (X * x + U * u + Fw * f) * k

        def fing(t, pts, r0, r1):
            t.tube([V(q) for q in pts], [r0 * k, (r0 * .54 + r1 * .46) * k * 1.03, r1 * k * 1.04, r1 * k], w, 12, 5)
            t.sph(pts[-1], r1 * k, w, u=12, v=8)

        def build(t):
            e = wr + (h - wr) * .6
            if sleeve:
                t.tube([wr - d * .10, wr, e], [.050, .046, .055], w, 12, 3)
            else:           # soft forearm that gets thinner towards the wrist
                t.tube([sh, sh.lerp(mid, .55) + V(bend) * .22, mid, mid.lerp(wr, .45) + V(bend) * .10, wr, e], [.082, .066, .062, .068, .047, .055], w, 14, 5)
            if loose:
                c = .030 if pose == 'open' else .085           # how far the finger tips come forward
                sp = 1.0 if pose == 'open' else .42
                t.tube([at_(0, -.065), at_(0, -.01), at_(0, .05, .004), at_(.004, .105, .004)], [.050 * k, .066 * k, .084 * k, .078 * k], w, 16, 4)
                t.sph(wr + d * .02, .056, w, u=12, v=8)
                t.sph(at_(-.048, .030, .022), .046 * k, w, u=12, v=8)                              # ball of the thumb
                for x, u, a, L, r in ((-.054, .108, -.20, .150, .0325), (.003, .122, .03, .172, .0340), (.056, .106, .30, .132, .0310)):
                    a *= sp
                    q = lambda l, f: at_(x + math.sin(a) * l, u + math.cos(a) * l, f)
                    fing(t, (q(0, 0), q(L * .38, c * .10), q(L * .74, c * .45), q(L * (1 if pose == 'open' else .93), c)), r * 1.10, r * .80)
                t1 = ((-.045, .020, .02), (-.095, .052, .034), (-.118, .098, .042), (-.112, .134, .046)) if pose == 'open' else ((-.040, .025, .03), (-.070, .070, .062), (-.072, .115, .078), (-.060, .145, .082))
                fing(t, [at_(*q) for q in t1], .040, .029)
            elif pose == 'cup':
                c = h + V((0, -.055, .012))
                t.sph(c, 1, w, scale=(.110 * k, .096 * k, .050 * k))
                t.sph(c - S * .03, .058 * k, w)
                for a, L in ((-74, .95), (-28, 1.06), (20, .98)):
                    q = V((sx * math.cos(math.radians(a)), math.sin(math.radians(a)), 0))
                    fing(t, (c + q * .060 * k, c + q * .118 * k + V((0, 0, .006)), c + q * .158 * L * k + V((0, 0, .040 * k)), c + q * .160 * L * k + V((0, 0, .098 * k))), .037, .027)
                q = V((-sx * .90, -.44, 0))
                fing(t, (c + q * .050 * k, c + q * .105 * k + V((0, 0, .012)), c + q * .132 * k + V((0, 0, .050 * k)), c + q * .124 * k + V((0, 0, .095 * k))), .040, .029)
            else:
                g = pose == 'grip'
                r = .050 if g else .026
                c = h + Fw * ((.118 if g else .040) * k)
                t.sph(h + Fw * (.012 if g else 0), 1, w, R=M((X, Fw, U)).transposed().to_4x4() if X.cross(Fw).dot(U) > 0 else M((X, -Fw, U)).transposed().to_4x4(), scale=(.088 * k, .064 * k, .094 * k))
                for i, (u, dr, tl) in enumerate(((-.060, -.006, .010), (-.004, .004, .0), (.053, .0, -.012))):      # every finger sits a little differently
                    R_ = (r + .030 + dr) * k
                    q = c + U * u * k
                    fing(t, (q + X * R_ * .95 - Fw * .06 * k + U * tl, q + X * R_ * 1.16 + Fw * .012 * k + U * tl * .5, q + X * R_ * .42 + Fw * R_ * 1.02, q - X * R_ * .55 + Fw * R_ * .86 - U * tl), .037, .030)
                if pose == 'thumb':
                    fing(t, (h - X * .034 * k + U * .03 * k, h - X * .040 * k + U * .10 * k + Fw * .02, h - X * .036 * k + U * .155 * k + Fw * .022, h - X * .020 * k + U * .205 * k + Fw * .018), .043, .033)
                else:
                    fing(t, (h - X * .056 * k + U * .0, c - X * (r + .030) * k + U * .035 * k, c - X * (r + .006) * k + Fw * (r + .030) * k + U * .078 * k, c + X * .012 * k + Fw * (r + .052) * k + U * .088 * k), .041, .031)
        b.blob(build, skin or m or s.armm)
        if sleeve:
            e = wr - d * .03
            b.tube([sh, sh.lerp(mid, .55) + V(bend) * .22, mid, mid.lerp(e, .5) + V(bend) * .08, e], [.092, .082, .078, .082, .098], sleeve, 14, 5)
        if cuff:
            q = V((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4()
            e = wr - d * .03
            r0 = .104 if sleeve else .064
            b.lathe([(r0 * .6, -.026), (r0, -.026), (r0 + .012, 0), (r0, .026), (r0 * .6, .026)], cuff, M.Translation(e) @ q, 18)
        o = s.add(key, b, pop=False)
        if loose:
            # shape keys: the wrist bends to both sides and the fingers close, so the hand never stays frozen
            o.shape_key_add(name='Basis', from_mix=False)
            kn = at_(0, .095)
            for nm, piv, ax, ang, lo, hi, dr in (('WaveIn', wr, Fw, 30, -.06, .07, d), ('WaveOut', wr, Fw, -30, -.06, .07, d), ('Curl', kn, X, 62, -.01, .13, U)):
                if nm == 'Curl' and (M.Rotation(.3, 3, X) @ U).dot(Fw) < 0:
                    ang = -ang
                kb = o.shape_key_add(name=nm, from_mix=False)
                kb.value = 0
                for v, q in zip(o.data.vertices, kb.data):
                    x = v.co + sh
                    f = min(max(((x - piv).dot(dr) - lo) / (hi - lo), 0), 1)
                    f = f * f * (3 - 2 * f)
                    if f > 0:
                        q.co = M.Rotation(math.radians(ang) * f, 3, ax) @ (x - piv) + piv - sh
        s.raised = getattr(s, 'raised', {})
        s.raised[key] = loose and d.z > .3
        return o

    # ---- medieval shoes
    def legs(s, boot, m=None, dx=.36, y=.02, cuff=None, kind='boot', trim=None, sole=None):
        """kind: bare (no shoes), boot (leather, folded top, strap and buckle), poulaine (long curled toe), sabaton (plate armour), wrap (soft shoe with crossed laces)."""
        gold, dark = (trim or s.c['gold'], sole or mat('Sole', '#3a2216', spec=0)) if kind != 'bare' else (None, None)
        for key, sx in (('LegL', -1), ('LegR', 1)):
            p, n = s.die.ray((sx * dx, y, -4), (0, 0, 1))
            hip = p + V((0, 0, .08))
            b = s.new(key, hip, .020)
            f = V((sx * (dx + .05), y - .02, -CZ + .16))
            D = V((sx * .20, -1, 0)).normalized()                       # toes a little outwards
            W = D.cross(V((0, 0, 1)))
            up = lambda d_, z, w_=0.0: f + D * d_ + W * w_ + V((0, 0, z))
            if kind == 'bare':                                                                     # soft bare foot with three toes, one skin with the leg
                def foot(t):
                    w = s.c['white']
                    t.tube([hip, (hip + f) / 2 + V((sx * .03, -.035, .02)), up(-.015, .050), up(-.020, -.030)], [.112, .094, .072, .078], w, 14, 6)
                    t.sph(up(-.045, -.078), .076, w, scale=(1, 1, .98))
                    t.tube([up(-.03, -.045), up(.07, -.066), up(.175, -.098)], [.074, .074, .056], w, 16, 4)
                    t.sph(up(.165, -.108), .080, w, scale=(1.18, 1.0, .58))
                    for x, a, r in ((-.066, .232, .043), (.004, .246, .037), (.066, .222, .033)):
                        t.tube([up(a - .07, -.112, x * sx * -.9), up(a, -.118, x * sx * -1.0)], [r * .92, r], w, 12, 2)
                        t.sph(up(a, -.118, x * sx * -1.0), r, w, u=14, v=10)
                b.blob(foot, m or s.armm, smooth=6, faces=2200)
                s.add(key, b, parent=s.root, pop=False)
                continue
            top = {'boot': .215, 'poulaine': .100, 'sabaton': .180, 'wrap': .190}[kind]
            b.tube([hip, (hip + f) / 2 + V((sx * .03, -.035, .02)), up(0, top - .03)], [.115, .100, .088], m or s.armm, 14, 6)
            L = {'boot': .350, 'poulaine': .350, 'sabaton': .340, 'wrap': .310}[kind]

            def build(t):
                w = s.c['white']
                t.sph(up(-.040, -.030), .100, w, scale=(1, 1, .92))
                tip = [(L * .40, -.030, .086), (L * .70, -.066, .058), (L, -.078, .022)]
                if kind == 'poulaine':
                    tip += [(L + .065, -.060, .025), (L + .095, -.005, .019), (L + .070, .045, .013)]
                t.tube([up(-.02, .015)] + [up(a, z) for a, z, r in tip], [.098] + [r for a, z, r in tip], w, 16, 4)
                t.sph(up(L * .46, -.066), .084, w, scale=(1.06, 1.25, .60))                        # ball of the foot
                t.tube([up(-.030, -.02), up(-.020, .045), up(-.005, top)], [.100, .096, .112], w, 16, 5)
                if kind in ('boot', 'wrap'):                                                       # folds of soft leather at the ankle
                    for z, r in ((.030, .097), (.072, .099)):
                        t.torus(up(-.018, z), r, .016, w, rot(x=10), a=24, b=8)
            b.blob(build, boot, voxel=.011, smooth=5, faces=1700)
            # thin sole cut to the shape of the foot and a separate low heel
            side = [(-.128, .030), (-.105, .070), (-.03, .070), (L * .42, .086), (L * .68, .064), (L * .88, .032), (L + .010, .008)]
            o = [(w_, a) for a, w_ in side] + [(-w_, a) for a, w_ in side[::-1]]
            Y = D.cross(W)
            T = lambda z: M.Translation(up(0, z)) @ M((W, Y if W.cross(Y).dot(D) > 0 else -Y, D)).transposed().to_4x4()
            b.poly(o, .024, dark, T(-.124), sub=3)
            hl = [(-.128, .030), (-.105, .068), (-.06, .072), (-.01, .066)]
            b.poly([(w_, a) for a, w_ in hl] + [(-w_, a) for a, w_ in hl[::-1]], .030, dark, T(-.145))
            if kind == 'boot':
                b.lathe([(.085, top - .010), (.128, top - .078), (.146, top - .070), (.150, top - .030), (.138, top + .018), (.118, top + .032), (.085, top + .020)], cuff or s.c['wood'], M.Translation(up(-.006, 0)), 22)
                R = M.Rotation(math.atan2(D.x, -D.y), 4, 'Z') @ rot(x=-38)
                b.torus(up(.022, -.006), .112, .016, dark, R, scale=(1, 1.14, 1.5), a=28, b=8)          # strap over the instep
                q = up(.118, .062)
                b.box(q, (.100, .030, .080), gold, R @ rot(x=90) @ rot(x=-8), .012)
                b.box(q + V((0, -.012, .008)), (.052, .022, .038), dark, R @ rot(x=90) @ rot(x=-8), .004)
                for z in (.095, .125):                                                                # stitches down the front of the shaft
                    b.tube([up(.094, z, -.026), up(.104, z + .010), up(.094, z + .020, .026)], [.007, .007], s.c['cream'], 6, 2)
            elif kind == 'poulaine':
                b.lathe([(.080, top - .025), (.116, top - .025), (.128, top), (.116, top + .022), (.080, top + .022)], cuff or gold, M.Translation(up(-.006, 0)), 20)
                for i in range(7):                                                                 # dagged edge
                    a = math.radians(-150 + i * 50)
                    b.poly([(-.044, 0), (.044, 0), (0, -.075)], .016, cuff or gold, M.Translation(up(-.006, top - .015) + V((math.cos(a) * .122, math.sin(a) * .122, 0))) @ rot(z=math.degrees(a) + 90) @ rot(x=14))
                b.sph(up(L + .062, .066), .030, gold, u=12, v=8)
            elif kind == 'sabaton':
                for a, z, r in ((.070, .012, .105), (.135, -.016, .098), (.198, -.038, .086), (.258, -.056, .068)):      # overlapping plates
                    b.tube([up(a, z - .100 + r * .10, -r * 1.02), up(a + .012, z - .010, -r * .84), up(a + .020, z + r * .42), up(a + .012, z - .010, r * .84), up(a, z - .100 + r * .10, r * 1.02)], [.014, .020, .024, .020, .014], boot, 8, 5)
                b.lathe([(.085, top - .01), (.135, top - .018), (.142, top + .006), (.128, top + .030), (.085, top + .030)], gold, M.Translation(up(-.006, 0)), 22)
                b.sph(up(.0, .02, sx * -.105), .030, gold, u=10, v=8)
            else:
                for ph in (0, math.pi):                                                            # crossed laces up the shin
                    b.tube([up(-.015, .0 + .165 * i / 14) + V((math.cos(ph + i * .62) * .112, math.sin(ph + i * .62) * .112, 0)) for i in range(15)], [.013, .013], cuff or s.c['cream'], 7, 2)
                b.lathe([(.085, top - .012), (.126, top - .012), (.136, top + .008), (.122, top + .028), (.085, top + .028)], cuff or s.c['cream'], M.Translation(up(-.006, 0)), 20)
            s.add(key, b, parent=s.root, pop=False)


# ------------------------------------------------------------------ small props
def flame(b, base, h, r, mo, mi, bend=.1, flat=1.0):
    p = V(base)
    b.tube([p + V((0, 0, -r * .5)), p + V((0, 0, h * .18)), p + V((-bend, 0, h * .5)), p + V((bend * .4, 0, h * .78)), p + V((bend * .2, 0, h))],
           [.02, r, r * .8, r * .32, .004], mo, 12, 6, flat)
    q = p + V((0, -r * .75 * flat - .01, -r * .25))
    b.tube([q + V((0, 0, -r * .1)), q + V((0, 0, h * .13)), q + V((-bend * .5, 0, h * .34)), q + V((0, 0, h * .55))],
           [.012, r * .55, r * .4, .004], mi, 10, 6, .5)


def leaf(b, p, L, m, R):
    b.poly([(0, 0), (L * .22, L * .22), (L * .27, L * .5), (L * .16, L * .8), (0, L * 1.05), (-L * .16, L * .8), (-L * .27, L * .5), (-L * .22, L * .22)], .03, m,
           M.Translation(V(p)) @ R, sub=2)


def star(n=5, r=.1, k=.45):
    return [((r if i % 2 == 0 else r * k) * math.sin(math.pi * i / n), (r if i % 2 == 0 else r * k) * math.cos(math.pi * i / n)) for i in range(2 * n)]


def note(b, p, s, m):
    T = M.Translation(V(p)) @ rot(y=8)
    b.sph(T @ V((-.04 * s, 0, 0)), .075 * s, m, scale=(1.25, .7, .9), u=12, v=8)
    b.sph(T @ V((.20 * s, 0, .03 * s)), .075 * s, m, scale=(1.25, .7, .9), u=12, v=8)
    b.box(T @ V((.035 * s, 0, .17 * s)), (.03 * s, .03 * s, .34 * s), m, bevel=0)
    b.box(T @ V((.275 * s, 0, .20 * s)), (.03 * s, .03 * s, .34 * s), m, bevel=0)
    b.box(T @ V((.155 * s, 0, .35 * s)), (.27 * s, .035 * s, .075 * s), m, R=rot(y=-7), bevel=0)


def spark_shape(name, b, m):
    """Particle used by the transformation burst: every class has its own."""
    if name == 'Bard':
        note(b, (-.1, 0, -.15), .8, m)
    elif name == 'Druid':
        leaf(b, (0, 0, -.14), .28, m, rot())
    elif name in ('Warlock', 'Sorcerer'):
        b.tube([(0, 0, -.12), (0, 0, -.02), (-.04, 0, .08), (.02, 0, .2)], [.01, .085, .05, .003], m, 8, 4)
    elif name == 'Ranger':
        b.box((0, 0, 0), (.03, .03, .3), m, bevel=0)
        b.poly([(-.07, .1), (.07, .1), (0, .24)], .03, m)
    elif name == 'Fighter':
        b.poly(star(4, .17, .22), .03, m)
    else:
        b.poly(star(5, .14), .03, m)


# ------------------------------------------------------------------ heroes
# numbers, size, forehead number (text, z, size), eyes (dx, z, r, look), brows (z, inner, outer), mouth (kind, z, w, h), hands L/R, legs dx
DEF = dict(
    D4=(['4', '1', '2', '3'], .32, None, (.21, -.16, .17, (.1, .25)), (.10, -.05, .04), ('smirk', -.52, .13, .1), (-1.22, -.35, -.62), (1.20, -.12, .02), .36),
    D6=(['5', '2', '4', '3', '1'], .80, ('6', .55, .36), (.28, .08, .215, (.15, .1)), (.40, .0, -.02), ('open', -.34, .20, .18), (-1.20, -.35, -.50), (1.22, -.12, .36), .36),
    D8=(['5', '7', '2', '1', '3', '4', '6'], .56, ('8', .50, .40), (.27, .03, .20, (-.15, .1)), (.31, .02, -.03), ('open', -.25, .18, .16), (-1.22, -.35, -.40), (1.22, -.12, .30), .36),
    D10=(['9', '2', '7', '4', '3', '8', '5', '6', '1'], .56, ('0', .47, .38), (.26, .02, .195, (.1, 0)), (.245, -.05, .05), ('smirk', -.31, .16, .1), (-1.24, -.35, -.46), (1.28, -.12, .20), .40),
    D100=(['90', '20', '70', '40', '30', '80', '50', '60', '10'], .40, ('00', .47, .34), (.26, .02, .195, (0, .3)), (.27, .03, -.04), ('smile', -.31, .15, .1), (-1.24, -.35, -.20), (1.28, -.12, -.46), .40),
    D12=(['11', '3', '7', '5', '9', '2', '8', '4', '10', '6', '1'], .40, ('12', .72, .30), (.25, .06, .205, (.15, .1)), (.36, .0, -.02), ('open', -.30, .18, .16), (-1.28, -.30, -.42), (1.30, -.35, .34), .36),
    D20=([str(i) for i in (1, 19, 7, 13, 3, 9, 17, 5, 11, 15, 2, 12, 4, 14, 6, 16, 8, 18, 10)], .36, ('20', .60, .34), (.235, .04, .215, (.15, .1)), (.345, .0, -.02),
         ('open', -.30, .17, .17), (-1.32, -.25, -.42), (1.34, -.30, .42), .33),
)


HANDS = dict(D4=('fist', 'fist'), D10=('fist', 'open'), D12=('open', 'thumb'))


def default_die(name):
    """Red marble, gold numbers: one character for every die of the set."""
    num, size, fore, (dx, ez, r, look), (bz, bi, bo), (mk, mz, mw, mh), hl, hr, ldx = DEF[name]
    pl, pr = HANDS.get(name, ('open', 'open'))
    h = Hero(name)
    c = h.c
    h.set_body(('#7a0808', '#cf1a12', '#ff8660'), mat('InkDefault', '#ffc93c', metal=True), num, size, fore)
    h.eyes(dx=dx, z=ez, r=r, look=look)
    b = h.new('Face')
    h.brows(b, dx=dx + .015, z=bz, w=.13, inner=bi, outer=bo, m=c['gold'], th=.05, off=.07)
    h.mouth(b, mk, z=mz, w=mw, h=mh)
    h.add('Face', b, pop=False)
    if name == 'D4':
        h.arm(-1, hl, (-.05, 0, -.1), pose=pl)
    else:                                                # hangs down next to the body
        p, n = h.die.side(-1, -.2, -.05)
        h.arm(-1, p + V((-.27, -.20, -.30)), (-.11, 0, .06), pose='relax' if pl == 'open' else pl, up=(-.30, -.12, -1) if pl == 'open' else None, roll=38)
    if name == 'D100':
        p, n = h.die.side(1, -.2, -.05)
        h.arm(1, p + V((.27, -.20, -.30)), (.11, 0, .06), pose='relax', up=(.30, -.12, -1), roll=-38)
    else:
        h.arm(1, hr, (.12, 0, -.20), pose=pr, up=(.24, -.05, 1) if pr == 'open' else None)
    h.legs(None, dx=ldx, y=.02 if name != 'D4' else 0, kind='bare')
    return h


def Fighter():
    h = Hero('Fighter')
    c = h.c
    h.set_body(('#6d2620', '#c34c3a', '#f2a17f'), mat('InkFighter', '#4a1510'), ['9', '2', '7', '4', '3', '8', '5', '6', '1'], .56, ('10', .47, .36), lid='#9c3a2c')
    h.eyes(dx=.26, z=.02, r=.19, lid=.42, tilt=-20, look=(.1, -.1))
    b = h.new('Face')
    h.brows(b, dx=.27, z=.235, w=.19, inner=-.06, outer=.07, th=.06, m=mat('BrowFighter', '#4a1510'), off=.09)
    h.mouth(b, 'grit', z=-.33, w=.19, h=.12)
    T = h.die.facing(.44, -.02, off=.02)
    b.tube([T @ V((.02, -.1, .30)), T @ V((.04, -.1, .05)), T @ V((.0, -.06, -.2))], [.005, .013, .005], c['cream'], 6)
    h.add('Face', b, pop=False)
    # steel cap with a red plume
    tp = V(h.die.vs[max(range(len(h.die.vs)), key=lambda i: h.die.vs[i].z)])
    R = rot(x=20)
    b = h.new('Helmet', tp)
    b.lathe([(.36, -.31), (.43, -.31), (.44, -.25), (.40, -.22), (.37, -.06), (.28, .08), (.15, .16), (.0, .18)], c['steel'], M.Translation(tp) @ R, 26)
    b.torus(tp + R.to_3x3() @ V((0, 0, -.28)), .425, .035, c['gold'], R)
    for i in range(6):
        a = math.radians(-150 + i * 24)
        b.sph(tp + R.to_3x3() @ V((.425 * math.cos(a), .425 * math.sin(a), -.18)), .03, c['gold'], u=8, v=6)
    plume = mat('Plume', '#e3262a')
    for i in range(6):
        t = i / 5
        b.tube([tp + V((0, .02 + .04 * i, .08)), tp + V(((i % 2 - .5) * .05, .05 + .16 * t, .42 - .10 * t)), tp + V(((i % 2 - .5) * .06, .32 + .34 * t, .46 - .42 * t))],
               [.05, .09, .012], plume, 8, 5)
    h.add('Helmet', b)
    # belt
    b = h.new('Belt')
    N, d = (.28, 0, 1), -.50
    h.die.strap(b, N, d, .15, c['leather'])
    p, n = h.die.strap_point(N, d, -.02)
    b.box(p + n * .05, (.25, .07, .22), c['gold'], R=rot(y=16), bevel=.02)
    b.box(p + n * .07, (.14, .07, .11), c['leather'], R=rot(y=16), bevel=.01)
    h.add('Belt', b)
    h.arm(-1, (-1.26, -.45, -.40), (-.1, 0, 0), pose='grip', sleeve=c['dsteel'], cuff=c['steel'])
    h.arm(1, (1.30, -.45, -.05), (.12, 0, -.18), pose='grip', sleeve=c['dsteel'], cuff=c['steel'])
    for key, sx in (('PauldronL', -1), ('PauldronR', 1)):
        p, n = h.die.side(sx, .02, -.05)
        b = h.new(key, p)
        T = M.Translation(p + V((sx * .04, 0, -.02))) @ rot(y=sx * 52)
        for k, (r, z) in enumerate(((.36, -.10), (.32, .0), (.25, .10))):
            b.lathe([(r * .9, z - .05), (r, z - .05), (r * 1.0, z), (r * .86, z + .10), (r * .5, z + .17), (.0, z + .19)], c['steel'], T, 22)
            b.torus(T @ V((0, 0, z - .045)), r, .022, c['gold'], T.to_3x3().to_4x4(), a=22, b=6)
        h.add(key, b)
    # sword
    g = V((1.30, -.58, -.05))
    b = h.new('Sword', g)
    T = M.Translation(g) @ rot(x=8, y=10)
    b.poly([(-.10, .18), (.10, .18), (.095, 1.02), (0, 1.26), (-.095, 1.02)], .05, c['steel'], T)
    b.poly([(-.022, .2), (.022, .2), (.015, .98), (-.015, .98)], .07, c['dsteel'], T)
    b.box(T @ V((0, 0, .15)), (.46, .1, .09), c['gold'], T.to_3x3().to_4x4(), .03)
    b.tube([T @ V((0, 0, .12)), T @ V((0, 0, -.2))], [.045, .045], c['leather'], 10, 1)
    b.sph(T @ V((0, 0, -.24)), .075, c['gold'], u=12, v=8)
    h.add('Sword', b, h.parts['ArmR'])
    # round wooden shield
    g = V((-1.30, -.66, -.40))
    b = h.new('Shield', g)
    T = M.Translation(g) @ rot(x=90) @ rot(y=-14)
    b.lathe([(.0, -.03), (.50, -.03), (.50, .03), (.30, .09), (.0, .11)], c['wood'], T, 32)
    b.torus(T @ V((0, 0, .01)), .50, .052, c['steel'], T.to_3x3().to_4x4(), a=32)
    for x in (-.25, 0, .25):
        L = math.sqrt(.46 ** 2 - x * x)
        b.box(T @ V((x, 0, .055 if x else .07)), (.016, 2 * L, .08), c['dwood'], T.to_3x3().to_4x4(), 0)
    b.lathe([(.17, .07), (.16, .13), (.10, .19), (.0, .21)], c['steel'], T, 18)
    for i in range(8):
        a = i * math.pi / 4
        b.sph(T @ V((.50 * math.cos(a), .50 * math.sin(a), .05)), .032, c['gold'], u=8, v=6)
    h.add('Shield', b, h.parts['ArmL'])
    h.legs(c['steel'], m=c['dsteel'], dx=.40, y=-.02, kind='sabaton', sole=c['dsteel'])
    return h


def Bard():
    h = Hero('Bard')
    c = h.c
    h.set_body(('#d8920a', '#ffd034', '#fff6b4'), mat('InkBard', '#c8560a'), ['5', '7', '2', '1', '3', '4', '6'], .56, ('8', .48, .42))
    h.eyes(dx=.28, z=.03, r=.2, iris=mat('IrisBard', '#2f9e8f'), wink=True, look=(.1, .1))
    b = h.new('Face')
    h.brows(b, dx=.29, z=.31, w=.15, inner=-.01, outer=-.01, m=mat('BrowBard', '#a3480a'))
    h.mouth(b, 'open', z=-.23, w=.2, h=.16)
    for sx in (-1, 1):
        T = h.die.facing(sx * .5, -.19, off=.0)
        b.sph(T.translation, .075, mat('BlushBard', '#ff9d52', spec=0), scale=(1.2, .3, .7), u=12, v=8)
    h.add('Face', b, pop=False)
    # wide hat with a feather
    tp = V((.10, -.42, .90))
    R = rot(x=-14, y=20)
    b = h.new('Hat', tp)
    hm, hb = mat('HatBard', '#7b2fa0'), mat('HatBardBand', '#ffd23a')
    T = M.Translation(tp) @ R
    b.lathe([(.02, -.06), (.60, -.02), (.70, .05), (.72, .10), (.66, .07), (.43, .03), (.43, .14), (.42, .24), (.38, .34), (.29, .41), (.16, .44), (.0, .445)], hm, T, 32)
    b.torus(T @ V((0, 0, .08)), .405, .04, hb, R, (1, 1, 1.3))
    f0 = T @ V((.38, -.12, .10))
    fm, fl = mat('FeatherBard', '#ff5b6e'), c['cream']
    fp = [f0, f0 + V((.16, .04, .28)), f0 + V((.14, .12, .58)), f0 + V((-.10, .18, .80))]
    b.tube(fp, [.02, .13, .13, .008], fm, 10, 6, .22)
    b.tube([p + V((0, -.035, 0)) for p in fp], [.016, .014, .01, .004], fl, 6, 6)
    h.add('Hat', b)
    b = h.new('Strap')
    N, d = (.62, 0, 1), -.16
    N, d = (.75, 0, 1), -.46
    h.die.strap(b, N, d, .12, mat('StrapBard', '#4a2530'))
    p, n = h.die.strap_point(N, d, -.62)
    b.box(p + n * .05, (.2, .06, .2), c['gold'], R=rot(y=36), bevel=.02)
    h.add('Strap', b)
    h.arm(-1, (-.80, -1.16, -.50), (-.42, -.15, -.02), pose='open', up=(.9, -.25, -.35), cuff=hm, sleeve=hm)
    # lute across the belly
    g = V((-.36, -1.12, -.62))
    b = h.new('Lute', g)
    ax = (V((1.42, -.86, .06)) - g).normalized()
    ang = math.degrees(math.atan2(ax.z, ax.x))
    T = M.Translation(g) @ rot(z=8) @ rot(y=-ang)
    body = [(.36, 0), (.30, .14), (.12, .27), (-.10, .33), (-.30, .26), (-.41, .10), (-.43, 0)]
    out = body + [(x, -z) for x, z in body[-2:0:-1]]
    b.poly(out, .20, c['wood'], T @ M.Translation((0, .06, 0)), sub=3)
    b.poly([(x * .92, z * .92) for x, z in out], .03, mat('LuteTop', '#f2b35c'), T @ M.Translation((0, -.055, 0)), sub=3)
    b.lathe([(.0, 0), (.095, 0), (.095, .02), (.0, .02)], c['dwood'], T @ M.Translation((.0, -.068, 0)) @ rot(x=90), 18)
    b.torus(T @ V((0, -.085, 0)), .105, .014, c['gold'], T.to_3x3().to_4x4() @ rot(x=90), a=20, b=6)
    b.box(T @ V((.72, -.03, 0)), (.86, .08, .10), c['dwood'], T.to_3x3().to_4x4(), .02)
    b.box(T @ V((1.24, .0, .0)), (.26, .07, .17), c['wood'], T.to_3x3().to_4x4() @ rot(y=0, z=12), .025)
    b.box(T @ V((-.24, -.08, 0)), (.05, .04, .22), c['dwood'], T.to_3x3().to_4x4(), .01)
    for i in range(3):
        z = (i - 1) * .032
        b.tube([T @ V((-.24, -.10, z * 1.5)), T @ V((1.16, -.085, z))], [.006, .006], c['cream'], 5, 1)
        for sz in (-1, 1):
            b.sph(T @ V((1.15 + i * .08, -.01, sz * .115)), .03, c['gold'], u=8, v=6)
    h.add('Lute', b)
    h.arm(1, T @ V((.98, .06, -.02)), (.34, -.10, -.16), pose='grip', up=ax, cuff=hm, sleeve=hm)
    for i, (p, sc) in enumerate((((-1.35, -.2, .55), .9), ((1.45, -.1, .95), .75), ((-1.1, 0, 1.15), .6))):
        b = h.new('Note%d' % i, p)
        note(b, p, sc, c['gold'])
        h.add('Note%d' % i, b)
    h.legs(hm, cuff=c['gold'], m=mat('HoseBard', '#f3e3c0', spec=.05), dx=.36, y=-.05, kind='poulaine')
    return h


def Wizard():
    h = Hero('Wizard')
    c = h.c
    h.set_body(('#c4523a', '#f5886a', '#ffd0b6'), mat('InkWizard', '#6e2a20'), ['5', '2', '4', '3', '1'], .80)
    h.eyes(dx=.25, z=.14, r=.175, iris=mat('IrisWizard', '#3f7fd0'), look=(0, .05))
    b = h.new('Face')
    wh = mat('Beard', '#f4f1ee', spec=.1)
    h.brows(b, dx=.28, z=.43, w=.2, inner=-.02, outer=.05, th=.075, m=wh, off=.07)
    for sx in (-1, 1):
        b.torus((sx * .25, -.94, .14), .235, .022, c['gold'], rot(x=90), a=26, b=6)
        b.tube([(sx * .48, -.94, .17), (sx * .74, -.86, .2), (sx * .82, -.70, .2)], [.016, .016, .016], c['gold'], 6)
    b.tube([(-.02, -.95, .16), (0, -.97, .18), (.02, -.95, .16)], [.02, .02, .02], c['gold'], 6)
    b.sph((0, -.90, -.02), .085, mat('NoseWizard', '#ff6f5a'), u=14, v=10)
    # big soft beard with a moustache
    b.poly([(-.60, -.02), (-.30, -.10), (0, -.08), (.30, -.10), (.60, -.02), (.62, -.32), (.46, -.60), (.34, -.62), (.22, -.86), (.10, -.80), (-.02, -1.02), (-.14, -.82),
            (-.26, -.88), (-.36, -.62), (-.48, -.60), (-.62, -.32)], .16, wh, M.Translation((0, -.86, -.02)), sub=3)
    for sx in (-1, 1):
        b.tube([(sx * .02, -.98, -.13), (sx * .2, -1.02, -.14), (sx * .38, -1.0, -.22), (sx * .52, -.97, -.12)], [.05, .085, .06, .008], wh, 10)
    b.poly([(-.09, 0), (.09, 0), (.05, -.06), (-.05, -.06)], .02, c['mouth'], M.Translation((0, -.95, -.23)), sub=2)
    h.add('Face', b, pop=False)
    # crooked hat
    hm, hd = mat('HatWizard', '#8f2a2c'), mat('HatWizardIn', '#5e1a20')
    tp = V((.06, 0, .76))
    R = rot(x=-8, y=7)
    T = M.Translation(tp) @ R
    b = h.new('Hat', tp)
    b.lathe([(.02, -.02), (.98, .03), (1.10, .09), (1.12, .13), (1.04, .12), (.60, .08), (.02, .08)], hm, T, 36)
    b.tube([T @ V(p) for p in ((0, 0, .06), (0, 0, .26), (.05, 0, .52), (.20, 0, .82), (.44, -.02, 1.02), (.70, -.06, .98), (.84, -.1, .80))],
           [.64, .55, .43, .30, .19, .10, .02], hm, 22, 5)
    b.torus(T @ V((0, 0, .14)), .60, .065, c['gold'], R, (1, 1, 1.3), a=32)
    b.box(T @ V((-.1, -.63, .15)), (.24, .07, .22), hd, R, .02)
    b.box(T @ V((-.1, -.65, .15)), (.16, .06, .14), c['gold'], R, .02)
    b.poly(star(5, .12), .04, c['gold'], T @ M.Translation((.16, -.50, .42)) @ rot(x=-18))
    b.poly(star(5, .08), .04, c['gold'], T @ M.Translation((-.22, -.43, .50)) @ rot(x=-22, z=20))
    b.sph(T @ V((.86, -.1, .76)), .06, c['gold'], u=12, v=8)
    h.add('Hat', b)
    h.arm(-1, (-1.12, -.80, -.34), (-.18, 0, -.10), pose='cup', cuff=c['gold'], sleeve=hm)
    h.arm(1, (1.22, -.50, -.10), (.12, 0, -.16), pose='grip', cuff=c['gold'], sleeve=hm)
    # open spell book
    g = V((-1.14, -.98, -.18))
    b = h.new('Book', g)
    T = M.Translation(g) @ rot(x=-34, z=14)
    for sx in (-1, 1):
        Q = T @ M.Translation((sx * .22, 0, .05)) @ rot(y=-sx * 16)
        b.box(Q @ V((0, 0, -.035)), (.46, .035 + .55, .04), hm, Q.to_3x3().to_4x4(), .012)
        b.box(Q @ V((-sx * .01, 0, .02)), (.40, .50, .07), c['cream'], Q.to_3x3().to_4x4(), .012)
        for k in range(4):
            b.box(Q @ V((0, .16 - k * .1, .058)), (.28, .022, .01), mat('InkWizard'), Q.to_3x3().to_4x4(), 0)
    h.add('Book', b, h.parts['ArmL'])
    gl = mat('CrystalWizard', '#8fd4ff', emit=1.0)
    b = h.new('Page')
    for i, (p, r) in enumerate((((-1.3, -1.0, .42), .085), ((-1.0, -1.05, .62), .06), ((-1.22, -.95, .85), .05))):
        b.poly(star(4, r, .3), .03, gl, M.Translation(V(p)))
    h.add('Page', b)
    # staff with a crystal
    g = V((1.24, -.64, -.10))
    b = h.new('Staff', g)
    b.tube([(1.30, -.60, -1.34), (1.26, -.64, -.5), (1.24, -.64, .1), (1.28, -.62, .62), (1.24, -.62, .80)], [.05, .055, .05, .06, .05], c['dwood'], 10)
    b.tube([(1.24, -.62, .76), (1.03, -.62, .90), (1.04, -.62, 1.14), (1.20, -.62, 1.24)], [.05, .045, .035, .012], c['dwood'], 8)
    b.tube([(1.26, -.62, .76), (1.46, -.62, .90), (1.46, -.62, 1.10), (1.36, -.62, 1.20)], [.05, .045, .035, .012], c['dwood'], 8)
    b.lathe([(.0, -.17), (.11, -.02), (.11, .05), (.0, .20)], gl, M.Translation((1.25, -.62, 1.02)), 6)
    h.add('Staff', b, h.parts['ArmR'])
    h.legs(hm, cuff=c['gold'], dx=.36, y=-.1, kind='poulaine')
    return h


def Druid():
    h = Hero('Druid')
    c = h.c
    lf, lf2, vine = mat('Leaf', '#86b23a'), mat('LeafDark', '#5c8a2e'), mat('Vine', '#8a7a34')
    h.set_body(('#9cb4a4', '#dde5d2', '#ffffff'), mat('InkDruid', '#4f5f58'), ['5', '7', '2', '1', '3', '4', '6'], .56, ('8', .47, .42), lid='#a9c48e')
    h.eyes(dx=.28, z=.02, r=.2, iris=mat('IrisDruid', '#4c9a3a'), lid=.12, tilt=10, look=(0, -.25))
    b = h.new('Face')
    h.brows(b, dx=.29, z=.31, w=.15, inner=.02, outer=-.05, m=lf2, th=.055, off=.07)
    h.mouth(b, 'smile', z=-.24, w=.17)
    for sx in (-1, 1):
        for k in range(2):
            T = h.die.facing(sx * .53, -.10 - k * .10, off=.02)
            b.tube([T @ V((-.07, -.005, 0)), T @ V((.07, -.005, sx * .02))], [.02, .02], lf2, 6, 1)
    h.add('Face', b, pop=False)
    for key, sx in (('HornL', -1), ('HornR', 1)):
        p, n = h.die.top(sx * .36, -.22)
        b = h.new(key, p)
        q = [p + V((0, 0, -.06)), p + V((sx * .14, 0, .26)), p + V((sx * .38, 0, .50)), p + V((sx * .70, -.02, .56)), p + V((sx * .90, -.04, .36)), p + V((sx * .80, -.06, .16)),
             p + V((sx * .62, -.06, .20)), p + V((sx * .62, -.06, .32))]
        b.tube(q, [.15, .135, .12, .10, .08, .06, .04, .015], mat('HornDruid', '#f2dfa2'), 12, 6)
        sm = smooth_path(q, 4)
        for i in range(2, 16, 3):
            t = (sm[i + 1] - sm[i]).normalized()
            rr = lerp_list([.15, .135, .12, .10, .08, .06, .04, .015], len(sm))[i]
            b.torus(sm[i], rr, .018, mat('HornRing', '#c9a860'), V((0, 0, 1)).rotation_difference(t).to_matrix().to_4x4(), a=14, b=6)
        h.add(key, b)
    b = h.new('Leaves', (0, -.5, .8))
    for p, L, a, m in (((-.34, -.45, .60), .34, 50, lf), ((-.40, -.42, .58), .30, 95, lf2), ((.34, -.45, .60), .34, -50, lf), ((.40, -.42, .58), .30, -95, lf2),
                       ((0, -.70, .92), .36, 0, lf), ((-.05, -.66, .90), .32, 38, lf2), ((.05, -.66, .90), .32, -38, lf2)):
        leaf(b, p, L, m, rot(x=12) @ rot(y=-a))
    h.add('Leaves', b)
    # vine around the body
    b = h.new('Vine')
    pts = []
    for i in range(26):
        t = math.radians(-200 + i * 18)
        z = -.50 + .10 * math.sin(i * .8) + (.18 if i > 18 else 0) * (i - 18) / 8
        p, n = h.die.ray((4 * math.sin(t), -4 * math.cos(t), z), (-math.sin(t), math.cos(t), 0))
        pts.append(p + n * .03)
    b.tube(pts, [.025, .04, .04, .04, .02], vine, 8, 3)
    for i in range(2, 24, 2):
        d = pts[i].normalized()
        if pts[i].y < .3:
            leaf(b, pts[i] + V((0, -.03, 0)), .22, lf if i % 4 else lf2, rot(x=10, z=math.degrees(math.atan2(d.x, -d.y)) * .8) @ rot(y=(40 if i % 4 else 140)))
    h.add('Vine', b)
    h.arm(-1, (-1.18, -.50, .02), (-.16, 0, -.22), pose='grip', cuff=vine)
    h.arm(1, (1.18, -.63, -.11), (.16, 0, -.14), pose='cup', cuff=vine)
    # flask with a cyan brew
    g = V((1.20, -.70, -.02))
    b = h.new('Flask', g)
    glass, brew = mat('Glass', '#dff6f7', spec=.6), mat('Brew', '#22c9ea', emit=1.0)
    T = M.Translation(g) @ rot(y=10)
    b.lathe([(.0, 0), (.18, .01), (.27, .12), (.29, .24), (.27, .30), (.0, .30)], brew, T, 22)
    b.lathe([(.0, .30), (.27, .30), (.22, .40), (.10, .48), (.08, .62), (.11, .64), (.11, .67), (.0, .67)], glass, T, 22)
    b.lathe([(.0, .66), (.075, .66), (.085, .78), (.0, .79)], mat('Cork', '#e2a63c'), T, 12)
    for p, r in (((-.08, -.28, .17), .04), ((.09, -.27, .22), .028), ((.02, -.29, .10), .022)):
        b.sph(T @ V(p), r, c['glint'], u=8, v=6)
    h.add('Flask', b, h.parts['ArmR'])
    # living sprout staff in the other hand
    g = V((-1.20, -.62, .02))
    b = h.new('Branch', g)
    b.tube([(-1.14, -.60, -1.34), (-1.22, -.62, -.6), (-1.18, -.62, .1), (-1.26, -.62, .62), (-1.12, -.62, .96), (-.98, -.62, .88), (-1.02, -.62, .76)], [.045, .055, .05, .05, .045, .03, .012], vine, 10)
    leaf(b, (-1.26, -.66, .55), .30, lf, rot(y=-70))
    leaf(b, (-1.16, -.66, .92), .34, lf2, rot(y=-12))
    leaf(b, (-1.2, -.66, .28), .24, lf, rot(y=75))
    b.sph((-1.10, -.66, .70), .06, mat('Berry', '#3a8fd0'), u=12, v=8)
    h.add('Branch', b, h.parts['ArmL'])
    for i, (p, r) in enumerate((((1.42, -.2, .75), .075), ((1.58, -.15, .52), .05), ((-1.58, -.1, .3), .06))):
        b = h.new('Berry%d' % i, p)
        b.sph(p, r, mat('Berry'), u=14, v=10)
        b.sph(V(p) + V((-r * .3, -r * .8, r * .35)), r * .25, c['glint'], u=8, v=6)
        h.add('Berry%d' % i, b)
    h.legs(mat('BootMoss', '#6f5a2c', spec=.08), cuff=lf, dx=.36, y=-.05, kind='wrap')
    return h


def Warlock():
    h = Hero('Warlock')
    c = h.c
    red, dred, fy, fo = mat('DemonRed', '#a81a16'), mat('DemonDark', '#6e0f14'), mat('FireYellow', '#ffe14a', emit=1.0), mat('FireOrange', '#ff8a1c', emit=1.0)
    h.set_body(('#c23204', '#ff7418', '#ffd23a'), mat('InkWarlock', '#8e1a06'), ['5', '7', '2', '1', '3', '4', '6'], .56, ('8', .47, .42), lid='#c93a08')
    h.eyes(dx=.28, z=.04, r=.2, iris=mat('IrisWarlock', '#ffd21a'), glow=mat('EyeWarlock', '#fff0b0'), lid=.30, tilt=-24, pupil=.5, look=(.1, -.1))
    b = h.new('Face')
    h.brows(b, dx=.29, z=.28, w=.2, inner=-.08, outer=.10, th=.06, m=dred, off=.09)
    h.mouth(b, 'fang', z=-.22, w=.27, h=.17)
    b.poly([(-.07, .02), (.07, .02), (.03, -.12), (0, -.2), (-.03, -.12)], .06, dred, h.die.facing(0, -.45, off=.02))
    h.add('Face', b, pop=False)
    for key, sx in (('HornL', -1), ('HornR', 1)):
        p, n = h.die.top(sx * .40, -.22)
        b = h.new(key, p)
        q = [p + V((0, 0, -.08)), p + V((sx * .22, 0, .16)), p + V((sx * .34, 0, .42)), p + V((sx * .24, -.02, .68)), p + V((sx * .30, -.05, .92))]
        b.tube(q, [.17, .16, .13, .08, .005], red, 12, 6)
        sm = smooth_path(q, 6)
        for i in (5, 9, 13):
            t = (sm[i + 1] - sm[i]).normalized()
            b.torus(sm[i], lerp_list([.17, .16, .13, .08, .005], len(sm))[i], .022, dred, V((0, 0, 1)).rotation_difference(t).to_matrix().to_4x4(), a=14, b=6)
        h.add(key, b)
    wing = [(0, 0), (.22, .34), (.62, .62), (.98, .70), (.92, .38), (1.02, .06), (.76, .10), (.70, -.22), (.48, -.08), (.34, -.36), (.16, -.16)]
    for key, sx in (('WingL', -1), ('WingR', 1)):
        g = V((sx * .62, .50, .02))
        b = h.new(key, g)
        T = M.Translation(g) @ rot(z=sx * 12) @ M.Diagonal((sx, 1, 1, 1))
        b.poly(wing, .05, red, T)
        for tip in ((.98, .70), (1.02, .06), (.70, -.22), (.34, -.36)):
            b.tube([T @ V((.02, -.03, .02)), T @ V((tip[0] * .5 + .05, -.05, tip[1] * .5 + .10)), T @ V((tip[0], -.03, tip[1]))], [.045, .035, .012], dred, 8)
        h.add(key, b)
    b = h.new('Tail', (.25, .55, -.55))
    q = [(.25, .5, -.6), (.75, .55, -1.02), (1.25, .30, -1.08), (1.55, .05, -.80), (1.50, -.05, -.42)]
    b.tube(q, [.085, .075, .06, .05, .035], red, 10, 7)
    b.poly([(0, .30), (.17, .0), (.04, .05), (-.04, .05), (-.17, 0)], .07, dred, M.Translation((1.49, -.06, -.45)) @ rot(y=-8))
    h.add('Tail', b)
    h.arm(-1, (-1.24, -.60, -.14), (-.12, 0, -.22), pose='cup', cuff=c['gold'], m=red)
    h.arm(1, (1.14, -.55, -.42), (.18, 0, -.04), pose='relax', up=(.25, -.2, -1), roll=-30, cuff=c['gold'], m=red)
    g = V((-1.26, -.68, .08))
    b = h.new('Fire', g, .016)
    flame(b, g, .86, .25, fo, fy, .09)
    flame(b, g + V((-.17, .05, -.02)), .50, .13, fo, fy, .05)
    flame(b, g + V((.18, .05, -.02)), .46, .12, fo, fy, -.05)
    h.add('Fire', b, h.parts['ArmL'])
    for i, (p, s_) in enumerate((((1.35, -.35, .10), .34), ((-.98, -.2, 1.05), .24))):
        b = h.new('Ember%d' % i, p, .012)
        flame(b, p, s_, s_ * .3, fo, fy, .03)
        h.add('Ember%d' % i, b)
    h.legs(mat('BootDark', '#3c1a1c', spec=.15), cuff=dred, m=red, dx=.36, y=-.05, kind='boot')
    return h


def Ranger():
    h = Hero('Ranger')
    c = h.c
    gl, gr, gd = mat('LeatherGold', '#dc9c2c'), mat('Cape', '#3f7a3c'), mat('CapeDark', '#2b5530')
    h.set_body(('#4a5c36', '#8fa05a', '#e6e6a4'), mat('InkRanger', '#33421f'), ['9', '2', '7', '4', '3', '8', '5', '6', '1'], .56, ('10', .43, .38), lid='#66793f')
    h.eyes(dx=.26, z=.0, r=.185, iris=mat('IrisRanger', '#a8681c'), lid=.40, tilt=-6, look=(.45, 0))
    b = h.new('Face')
    h.brows(b, dx=.27, z=.225, w=.17, inner=-.03, outer=.03, th=.05, m=mat('InkRanger'), off=.085)
    h.mouth(b, 'smirk', z=-.30, w=.15)
    for sx in (-1, 1):
        for q in ((.40, -.21), (.48, -.17), (.46, -.25)):
            b.sph(h.die.facing(sx * q[0], q[1], off=.0).translation, .018, mat('InkRanger'), scale=(1, .6, 1), u=8, v=6)
    h.add('Face', b, pop=False)
    # feathered hat
    tp = V(h.die.vs[max(range(len(h.die.vs)), key=lambda i: h.die.vs[i].z)]) + V((0, 0, -.40))
    R = rot(x=12, y=-8)
    T = M.Translation(tp) @ R
    b = h.new('Hat', tp)
    b.lathe([(.02, 0), (.50, .0), (.60, .05), (.63, .14), (.57, .12), (.46, .07), (.42, .22), (.32, .42), (.14, .56), (.0, .58)], gr, T @ M.Diagonal((.9, 1.15, 1, 1)), 28)
    b.poly([(-.0, 0), (.0, 0.001), (.0, 0.002)], .001, gr, T) if False else None
    b.torus(T @ V((0, 0, .115)), .44, .04, gl, R @ M.Diagonal((.94, 1.17, 1, 1)), (1, 1, 1.3))
    f0 = T @ V((-.36, -.20, .14))
    fp = [f0, f0 + V((-.18, .08, .24)), f0 + V((-.22, .20, .52)), f0 + V((-.05, .34, .74))]
    b.tube(fp, [.02, .11, .10, .006], mat('FeatherRanger', '#e8402c'), 10, 6, .22)
    b.tube([p + V((0, -.03, 0)) for p in fp], [.014, .012, .01, .004], c['cream'], 6, 6)
    h.add('Hat', b)
    b = h.new('Strap')
    N, d = (-.62, 0, 1), -.56
    h.die.strap(b, N, d, .15, gl)
    p, n = h.die.strap_point(N, d, .16)
    b.box(p + n * .05, (.22, .07, .24), c['gold'], R=rot(y=-36), bevel=.02)
    b.box(p + n * .07, (.12, .07, .13), c['leather'], R=rot(y=-36), bevel=.01)
    h.add('Strap', b)
    # cape
    b = h.new('Cape', (0, .55, .45))
    cp = [(-.50, .42), (0, .50), (.50, .42), (.86, -.30), (1.02, -.98), (.74, -.86), (.50, -1.06), (.22, -.90), (0, -1.08), (-.22, -.90), (-.50, -1.06), (-.74, -.86), (-1.02, -.98), (-.86, -.30)]
    cp = [(x * 1.28, z * 1.12 if z < 0 else z) for x, z in cp]
    b.poly(cp, .06, gr, M.Translation((0, .86, 0)) @ rot(x=-8))
    b.poly([(x * .9, z * .93 - .02) for x, z in cp], .03, gd, M.Translation((0, .81, 0)) @ rot(x=-8))
    h.add('Cape', b)
    # quiver
    g = V((-.78, .42, .30))
    b = h.new('Quiver', g)
    Q = M.Translation(g) @ rot(y=-30)
    b.lathe([(.0, -.50), (.17, -.48), (.20, .30), (.24, .32), (.24, .42), (.19, .42), (.18, .36), (.0, .36)], c['wood'], Q, 20)
    b.torus(Q @ V((0, 0, .37)), .23, .035, gl, Q.to_3x3().to_4x4(), a=22)
    b.torus(Q @ V((0, 0, .0)), .19, .025, gl, Q.to_3x3().to_4x4(), a=22)
    for i, (x, y, zz) in enumerate(((-.09, -.04, .88), (.02, -.09, .98), (.10, .0, .86), (-.02, .08, .80))):
        b.tube([Q @ V((x, y, .30)), Q @ V((x * 1.25, y, zz))], [.018, .018], c['dwood'], 6, 1)
        for a in (0, 90):
            b.poly([(-.0, 0), (.085, .06), (.085, .26), (0, .22), (-.085, .26), (-.085, .06)], .02, c['white'] if i != 1 else mat('FeatherRanger'),
                   Q @ M.Translation((x * 1.25, y, zz - .20)) @ rot(z=a + 20))
    h.add('Quiver', b)
    h.arm(-1, (-1.18, -.55, -.46), (-.14, 0, -.02), pose='relax', up=(-.25, -.2, -1), roll=30, cuff=gl, sleeve=gr)
    h.arm(1, (1.30, -.55, -.10), (.12, 0, -.16), pose='grip', cuff=gl, sleeve=gr)
    g = V((1.32, -.70, -.10))
    b = h.new('Bow', g)
    b.tube([g + V((-.34, 0, 1.02)), g + V((-.22, 0, .90)), g + V((.04, 0, .52)), g + V((.0, 0, .10)), g + V((0, 0, -.10)), g + V((.04, 0, -.52)), g + V((-.22, 0, -.90)), g + V((-.34, 0, -1.02))],
           [.02, .04, .055, .06, .06, .055, .04, .02], c['wood'], 10, 6)
    b.tube([g + V((0, 0, .13)), g + V((0, 0, -.13))], [.072, .072], gl, 10, 1)
    b.tube([g + V((-.27, 0, .95)), g + V((-.27, 0, -.95))], [.009, .009], c['cream'], 6, 1)
    h.add('Bow', b, h.parts['ArmR'])
    h.legs(c['leather'], cuff=gr, m=gr, dx=.40, y=-.02)
    return h


def Sorcerer():
    h = Hero('Sorcerer')
    c = h.c
    a1, a2, a3 = mat('AuraDark', '#1587b8', emit=1.0), mat('AuraMid', '#39c9ee', emit=1.0), mat('AuraLight', '#d2fbff', emit=1.0)
    h.set_body(('#0488ba', '#12c8ea', '#c8fdff'), mat('InkSorcerer', '#06608e'), ['5', '2', '4', '3', '1'], .80, ('6', .55, .40))
    h.eyes(dx=.29, z=.08, r=.20, glow=mat('EyeSorcerer', '#e8feff', emit=1.15), pupil=0, lid=.46, tilt=-16)
    b = h.new('Face')
    h.brows(b, dx=.30, z=.33, w=.19, inner=-.05, outer=.07, th=.05, m=mat('InkSorcerer'), off=.07)
    h.mouth(b, 'smirk', z=-.32, w=.2)
    for sx in (-1, 1):   # cracks with raw magic inside
        b.poly([(0, .16), (.05, .03), (.0, .02), (.06, -.16), (-.04, -.02), (.01, -.01), (-.04, .10)], .025, a3, M.Translation((sx * .58, -.77, -.34)) @ rot(y=sx * 20))
    h.add('Face', b, pop=False)
    # flaming hair
    b = h.new('Hair', (0, 0, .74), .016)
    for x, y, hh, r, bd in ((0, -.22, 1.02, .24, .12), (-.34, -.18, .78, .21, .10), (.34, -.18, .84, .21, -.09), (-.60, -.06, .52, .17, .08), (.61, -.06, .56, .17, -.07),
                            (-.17, .18, 1.00, .25, .06), (.18, .18, 1.12, .25, -.06), (.48, .25, .72, .22, -.06), (-.48, .25, .68, .22, .06)):
        flame(b, (x, y, .78), hh, r, a1 if y > 0 else a2, a3, bd)
    h.add('Hair', b)
    # aura behind
    for key, sc, m, y in (('AuraA', 1.0, a1, 1.10), ('AuraB', .84, a2, 1.04)):
        left = [(0, -1.12), (-.62, -1.10), (-1.10, -.92), (-1.34, -.50), (-1.62, -.22), (-1.40, -.18), (-1.34, .10), (-1.44, .42), (-1.74, .74), (-1.42, .66), (-1.24, .86),
                (-1.20, 1.16), (-1.36, 1.56), (-1.02, 1.30), (-.80, 1.40), (-.66, 1.70), (-.72, 2.10), (-.42, 1.76), (-.20, 1.80), (-.04, 2.06)]
        right = [(.06, 2.42), (.22, 1.98), (.40, 1.74), (.60, 1.78), (.86, 2.06), (.82, 1.62), (.96, 1.36), (1.14, 1.30), (1.46, 1.46), (1.30, 1.08), (1.32, .78), (1.46, .56),
                 (1.80, .52), (1.50, .24), (1.40, -.02), (1.46, -.30), (1.68, -.44), (1.38, -.60), (1.12, -.94), (.62, -1.10)]
        b = h.new(key, (0, y, -.9), 0)
        b.poly([(x * sc, (z + .9) * sc - .9 + (.06 if sc < 1 else 0)) for x, z in left + right], .03, m, M.Translation((0, y, 0)), sub=4)
        h.add(key, b)
    mat('GloveSorcerer', '#0b4f86')
    h.arm(-1, (-1.20, -.60, -.20), (-.14, 0, -.20), pose='grip', cuff=a2)
    h.arm(1, (1.22, -.60, .10), (.16, 0, -.26), pose='cup', cuff=a2)
    g = V((1.24, -.72, .52))
    b = h.new('Orb', g, .016)
    b.sph(g, .21, a2, u=18, v=12)
    b.sph(g + V((0, -.10, 0)), .13, a3, u=14, v=10)
    b.torus(g, .33, .022, a3, rot(x=14, y=18), a=28, b=6)
    h.add('Orb', b, h.parts['ArmR'])
    g = V((-1.22, -.72, -.20))
    b = h.new('Rune', g)
    st, sd = mat('Stone', '#e4e9ee'), mat('StoneDark', '#6f7f92')
    T = M.Translation(g) @ rot(y=-14)
    b.poly([(-.10, -.34), (.10, -.34), (.15, .0), (.21, .42), (.12, .74), (-.08, .80), (-.20, .56), (-.15, .1)], .16, st, T)
    b.poly([(0, .64), (.09, .42), (.03, .42), (.08, .14), (-.08, .40), (-.02, .40), (-.07, .56)], .03, a2, T @ M.Translation((0, -.095, .02)))
    b.box(T @ V((0, 0, .0)), (.30, .20, .09), sd, T.to_3x3().to_4x4(), .02)
    h.add('Rune', b, h.parts['ArmL'])
    for i, p in enumerate(((-1.35, -.3, .95), (1.55, -.2, .95))):
        b = h.new('Bolt%d' % i, p, .016)
        b.poly([(-.02, .26), (.12, .26), (.04, .06), (.14, .06), (-.08, -.28), (-.01, -.04), (-.11, -.04)], .05, a3, M.Translation(V(p)) @ rot(y=20 - 40 * i))
        h.add('Bolt%d' % i, b)
    h.legs(mat('GloveSorcerer'), cuff=a2, dx=.36, y=-.1, kind='poulaine', trim=a3)
    return h


BUILD = dict({d: partial(default_die, d) for d in DICE}, Fighter=Fighter, Bard=Bard, Wizard=Wizard, Druid=Druid, Warlock=Warlock, Ranger=Ranger, Sorcerer=Sorcerer)
