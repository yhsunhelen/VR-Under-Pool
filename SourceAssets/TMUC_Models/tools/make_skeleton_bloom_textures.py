"""Textures for Skeleton Bloom v2 (Quest version of the seated skeleton).

T_SB_Palette.png      128 px opaque colour swatches; every solid mesh (bones, chair, slippers, moss) maps its
                      faces onto one swatch, so all solid parts share one material.
T_SB_PaletteEmit.png  same layout, black except the glowing sprout-tip swatch (URP emission map).
T_SB_Growth.png       1024 px alpha atlas for the plant cards: 4 x 2 cells of 256 x 512.
                        0 white daisy bunch    1 blue / lilac clusters   2 mixed small flowers   3 moss fringe
                        4 hanging strands      5 strands with buds       6-7 (512 x 512) wall branch fan
Usage: python tools/make_skeleton_bloom_textures.py
"""
import os, math, random
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, 'output', 'Skeleton_Bloom_v2', 'textures')
os.makedirs(OUT, exist_ok=True)

# ---------------------------------------------------------------- palette (8 x 8 cells of 16 px)
# Index -> sRGB colour. build_skeleton_bloom_v2.py uses the same indices (SW dict).
SWATCH = {
    0: (214, 205, 178), 1: (198, 188, 160), 2: (182, 172, 143),     # bone ivory, three tones
    3: (122, 110, 88),                                                # bone crevice
    4: (28, 24, 20),                                                  # cavity (eye sockets, nose)
    5: (226, 220, 198),                                               # teeth
    8: (112, 150, 170), 9: (92, 128, 150),                            # chair shell, chair shadow side
    10: (150, 160, 166),                                              # chair legs (worn metal)
    11: (96, 140, 172),                                               # slippers
    16: (70, 84, 34), 17: (96, 110, 44), 18: (128, 134, 58),          # moss greens
    19: (150, 140, 70), 20: (60, 70, 40),                             # mustard moss, dark moss
    21: (128, 140, 160), 22: (150, 136, 160),                         # lichen blue-grey, lichen lilac
    24: (120, 70, 58), 25: (196, 236, 196),                           # sprout stem (rust), sprout tip (glow)
}
EMIT = {25}

