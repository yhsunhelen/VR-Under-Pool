"""Textures for the lichen-covered stone child (tools/build_statue_bloom.py), level 3, chair 2.

T_ST_Swatch.png      256 px, 4 x 4 flat swatches (hollow, moss greens, lichen, sprout, glow, stone greys)
                     for the moss cushions, the stone goggles and the glowing sprout.
T_ST_SwatchEmit.png  black except the glow swatch.
T_ST_Growth.png      the Skeleton Bloom v2 plant atlas under a level-unique name.
The stone itself (marble, lichen islands, breaks, AO) is baked by build_statue_bloom.py into
T_ST_StoneBake.png.
Run: python tools/make_statue_textures.py   (after tools/make_skeleton_bloom_textures.py)
"""
import shutil
from pathlib import Path
import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
OUT = ROOT / 'output' / 'Statue_Bloom_v1' / 'textures'
OUT.mkdir(parents=True, exist_ok=True)

# Index = swatch number used by the build script (row-major, top row first).
SW = [(22, 21, 19), (40, 42, 34), (56, 76, 38), (84, 106, 50), (118, 136, 68), (148, 148, 70),
      (150, 76, 46), (190, 154, 62), (108, 168, 90), (230, 250, 205), (72, 70, 64), (98, 92, 82),
      (64, 60, 52), (130, 120, 104), (186, 146, 146), (96, 116, 142)]
S = 64
sw = np.zeros((4 * S, 4 * S, 3), np.uint8); emit = np.zeros_like(sw)
for k, c in enumerate(SW):
    x, y = (k % 4) * S, (k // 4) * S
    sw[y:y + S, x:x + S] = c
    if k == 9:
        emit[y:y + S, x:x + S] = (217, 255, 191)
Image.fromarray(sw).save(OUT / 'T_ST_Swatch.png')
Image.fromarray(emit).save(OUT / 'T_ST_SwatchEmit.png')
shutil.copyfile(ROOT / 'output' / 'Skeleton_Bloom_v2' / 'textures' / 'T_SB_Growth.png', OUT / 'T_ST_Growth.png')
for old in ('T_ST_Stone.png', 'T_ST_StoneEmit.png'):          # earlier layout, no longer used
    (OUT / old).unlink(missing_ok=True)
print('STATUE_TEXTURES', OUT)
