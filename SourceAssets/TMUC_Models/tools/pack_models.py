"""Pack every model the game uses into one zip, keeping the repo layout so the .blend files still find
their textures (output/<scene>/textures and third_party/...).
Included: the five scene folders (.fbx, .blend, manifests, 导入说明.md, textures/), the used third-party
texture maps with their CREDITS.md, the Unity scripts (unity/), the generator scripts (tools/*.py) and
CLAUDE.md. Left out: preview renders, logs, .glb backups, the *_Muted alternates, earlier prototypes.
Run: python tools/pack_models.py   -> TMUC_Models_<date>.zip in the repo root
"""
import datetime, os, zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SCENES = ['01_Pool_Normal', '02_Pool_Empty', '03_Pool_Inverted', '04_Corridor', '05_Ending_Outside']
KEEP_EXT = {'.fbx', '.blend', '.json', '.md', '.png', '.jpg'}
out = os.path.join(ROOT, 'TMUC_Models_%s.zip' % datetime.date.today().isoformat())
files = []
for sc in SCENES:
    base = os.path.join(ROOT, 'output', sc)
    for dp, _, fns in os.walk(base):
        in_tex = os.path.relpath(dp, base).split(os.sep)[0] == 'textures'
        for fn in fns:
            ext = os.path.splitext(fn)[1].lower()
            if ext not in KEEP_EXT or (ext == '.png' and not in_tex):     # previews live next to the models
                continue
            files.append(os.path.join(dp, fn))
for dp, _, fns in os.walk(os.path.join(ROOT, 'third_party')):
    for fn in fns:
        if fn == 'CREDITS.md' or (fn.lower().endswith('.jpg') and 'skeleton_a' not in dp):
            files.append(os.path.join(dp, fn))
for dp, _, fns in os.walk(os.path.join(ROOT, 'unity')):
    files += [os.path.join(dp, fn) for fn in fns]
files += [os.path.join(ROOT, 'tools', fn) for fn in os.listdir(os.path.join(ROOT, 'tools')) if fn.endswith('.py')]
files.append(os.path.join(ROOT, 'CLAUDE.md'))
with zipfile.ZipFile(out, 'w', zipfile.ZIP_DEFLATED, compresslevel=6) as z:
    for f in sorted(set(files)):
        rel = os.path.relpath(f, ROOT)
        comp = zipfile.ZIP_STORED if f.lower().endswith(('.jpg', '.png')) else zipfile.ZIP_DEFLATED
        z.write(f, os.path.join('TMUC_Models', rel), compress_type=comp)
print('PACKED', out, len(set(files)), 'files', round(os.path.getsize(out) / 1e6, 1), 'MB')
