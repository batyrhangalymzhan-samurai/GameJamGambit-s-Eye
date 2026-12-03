"""Living materials of the bodies. Everything is solid 3D noise in object space, so there are no seams and no UV map.
The motion is a walk on a circle through the noise: it never fades, never jumps and closes exactly after LIFE['period'] frames."""
import math

LIFE = dict(period=192, rate=.075)      # frames in one closed cycle, speed of the drift in noise units per second


def srgb(h):
    h = h.lstrip('#')
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple((x / 12.92 if x <= .04045 else ((x + .055) / 1.055) ** 2.4) for x in c)


class G:
    """Short names for shader nodes."""

    def __init__(s, t):
        s.t, s.N, s.L = t, t.nodes.new, t.links.new

    def put(s, sock, v):
        if hasattr(v, 'links'):
            s.L(v, sock)
        else:
            sock.default_value = v

    def m(s, op, *a, clamp=False):
        n = s.N('ShaderNodeMath')
        n.operation, n.use_clamp = op, clamp
        for k, v in zip(n.inputs, a):
            s.put(k, v)
        return n.outputs[0]

    def v(s, op, *a):
        n = s.N('ShaderNodeVectorMath')
        n.operation = op
        for k, v in zip(n.inputs, a):
            s.put(k, v)
        return n.outputs[0]

    def k(s, v, f):
        n = s.N('ShaderNodeVectorMath')
        n.operation = 'SCALE'
        s.put(n.inputs[0], v)
        s.put(n.inputs['Scale'], f)
        return n.outputs[0]

    def step(s, v, lo, hi, a=0.0, b=1.0):
        n = s.N('ShaderNodeMapRange')
        n.interpolation_type = 'SMOOTHSTEP'
        for nm, x in (('Value', v), ('From Min', lo), ('From Max', hi), ('To Min', a), ('To Max', b)):
            s.put(n.inputs[nm], x)
        return n.outputs['Result']

    def mix(s, f, a, b, kind='MIX'):
        n = s.N('ShaderNodeMixRGB')
        n.blend_type = kind
        for k, v in zip(n.inputs, (f, a, b)):
            s.put(k, v)
        return n.outputs[0]

    def noise(s, p, scale, detail=0.0, color=False):
        n = s.N('ShaderNodeTexNoise')
        s.L(p, n.inputs['Vector'])
        n.inputs['Scale'].default_value, n.inputs['Detail'].default_value = scale, detail
        return n.outputs['Color'] if color else n.outputs[0]

    def warp(s, p, scale, amount):
        return s.k(s.v('SUBTRACT', s.noise(p, scale, 0, True), (.5, .5, .5)), amount)

    def ramp(s, f, stops, kind='LINEAR'):
        r = s.N('ShaderNodeValToRGB')
        r.color_ramp.interpolation = kind
        e = r.color_ramp.elements
        while len(e) < len(stops):
            e.new(.5)
        for el, (p, c) in zip(e, stops):
            el.position, el.color = p, (*srgb(c), 1)
        s.L(f, r.inputs[0])
        return r.outputs[0]

    def base(s, seed):
        return s.v('ADD', s.N('ShaderNodeTexCoord').outputs['Object'], (seed * 3.7, seed * 1.3, seed * 2.1))

    def circle(s, k, turns=1, phase=0.0):
        """Closed walk through the noise. The radius follows from the speed, so every clip flows equally calmly."""
        r = k * LIFE['rate'] * LIFE['period'] / 30 / (2 * math.pi)
        c = s.N('ShaderNodeCombineXYZ')
        a = 'frame*%r+%r' % (2 * math.pi * turns / LIFE['period'], phase)
        for i, e in enumerate(('cos(%s)*%r', 'sin(%s)*%r', 'sin(%s)*%r')):
            d = c.inputs[i].driver_add('default_value').driver
            d.type, d.expression = 'SCRIPTED', e % (a, r if i < 2 else r * .4)
        return c.outputs[0]