pal = Image.new('RGB', (128, 128), (255, 0, 255))
emi = Image.new('RGB', (128, 128), (0, 0, 0))
dp, de = ImageDraw.Draw(pal), ImageDraw.Draw(emi)
for i, c in SWATCH.items():
    x, y = (i % 8) * 16, (i // 8) * 16
    dp.rectangle([x, y, x + 15, y + 15], fill=c)
    if i in EMIT:
        de.rectangle([x, y, x + 15, y + 15], fill=c)
pal.save(os.path.join(OUT, 'T_SB_Palette.png'))
emi.save(os.path.join(OUT, 'T_SB_PaletteEmit.png'))

# ---------------------------------------------------------------- growth atlas, drawn at 2x then reduced
S = 2
W, H = 1024 * S, 1024 * S
atlas = Image.new('RGBA', (W, H), (0, 0, 0, 0))
d = ImageDraw.Draw(atlas)
rnd = random.Random(5)

STEM = [(78, 96, 44, 255), (96, 112, 52, 255), (62, 78, 38, 255)]
LEAF = [(92, 120, 60, 255), (110, 132, 70, 255), (74, 98, 50, 255)]


def cell(i):
    """Pixel box (x0, y0, w, h) of atlas cell i at drawing scale."""
    if i == 6:
        return 512 * S, 512 * S, 512 * S, 512 * S
    return (i % 4) * 256 * S, (i // 4) * 512 * S, 256 * S, 512 * S


def curve(p0, p1, bend, n=14):
    (x0, y0), (x1, y1) = p0, p1
    mx, my = (x0 + x1) / 2 + bend, (y0 + y1) / 2
    return [((1 - t) ** 2 * x0 + 2 * (1 - t) * t * mx + t * t * x1,
             (1 - t) ** 2 * y0 + 2 * (1 - t) * t * my + t * t * y1) for t in (k / n for k in range(n + 1))]


def leaf(x, y, ang, ln, col):
    pts = []
    for k in range(9):
        t = k / 8
        w = math.sin(t * math.pi) * ln * .28
        for sgn in ((1,) if k < 8 else ()):
            pass
        pts.append((t, w))
    poly = [(x + math.cos(ang) * t * ln - math.sin(ang) * w, y + math.sin(ang) * t * ln + math.cos(ang) * w) for t, w in pts]
    poly += [(x + math.cos(ang) * t * ln + math.sin(ang) * w, y + math.sin(ang) * t * ln - math.cos(ang) * w) for t, w in reversed(pts)]
    d.polygon(poly, fill=col)


def daisy(x, y, r, petal, centre, n=None):
    n = n or rnd.randint(8, 12)
    for k in range(n):
        a = k / n * 2 * math.pi + rnd.uniform(-.1, .1)
        px, py = x + math.cos(a) * r * .55, y + math.sin(a) * r * .55 * .8
        d.ellipse([px - r * .5, py - r * .22, px + r * .5, py + r * .22], fill=petal)
        # rotate by drawing a small polygon instead of an axis-aligned ellipse
        poly = [(x + math.cos(a + s) * r * f, y + math.sin(a + s) * r * f * .8) for s, f in ((-.18, .2), (0, 1.0), (.18, .2))]
        d.polygon(poly, fill=petal)
    d.ellipse([x - r * .3, y - r * .26, x + r * .3, y + r * .26], fill=centre)


def cluster(x, y, r, cols, n=14):
    """Hydrangea / lichen-like clump of tiny four-petal florets."""
    for _ in range(n):
        a, rr = rnd.uniform(0, 6.28), r * math.sqrt(rnd.random())
        fx, fy = x + math.cos(a) * rr, y + math.sin(a) * rr * .8
        c = rnd.choice(cols)
        s = r * rnd.uniform(.16, .26)
        for k in range(4):
            b = k * math.pi / 2 + a
            d.ellipse([fx + math.cos(b) * s * .6 - s * .5, fy + math.sin(b) * s * .6 - s * .5,
                       fx + math.cos(b) * s * .6 + s * .5, fy + math.sin(b) * s * .6 + s * .5], fill=c)
        d.ellipse([fx - s * .25, fy - s * .25, fx + s * .25, fy + s * .25], fill=(236, 226, 180, 255))


def stems_up(i, count, heads):
    x0, y0, w, h = cell(i)
    base_y = y0 + h - 4 * S
    for k in range(count):
        bx = x0 + w * (.3 + .4 * rnd.random())
        tx = x0 + w * (.08 + .84 * rnd.random())
        ty = y0 + h * rnd.uniform(.08, .55)
        pts = curve((bx, base_y), (tx, ty), rnd.uniform(-30, 30) * S)
        d.line(pts, fill=rnd.choice(STEM), width=int(rnd.uniform(2, 3.2) * S))
        for j in (5, 8, 11):
            if rnd.random() < .7:
                lx, ly = pts[j]
                leaf(lx, ly, rnd.uniform(-2.6, -.5), rnd.uniform(14, 26) * S, rnd.choice(LEAF))
        heads(tx, ty)
    # a few leaves at the base so the card's bottom edge reads as a tuft
    for _ in range(10):
        leaf(x0 + w * rnd.uniform(.2, .8), base_y, rnd.uniform(-2.8, -.3), rnd.uniform(20, 40) * S, rnd.choice(LEAF))


# 0: white daisies
stems_up(0, 13, lambda x, y: daisy(x, y, rnd.uniform(13, 19) * S, (238, 234, 220, 255), (214, 170, 52, 255)))
# 1: blue / lilac clusters
stems_up(1, 7, lambda x, y: cluster(x, y, rnd.uniform(26, 40) * S,
                                    [(132, 150, 184, 255), (150, 138, 178, 255), (178, 168, 200, 255), (112, 132, 168, 255)], 16))
# 2: mixed small yellow and white flowers
stems_up(2, 16, lambda x, y: daisy(x, y, rnd.uniform(8, 13) * S,
                                   rnd.choice([(232, 206, 92, 255), (238, 234, 220, 255), (200, 186, 220, 255)]), (190, 140, 40, 255), 6))

# 3: moss fringe: dense short tufts with a few pale lichen rosettes
x0, y0, w, h = cell(3)
for _ in range(260):
    bx, by = x0 + w * rnd.random(), y0 + h * rnd.uniform(.55, 1.0)
    ln = rnd.uniform(18, 60) * S
    ang = -math.pi / 2 + rnd.uniform(-.7, .7)
    d.line([(bx, by), (bx + math.cos(ang) * ln, by + math.sin(ang) * ln)],
           fill=rnd.choice([(70, 84, 34, 255), (96, 110, 44, 255), (128, 134, 58, 255), (150, 140, 70, 255)]), width=int(3 * S))
d.rectangle([x0, y0 + h * .88, x0 + w, y0 + h], fill=(70, 84, 34, 255))
for _ in range(9):
    cluster(x0 + w * rnd.random(), y0 + h * rnd.uniform(.7, .95), 22 * S, [(150, 160, 176, 255), (160, 150, 172, 255)], 8)


# 4 and 5: hanging strands, hung from the top edge
def strands(i, buds):
    x0, y0, w, h = cell(i)
    for k in range(18):
        sx = x0 + w * rnd.uniform(.05, .95)
        ln = h * rnd.uniform(.45, .98)
        pts = [(sx + math.sin(t * 5 + k) * 6 * S * t, y0 + t * ln) for t in (j / 20 for j in range(21))]
        d.line(pts, fill=rnd.choice(STEM), width=int(rnd.uniform(1.6, 2.6) * S))
        for j in range(3, 20, 3):
            lx, ly = pts[j]
            leaf(lx, ly, math.pi / 2 + rnd.uniform(-.9, .9), rnd.uniform(8, 14) * S, rnd.choice(LEAF))
        if buds and rnd.random() < .6:
            lx, ly = pts[-1]
            daisy(lx, ly, 7 * S, (236, 232, 216, 255), (200, 160, 50, 255), 6)
    d.rectangle([x0, y0, x0 + w, y0 + 10 * S], fill=(70, 84, 34, 255))     # moss band the strands hang from


strands(4, False)
strands(5, True)

# 6: wall fan: thin dark branches radiating from one point, dark plum flowers
x0, y0, w, h = cell(6)
cx, cy = x0 + w * .5, y0 + h * .62


def branch(x, y, ang, ln, depth):
    ex, ey = x + math.cos(ang) * ln, y + math.sin(ang) * ln
    pts = curve((x, y), (ex, ey), rnd.uniform(-12, 12) * S, 10)
    d.line(pts, fill=(84, 58, 52, 255), width=max(1, int((1.2 + depth * 1.3) * S)))
    if depth == 0:
        daisy(ex, ey, rnd.uniform(8, 11) * S, (70, 44, 62, 255), (40, 26, 36, 255), 6)
        return
    for _ in range(2):
        branch(ex, ey, ang + rnd.uniform(-.45, .45), ln * rnd.uniform(.6, .75), depth - 1)
    if rnd.random() < .25:
        daisy(ex, ey, 7 * S, (70, 44, 62, 255), (40, 26, 36, 255), 6)


for k in range(7):
    a = -math.pi * (.08 + .84 * k / 6) + rnd.uniform(-.08, .08)
    branch(cx, cy, a, h * rnd.uniform(.15, .19), 3)
branch(cx, cy, math.pi * .62, h * .2, 2)          # one drooping arm below the centre

atlas = atlas.resize((1024, 1024), Image.LANCZOS)
# Bleed colour into transparent texels so mipmaps do not get dark fringes.
rgb = atlas.convert('RGB')
alpha = atlas.getchannel('A')
grown = rgb.filter(ImageFilter.MaxFilter(5))
mask = alpha.point(lambda a: 255 if a > 8 else 0)
bled = Image.composite(rgb, grown, mask)
bled.putalpha(alpha)
bled.save(os.path.join(OUT, 'T_SB_Growth.png'))
print('textures ->', OUT)
