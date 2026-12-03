"""Close-up knight for Intro. Blender -b -P Art/Scripts/SM_Knight_Hero.py"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.realpath(__file__)))
import horse_art as H

NAME = "SM_Knight_Hero"
BODY, GOLD = "Knight_Body", "Knight_Accent"
tau = math.tau


def spline(points, t):
    i = min(int(t), len(points) - 2)
    u = t - i
    return tuple(b + .5*u*((c-a) + u*((2*a-5*b+4*c-d) + u*(3*b-a-3*c+d)))
                 for a, b, c, d in zip(points[max(i-1, 0)], points[i], points[i+1],
                                       points[min(i+2, len(points)-1)]))


def bump(x, radius):
    return math.exp(-(x / radius)**2)


def loft(mesh, point, sections, sides, role=BODY, stripe=False):
    rings = [[mesh.vert(point(i/sections, j*tau/sides)) for j in range(sides)]
             for i in range(sections + 1)]
    mesh.face(rings[0][::-1], role)
    for a, b in zip(rings, rings[1:]):
        for j in range(sides):
            k = (j+1) % sides
            color = GOLD if stripe and j in (0, sides-1) else role
            mesh.face((a[j], a[k], b[k], b[j]), color)
    mesh.face(rings[-1], role)


# A continuous sweep from the breast to the nose. Each station specifies the
# dorsal and ventral contours in (forward, height), then the lateral radius.
# Blender -Y becomes Unity +Z.
CONTOURS = [
    (-.202,.255, .205,.255,.162), (-.230,.345, .224,.345,.173),
    (-.261,.486, .179,.468,.148), (-.264,.624, .113,.573,.125),
    (-.237,.764, .074,.668,.108), (-.175,.927, .068,.729,.094),
    (-.074,1.043, .086,.755,.104), (.024,1.101, .116,.745,.132),
    (.122,1.085, .154,.727,.141), (.195,1.042, .205,.727,.128),
    (.252,.991, .249,.740,.104), (.307,.934, .285,.730,.085),
    (.373,.870, .323,.700,.079), (.433,.825, .360,.665,.093),
    (.465,.780, .396,.654,.098), (.471,.746, .426,.663,.084),
    (.459,.708, .444,.683,.037), (.453,.695, .450,.690,.007)
]


def skin(t, angle):
    back, high, front, low, width = spline(CONTOURS, t)
    a = abs(math.remainder(angle, tau))
    v = .5 - .5*math.cos(angle)
    # Shoulder, jaw and facial ridge. Cut hollows around the eye and nostril.
    width += .012*bump(t-3,2)*bump(a-(1.85-.16*t),.23)
    width += .024*bump(t-8.35,1.1)*bump(a-1.97,.52)
    width += .011*bump(t-10.6,1.35)*bump(a-1.45,.15)
    socket = math.hypot((t-9.38)/.54, (a-1.04)/.21)
    width += .014*bump(socket-1,.29) - .012*bump(socket,.74)
    nose = math.hypot((t-13.92)/.72, (a-1.03)/.34)
    width += .012*bump(nose-1,.28) - .037*bump(nose,.70)
    # Separate the lip pads with an engraved line, running out at the chin.
    width -= .018*H.smoothstep(11.6,13,t)*(1-H.smoothstep(15.7,17,t))*bump(a-2.16,.105)
    return Vector((width*math.sin(angle), -(back+(front-back)*v), high+(low-high)*v))


def eye(side, u, a):
    # Almond-shaped gilt inlay following the slope of the eye socket.
    w = math.sin(math.pi*(.006+.988*u))
    p = skin(9.38 + .85*(u-.5), side*(1.04 + .132*w*math.cos(a)))
    p.x += side*w*(.008 + .012*math.sin(a))
    return p


def ear(side, t, a):
    # Tapered leaf with a deep, forward-facing concha.
    w = .002 + .041*math.sin(math.pi*(.23+.77*t))**.85
    x = .058 + .036*t + w*math.sin(a)
    forward = -.006 + .021*t + .65*w*math.cos(a)
    forward -= .83*w*bump(math.remainder(a,tau),.67)*math.sin(math.pi*t)
    return (side*x, -forward, 1.028+.212*t)


def mane(t, a):
    # Seven fluted waves wrap around the crest. Shear each groove down and
    # back at the spine, sweeping it forward into the neck at the shoulders.
    edge = .5+.5*math.cos(a)
    station = .55 + 6.75*t + 1.52*(1-edge)*math.sin(math.pi*t)
    back, high, front, low, _ = spline(CONTOURS, station)
    normal = Vector((back-front, high-low)).normalized()
    taper = .19 + .81*math.sin(math.pi*(.025+.95*t))**.54
    cut = (.5+.5*math.cos(tau*7*t))**5
    depth = (-.108 + edge*(.218-.035*cut))*taper
    breadth = (.116-.020*cut)*taper
    return (breadth*math.sin(a), -(back+normal.x*depth), high+normal.y*depth)


def pedestal(mesh):
    # Turned ogee, two narrow metal fillets and a raised upper collar.
    profile = [
        (0,0),(.311,0),(.325,.003),(.334,.012),(.336,.023),
        (.334,.030),(.330,.034),(.330,.041),(.337,.046),(.341,.057),
        (.341,.069),(.337,.082),(.326,.093),(.306,.101),(.286,.104),
        (.279,.110),(.277,.120),(.267,.126),(.254,.133),(.227,.157),
        (.209,.185),(.204,.205),(.205,.217),(.219,.224),(.238,.227),
        (.246,.231),(.248,.236),(.247,.244),(.242,.248),(.239,.250),
        (.241,.256),(.245,.262),(.243,.274),(.235,.282),(.220,.285),(0,.285)]
    bands = [GOLD if i in (6,25,26,27) else BODY for i in range(len(profile)-1)]
    H.add_lathe(mesh, profile, 72, bands)


def sculpt(coll, root):
    mesh = H.MeshBuilder()
    pedestal(mesh)
    # Concentrate rings at the eyes and muzzle.
    stations = [i/3 for i in range(24)] + [8+i/6 for i in range(55)]
    loft(mesh, lambda u,a: skin(stations[round(u*(len(stations)-1))],a),
         len(stations)-1, 72)
    loft(mesh, mane, 84, 32, stripe=True)
    for side in (-1, 1):
        loft(mesh, lambda u,a: ear(side,u,a), 14, 20)
        loft(mesh, lambda u,a: eye(side,u,a), 12, 14, GOLD)
    body = mesh.build(NAME+"_Body", coll, root, smooth=True)
    bm = bmesh.new()
    bm.from_mesh(body.data)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(body.data)
    bm.free()
    H.bake_ao(body, distance=.14, samples=64, strength=1.12)
    return body


def animate(body):
    # Contact is frame 24. Only local shape changes, preserving volume.
    stretch = [(0,1), (5,.868), (7,.945), (11,1.128), (17,1.065),
               (22,1.038), (24,1), (27,.837), (31,1.049), (34,.993), (36,1)]
    H.key_scale(body, [(f,(1/math.sqrt(z),1/math.sqrt(z),z),'BEZIER')
                       for f,z in stretch], "A_Knight_Hop")
    hop = body.animation_data.action
    hop.use_fake_user = True
    body.animation_data.action = None
    rock = [(0,0), (8,1.65), (19,-.95), (30,.42), (39,-.12), (48,0)]
    H.key_rotation(body, 1, [(f,deg,'BEZIER') for f,deg in rock], "A_Knight_Settle")
    body.animation_data.action.use_fake_user = True
    body.animation_data.action = hop
    body.animation_data.action_slot = hop.slots[0]
    bpy.context.scene.frame_end = 48
    bpy.context.scene.frame_set(0)


def main():
    opt = H.options()
    sc = H.reset_scene(NAME, opt.theme, fps=60)
    coll = H.collection("Export")
    root = bpy.data.objects.new(NAME,None)
    coll.objects.link(root)
    body = sculpt(coll,root)
    H.report(NAME, [body], (15000,25000))
    animate(body)
    if opt.export:
        H.export_fbx([root],NAME+".fbx",animated=True,all_actions=True)
    if opt.render or opt.save:
        rig = H.preview_rig(opt.theme)
        rig.cam.data.lens = 112
        rig.key.data.angle = math.radians(18)
        rig.fill.data.energy = 1.1
        rig.fill.data.angle = math.radians(22)
        floor = H.material("PreviewGround")
        floor.node_tree.nodes.get("Principled BSDF").inputs["Base Color"].default_value = (.017,.027,.046,1)
        sc.view_settings.view_transform = 'AgX'
        panels = [dict(objs=[body], yaw=yaw, elev=13, res=(900,1240), margin=1.11)
                  for yaw in (-36,-90,-139)]
        if opt.render:
            H.render_panels(rig,panels,H.preview_path(NAME),gap=3)
        H.frame_camera(rig,[body],(900,1240),yaw=-139,elev=13,margin=1.11)
    if opt.save:
        H.save_blend(NAME)


if __name__ == "__main__":
    main()