def lava(t, seed, crust, melt, size=1.0, width=1.0, speed=1.0):
    """Plates of crust floating on glowing melt. crust: dark and light, melt: four colours from dull to white-hot.
    Returns (surface colour, glow colour, how much glow replaces the surface, bump height)."""
    g = G(t)
    P = g.base(seed)
    c1, c2 = g.circle(speed), g.circle(1.2 * speed, -1, 1.3)
    Q = g.v('ADD', g.v('ADD', P, g.warp(g.v('ADD', P, c1), 1.0 * size, .75 / size)), g.warp(g.v('ADD', P, c2), 2.6 * size, .20 / size))

    def vor(kind):
        n = g.N('ShaderNodeTexVoronoi')
        n.feature = kind
        g.L(Q, n.inputs['Vector'])
        n.inputs['Scale'].default_value = 1.45 * size
        return n
    if not width:                                        # only the crust
        grit = g.noise(P, 2.2 * size, 2)
        return g.mix(g.step(grit, .30, .70), (*srgb(crust[0]), 1), (*srgb(crust[1]), 1)), None, None, g.m('MULTIPLY', grit, .35)
    e = vor('DISTANCE_TO_EDGE').outputs['Distance']
    tint = g.N('ShaderNodeSeparateColor')
    g.L(vor('F1').outputs['Color'], tint.inputs[0])
    pool = g.step(g.noise(g.v('ADD', P, c2), .85 * size, 1), .46, .68)
    w = g.m('MULTIPLY', g.m('ADD', .055, g.m('MULTIPLY', pool, .17)), width)
    melted = g.step(e, g.m('MULTIPLY', w, .55), w, 1.0, 0.0)
    core = g.step(e, 0.0, g.m('MULTIPLY', w, .60), 1.0, 0.0)
    pulse = g.step(g.noise(g.v('ADD', P, g.k(c1, 1.8)), 1.5 * size, 1), .30, .70, .62, .95)
    halo = g.m('MULTIPLY', g.step(e, 0.0, g.m('ADD', w, .16), 1.0, 0.0), pulse)
    heat = g.m('MULTIPLY', g.m('ADD', .36, g.m('MULTIPLY', core, .56)), pulse)
    grit = g.noise(Q, 5.0 * size, 2)
    col = g.mix(g.m('ADD', g.m('MULTIPLY', tint.outputs[0], .7), g.m('MULTIPLY', g.step(grit, .35, .65), .3)), (*srgb(crust[0]), 1), (*srgb(crust[1]), 1))
    col = g.mix(g.m('MULTIPLY', halo, .85), col, (*srgb(melt[0]), 1))
    glow = g.ramp(heat, [(.18, melt[0]), (.42, melt[1]), (.70, melt[2]), (.96, melt[3])])
    h = g.m('ADD', g.step(e, g.m('MULTIPLY', w, .5), g.m('ADD', w, .16)), g.m('MULTIPLY', grit, .30))
    return col, glow, melted, h


def liquid(t, seed, cols, size=1.0, speed=1.0, line=.5, stars=0.0, star='#ffffff', depth=.35):
    """Swirling resin: folded noise with soft bands, thin bright currents and, if wanted, sparks that twinkle deep inside."""
    g = G(t)
    P = g.base(seed)
    c1, c2 = g.circle(speed), g.circle(speed, -1, 2.1)
    w1 = g.warp(g.v('ADD', P, c1), .95 * size, 1.9 / size)
    w2 = g.warp(g.v('ADD', g.v('ADD', P, w1), c2), 1.1 * size, 1.3 / size)
    n = g.noise(g.v('ADD', P, g.v('ADD', g.k(w1, .45), w2)), .95 * size, 1)
    f = g.step(n, .26, .74)
    k = len(cols) - 1
    col = g.ramp(f, [(.04 + .92 * i / k, c) for i, c in enumerate(cols)], 'EASE')
    a = g.m('ABSOLUTE', g.m('SUBTRACT', n, .57))
    cur = g.m('MULTIPLY', g.m('ADD', g.m('MULTIPLY', g.step(a, 0.0, .035, 1.0, 0.0), .45), g.step(a, 0.0, .011, 1.0, 0.0)), line)
    glow = g.mix(cur, (0, 0, 0, 1), (*srgb(cols[-1]), 1))
    if stars:
        vt = g.N('ShaderNodeVectorTransform')
        vt.vector_type, vt.convert_from, vt.convert_to = 'VECTOR', 'WORLD', 'OBJECT'
        g.L(g.N('ShaderNodeNewGeometry').outputs['Incoming'], vt.inputs[0])
        D = g.v('ADD', g.v('SUBTRACT', P, g.k(g.v('NORMALIZE', vt.outputs[0]), depth)), g.k(c1, .22))
        v = g.N('ShaderNodeTexVoronoi')
        g.L(D, v.inputs['Vector'])
        v.inputs['Scale'].default_value = 3.6
        sp = g.N('ShaderNodeSeparateColor')
        g.L(v.outputs['Color'], sp.inputs[0])
        val = g.N('ShaderNodeValue')
        d = val.outputs[0].driver_add('default_value').driver
        d.type, d.expression = 'SCRIPTED', 'frame*%r' % (2 * math.pi * 2 / LIFE['period'])
        tw = g.m('ADD', .55, g.m('MULTIPLY', g.m('SINE', g.m('ADD', val.outputs[0], g.m('MULTIPLY', sp.outputs[0], 6.2832))), .45))
        big = g.m('MULTIPLY', g.step(sp.outputs[1], .45, .95, .10, .26), tw)
        s_ = g.m('MULTIPLY', g.m('MULTIPLY', g.step(v.outputs['Distance'], g.m('MULTIPLY', big, .55), big, 1.0, 0.0), g.step(sp.outputs[1], .45, .50)), stars)
        glow = g.mix(s_, glow, (*srgb(star), 1), 'ADD')
    return col, glow, None, None


MAKE = dict(lava=lava, liquid=liquid)
