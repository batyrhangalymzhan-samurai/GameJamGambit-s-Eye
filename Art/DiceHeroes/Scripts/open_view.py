"""Show the scene through the camera with real colours as soon as the window is up."""
import bpy
def go():
    for w in bpy.context.window_manager.windows:
        for a in w.screen.areas:
            if a.type == 'VIEW_3D':
                s = a.spaces.active
                s.shading.type = 'RENDERED'
                s.overlay.show_overlays = False
                s.region_3d.view_perspective = 'CAMERA'
                with bpy.context.temp_override(window=w, area=a, region=next(r for r in a.regions if r.type == 'WINDOW')):
                    bpy.ops.view3d.view_center_camera()
    print('VIEW READY', bpy.data.filepath, len(bpy.data.objects), flush=True)
bpy.app.timers.register(go, first_interval=1.5)
