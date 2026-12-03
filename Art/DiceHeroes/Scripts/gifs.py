"""GIF previews for the GitHub page: every second frame, 480x270."""
from PIL import Image
import glob, os, sys
src, dst = 'out', sys.argv[1]
CLS = ['Fighter', 'Bard', 'Wizard', 'Druid', 'Warlock', 'Ranger', 'Sorcerer']
for kind, c in [('frames', c) for c in CLS] + [('walk', c) for c in ['D4', 'D6', 'D8', 'D10', 'D100', 'D12', 'D20'] + CLS]:
    W = 480 if kind == 'frames' else 400
    fs = [Image.open(p).convert('RGB').resize((W, W * 9 // 16), Image.LANCZOS) for p in sorted(glob.glob(os.path.join(src, kind, c, '*.png')))[:192:2]]
    # one shared palette keeps the flat background from flickering
    m = Image.new('RGB', (W * 4, W * 9 // 16 * 3))
    for i, k in enumerate((0, 8, 12, 18, 20, 22, 25, 30, 34, 40, 50, 66)):
        m.paste(fs[k], (i % 4 * W, i // 4 * (W * 9 // 16)))
    pal = m.quantize(255, method=Image.Quantize.MEDIANCUT)
    q = [f.quantize(palette=pal, dither=Image.Dither.NONE) for f in fs]
    p = os.path.join(dst, ('Transform_' if kind == 'frames' else 'Walk_') + c + '.gif')
    q[0].save(p, save_all=True, append_images=q[1:], duration=70, loop=0, optimize=False, disposal=1)
    g = Image.open(p)
    print(c, g.n_frames, 'frames', round(os.path.getsize(p) / 1e6, 2), 'MB')
