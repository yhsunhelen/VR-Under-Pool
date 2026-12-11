"""Textures unique to 02_Pool_Empty. Shared textures stay in output/01_Pool_Normal/textures.
Every file name here is distinct from level 1 so Unity never remaps one level's material onto another."""
import math
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageChops

ROOT = Path(__file__).resolve().parents[1] / 'output'
SHARED = ROOT / '01_Pool_Normal' / 'textures'
OUT = ROOT / '02_Pool_Empty' / 'textures'
OUT.mkdir(parents=True, exist_ok=True)
BOLD = 'C:/Windows/Fonts/arialbd.ttf'
REG = 'C:/Windows/Fonts/arial.ttf'
rng = random.Random(9)


def font(size, bold=False):
    return ImageFont.truetype(BOLD if bold else REG, size)


def centered(d, box, text, f, fill):
    b = d.textbbox((0, 0), text, font=f)
    d.text((box[0] + (box[2] - box[0] - (b[2] - b[0])) / 2 - b[0],
            box[1] + (box[3] - box[1] - (b[3] - b[1])) / 2 - b[1]), text, font=f, fill=fill)


def shimmer(t, alpha):
    """Pale iridescent hue drifting pink -> lilac -> pale teal, as in the reference growth."""
    h = (math.sin(t) + 1) / 2
    pink, lilac, teal = (246, 214, 226), (222, 210, 244), (208, 236, 238)
    a, b, k = (pink, lilac, h * 2) if h < .5 else (lilac, teal, h * 2 - 1)
    return tuple(int(a[i] + (b[i] - a[i]) * k) for i in range(3)) + (alpha,)


# ---- dried pool mosaic: paler, chalky, with grime pooling in grout
src = Image.open(SHARED / 'T_PoolMosaic.png').convert('RGB')
grey = src.convert('L').convert('RGB')
dry = Image.blend(src, grey, .45)
dry = Image.blend(dry, Image.new('RGB', dry.size, (214, 222, 220)), .3)
noise = Image.effect_noise(dry.size, 40).filter(ImageFilter.GaussianBlur(18)).point(lambda v: max(0, v - 120) * 2)
grime = Image.new('RGB', dry.size, (150, 140, 118))
dry = Image.composite(grime, dry, noise.point(lambda v: min(90, v)))
dry.save(OUT / 'T_PoolMosaic_Dry.png')


# ---- mold blotches (RGBA), three variants
def mold(name, seed):
    r = random.Random(seed)
    im = Image.new('RGBA', (1024, 1024), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    for _ in range(260):
        ang, dist = r.uniform(0, math.tau), min(420, abs(r.gauss(0, 200)))
        x, y = 512 + math.cos(ang) * dist, 512 + math.sin(ang) * dist
        s = r.uniform(6, 46) * (1 - dist / 700)
        c = shimmer(r.uniform(0, 6), 255)
        c = tuple(int(v * .78) for v in c[:3]) + (int(r.uniform(110, 210)),)   # deeper than the tile
        d.ellipse((x - s, y - s, x + s, y + s), fill=c)
        if r.random() < .45:  # darker spore centres
            d.ellipse((x - s * .35, y - s * .35, x + s * .35, y + s * .35), fill=(122, 92, 116, 190))
    im = im.filter(ImageFilter.GaussianBlur(3))
    im.save(OUT / name)


for i, seed in enumerate((3, 17, 41)):
    mold('T_Mold_%s.png' % 'ABC'[i], seed)


# ---- water-stain flora: branching filigree with small blossoms (the Shimmer "flowers")
def flora(name, seed, arms):
    r = random.Random(seed)
    S = 1536
    im = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)

    def grow(x, y, ang, length, width, depth, t):
        if depth == 0 or length < 6:
            s = r.uniform(5, 13)
            for k in range(5):  # five-petal blossom
                a = ang + k * math.tau / 5
                d.ellipse((x + math.cos(a) * s - s * .6, y + math.sin(a) * s - s * .6,
                           x + math.cos(a) * s + s * .6, y + math.sin(a) * s + s * .6), fill=shimmer(t + k, 200))
            d.ellipse((x - s * .4, y - s * .4, x + s * .4, y + s * .4), fill=(255, 250, 246, 230))
            return
        steps = 6
        for _ in range(steps):
            nx, ny = x + math.cos(ang) * length / steps, y + math.sin(ang) * length / steps
            d.line((x, y, nx, ny), fill=shimmer(t, 210), width=max(1, int(width)))
            x, y, ang = nx, ny, ang + r.uniform(-.25, .25)
        for _ in range(r.choice((2, 2, 3))):
            grow(x, y, ang + r.uniform(-.9, .9), length * r.uniform(.55, .75), width * .72, depth - 1, t + .7)

    for k in range(arms):
        grow(S / 2, S / 2, k * math.tau / arms + r.uniform(-.2, .2), r.uniform(220, 300), 9, 5, k)
    d.ellipse((S / 2 - 30, S / 2 - 30, S / 2 + 30, S / 2 + 30), fill=(240, 226, 236, 220))
    im.filter(ImageFilter.GaussianBlur(1.2)).save(OUT / name)


