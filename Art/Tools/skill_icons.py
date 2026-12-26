"""White skill and trait icons for the game, drawn from docs/Skills_Design/data.js with headless Edge: Resources/Skills/icon_<name>.png (128 px) and the dock's bar_skills.png.
Run: python Art/Tools/skill_icons.py"""
import re, subprocess, tempfile, pathlib
from PIL import Image
R = pathlib.Path(__file__).resolve().parents[2]
EDGE = r'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
glyphs = dict(re.findall(r"^\s*(\w+):'(.*?)',?$", (R / 'docs/Skills_Design/data.js').read_text(encoding='utf-8').split('const T')[0], re.M))
book = (R / 'Assets/_Project/Scripts/Actors/EmployeeSystem/Growth/SkillBook.cs').read_text(encoding='utf-8')
traits = (R / 'Assets/_Project/Scripts/Actors/EmployeeSystem/Growth/TraitRules.cs').read_text(encoding='utf-8')
names = sorted(set(re.findall(r'S\("\w+", "[^"]+", "(\w+)"', book)) | set(re.findall(r'^        new\("(\w+)", "', traits, re.M)))
assert all(n in glyphs for n in names), [n for n in names if n not in glyphs]
glyphs['dock'] = ('<path d="M24 3 30 16l14 2-10 10 2 15-12-7-12 7 2-15L4 18l14-2z" style="fill:#f4c846;stroke:#fff;stroke-width:5"/><path d="M24 3 30 16l14 2-10 10 2 15-12-7-12 7 2-15L4 18l14-2z" style="fill:#f4c846;stroke:#1b2540;stroke-width:2"/>'
                  '<path d="M24 13 15 23h5v9h8v-9h5z" style="fill:#fff;stroke:#1b2540;stroke-width:2"/>')
sheet = names + ['dock']; W, H = 4096, 512 * -(-len(sheet) // 8)   # rows of eight: one long strip got too wide for the browser
html = ('<style>*{margin:0}body{width:%dpx;height:%dpx;background:transparent}svg{position:absolute;width:512px;height:512px;fill:none;stroke:#fff;stroke-width:3;stroke-linecap:round;stroke-linejoin:round;overflow:hidden}'
        '.f{fill:#fff;stroke-width:1.5}</style>' % (W, H)) + ''.join(f'<svg style="left:{i%8*512}px;top:{i//8*512}px" viewBox="0 0 48 48">{glyphs[n]}</svg>' for i, n in enumerate(sheet))
with tempfile.TemporaryDirectory() as d:
    p = pathlib.Path(d); (p / 'i.html').write_text(html, encoding='utf-8')
    subprocess.run([EDGE, '--headless', '--disable-gpu', '--hide-scrollbars', '--default-background-color=00000000', f'--user-data-dir={p/"u"}', f'--window-size={W},{H}',
                    f'--screenshot={p/"o.png"}', (p / 'i.html').as_uri()], check=True, capture_output=True, timeout=90)
    im = Image.open(p / 'o.png').convert('RGBA')
out = R / 'Assets/_Project/Resources/Skills'; out.mkdir(exist_ok=True)
for i, n in enumerate(sheet):
    g = im.crop((i % 8 * 512, i // 8 * 512, i % 8 * 512 + 512, i // 8 * 512 + 512)).resize((128, 128), Image.LANCZOS)
    if n == 'dock': g.save(R / 'Assets/_Project/Resources/UI/Icons/Hud/bar_skills.png')
    else: g.save(out / f'icon_{n}.png')
print(len(names), 'icons')
