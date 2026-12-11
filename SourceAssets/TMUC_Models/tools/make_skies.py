"""Per-level skies (360-degree, equirectangular 4096 x 2048) and the silhouette strips seen through the
high windows. Each level's files go into that level's texture folder.

    level 1  T_Sky_L1_Dusk          blue hour at 21:50, the sun just set behind the window wall
             T_WindowSilhouettes_L1 an ordinary treeline and rooftops
    level 2  T_Sky_L2_Day           a still frame for the preview; in Unity the sky races through day and
                                    night (unity/Scripts/SkyTimeLapse.cs)
             T_WindowSilhouettes_L2 the same trees, bare and beginning to fork
    level 3  T_Sky_L3_Underwater    a deep teal night with caustic light rippling across the top, as if the
                                    world outside had sunk too
             T_WindowSilhouettes_L3 huge branching coral where the trees were

In Blender's equirect mapping the window wall (+X) is at u = 0 / 1, so the after-glow sits there.
"""
import math
import random
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from texlib import sky, save_rgb

ROOT = Path(__file__).resolve().parents[1] / 'output'
DIRS = {1: ROOT / '01_Pool_Normal' / 'textures', 2: ROOT / '02_Pool_Empty' / 'textures',
        3: ROOT / '03_Pool_Inverted' / 'textures'}