flora('T_StainFlora_A.png', 5, 7)
flora('T_StainFlora_B.png', 23, 5)


# ---- lattice crust: reticulated net like the reference coral webbing
def lattice(name, seed, n=150):
    r = random.Random(seed)
    S = 1024
    im = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    pts = []
    for _ in range(n):
        a, dist = r.uniform(0, math.tau), abs(r.gauss(0, 200))
        pts.append((S / 2 + math.cos(a) * dist, S / 2 + math.sin(a) * dist))
    for i, p in enumerate(pts):
        near = sorted(pts, key=lambda q: (q[0] - p[0]) ** 2 + (q[1] - p[1]) ** 2)[1:4]
        for q in near:
            fade = max(0, 1 - math.dist(p, (S / 2, S / 2)) / 480)
            d.line((*p, *q), fill=shimmer(i * .3, int(220 * fade)), width=5)
    for i, p in enumerate(pts):
        s = r.uniform(4, 11)
        fade = max(0, 1 - math.dist(p, (S / 2, S / 2)) / 480)
        d.ellipse((p[0] - s, p[1] - s, p[0] + s, p[1] + s), fill=(255, 248, 250, int(240 * fade)))
    im.filter(ImageFilter.GaussianBlur(1)).save(OUT / name)


lattice('T_LatticeCrust.png', 11)

# ---- waterline "bathtub ring": 4 m x 0.3 m, tiles horizontally
W, H = 2048, 154
im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
px = im.load()
for x in range(W):
    edge = 40 + 6 * math.sin(x / W * math.tau * 3) + 4 * math.sin(x / W * math.tau * 11)
    for y in range(H):
        if y < edge:          # sharp mineral line at the old surface
            a = 150 if edge - y < 10 else 70
        else:                 # fading tide marks below
            a = int(110 * math.exp(-(y - edge) / 30))
        px[x, y] = (150, 136, 112, a)
d = ImageDraw.Draw(im)
for _ in range(70):           # drips
    x = rng.randrange(W)
    L = rng.uniform(20, 110)
    d.line((x, 45, x + rng.uniform(-3, 3), 45 + L), fill=(140, 124, 100, 110), width=rng.choice((2, 3, 4)))
im.filter(ImageFilter.GaussianBlur(1.5)).save(OUT / 'T_WaterlineStain.png')

# ---- streaks running down under the windows: 4 m x 2.4 m, tiles horizontally
W, H = 1024, 614
im = Image.new('RGBA', (W, H), (0, 0, 0, 0))
d = ImageDraw.Draw(im)
for _ in range(28):
    x = rng.randrange(W)
    L = rng.uniform(.15, .8) * H
    w = rng.uniform(2, 9)
    for k in range(int(L)):
        a = int(75 * (1 - k / L) ** 1.8)
        d.line((x - w / 2, k, x + w / 2, k), fill=(104, 94, 78, a))
    x += rng.uniform(-2, 2)
