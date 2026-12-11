"""Textures unique to 03_Pool_Inverted. Mold and wall streaks are reused from level 2, tiles from level 1.
Names are distinct from the other levels so Unity never remaps one level's material onto another."""
import math
import random
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = Path(__file__).resolve().parents[1] / 'output'
OUT = ROOT / '03_Pool_Inverted' / 'textures'
OUT.mkdir(parents=True, exist_ok=True)
BOLD = 'C:/Windows/Fonts/arialbd.ttf'
REG = 'C:/Windows/Fonts/arial.ttf'
rng = random.Random(3)

# Level-3 colours: the saturated reef palette used by the growth in build_pool_hall.py.
# Level-3 colours, after the lichen wall in Annihilation: colour lives in patches, rich but not neon
# (teal-grey, mustard, rust, dusty pink, slate blue, crimson accents, cream).
VIVID = [(118, 168, 160), (206, 172, 72), (172, 82, 52), (212, 142, 132), (112, 132, 172), (166, 42, 52),
         (236, 232, 218), (150, 170, 110)]


def font(size, bold=False):
    return ImageFont.truetype(BOLD if bold else REG, size)


def centered(d, box, text, f, fill):
    b = d.textbbox((0, 0), text, font=f)
    d.text((box[0] + (box[2] - box[0] - (b[2] - b[0])) / 2 - b[0],
            box[1] + (box[3] - box[1] - (b[3] - b[1])) / 2 - b[1]), text, font=f, fill=fill)


def vivid(t, alpha):
    a, b = VIVID[int(t) % len(VIVID)], VIVID[(int(t) + 1) % len(VIVID)]
    k = t - int(t)
    return tuple(int(a[i] + (b[i] - a[i]) * k) for i in range(3)) + (alpha,)


# ---- caustics: tileable Voronoi edge web (toroidal distances), white lines on transparent
N = 512
r = np.random.default_rng(5)
pts = r.uniform(0, N, (46, 2))
yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
dx = np.abs(xx[None] - pts[:, 0, None, None])
dy = np.abs(yy[None] - pts[:, 1, None, None])
dist = np.sqrt(np.minimum(dx, N - dx) ** 2 + np.minimum(dy, N - dy) ** 2)
part = np.partition(dist, 1, axis=0)
edge = part[1] - part[0]
c = np.exp(-edge / 3.5)
# (This coarse web is now only used by the white version's water, below.)

# Colour version: real pool caustics are fine, soft and curved, so the cells are smaller and their
# edges wavy (domain-warped by tileable sines), and the water is mostly see-through so the tiled
# basin, lane line, ramp and lamps behind it stay visible.
r2 = np.random.default_rng(6)
g = (np.mgrid[0:12, 0:12].reshape(2, -1).T + .5) * (N / 12)                 # jittered grid: no near-duplicate
pts2 = (g + r2.uniform(-.35, .35, g.shape) * (N / 12)) % N                   # seeds, so no blown-out blobs
wx = xx + 9 * np.sin(2 * np.pi * (yy / N * 3 + .2)) + 5 * np.sin(2 * np.pi * (xx / N * 5 + yy / N * 2))
wy = yy + 9 * np.sin(2 * np.pi * (xx / N * 4 + .7)) + 5 * np.sin(2 * np.pi * (yy / N * 6 - xx / N * 3))
dx2 = np.abs((wx[None] - pts2[:, 0, None, None]) % N)
dy2 = np.abs((wy[None] - pts2[:, 1, None, None]) % N)
dist2 = np.sqrt(np.minimum(dx2, N - dx2) ** 2 + np.minimum(dy2, N - dy2) ** 2)
part2 = np.partition(dist2, 1, axis=0)
c2 = np.exp(-(part2[1] - part2[0]) / 2.2)
c2 = c2 * (.75 + .25 * np.sin(2 * np.pi * (xx / N * 2 + yy / N)))          # lines brighten and fade
img = np.zeros((N, N, 4), np.uint8)
# Floor decal: soft light lines only.
for i, v in enumerate((210, 255, 248)):
    img[..., i] = np.clip(c2 * v, 0, 255).astype(np.uint8)
