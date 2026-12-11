"""Neutral "detail" colour maps for the ambientCG prop sets (plastic, painted metal, fabric).

Each <id>_1K-JPG_ColorN.jpg is the set's colour map turned grey and rescaled so its average is 0.92
(linear), keeping the grain, scratches and grime. build_pool_hall.mat(..., pbr=<id>) multiplies it by the
material's own colour, so one texture serves the blue chair, the yellow duck and the white towel alike,
and the colour stays at or below 1 for Unity's material tint.
Run: python tools/make_pbr_detail.py   (after the sets are extracted into third_party/ambientcg/<id>/extracted)
"""
from pathlib import Path
import numpy as np
from PIL import Image

ACG = Path(__file__).resolve().parents[1] / 'third_party' / 'ambientcg'
# Contrast kept per set: the worn plastic and the painted steel are blotchy photos, so only a trace of
# their grime stays in the colour (their roughness and normal maps carry the rest).
DETAIL_SETS = {'Plastic018B': .3, 'Plastic010': 1., 'Metal016': .18, 'Fabric019': 1.}
TARGET = .92

for a, k in DETAIL_SETS.items():
    src = ACG / a / 'extracted' / (a + '_1K-JPG_Color.jpg')
    x = (np.asarray(Image.open(src).convert('L'), np.float32) / 255) ** 2.2        # linear grey
    x = x.mean() + (x - x.mean()) * k
    x = np.clip(x * (TARGET / x.mean()), 0, 1)
    Image.fromarray((x ** (1 / 2.2) * 255).round().astype(np.uint8)).save(src.with_name(a + '_1K-JPG_ColorN.jpg'), quality=92)
    print('DETAIL', a, round(float(x.mean()), 3))