im.filter(ImageFilter.GaussianBlur(2.5)).save(OUT / 'T_WallStreaks.png')

# ---- puddle (alpha mask, glossy material in the scene)
im = Image.new('RGBA', (512, 512), (0, 0, 0, 0))
d = ImageDraw.Draw(im)
for _ in range(14):
    x, y, s = 256 + rng.gauss(0, 60), 256 + rng.gauss(0, 40), rng.uniform(50, 120)
    d.ellipse((x - s, y - s * .7, x + s, y + s * .7), fill=(118, 150, 156, 200))
im.filter(ImageFilter.GaussianBlur(10)).save(OUT / 'T_Puddle.png')

# ---- ghost ripple at the remembered water surface under hovering items
im = Image.new('RGBA', (512, 512), (0, 0, 0, 0))
d = ImageDraw.Draw(im)
for k, rad in enumerate(range(60, 250, 34)):
    d.ellipse((256 - rad, 256 - rad, 256 + rad, 256 + rad), outline=(200, 236, 246, int(120 - k * 18)), width=6)
im.filter(ImageFilter.GaussianBlur(2)).save(OUT / 'T_GhostRipple.png')


# ---- level-2 rules poster: two rules have changed, paper water-damaged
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


im = Image.new('RGB', (720, 1020), '#ede9dc')
d = ImageDraw.Draw(im)
d.rectangle((0, 0, 720, 150), fill='#2f6f8f')
centered(d, (0, 0, 720, 150), 'CLOSING RULES', font(70, True), '#ffffff')
rules = ['Return kickboards to the rack.', 'Place swim rings and floats in the blue return zone.',
         'Return lost items to their owner.', 'Do not leave after closing.']
for i, r_ in enumerate(rules):
    y = 200 + i * 172
    d.ellipse((50, y, 130, y + 80), fill='#2f6f8f')
    centered(d, (50, y, 130, y + 80), str(i + 1), font(50, True), '#ffffff')
    f = font(37)
    for k, line in enumerate(wrap(d, r_, f, 545)):
        d.text((158, y + 4 + k * 50), line, font=f, fill='#28414d')
d.line((60, 900, 660, 900), fill='#9fb6c0', width=3)
centered(d, (0, 915, 720, 1000), 'Dawn Aquatic Center  ·  Management', font(32), '#6b8590')
stain = Image.new('L', im.size, 0)
sd = ImageDraw.Draw(stain)
for k in range(5):                                 # tide lines rising from the bottom edge
    y0 = 1020 - 120 - k * 26
    pts = [(x, y0 + 14 * math.sin(x / 70 + k)) for x in range(0, 721, 20)]
    sd.line(pts, fill=90 - k * 12, width=5)
sd.rectangle((0, 920, 720, 1020), fill=45)
im = Image.composite(Image.new('RGB', im.size, (176, 160, 128)), im, stain.filter(ImageFilter.GaussianBlur(3)))
im.save(OUT / 'T_Poster_Rules_L2.png')

# ---- level-2 CRT frame: the instructor is slowing down and starting to grow lattice
im = Image.new('RGB', (640, 480), '#1d3f8c')
d = ImageDraw.Draw(im)
d.text((30, 24), '► PLAY', font=font(34, True), fill='#e8f0ff')
d.text((470, 24), '00:09:00', font=font(30), fill='#e8f0ff')
d.ellipse((290, 120, 350, 180), fill='#9fb2d8')                     # instructor silhouette
d.rounded_rectangle((260, 180, 380, 360), radius=30, fill='#9fb2d8')
r = random.Random(4)
for _ in range(40):                                                    # white lattice on the figure
    x, y = r.uniform(270, 370), r.uniform(150, 350)
    d.line((x, y, x + r.uniform(-30, 30), y + r.uniform(-30, 30)), fill='#f4f1f6', width=2)
    d.ellipse((x - 3, y - 3, x + 3, y + 3), fill='#ffffff')