img[..., 3] = np.clip(c2 * 200, 0, 255).astype(np.uint8)
Image.fromarray(img, 'RGBA').filter(ImageFilter.GaussianBlur(1.4)).save(OUT / 'T_Caustics_L3.png')
# The inverted water: faint teal tint (alpha ~0.3) with brighter, more opaque light lines.
base = np.array((40, 130, 140), np.float32)
water = base[None, None] + c2[..., None] * (np.array((210, 255, 250), np.float32) - base)[None, None]
wimg = np.dstack([np.clip(water, 0, 255), np.clip(75 + c2 * 170, 0, 255)]).astype(np.uint8)
Image.fromarray(wimg, 'RGBA').filter(ImageFilter.GaussianBlur(1.4)).save(OUT / 'T_WaterCaustics_L3.png')
# Muted version: pale grey-white water, so the room reads white rather than cyan.
base = np.array((150, 160, 164), np.float32)
water = base[None, None] + c[..., None] * (np.array((250, 252, 252), np.float32) - base)[None, None]
Image.fromarray(np.clip(water, 0, 255).astype(np.uint8), 'RGB').filter(ImageFilter.GaussianBlur(1.5)).save(
    OUT / 'T_WaterCaustics_L3M.png')


# ---- saturated stain flora and lattice crust
def flora(name, seed, arms):
    rr = random.Random(seed)
    S = 1536
    im = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)

    def grow(x, y, ang, length, width, depth, t):
        if depth == 0 or length < 6:
            s = rr.uniform(6, 15)
            for k in range(5):
                a = ang + k * math.tau / 5
                d.ellipse((x + math.cos(a) * s - s * .6, y + math.sin(a) * s - s * .6,
                           x + math.cos(a) * s + s * .6, y + math.sin(a) * s + s * .6), fill=vivid(t + k * .3, 235))
            d.ellipse((x - s * .4, y - s * .4, x + s * .4, y + s * .4), fill=(255, 246, 220, 240))
            return
        for _ in range(6):
            nx, ny = x + math.cos(ang) * length / 6, y + math.sin(ang) * length / 6
            d.line((x, y, nx, ny), fill=vivid(t, 230), width=max(1, int(width)))
            x, y, ang = nx, ny, ang + rr.uniform(-.25, .25)
        for _ in range(rr.choice((2, 2, 3))):
            grow(x, y, ang + rr.uniform(-.9, .9), length * rr.uniform(.55, .75), width * .72, depth - 1, t + .6)

    for k in range(arms):
        grow(S / 2, S / 2, k * math.tau / arms + rr.uniform(-.2, .2), rr.uniform(240, 320), 11, 5, k * 1.3)
    im.filter(ImageFilter.GaussianBlur(1)).save(OUT / name)


def lattice(name, seed, n=190):
    rr = random.Random(seed)
    S = 1024
    im = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    pts_ = []
    for _ in range(n):
        a, dd = rr.uniform(0, math.tau), min(470, abs(rr.gauss(0, 210)))
        pts_.append((S / 2 + math.cos(a) * dd, S / 2 + math.sin(a) * dd))
    for i, p in enumerate(pts_):
        fade = max(0, 1 - math.dist(p, (S / 2, S / 2)) / 490)
        for q in sorted(pts_, key=lambda q: (q[0] - p[0]) ** 2 + (q[1] - p[1]) ** 2)[1:4]:
            d.line((*p, *q), fill=vivid(i * .05, int(235 * fade)), width=6)
    for i, p in enumerate(pts_):
        s = rr.uniform(5, 13)
        fade = max(0, 1 - math.dist(p, (S / 2, S / 2)) / 490)
        d.ellipse((p[0] - s, p[1] - s, p[0] + s, p[1] + s), fill=(255, 244, 228, int(250 * fade)))
    im.filter(ImageFilter.GaussianBlur(1)).save(OUT / name)


flora('T_StainFlora_L3_A.png', 31, 7)
flora('T_StainFlora_L3_B.png', 47, 6)
lattice('T_LatticeCrust_L3.png', 13)

