"""Two collections of scenes: DiceTransform_All.blend (7 transformations) and DiceWalk_All.blend (14 rolling characters)."""
import bpy, os
D = os.path.dirname(os.path.abspath(__file__))
PW = os.path.abspath(os.path.join(D, open(os.path.join(D, 'outdir.txt')).read().strip()))
ORDER = [('Fighter', 'Воин'), ('Bard', 'Бард'), ('Wizard', 'Волшебник'), ('Druid', 'Друид'),
         ('Warlock', 'Колдун'), ('Ranger', 'Следопыт'), ('Sorcerer', 'Чародей')]
DICE = [('D4', 'd4'), ('D6', 'd6'), ('D8', 'd8'), ('D10', 'd10'), ('D100', 'd%'), ('D12', 'd12'), ('D20', 'd20')]
kind = os.sys.argv[-1] if os.sys.argv[-1] in ('Transform', 'Walk') else 'Transform'
bpy.ops.wm.read_factory_settings(use_empty=True)
first = bpy.context.scene
for i, (c, ru) in enumerate(ORDER if kind == 'Transform' else DICE + ORDER, 1):
    with bpy.data.libraries.load(os.path.join(D, 'out', 'blend', '%s_%s.blend' % (kind, c))) as (src, dst):
        dst.scenes = src.scenes[:1]
    sc = dst.scenes[0]
    sc.name = '%02d %s' % (i, ru)
    sc.sync_mode = 'FRAME_DROP'
    sc.render.filepath = '//render_%s_' % c
    sc.frame_set(1)
    print('SCENE', sc.name, len(sc.objects), sc.frame_start, sc.frame_end, sc.camera.name)
bpy.context.window.scene = sorted(bpy.data.scenes, key=lambda s: (s == first, s.name))[0]
bpy.data.scenes.remove(first)
bpy.ops.outliner.orphans_purge(do_recursive=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(PW, 'Blender', 'Dice%s_All.blend' % kind), compress=True)
print('DONE showreel')