centered(d, (0, 380, 640, 430), 'Closing Procedure  ·  Part 1', font(32), '#cfe0ff')
for y in range(0, 480, 4):
    d.line((0, y, 640, y), fill='#183677')
for y in (96, 97, 98, 300, 301):                                       # tracking glitch
    row = im.crop((0, y, 640, y + 1))
    im.paste(row, (r.randint(8, 30), y))
im.save(OUT / 'T_CRT_Screen_L2.png')

# ---- the level-2 lost item: a 1999 swim pass, name washed out
im = Image.new('RGB', (600, 400), '#f3f1ea')
d = ImageDraw.Draw(im)
d.rectangle((0, 0, 600, 80), fill='#2f6f8f')
centered(d, (0, 0, 600, 80), 'DAWN AQUATIC CENTER', font(38, True), '#ffffff')
d.rectangle((30, 110, 200, 330), fill='#cfdbe0')
d.ellipse((80, 140, 150, 215), fill='#8fa4ad')                         # child's photo
d.rounded_rectangle((65, 215, 165, 330), radius=30, fill='#8fa4ad')
d.text((230, 110), 'SWIM PASS  ·  CHILD', font=font(30, True), fill='#2f6f8f')
d.text((230, 165), 'Name:', font=font(28), fill='#3b4a50')
d.text((320, 165), 'Xiaoman Chen', font=font(28, True), fill='#3b4a50')
d.text((230, 215), 'Issued: 10/29/1999', font=font(28), fill='#3b4a50')
d.text((230, 265), 'No. 0001', font=font(28), fill='#3b4a50')
d.text((30, 350), 'Opening day member', font=font(24), fill='#6b8590')
blot = Image.new('L', im.size, 0)                                      # water blot over the name
ImageDraw.Draw(blot).ellipse((300, 140, 560, 215), fill=235)
blot = blot.filter(ImageFilter.GaussianBlur(14))
im = Image.composite(im.filter(ImageFilter.GaussianBlur(7)), im, blot)
im = Image.composite(Image.new('RGB', im.size, (214, 206, 186)), im, blot.point(lambda v: v // 3))
im.save(OUT / 'T_SwimPass_1999.png')

# ---- pastel growth crust (tileable): the first low mounds; level 3 uses a saturated version
S = 1024
r = random.Random(12)
im = Image.new('RGB', (S, S), (226, 222, 220))
d = ImageDraw.Draw(im)
pal = [(238, 232, 228), (232, 206, 218), (214, 206, 236), (202, 228, 224), (244, 240, 230)]
for _ in range(1500):
    x, y, s = r.uniform(0, S), r.uniform(0, S), r.uniform(5, 36)
    c = tuple(max(0, min(255, v + r.randint(-10, 10))) for v in r.choice(pal))
    for ox in (-S, 0, S):
        for oy in (-S, 0, S):
            d.ellipse((x + ox - s, y + oy - s, x + ox + s, y + oy + s), fill=c)
im = im.filter(ImageFilter.GaussianBlur(1.6))
d = ImageDraw.Draw(im)
for _ in range(3000):
    x, y, s = r.uniform(0, S), r.uniform(0, S), r.uniform(1, 3.5)
    for ox in (-S, 0, S):
        for oy in (-S, 0, S):
            d.ellipse((x + ox - s, y + oy - s, x + ox + s, y + oy + s), fill=(168, 150, 164))
im.filter(ImageFilter.GaussianBlur(.6)).save(OUT / 'T_GrowthCrust_L2.png')

# Muted set ("_L2M"): the same crust in near-white pearl and grey, no pink, lilac or teal.
grey = im.convert('L').point(lambda v: min(255, v + 6))
Image.merge('RGB', (grey, grey.point(lambda v: max(0, v - 2)), grey.point(lambda v: max(0, v - 6)))) \
    .filter(ImageFilter.GaussianBlur(.6)).save(OUT / 'T_GrowthCrust_L2M.png')

print('TEXTURES_02_OK', OUT)