# ---- torn banner: words swapped, a jagged tear through the middle (alpha), frayed holes
W, H = 2400, 432
im = Image.new('RGBA', (W, H), (168, 38, 43, 255))
d = ImageDraw.Draw(im)
centered(d, (0, 0, W, 350), 'OPENING      GRAND', font(220, True), (239, 215, 154, 255))
centered(d, (0, 335, W, 420), 'DAWN AQUATIC CENTER  ·  OCTOBER 1999', font(56), (231, 201, 138, 255))
mask = Image.new('L', (W, H), 255)
md = ImageDraw.Draw(mask)
tear = [(1200 + rng.uniform(-60, 60), y) for y in range(0, H + 24, 24)]
md.polygon([(x - rng.uniform(8, 30), y) for x, y in tear] + [(x + rng.uniform(8, 30), y) for x, y in reversed(tear)], fill=0)
for _ in range(9):
    x, y, s = rng.uniform(100, W - 100), rng.uniform(40, H - 40), rng.uniform(10, 34)
    md.ellipse((x - s, y - s * .7, x + s, y + s * .7), fill=0)
im.putalpha(mask.filter(ImageFilter.GaussianBlur(1.5)))
im.save(OUT / 'T_Banner_Torn_L3.png')


# ---- poster: one rule left, overgrown from the corners
def wrap(d, text, f, width):
    lines, line = [], ''
    for word in text.split():
        trial = (line + ' ' + word).strip()
        if d.textlength(trial, font=f) <= width:
            line = trial
        else:
            lines.append(line)
            line = word
    return lines + [line]


def poster(name):
    im = Image.new('RGB', (720, 1020), '#e6dfcc')
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, 720, 150), fill='#2f6f8f')
    centered(d, (0, 0, 720, 150), 'CLOSING RULES', font(70, True), '#ffffff')
    f = font(58, True)
    for k, line in enumerate(wrap(d, 'Return everything to where it belongs.', f, 600)):
        centered(d, (0, 300 + k * 78, 720, 370 + k * 78), line, f, '#28414d')
    centered(d, (0, 640, 720, 720), 'Including you.', font(52), '#8e3b2f')
    over = Image.new('RGBA', im.size, (0, 0, 0, 0))
    od = ImageDraw.Draw(over)
    rr = random.Random(8)
    for cx, cy in ((0, 1020), (720, 1020), (720, 150)):
        for i in range(120):
            a, dd = rr.uniform(0, math.tau), abs(rr.gauss(0, 170))
            x, y = cx + math.cos(a) * dd, cy + math.sin(a) * dd
            x2, y2 = x + rr.uniform(-60, 60), y + rr.uniform(-60, 60)
            od.line((x, y, x2, y2), fill=vivid(i * .07, 230), width=4)
            od.ellipse((x2 - 6, y2 - 6, x2 + 6, y2 + 6), fill=(255, 244, 228, 240))
    Image.alpha_composite(im.convert('RGBA'), over).convert('RGB').save(OUT / name)


poster('T_Poster_Rules_L3.png')

# ---- CRT: only the chair is left in frame
im = Image.new('RGB', (640, 480), '#1d3f8c')
d = ImageDraw.Draw(im)
d.text((30, 24), '► PLAY', font=font(34, True), fill='#e8f0ff')
d.text((440, 24), '99:59:59', font=font(30), fill='#e8f0ff')
d.line((270, 330, 260, 390), fill='#9fb2d8', width=6)                  # chair legs
d.line((370, 330, 380, 390), fill='#9fb2d8', width=6)
d.rounded_rectangle((250, 300, 390, 335), radius=14, fill='#9fb2d8')   # seat
d.rounded_rectangle((350, 190, 392, 320), radius=18, fill='#9fb2d8')   # back
centered(d, (0, 410, 640, 450), 'Closing Procedure  ·  Part 1', font(30), '#7d93c2')
for y in range(0, 480, 4):
    d.line((0, y, 640, y), fill='#183677')
im.save(OUT / 'T_CRT_Screen_L3.png')

# ---- floor marking under the overhead return zone
im = Image.new('RGBA', (1024, 512), (0, 0, 0, 0))
d = ImageDraw.Draw(im)
d.rounded_rectangle((10, 10, 1014, 502), radius=40, outline=(47, 111, 143, 235), width=22)
centered(d, (0, 50, 1024, 290), 'RELEASE', font(200, True), (47, 111, 143, 235))
centered(d, (0, 300, 1024, 470), 'UPWARD  ▲', font(110, True), (47, 111, 143, 235))
im.save(OUT / 'T_FloorMark_Release_L3.png')

