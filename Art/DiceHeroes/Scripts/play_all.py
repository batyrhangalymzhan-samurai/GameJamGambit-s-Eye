"""Open DiceTransform_All.blend or DiceWalk_All.blend and play its scenes one after another.

blender ../Blender/DiceWalk_All.blend -P play_all.py      (Space = pause, scene list = choose a character)
"""
import bpy, sys

S = {'prev': 0, 'n': 0}
SHOT = sys.argv[sys.argv.index('--') + 1] if '--' in sys.argv else None


def view():
    w = bpy.context.window_manager.windows[0]
    a = max((a for a in w.screen.areas if a.type == 'VIEW_3D'), key=lambda a: a.width * a.height)
    return w, a, next(r for r in a.regions if r.type == 'WINDOW')


def camera_view(zoom=False):
    w, a, r = view()
    s = a.spaces.active
    s.shading.type = 'RENDERED'
    s.overlay.show_overlays = False
    s.region_3d.view_perspective = 'CAMERA'
    if zoom:
        with bpy.context.temp_override(window=w, area=a, region=r):
            bpy.ops.view3d.view_center_camera()


def play():
    w, a, r = view()
    with bpy.context.temp_override(window=w, area=a, region=r, scene=w.scene):
        bpy.ops.screen.animation_play()


def start():
    camera_view(True)
    bpy.context.window_manager.windows[0].scene.frame_set(1)
    play()
    bpy.app.timers.register(tick, first_interval=.2)


def tick():
    w = bpy.context.window_manager.windows[0]
    f = w.scene.frame_current
    if w.screen.is_animation_playing:
        if f < S['prev'] - 60:          # the clip has wrapped around: go to the next scene
            play()                      # stops the playback
            sc = sorted(bpy.data.scenes, key=lambda s: s.name)
            w.scene = sc[(sc.index(w.scene) + 1) % len(sc)]
            w.scene.frame_set(1)
            camera_view()
            play()
            S['n'] += 1
            print('NOW', w.scene.name, 'playing', w.screen.is_animation_playing, flush=True)
            f = 1
        S['prev'] = f
        if SHOT and S['n'] in (1, 5) and f > 100 and S.get('shot') != S['n']:
            S['shot'] = S['n']
            v, a, r = view()
            with bpy.context.temp_override(window=v, area=a, region=r):
                bpy.ops.screen.screenshot(filepath=SHOT % S['n'])
    return .1


bpy.app.timers.register(start, first_interval=1.5)
