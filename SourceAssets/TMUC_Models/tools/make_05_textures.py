"""Textures for 05_Ending_Outside: ground, concrete, site hoarding and two 360-degree dawn skies
(equirectangular, usable directly as a Unity panoramic skybox)."""
import math
import random
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from texlib import tileable_noise, sky, save_rgb

OUT = Path(__file__).resolve().parents[1] / 'output' / '05_Ending_Outside' / 'textures'
OUT.mkdir(parents=True, exist_ok=True)
BOLD = 'C:/Windows/Fonts/arialbd.ttf'
REG = 'C:/Windows/Fonts/arial.ttf'
rng = random.Random(55)


def font(size, bold=False):
    return ImageFont.truetype(BOLD if bold else REG, size)


def centered(d, box, text, f, fill):
    b = d.textbbox((0, 0), text, font=f)
    d.text((box[0] + (box[2] - box[0] - (b[2] - b[0])) / 2 - b[0],
            box[1] + (box[3] - box[1] - (b[3] - b[1])) / 2 - b[1]), text, font=f, fill=fill)


# ---- gravel / dirt ground (texture spans 2 m)
N = 1024
n1, n2 = tileable_noise(N, 64, 1), tileable_noise(N, 16, 2)
base = np.array((116, 108, 96), np.float32)
g = base[None, None] * (.8 + .3 * n1[..., None]) + (n2[..., None] - .5) * 30
img = Image.fromarray(np.clip(g, 0, 255).astype(np.uint8), 'RGB')
d = ImageDraw.Draw(img)
for _ in range(9000):                         # pebbles, wrapped so the tile is seamless
    x, y, s = rng.uniform(0, N), rng.uniform(0, N), rng.uniform(1.5, 6)
    c = rng.choice([(150, 144, 132), (92, 86, 78), (170, 164, 150), (128, 118, 104)])
    for ox in (-N, 0, N):
        for oy in (-N, 0, N):
            d.ellipse((x + ox - s, y + oy - s * .8, x + ox + s, y + oy + s * .8), fill=c)
img.filter(ImageFilter.GaussianBlur(.6)).save(OUT / 'T_Ground_Gravel.png')

# ---- broken concrete (texture spans 2 m)
n3, n4 = tileable_noise(N, 128, 3), tileable_noise(N, 8, 4)
c = np.array((168, 166, 160), np.float32)[None, None] * (.85 + .2 * n3[..., None]) + (n4[..., None] - .5) * 18
img = Image.fromarray(np.clip(c, 0, 255).astype(np.uint8), 'RGB')
d = ImageDraw.Draw(img)
for _ in range(14):                            # stains running down
    x = rng.uniform(0, N)
    for k in range(int(rng.uniform(80, 400))):
        d.line((x - 4, k, x + 4, k), fill=(132, 128, 118))
img.filter(ImageFilter.GaussianBlur(1.5)).save(OUT / 'T_Concrete.png')

# ---- site hoarding panel (2.4 m x 2.4 m)
im = Image.new('RGB', (1024, 1024), '#e8e6df')
d = ImageDraw.Draw(im)
d.rectangle((0, 0, 1024, 170), fill='#2f6f8f')
centered(d, (0, 0, 1024, 170), 'DEMOLITION SITE', font(104, True), '#ffffff')
centered(d, (0, 260, 1024, 360), 'Dawn Aquatic Center', font(76, True), '#28414d')
centered(d, (0, 360, 1024, 430), '1999 - 2026', font(56), '#56636a')
d.rectangle((140, 520, 884, 700), fill='#b33135')
centered(d, (140, 520, 884, 700), 'KEEP OUT', font(110, True), '#ffffff')
centered(d, (0, 760, 1024, 820), 'Thank you for twenty-seven years of swimming.', font(36), '#56636a')
for x in range(0, 1024, 128):                  # panel seams and grime
    d.line((x, 0, x, 1024), fill='#cfcbc0', width=4)
im = Image.composite(Image.new('RGB', im.size, (176, 168, 150)), im,
                     Image.fromarray((tileable_noise(1024, 64, 9) * 70).astype(np.uint8)).filter(ImageFilter.GaussianBlur(4)))
im.save(OUT / 'T_Hoarding.png')


# ---- 360-degree dawn skies (equirectangular, 4096 x 2048), sun low ahead-right of the door.
# Closed: pale grey-blue dawn, a thin warm line at the horizon.
save_rgb(sky((150, 164, 182), (214, 212, 206), (120, 96, 60), (120, 118, 112), (200, 202, 206))[0],
         OUT / 'T_Sky_Dawn_Grey.png')
# Bloom: rosy, iridescent dawn to match the overgrown lot.
save_rgb(sky((110, 128, 186), (246, 196, 186), (150, 100, 40), (150, 130, 128), (246, 214, 226), cloud_amt=.7)[0],
         OUT / 'T_Sky_Dawn_Rose.png')

print('TEXTURES_05_OK', OUT)