# ---- the swim pass again, now legible, clipped to the roster
im = Image.new('RGB', (600, 400), '#f3f1ea')
d = ImageDraw.Draw(im)
d.rectangle((0, 0, 600, 80), fill='#2f6f8f')
centered(d, (0, 0, 600, 80), 'DAWN AQUATIC CENTER', font(38, True), '#ffffff')
d.rectangle((30, 110, 200, 330), fill='#cfdbe0')
d.ellipse((80, 140, 150, 215), fill='#8fa4ad')
d.rounded_rectangle((65, 215, 165, 330), radius=30, fill='#8fa4ad')
d.text((230, 110), 'SWIM PASS  ·  CHILD', font=font(30, True), fill='#2f6f8f')
d.text((230, 165), 'Name:', font=font(28), fill='#3b4a50')
d.text((320, 165), 'Xiaoman Chen', font=font(28, True), fill='#3b4a50')
d.text((230, 215), 'Issued: 10/29/1999', font=font(28), fill='#3b4a50')
d.text((230, 265), 'No. 0001', font=font(28), fill='#3b4a50')
d.text((30, 350), 'Opening day member', font=font(24), fill='#6b8590')
im.save(OUT / 'T_SwimPass_1999_Clear.png')

# ---- growth crust and moss: tileable (blobs wrap around the edges), cover big low-poly mounds
def crust(name, seed, base, palette, weights, pores, n=1700, S=1024, hue_jitter=True):
    rr = random.Random(seed)
    im = Image.new('RGB', (S, S), base)
    d = ImageDraw.Draw(im)
    for _ in range(n):
        x, y, s = rr.uniform(0, S), rr.uniform(0, S), rr.uniform(5, 38)
        col = rr.choices(palette, weights)[0]
        k = rr.randint(-18, 18)      # per-channel jitter adds hue; the muted set only varies brightness
        col = tuple(max(0, min(255, v + (rr.randint(-18, 18) if hue_jitter else k))) for v in col)
        for ox in (-S, 0, S):
            for oy in (-S, 0, S):
                d.ellipse((x + ox - s, y + oy - s * rr.uniform(.6, 1), x + ox + s, y + oy + s), fill=col)
    im = im.filter(ImageFilter.GaussianBlur(1.6))
    d = ImageDraw.Draw(im)
    for _ in range(n):              # pores and specks give the sponge/moss grain
        x, y, s = rr.uniform(0, S), rr.uniform(0, S), rr.uniform(1, 3)
        c = pores if rr.random() < .92 else (236, 230, 205)
        for ox in (-S, 0, S):
            for oy in (-S, 0, S):
                d.ellipse((x + ox - s, y + oy - s, x + ox + s, y + oy + s), fill=c)
    im.filter(ImageFilter.GaussianBlur(.6)).save(OUT / name)


# Sponge crust (reference: a sculpture overgrown with sponges): moss green, ochre, magenta, orange, lilac.
crust('T_GrowthCrust_L3.png', 1, (128, 150, 140),
      [(118, 168, 160), (150, 170, 110), (206, 172, 72), (212, 142, 132), (112, 132, 172), (172, 82, 52), (236, 232, 218)],
      [6, 4, 3, 2, 2, 1.2, 1.5], (60, 70, 66), n=1100)
# Moss cushions: the Mossy Rock photo (tileable) pushed greener, with its normal map.