def stars(col, elev, n, seed, colour, min_elev=.15):
    r = np.random.default_rng(seed)
    Hh, W = col.shape[:2]
    for _ in range(n):
        x, y = r.integers(0, W), r.integers(0, Hh // 2)
        if elev[y, 0] > min_elev:
            b = r.uniform(.3, 1.)
            col[y, x] = col[y, x] * (1 - b) + np.array(colour) * b
            if b > .85 and 0 < x < W - 1:
                col[y, x - 1:x + 2] = col[y, x - 1:x + 2] * .6 + np.array(colour) * .4
    return col


# ---- level 1: blue hour
col, elev, ang = sky((26, 38, 82), (118, 98, 132), (190, 100, 46), (28, 30, 40), (64, 66, 96),
                     u_sun=.985, sun_el=-5, cloud_amt=.45, seed=11)
save_rgb(stars(col, elev, 1400, 1, (210, 220, 255), .45), DIRS[1] / 'T_Sky_L1_Dusk.png')

# ---- level 2: a still, overcast late afternoon (the time-lapse runs in Unity)
col, elev, ang = sky((122, 140, 168), (204, 204, 200), (110, 92, 60), (110, 110, 106), (214, 214, 212),
                     u_sun=.03, sun_el=24, cloud_amt=.85, seed=12)
save_rgb(col, DIRS[2] / 'T_Sky_L2_Day.png')

# ---- level 3: underwater night, caustics rippling across the top of the sky
col, elev, ang = sky((6, 32, 42), (22, 74, 84), (24, 70, 70), (5, 16, 20), (30, 84, 92),
                     u_sun=.5, sun_el=-30, cloud_amt=.3, seed=13)
Hh, W = col.shape[:2]
ca = Image.open(DIRS[3] / 'T_Caustics_L3.png').split()[3].resize((1024, 1024), Image.BICUBIC)
tiled = Image.new('L', (W, Hh // 2))
for x in range(0, W, 1024):
    for y in range(0, Hh // 2, 1024):
        tiled.paste(ca, (x, y))
c = np.asarray(tiled, np.float32) / 255
c = np.vstack([c, np.zeros((Hh - Hh // 2, W), np.float32)])
w_ = np.clip(np.sin(np.maximum(elev, 0)), 0, 1) ** 1.4                    # strongest overhead
col = col + c[..., None] * w_[..., None] * np.array((120, 220, 210))[None, None] * .8
save_rgb(stars(col, elev, 900, 3, (180, 255, 240), .2), DIRS[3] / 'T_Sky_L3_Underwater.png')


# ---- window silhouettes: 2048 x 1024 RGBA strips, tile horizontally (one repeat = 24 m wide x 12 m tall)
SW, SH = 2048, 1024


def wrapped(draw_fn):
    """Draw at x and x +/- SW so shapes crossing the edge wrap and the strip tiles."""
    def go(*a, **k):
        for ox in (-SW, 0, SW):
            draw_fn(ox, *a, **k)
    return go


def silhouette(path, kind, tint, tip=None, seed=0):
    rr = random.Random(seed)
    im = Image.new('RGBA', (SW, SH), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    fill = tint + (255,)
    d.rectangle((0, SH - 30, SW, SH), fill=fill)                           # ground line

    @wrapped
    def blob(ox, x, y, rad):
        d.ellipse((ox + x - rad, y - rad, ox + x + rad, y + rad), fill=fill)

    @wrapped
    def line(ox, x0, y0, x1, y1, w):
        d.line((ox + x0, y0, ox + x1, y1), fill=fill, width=max(1, int(w)))

    @wrapped
    def rect(ox, x0, y0, x1, y1):
        d.rectangle((ox + x0, y0, ox + x1, y1), fill=fill)

    def branch(x, y, a, length, w, depth, leaves):
        x1, y1 = x + math.cos(a) * length, y - math.sin(a) * length
        line(x, y, x1, y1, w)
        if depth == 0:
            if leaves == 'crown':
                for _ in range(3):
                    blob(x1 + rr.uniform(-20, 20), y1 + rr.uniform(-20, 20), rr.uniform(18, 34))
            elif leaves == 'bulb' and tip:
                @wrapped
                def bulb(ox, bx, by, br):
                    d.ellipse((ox + bx - br, by - br, ox + bx + br, by + br), fill=tip + (255,))
                bulb(x1, y1, rr.uniform(6, 14))
            return
        for _ in range(rr.choice((2, 2, 3))):
            branch(x1, y1, a + rr.uniform(-.6, .6), length * rr.uniform(.6, .8), w * .66, depth - 1, leaves)

    if kind in ('trees', 'bare'):
        x = 0.
        while x < SW:                                                       # rooftops between the trees
            if rr.random() < .35:
                w, h = rr.uniform(160, 380), rr.uniform(160, 380)
                rect(x, SH - 30 - h, x + w, SH)
                if rr.random() < .6:
                    rect(x + w * .2, SH - 30 - h - 50, x + w * .2 + 50, SH - 30 - h)  # water tank
                line(x + w * .7, SH - 30 - h, x + w * .7, SH - 30 - h - rr.uniform(60, 140), 4)  # antenna
                x += w + rr.uniform(20, 80)
            else:
                h = rr.uniform(340, 720)
                if kind == 'trees':
                    line(x, SH - 30, x, SH - h * .55, 16)
                    for _ in range(rr.randint(8, 13)):                      # full crown
                        blob(x + rr.gauss(0, 60), SH - h + rr.gauss(0, 70) + 60, rr.uniform(40, 95))
                else:
                    branch(x, SH - 30, math.pi / 2 + rr.uniform(-.1, .1), h * .42, 18, 4,
                           'crown' if rr.random() < .3 else None)          # bare, forking, a few last leaves
                x += rr.uniform(110, 220)
    else:                                                                   # coral: branching forms with bulbs
        x = 0.
        while x < SW:
            h = rr.uniform(500, 900)
            for _ in range(rr.randint(2, 4)):
                branch(x + rr.uniform(-30, 30), SH - 30, math.pi / 2 + rr.uniform(-.5, .5), h * .32, 34, 5, 'bulb')
            if rr.random() < .4:                                            # a fan coral
                for k in range(14):
                    a = math.pi * (.15 + .7 * k / 13)
                    line(x + 160, SH - 30, x + 160 + math.cos(a) * h * .5, SH - 30 - math.sin(a) * h * .5, 8)
                    blob(x + 160 + math.cos(a) * h * .5, SH - 30 - math.sin(a) * h * .5, 12)
            x += rr.uniform(200, 340)
    im.filter(ImageFilter.GaussianBlur(.8)).save(path)


silhouette(DIRS[1] / 'T_WindowSilhouettes_L1.png', 'trees', (16, 20, 38), seed=21)
silhouette(DIRS[2] / 'T_WindowSilhouettes_L2.png', 'bare', (50, 54, 60), seed=21)          # same seed: same trees
silhouette(DIRS[3] / 'T_WindowSilhouettes_L3.png', 'coral', (8, 40, 46), tip=(70, 190, 180), seed=23)
print('SKIES_OK')
