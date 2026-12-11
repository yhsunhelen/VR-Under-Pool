"""Write the material table from build_pool_hall.py as JSON for the Unity scene builder.

Reads every mat('MAT_...', ...) call with a constant name and literal arguments, so Unity can rebuild
colour, roughness, metal, emission and alpha without trusting the FBX material conversion.
Usage: python tools/export_unity_materials.py <out.json>
"""
import ast, json, sys, os

SRC = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'build_pool_hall.py')
POS = ['name', 'color', 'rough', 'metal']
# Same defaults as mat() in build_pool_hall.py, written out so Unity's JsonUtility sees every field.
DEFAULTS = dict(color=(1, 1, 1), rough=.6, metal=0., size=1., strength=0., transmission=0., alpha=1.,
                emit_tex=False, film=0., vcol=False)
out = {}
for node in ast.walk(ast.parse(open(SRC, encoding='utf8').read())):
    if not (isinstance(node, ast.Call) and getattr(node.func, 'id', None) == 'mat'):
        continue
    if not (node.args and isinstance(node.args[0], ast.Constant)):
        continue
    d = dict(DEFAULTS)
    try:
        for k, a in zip(POS, node.args):
            d[k] = ast.literal_eval(a)
        for kw in node.keywords:
            d[kw.arg] = ast.literal_eval(kw.value)
    except ValueError:
        continue
    out[d.pop('name')] = d
json.dump({'materials': [dict(name=k, **v) for k, v in sorted(out.items())]}, open(sys.argv[1], 'w'), indent=1)
print(len(out), 'materials')