# ---- flower atlas: 4 x 2 cells of clumps on transparent, for crossed-card meadows
def clump(d, ox, oy, S, rr, colours, kind):
    base_x, base_y = ox + S / 2, oy + S - 6
    for _ in range(rr.randint(7, 14)):
        tx = base_x + rr.gauss(0, S * .16)
        ty = oy + rr.uniform(S * .08, S * .55)
        bend = rr.uniform(-40, 40)
        pts = [(base_x + rr.uniform(-20, 20) + (tx - base_x) * t + bend * math.sin(t * math.pi),
                base_y + (ty - base_y) * t) for t in [i / 8 for i in range(9)]]
        d.line(pts, fill=(58 + rr.randint(0, 40), 104 + rr.randint(0, 50), 40, 255), width=rr.choice((3, 4, 5)))
        for _ in range(rr.randint(0, 2)):              # a leaf
            lx, ly = pts[rr.randint(2, 6)]
            d.ellipse((lx - 14, ly - 5, lx + 14, ly + 5), fill=(70, 130, 50, 255))
        c = rr.choice(colours)
        if kind == 'spike':                              # lupine-like spike of small blossoms
            for k in range(9):
                s = 9 - k * .6
                d.ellipse((tx - s, ty + k * 13 - s, tx + s, ty + k * 13 + s), fill=c + (255,))
        elif kind == 'grass':                            # seed heads
            d.ellipse((tx - 4, ty - 16, tx + 4, ty + 16), fill=(206, 196, 120, 255))
        else:                                            # five or more petals with a centre
            s = rr.uniform(14, 26) if kind == 'big' else rr.uniform(8, 15)
            petals = rr.choice((5, 6, 8))
            for k in range(petals):
                a = k * math.tau / petals
                d.ellipse((tx + math.cos(a) * s * .8 - s * .55, ty + math.sin(a) * s * .8 - s * .55,
                           tx + math.cos(a) * s * .8 + s * .55, ty + math.sin(a) * s * .8 + s * .55), fill=c + (255,))
            d.ellipse((tx - s * .35, ty - s * .35, tx + s * .35, ty + s * .35), fill=(250, 210, 70, 255))


