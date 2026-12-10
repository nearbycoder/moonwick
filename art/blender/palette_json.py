"""Writes every palette entry (common.py + pal_*.py) to game/Assets/Art/palette.json for Unity's Palette importer.
Run with plain python3 (no Blender needed): python3 art/blender/palette_json.py"""
import ast, glob, json, os
here = os.path.dirname(os.path.abspath(__file__)); root = os.path.abspath(os.path.join(here, '..', '..'))
src = open(os.path.join(here, 'common.py')).read()
start = src.index('PALETTE = {'); end = src.index('\n}\n', start) + 2
pal = ast.literal_eval(src[start + len('PALETTE = '):end])
for f in sorted(glob.glob(os.path.join(here, 'pal_*.py'))):
    tree = ast.parse(open(f).read())
    for node in tree.body:
        if isinstance(node, ast.Assign) and getattr(node.targets[0], 'id', '') == 'PAL':
            pal.update(ast.literal_eval(node.value))
items = [dict(name=k, hex=v[0], metal=v[1], smooth=v[2], emit=v[3]) for k, v in sorted(pal.items())]
out = os.path.join(root, 'game', 'Assets', 'Art', 'palette.json')
json.dump({'items': items}, open(out, 'w'), indent=0)
print(f'palette.json: {len(items)} materials')
