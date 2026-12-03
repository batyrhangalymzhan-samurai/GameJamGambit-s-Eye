"""Pack the hero-choice page into one offline file: icons and small clips go inside as base64."""
import base64, glob, io, json, os
from PIL import Image
D = os.path.dirname(os.path.abspath(__file__))
PW = os.path.abspath(os.path.join(D, open(os.path.join(D, 'outdir.txt')).read().strip()))
N = ['D4', 'D6', 'D8', 'D10', 'D100', 'D12', 'D20', 'Fighter', 'Bard', 'Wizard', 'Druid', 'Warlock', 'Ranger', 'Sorcerer']
uri = lambda b, t: 'data:%s;base64,%s' % (t, base64.b64encode(b).decode())


def icon(n):
    im = Image.open(os.path.join(PW, 'Portraits', n + '.png'))
    x0, y0, x1, y1 = im.getbbox()
    k = max(x1 - x0, y1 - y0) // 2 + 8
    cx, cy = (x0 + x1) // 2, (y0 + y1) // 2
    b = io.BytesIO()
    im.crop((cx - k, cy - k, cx + k, cy + k)).resize((200, 200), Image.LANCZOS).save(b, 'PNG', optimize=True)
    return uri(b.getvalue(), 'image/png')


s = open(os.path.join(D, 'choose_template.html'), encoding='utf-8').read()
s = s.replace('{{ICONS}}', json.dumps({n: icon(n) for n in N}))
s = s.replace('{{CLIPS}}', json.dumps({os.path.basename(p)[:-4]: uri(open(p, 'rb').read(), 'video/mp4') for p in sorted(glob.glob(os.path.join(D, 'out', 'page', '*.mp4')))}))
open(os.path.join(PW, 'Choose_hero.html'), 'w', encoding='utf-8').write(s)
print('page MB', round(len(s) / 1e6, 1))