def flower_atlas(name, cells, stem=None):
    S = 512
    atlas = Image.new('RGBA', (S * 4, S * 2), (0, 0, 0, 0))
    ad = ImageDraw.Draw(atlas)
    for i, (kind, cols) in enumerate(cells):
        clump(ad, (i % 4) * S, (i // 4) * S, S, random.Random(60 + i), cols, kind)
    if stem:   # recolour the green stems and leaves (muted set)
        px = np.array(atlas)
        c16 = px.astype(np.int16)   # avoid uint8 wrap-around on near-white petals
        green = (c16[..., 1] > c16[..., 0] + 25) & (c16[..., 1] > c16[..., 2] + 25) & (px[..., 3] > 0)
        px[green, :3] = stem
        atlas = Image.fromarray(px, 'RGBA')
    atlas.save(OUT / name)


flower_atlas('T_FlowerAtlas_L3.png',   # mostly cream and white with mustard, crimson and blue accents
             [('small', [(244, 240, 228), (236, 228, 206)]), ('small', [(226, 190, 72), (244, 240, 228)]),
              ('spike', [(132, 140, 196), (164, 150, 200)]), ('big', [(244, 240, 228), (232, 222, 200)]),
              ('small', [(176, 44, 56), (212, 142, 132)]), ('grass', [(0, 0, 0)]),
              ('big', [(206, 172, 72), (236, 200, 96)]), ('small', [(150, 186, 210), (244, 240, 228)])])


# ---- hanging moss card: dense at the top edge, strands trailing down, the odd blossom
def hanging(name, top, strands, blossoms):
    im = Image.new('RGBA', (512, 1024), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    rr = random.Random(77)
    d.rectangle((0, 0, 512, 40), fill=top + (255,))
    for _ in range(140):
        x = rr.uniform(0, 512)
        L = rr.uniform(.2, 1.) ** .7 * 1000
        col = rr.choice(strands)
        pts = [(x + 8 * math.sin(t / 60 + x), t) for t in range(0, int(L), 20)]
        if len(pts) > 1:
            d.line(pts, fill=col + (255,), width=rr.choice((2, 3, 4, 6)))
        if rr.random() < .25:
            tx, ty = pts[-1]
            d.ellipse((tx - 7, ty - 7, tx + 7, ty + 7), fill=rr.choice(blossoms) + (255,))
    im.save(OUT / name)


hanging('T_HangingMoss_L3.png', (64, 92, 34), [(70, 104, 36), (98, 132, 46), (134, 150, 52), (184, 168, 64)],
        [(244, 240, 228), (206, 172, 72), (176, 44, 56), (132, 140, 196)])


# ---- lichen islands: per colour a 2 x 2 atlas, each cell one whole island with alpha (1024 px).
# Lobed, scalloped margin with a pale growth rim, faint concentric growth rings, cracked crust (areolae)
# towards the centre, small contrasting fruiting cups, grain. build_pool_hall.py maps one cell onto
# each patch disc, so the wavy edge comes from the alpha, not from geometry.
# Photo sources (Poly Haven, CC0, see third_party/polyhaven/CREDITS.md): Mossy Rock is a rock face crusted
# with yellow-green map lichen, Lichen Rock has pale grey-green lichen on dark stone.
PH = Path(__file__).resolve().parents[1] / 'third_party' / 'polyhaven'


def _photo(asset, kind):
    return np.asarray(Image.open(PH / asset / ('%s_%s_2k.jpg' % (asset, kind))).convert('RGB'), np.float32) / 255


def lichen_atlas(name, base, accent, seed):
    """2 x 2 atlas of lichen islands on transparency, filled with the photographed lichen crust and graded
    towards `base`, plus a matching normal atlas (<name>_N.png). Each island: lobed outline with satellite
    islets, a pale ragged growth rim (the pale lichen of Lichen Rock), a few fruiting cups in `accent`."""
    import numpy as np
    rng = np.random.default_rng(seed)
    S, C = 1024, 512
    out = np.zeros((S, S, 4), np.float32)
    nrm = np.zeros((S, S, 3), np.float32); nrm[...] = (.5, .5, 1.)
    yy, xx = np.mgrid[0:C, 0:C].astype(np.float32)
    base = np.array(base, np.float32) / 255
    accent = np.array(accent, np.float32) / 255
    for cell in range(4):
        # A 1024 px window of the 2K photo, shrunk to the cell: about 0.5 m of real rock per island.
        ox_, oy_ = rng.integers(0, 1024, 2)
        win = (slice(oy_, oy_ + 1024), slice(ox_, ox_ + 1024))
        col_p = np.asarray(Image.fromarray((MOSSY_D[win] * 255).astype('uint8')).resize((C, C), Image.LANCZOS), np.float32) / 255
        nor_p = np.asarray(Image.fromarray((MOSSY_N[win] * 255).astype('uint8')).resize((C, C), Image.LANCZOS), np.float32) / 255
        pale = np.asarray(Image.fromarray((LICHEN_D[win] * 255).astype('uint8')).resize((C, C), Image.LANCZOS), np.float32) / 255
        lum = col_p.mean(2, keepdims=True)
        R = C * .48
        dx, dy = (xx - C / 2) / R, (yy - C / 2) / R
        rho, th = np.hypot(dx, dy), np.arctan2(dy, dx)
        ph = rng.uniform(0, 6.283, 6)
        outline = (.80 + .09 * np.sin(3 * th + ph[0]) + .06 * np.sin(5 * th + ph[1]) + .03 * np.sin(11 * th + ph[2])
                   + .018 * np.sin(23 * th + ph[3]) - .03 * np.abs(np.sin(9 * th + ph[4])))
        depth = (outline - rho) * R                                   # px inside the margin
        for _ in range(rng.integers(6, 12)):                          # satellite islets off the margin
            a = rng.uniform(0, 6.283)
            o = .80 + .09 * np.sin(3 * a + ph[0]) + .06 * np.sin(5 * a + ph[1])
            rr = rng.uniform(.025, .07)
            cx, cy = np.cos(a) * (o + rr + rng.uniform(.01, .07)), np.sin(a) * (o + rr + rng.uniform(.01, .07))
            depth = np.maximum(depth, (rr - np.hypot(dx - cx, dy - cy)) * R)
        depth = depth + (lum[..., 0] - lum.mean()) * 40                # the photo's own blotches fray the edge
        alpha = np.clip(depth / 1.5 + .5, 0, 1)
        # Colour: the photo regraded towards the patch colour, keeping its local light/dark and hue variety.
        rel = lum / max(float(lum.mean()), 1e-3)
        tinted = base * rel
        col = tinted * .62 + col_p * (base / max(float(base.mean()), 1e-3)) * .38
        col = (col * .76 + col.mean(2, keepdims=True) * .24) * .93      # keep it weathered, not paint-bright
        # Pale growth rim: the bright lichen flecks of Lichen Rock, densest at the margin.
        fleck = np.clip((pale.mean(2, keepdims=True) - .38) * 5, 0, 1)
        rimw = np.clip(1 - depth / 22, 0, 1)[..., None]
        cream = np.array((214, 214, 196), np.float32) / 255
        col = col * (1 - fleck * rimw * .8) + cream * pale.mean(2, keepdims=True) / .5 * fleck * rimw * .8
        col *= (1 - .14 * np.exp(-((depth - 26) / 5) ** 2))[..., None]  # darker growth line inside the rim
        # A few fruiting cups in the accent colour.
        for _ in range(rng.integers(6, 14)):
            a, r0 = rng.uniform(0, 6.283), rng.uniform(.05, .6)
            cx, cy = C / 2 + np.cos(a) * r0 * R, C / 2 + np.sin(a) * r0 * R
            rad = rng.uniform(2.5, 5.5)
            d = np.hypot(xx - cx, yy - cy)
            ring = np.clip(1 - np.abs(d - rad) / 1.2, 0, 1)[..., None]
            disc = np.clip(rad - d, 0, 1)[..., None]
            col = col * (1 - ring * .5) + cream * ring * .5
            col = col * (1 - disc) + accent * (.7 + .3 * rel) * disc
        ox, oy = (cell % 2) * C, (cell // 2) * C
        out[oy:oy + C, ox:ox + C, :3] = np.clip(col, 0, 1)
        out[oy:oy + C, ox:ox + C, 3] = alpha
        a3 = alpha[..., None]
        nrm[oy:oy + C, ox:ox + C] = nor_p * a3 + np.array((.5, .5, 1.), np.float32) * (1 - a3)
    im = Image.fromarray((out * 255).astype('uint8'), 'RGBA')
    # Bleed edge colour outwards so mipmaps keep the margin colour instead of black.
    rgb = im.convert('RGB').filter(ImageFilter.MaxFilter(5))
    a = im.getchannel('A')
    im = Image.composite(im.convert('RGB'), rgb, a.point(lambda v: 255 if v > 10 else 0))
    im.putalpha(a)
    im.save(OUT / name)
    Image.fromarray((np.clip(nrm, 0, 1) * 255).astype('uint8')).save(OUT / name.replace('.png', '_N.png'))


MOSSY_D, MOSSY_N, LICHEN_D = _photo('mossy_rock', 'diff'), _photo('mossy_rock', 'nor_gl'), _photo('lichen_rock', 'diff')

for i, (hue, base, accent) in enumerate([('Teal', (118, 168, 160), (150, 62, 40)), ('Ochre', (206, 172, 72), (140, 52, 34)),
                                         ('Rust', (172, 82, 52), (232, 214, 170)), ('Pink', (212, 142, 132), (150, 30, 44)),
                                         ('Slate', (112, 132, 172), (214, 170, 64))]):
    lichen_atlas('T_Lichen_L3_%s.png' % hue, base, accent, 90 + i)
_m = np.asarray(Image.fromarray((MOSSY_D * 255).astype('uint8')).resize((1024, 1024), Image.LANCZOS), np.float32) / 255
_l = _m.mean(2, keepdims=True)
_m = np.clip(_m * .45 + np.array((.30, .42, .16), np.float32) * (_l / float(_l.mean())) * .55, 0, 1)
Image.fromarray((_m * 255).astype('uint8')).save(OUT / 'T_Moss_L3.png')
Image.fromarray(MOSSY_N.__mul__(255).astype('uint8')).resize((1024, 1024), Image.LANCZOS).save(OUT / 'T_Moss_L3_N.png')

# ---- muted art direction (the "_L3M" set): same shapes, no saturated colour.
# Bone, ash, pale lichen and pearl, like growth that has bleached in the dark.
VIVID[:] = [(232, 228, 218), (200, 204, 192), (214, 210, 220), (188, 196, 190), (226, 222, 214), (206, 212, 214),
            (240, 238, 232), (180, 186, 180)]
flora('T_StainFlora_L3M_A.png', 31, 7)
flora('T_StainFlora_L3M_B.png', 47, 6)
lattice('T_LatticeCrust_L3M.png', 13)
poster('T_Poster_Rules_L3M.png')
crust('T_GrowthCrust_L3M.png', 1, (160, 162, 150),
      [(176, 180, 164), (196, 198, 184), (214, 210, 196), (200, 196, 206), (226, 222, 212), (150, 156, 140)],
      [6, 5, 3, 1.2, 1.5, 2], (92, 96, 86), n=1100, hue_jitter=False)
crust('T_Moss_L3M.png', 2, (104, 112, 96),
      [(120, 128, 108), (142, 150, 128), (164, 168, 148), (186, 186, 170), (220, 218, 208)],
      [6, 5, 3, 2, .6], (60, 66, 56), hue_jitter=False)
flower_atlas('T_FlowerAtlas_L3M.png',
             [('big', [(244, 242, 234), (230, 226, 216)]), ('small', [(250, 250, 244), (228, 224, 210)]),
              ('spike', [(210, 206, 220), (196, 200, 210)]), ('big', [(236, 228, 214), (220, 214, 200)]),
              ('small', [(214, 208, 222), (240, 236, 230)]), ('grass', [(0, 0, 0)]),
              ('big', [(250, 250, 245), (232, 230, 238)]), ('small', [(204, 214, 206), (226, 230, 220)])],
             stem=(118, 128, 106))
hanging('T_HangingMoss_L3M.png', (104, 112, 96), [(120, 128, 108), (142, 150, 128), (164, 168, 148), (186, 186, 170)],
        [(240, 238, 230), (220, 216, 226)])


# ---- white version's own materials: the room being preserved in salt and crystal, not grown over.
def voronoi(N, n_cells, seed):
    """Tileable Voronoi: (distance to nearest, edge width, cell id) per pixel."""
    r_ = np.random.default_rng(seed)
    pts_ = r_.uniform(0, N, (n_cells, 2))
    yy_, xx_ = np.mgrid[0:N, 0:N].astype(np.float32)
    dx_ = np.abs(xx_[None] - pts_[:, 0, None, None])
    dy_ = np.abs(yy_[None] - pts_[:, 1, None, None])
    dist_ = np.sqrt(np.minimum(dx_, N - dx_) ** 2 + np.minimum(dy_, N - dy_) ** 2)
    order = np.argsort(dist_, axis=0)
    d0 = np.take_along_axis(dist_, order[:1], 0)[0]
    d1 = np.take_along_axis(dist_, order[1:2], 0)[0]
    return d0, d1 - d0, order[0]


def salt(name, n_cells, crack, seed, base=238):
    """White salt crust: each cell a slightly different white, grey cracks between, sparkle specks."""
    N = 512
    d0, edge, cid = voronoi(N, n_cells, seed)
    rr = np.random.default_rng(seed + 1)
    shade = rr.uniform(-10, 8, n_cells)[cid]
    v = base + shade - 6 * (d0 / d0.max())                      # cells dome slightly
    v = np.where(edge < crack, v - 60 * (1 - edge / crack), v)  # cracks
    img = np.stack([v, v + 1, v + 3], -1)
    spark = rr.random((N, N)) < .004
    img[spark] = 255
    Image.fromarray(np.clip(img, 0, 255).astype(np.uint8), 'RGB').filter(ImageFilter.GaussianBlur(.7)).save(OUT / name)


salt('T_Salt_L3M.png', 160, 2.2, 21)          # crust on mounds and wall bases
salt('T_SaltFlat_L3M.png', 36, 3.5, 22, 232)  # the dry pool footprint: big polygonal salt-flat plates

# Lattice net: tileable reticulated web (the first reference image's coral lattice), white with pale pink nodes.
N = 512
d0, edge, cid = voronoi(N, 70, 23)
a = np.clip(1 - edge / 5.5, 0, 1) ** 1.5
img = np.zeros((N, N, 4), np.uint8)
img[..., 0], img[..., 1], img[..., 2] = 246, 238, 240
img[..., 3] = (a * 255).astype(np.uint8)
net = Image.fromarray(img, 'RGBA')
nd = ImageDraw.Draw(net)
rr = random.Random(24)
for _ in range(90):                                        # nodes where strands meet
    x, y, s = rr.uniform(0, N), rr.uniform(0, N), rr.uniform(3, 7)
    for ox in (-N, 0, N):
        for oy in (-N, 0, N):
            nd.ellipse((x + ox - s, y + oy - s, x + ox + s, y + oy + s), fill=(250, 226, 232, 255))
net.filter(ImageFilter.GaussianBlur(.8)).save(OUT / 'T_LatticeNet_L3M.png')

# White threads hanging from the rim (reference: the black-and-white filament drawing, inverted).
hanging('T_HangingThreads_L3M.png', (236, 234, 228), [(250, 250, 246), (232, 230, 224), (214, 214, 210)],
        [(255, 255, 255), (246, 230, 236)])

print('TEXTURES_03_OK', OUT)
