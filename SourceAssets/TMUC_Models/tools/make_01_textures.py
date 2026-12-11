"""Textures for 01_Pool_Normal. Tile textures are seamless; label textures map 0-1 onto their panels."""
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter

OUT = Path(__file__).resolve().parents[1] / 'output' / '01_Pool_Normal' / 'textures'
OUT.mkdir(parents=True, exist_ok=True)
BOLD = 'C:/Windows/Fonts/arialbd.ttf'
REG = 'C:/Windows/Fonts/arial.ttf'
rng = random.Random(1999)


def font(size, bold=False):
    return ImageFont.truetype(BOLD if bold else REG, size)


def tiles(name, px, count, base, var, grout, grout_px, speckle=4):
    """Seamless square tiles: `count` tiles per side, per-tile tint, thin grout lines."""
    im = Image.new('RGB', (px, px), grout)
    d = ImageDraw.Draw(im)
    step = px / count
    for j in range(count):
        for i in range(count):
            t = rng.uniform(-var, var)
            c = tuple(max(0, min(255, int(v + t * 255))) for v in base)
            g = grout_px / 2
            d.rectangle((i * step + g, j * step + g, (i + 1) * step - g - 1, (j + 1) * step - g - 1), fill=c)
    # Fine speckle so large floors do not read as flat colour in VR.
    for _ in range(px * px // 60):
        x, y = rng.randrange(px), rng.randrange(px)
        r, g_, b = im.getpixel((x, y))
        k = rng.randint(-speckle, speckle)
        im.putpixel((x, y), (r + k, g_ + k, b + k))
    im.save(OUT / name)


def plaster(name, px, base):
    im = Image.new('RGB', (px, px), base)
    for _ in range(px * px // 8):
        x, y = rng.randrange(px), rng.randrange(px)
        k = rng.randint(-5, 5)
        im.putpixel((x, y), tuple(v + k for v in base))
    im.filter(ImageFilter.GaussianBlur(1.2)).save(OUT / name)


def centered(d, box, text, f, fill):
    b = d.textbbox((0, 0), text, font=f)
    x = box[0] + (box[2] - box[0] - (b[2] - b[0])) / 2 - b[0]
    y = box[1] + (box[3] - box[1] - (b[3] - b[1])) / 2 - b[1]
    d.text((x, y), text, font=f, fill=fill)


# Architecture tiles. World size of each texture is set in the Blender script (uv_size).
tiles('T_DeckTile.png', 1024, 2, (204, 208, 210), .018, (168, 174, 178), 6)          # 0.6 m tiles, 1.2 m texture
tiles('T_PoolMosaic.png', 1024, 10, (150, 205, 222), .035, (120, 172, 190), 8)       # 0.1 m mosaic, 1 m texture
tiles('T_WallTile_White.png', 1024, 5, (232, 236, 238), .012, (200, 210, 216), 5)    # 0.2 m tiles
tiles('T_WallTile_Blue.png', 1024, 5, (170, 204, 222), .02, (140, 176, 196), 5)
tiles('T_CopingTile.png', 512, 2, (214, 226, 232), .015, (176, 190, 198), 6)         # 0.25 m edge tiles
plaster('T_Plaster.png', 1024, (226, 229, 231))

# Opening banner, 5 m x 0.9 m.
im = Image.new('RGB', (2400, 432), '#a8262b')
d = ImageDraw.Draw(im)
centered(d, (0, 0, 2400, 350), 'GRAND OPENING', font(230, True), '#efd79a')
centered(d, (0, 335, 2400, 420), 'DAWN AQUATIC CENTER  ·  OCTOBER 1999', font(56), '#e7c98a')
im.save(OUT / 'T_Banner_Opening.png')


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


# Closing rules poster, 0.6 m x 0.85 m. Level 1 wording from the redesign.
im = Image.new('RGB', (720, 1020), '#f4f2ea')
d = ImageDraw.Draw(im)
d.rectangle((0, 0, 720, 150), fill='#2f6f8f')
centered(d, (0, 0, 720, 150), 'CLOSING RULES', font(70, True), '#ffffff')
rules = ['Return kickboards to the rack.', 'Place swim rings and floats in the blue return zone.',
         'Hand lost items to Lost & Found.', 'Do not stay after closing.']
for i, r in enumerate(rules):
    y = 200 + i * 172
    d.ellipse((50, y, 130, y + 80), fill='#2f6f8f')
    centered(d, (50, y, 130, y + 80), str(i + 1), font(50, True), '#ffffff')
    f = font(37)
    for k, line in enumerate(wrap(d, r, f, 545)):
        d.text((158, y + 4 + k * 50), line, font=f, fill='#28414d')
d.line((60, 900, 660, 900), fill='#9fb6c0', width=3)
centered(d, (0, 915, 720, 1000), 'Dawn Aquatic Center  ·  Management', font(32), '#6b8590')
im.save(OUT / 'T_Poster_Rules.png')

# Staff roster, 0.6 m x 0.45 m.
im = Image.new('RGB', (800, 600), '#fbfaf5')
d = ImageDraw.Draw(im)
centered(d, (0, 10, 800, 100), 'STAFF ROSTER', font(56, True), '#30363a')
cols = [40, 200, 470, 760]
rows = [('Date', 'Shift', 'Staff'), ('10/27', 'Morning', 'J. Wang'), ('10/28', 'Evening', 'F. Liu'),
        ('10/29', 'Closing clean', 'X. Chen')]
for j, row in enumerate(rows):
    y = 120 + j * 110
    d.line((40, y, 760, y), fill='#5d676c', width=3)
    for i, cell in enumerate(row):
        d.text((cols[i] + 18, y + 30), cell, font=font(38, j == 0), fill='#30363a' if j else '#56636a')
d.line((40, 560, 760, 560), fill='#5d676c', width=3)
for x in cols:
    d.line((x, 120, x, 560), fill='#5d676c', width=3)
im.save(OUT / 'T_Roster.png')

# CRT training tape, still frame (swap for a video texture in Unity).
im = Image.new('RGB', (640, 480), '#1d3f8c')
d = ImageDraw.Draw(im)
d.text((30, 24), '► PLAY', font=font(34, True), fill='#e8f0ff')
d.text((470, 24), '00:00:07', font=font(30), fill='#e8f0ff')
centered(d, (0, 150, 640, 260), 'STAFF TRAINING', font(64, True), '#ffffff')
centered(d, (0, 260, 640, 340), 'Closing Procedure  ·  Part 1', font(36), '#cfe0ff')
for y in range(0, 480, 4):
    d.line((0, y, 640, y), fill='#183677')
im.save(OUT / 'T_CRT_Screen.png')

# Opening flyer, A4 proportion.
im = Image.new('RGB', (512, 724), '#f8f8f0')
d = ImageDraw.Draw(im)
d.text((44, 46), 'GRAND', font=font(68, True), fill='#b33135')
d.text((44, 118), 'OPENING', font=font(68, True), fill='#b33135')
d.text((48, 196), 'Welcome to Dawn Aquatic Center', font=font(24), fill='#4a6978')
d.rectangle((42, 240, 470, 450), fill='#bddde5')
for y in range(265, 450, 36):
    d.arc((45, y - 25, 190, y + 25), 0, 180, fill='#77b4c5', width=3)
    d.arc((190, y - 25, 335, y + 25), 0, 180, fill='#77b4c5', width=3)
for i, s in enumerate(['Open from October 29, 1999', 'Please return equipment after use', 'Thank you for visiting']):
    d.text((54, 503 + i * 55), s, font=font(26), fill='#58747b')
im.save(OUT / 'T_Flyer_Opening.png')

# Clock face, mapped onto a disc (UV circle inscribed in the square).
im = Image.new('RGB', (512, 512), '#d9dde0')
d = ImageDraw.Draw(im)
d.ellipse((6, 6, 506, 506), fill='#fbfbf8')
import math
for k in range(60):
    a = math.radians(k * 6)
    r0 = 222 if k % 5 else 200
    d.line((256 + r0 * math.sin(a), 256 - r0 * math.cos(a), 256 + 236 * math.sin(a), 256 - 236 * math.cos(a)),
           fill='#2b2f33', width=3 if k % 5 else 8)
for n in range(1, 13):
    a = math.radians(n * 30)
    centered(d, (256 + 165 * math.sin(a) - 30, 256 - 165 * math.cos(a) - 30,
                 256 + 165 * math.sin(a) + 30, 256 - 165 * math.cos(a) + 30), str(n), font(40, True), '#2b2f33')
centered(d, (156, 320, 356, 360), 'DAWN', font(26, True), '#7a8a92')
im.save(OUT / 'T_ClockFace.png')

# Small signs.
im = Image.new('RGB', (600, 200), '#3a7f5a')
d = ImageDraw.Draw(im)
centered(d, (0, 10, 600, 130), 'STAFF EXIT', font(90, True), '#ffffff')
centered(d, (0, 125, 600, 190), 'EMPLOYEES ONLY', font(40, True), '#e4f2ea')
im.save(OUT / 'T_Sign_StaffExit.png')

im = Image.new('RGB', (600, 220), '#e9e4d6')
d = ImageDraw.Draw(im)
centered(d, (0, 10, 600, 140), 'LOST & FOUND', font(70, True), '#8e3b2f')
centered(d, (0, 140, 600, 210), 'Hand in items here', font(42), '#6c5b4c')
im.save(OUT / 'T_Sign_LostFound.png')

im = Image.new('RGB', (700, 160), '#2f6f8f')
d = ImageDraw.Draw(im)
centered(d, (0, 0, 700, 160), 'KICKBOARD RETURN', font(56, True), '#ffffff')
im.save(OUT / 'T_Sign_Kickboard.png')

# Painted floor marking in front of the return zone; RGBA so only the paint shows.
im = Image.new('RGBA', (1024, 512), (0, 0, 0, 0))
d = ImageDraw.Draw(im)
d.rounded_rectangle((10, 10, 1014, 502), radius=40, outline=(47, 111, 143, 235), width=22)
centered(d, (0, 50, 1024, 290), 'RETURN', font(210, True), (47, 111, 143, 235))
centered(d, (0, 300, 1024, 470), 'EQUIPMENT  ▲', font(100, True), (47, 111, 143, 235))
im.save(OUT / 'T_FloorMark_Return.png')

# Speaker grille.
im = Image.new('RGB', (256, 256), '#d8dadb')
d = ImageDraw.Draw(im)
for y in range(12, 256, 16):
    for x in range(12, 256, 16):
        d.ellipse((x - 4, y - 4, x + 4, y + 4), fill='#585e62')
im.save(OUT / 'T_SpeakerGrille.png')

# ---- detail pass: the things a real pool has

# Depth markings and the no-diving sign, set into the coping (4 cells across: 1.3 M, 1.0 M, NO DIVING, 0.0).
im = Image.new('RGB', (1024, 256), '#eef1f2')
d = ImageDraw.Draw(im)
for i, txt in enumerate(('1.3 M', '1.0 M', '', '0.6 M')):
    x0 = i * 256
    d.rectangle((x0 + 6, 6, x0 + 250, 250), outline='#c9d2d6', width=4)
    if txt:
        centered(d, (x0, 0, x0 + 256, 256), txt, font(78, True), '#1d2a30')
    else:                                     # no-diving pictogram: diver, red ring and slash
        d.ellipse((x0 + 28, 28, x0 + 228, 228), outline='#c0282d', width=18)
        d.line((x0 + 70, 168, x0 + 186, 92), fill='#1d2a30', width=16)          # body
        d.ellipse((x0 + 168, 70, x0 + 198, 100), fill='#1d2a30')                # head
        d.line((x0 + 60, 60, x0 + 196, 196), fill='#c0282d', width=18)
im.save(OUT / 'T_DepthMarks.png')

# Overflow gutter grating (one repeat = 0.5 m along the edge).
im = Image.new('RGB', (512, 128), '#f2f4f4')
d = ImageDraw.Draw(im)
for x in range(0, 512, 16):
    d.rectangle((x + 10, 8, x + 15, 120), fill='#56656c')
d.line((0, 4, 512, 4), fill='#c4ccd0', width=6)
d.line((0, 124, 512, 124), fill='#c4ccd0', width=6)
im.save(OUT / 'T_GutterGrate.png')

# CAUTION WET FLOOR A-frame sign.
im = Image.new('RGB', (512, 768), '#f2c21b')
d = ImageDraw.Draw(im)
d.polygon([(256, 70), (420, 360), (92, 360)], outline='#1d1d1d', fill='#f2c21b')
d.line((256, 70, 420, 360, 92, 360, 256, 70), fill='#1d1d1d', width=16)
d.ellipse((236, 140, 276, 180), fill='#1d1d1d')                                  # slipping figure
d.line((256, 180, 236, 270), fill='#1d1d1d', width=16)
d.line((236, 270, 290, 320), fill='#1d1d1d', width=14)
d.line((236, 270, 180, 330), fill='#1d1d1d', width=14)
d.line((250, 210, 310, 190), fill='#1d1d1d', width=12)
centered(d, (0, 420, 512, 540), 'CAUTION', font(96, True), '#1d1d1d')
centered(d, (0, 540, 512, 640), 'WET FLOOR', font(70, True), '#1d1d1d')
im.save(OUT / 'T_WetFloorSign.png')

# First-aid box front.
im = Image.new('RGB', (512, 384), '#2e8b57')
d = ImageDraw.Draw(im)
d.rectangle((206, 80, 306, 300), fill='#ffffff')
d.rectangle((146, 140, 366, 240), fill='#ffffff')
centered(d, (0, 310, 512, 370), 'FIRST AID', font(46, True), '#ffffff')
im.save(OUT / 'T_FirstAid.png')

# Water quality board by the clock.
im = Image.new('RGB', (768, 512), '#f6f5ef')
d = ImageDraw.Draw(im)
d.rectangle((0, 0, 768, 96), fill='#2f6f8f')
centered(d, (0, 0, 768, 96), 'TODAY\'S WATER', font(56, True), '#ffffff')
for i, (k, v) in enumerate((('Water temp', '27 °C'), ('Air temp', '29 °C'), ('pH', '7.4'), ('Chlorine', '1.5 mg/L'))):
    y = 130 + i * 90
    d.text((50, y), k, font=font(44), fill='#28414d')
    d.text((500, y), v, font=font(44, True), fill='#28414d')
    d.line((40, y + 70, 728, y + 70), fill='#cfd8dc', width=3)
im.save(OUT / 'T_WaterBoard.png')

# Grime strip where walls meet the wet floor (RGBA, darkest at the bottom; tiles every 4 m).
W_, H_ = 2048, 128
im = Image.new('RGBA', (W_, H_), (0, 0, 0, 0))
px = im.load()
rr = random.Random(5)
heights = [0] * W_
h = 40.
for x in range(W_):
    h = max(14., min(90., h + rr.uniform(-3, 3)))
    heights[x] = h
for x in range(W_):
    top = H_ - heights[x]                                  # grime rises a wavy height from the bottom edge
    for y in range(int(top), H_):
        px[x, y] = (88, 84, 70, int(min(150, 30 + (y - top) / heights[x] * 120)))
im.filter(ImageFilter.GaussianBlur(3)).save(OUT / 'T_GrimeBand.png')

# Wear patches: scuffed, slightly darker blotches for the walking lines on the deck (RGBA).
im = Image.new('RGBA', (512, 512), (0, 0, 0, 0))
d = ImageDraw.Draw(im)
for _ in range(260):
    x, y, s = 256 + rr.gauss(0, 70), 256 + rr.gauss(0, 70), rr.uniform(6, 30)
    d.ellipse((x - s, y - s * .6, x + s, y + s * .6), fill=(96, 92, 80, rr.randint(14, 40)))
im.filter(ImageFilter.GaussianBlur(6)).save(OUT / 'T_WearPatch.png')

print('TEXTURES_OK', OUT)
