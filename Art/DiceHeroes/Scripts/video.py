"""PNG frames -> mp4: every clip, two long reels and small copies for the hero-choice page (out/page)."""
import bpy, os, glob
D = os.path.dirname(os.path.abspath(__file__))
PW = os.path.abspath(os.path.join(D, open(os.path.join(D, 'outdir.txt')).read().strip()))
CLS = ['Fighter', 'Bard', 'Wizard', 'Druid', 'Warlock', 'Ranger', 'Sorcerer']
DICE = ['D4', 'D6', 'D8', 'D10', 'D100', 'D12', 'D20']


def make(out, seqs, pct=100, crf='HIGH'):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.fps = 30
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = 1280, 720, pct
    sc.view_settings.view_transform = 'Standard'
    se = sc.sequence_editor_create()
    f = 1
    for k, files in enumerate(seqs):
        st = se.strips.new_image('s%d' % k, files[0], channel=1, frame_start=f)
        for p in files[1:]:
            st.elements.append(os.path.basename(p))
        f += len(files)
    sc.frame_start, sc.frame_end = 1, f - 1
    im = sc.render.image_settings
    im.media_type = 'VIDEO'
    im.file_format = 'FFMPEG'
    ff = sc.render.ffmpeg
    ff.format, ff.codec, ff.constant_rate_factor, ff.gopsize = 'MPEG4', 'H264', crf, 12 if pct == 100 else 24
    sc.render.filepath = out
    bpy.ops.render.render(animation=True)
    print('VIDEO', os.path.basename(out), f - 1, round(os.path.getsize(out) / 1e6, 2), 'MB')


fr = lambda kind, c: sorted(glob.glob(os.path.join(D, 'out', kind, c, '*.png')))
clips = [('Transform_' + c, fr('frames', c)) for c in CLS] + [('Walk_' + c, fr('walk', c)) for c in DICE + CLS]
os.makedirs(os.path.join(D, 'out', 'page'), exist_ok=True)
for n, f in clips:
    make(os.path.join(PW, 'Video', n + '.mp4'), [f])
    make(os.path.join(D, 'out', 'page', n + '.mp4'), [f], 70, 'MEDIUM')
make(os.path.join(PW, 'Video', 'All_transformations.mp4'), [f for n, f in clips if n[0] == 'T'])
make(os.path.join(PW, 'Video', 'All_walks.mp4'), [f for n, f in clips if n[0] == 'W'])
