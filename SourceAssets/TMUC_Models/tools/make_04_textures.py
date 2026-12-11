"""Textures for 04_Corridor (the staff corridor between rooms). Tiles and decay come from the room sets.
Calendar and staff board have one version per level: they carry the story in the corridor."""
import calendar
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageFilter

OUT = Path(__file__).resolve().parents[1] / 'output' / '04_Corridor' / 'textures'
OUT.mkdir(parents=True, exist_ok=True)
BOLD = 'C:/Windows/Fonts/arialbd.ttf'
REG = 'C:/Windows/Fonts/arial.ttf'


def font(size, bold=False):
    return ImageFont.truetype(BOLD if bold else REG, size)


def centered(d, box, text, f, fill):
    b = d.textbbox((0, 0), text, font=f)
    d.text((box[0] + (box[2] - box[0] - (b[2] - b[0])) / 2 - b[0],
            box[1] + (box[3] - box[1] - (b[3] - b[1])) / 2 - b[1]), text, font=f, fill=fill)


# ---- wall calendar, 0.4 m x 0.55 m: the date drifts from ten minutes to nine days to a hundred years
def wall_calendar(name, year, month, crossed, circled, faded=False):
    im = Image.new('RGB', (640, 880), '#f6f3ea')
    d = ImageDraw.Draw(im)
    d.rectangle((0, 0, 640, 300), fill='#bfdce6')
    d.ellipse((150, 70, 490, 250), fill='#e9f4f7', outline='#7fb4c6', width=6)   # pool photo, very simple
    for y in range(110, 230, 26):
        d.arc((190, y - 18, 320, y + 18), 0, 180, fill='#7fb4c6', width=4)
        d.arc((320, y - 18, 450, y + 18), 0, 180, fill='#7fb4c6', width=4)
    centered(d, (0, 310, 640, 380), '%s %d' % (calendar.month_name[month].upper(), year), font(54, True), '#28414d')
    centered(d, (0, 380, 640, 420), 'Dawn Aquatic Center', font(26), '#6b8590')
    for i, wd in enumerate('MTWTFSS'):
        centered(d, (40 + i * 80, 430, 120 + i * 80, 470), wd, font(28, True), '#56636a')
    first, n = calendar.monthrange(year, month)
    for day in range(1, n + 1):
        k = first + day - 1
        x, y = 40 + (k % 7) * 80, 480 + (k // 7) * 66
        centered(d, (x, y, x + 80, y + 60), str(day), font(30), '#30363a')
        if day in crossed:
            d.line((x + 18, y + 12, x + 62, y + 50), fill='#b33135', width=4)
            d.line((x + 62, y + 12, x + 18, y + 50), fill='#b33135', width=4)
        if day == circled:
            d.ellipse((x + 8, y + 2, x + 72, y + 58), outline='#b33135', width=5)
    if faded:   # sun-bleached and water-ringed
        im = Image.blend(im, Image.new('RGB', im.size, '#ece6d6'), .45)
        d = ImageDraw.Draw(im)
        for k in range(3):
            d.ellipse((380 - k * 70, 600 - k * 40, 600 - k * 30, 820 - k * 20), outline='#c8bea4', width=6)
    im.save(OUT / name)


wall_calendar('T_Calendar_L1.png', 1999, 10, set(range(1, 29)), 29)
wall_calendar('T_Calendar_L2.png', 1999, 11, set(range(1, 7)), 7)                    # nine days on
wall_calendar('T_Calendar_L3.png', 2099, 10, set(), 29, faded=True)                 # a hundred years


# ---- staff of the month board, 0.9 m x 0.6 m. X. Chen's photo turns into the child from the swim pass.
def staff_board(name, level):
    im = Image.new('RGB', (1080, 720), '#2f6f8f')
    d = ImageDraw.Draw(im)
    centered(d, (0, 10, 1080, 90), 'STAFF OF THE MONTH', font(56, True), '#ffffff')
    centered(d, (0, 80, 1080, 120), 'Dawn Aquatic Center  ·  October 1999', font(26), '#cfe0ff')
    names = ['J. Wang', 'F. Liu', 'M. Zhou', 'X. Chen']
    for i, nm in enumerate(names):
        x = 40 + i * 255
        d.rectangle((x, 150, x + 220, 600), fill='#f3f1ea')
        child = nm == 'X. Chen' and level >= 2
        blank = level == 3 and not child
        d.rectangle((x + 20, 170, x + 200, 460), fill='#cfdbe0')
        if not blank:
            if child:          # smaller head, smaller shoulders: the swim-pass photo
                d.ellipse((x + 75, 230, x + 145, 305), fill='#8fa4ad')
                d.rounded_rectangle((x + 60, 305, x + 160, 460), radius=30, fill='#8fa4ad')
            else:
                d.ellipse((x + 65, 200, x + 155, 295), fill='#8fa4ad')
                d.rounded_rectangle((x + 40, 295, x + 180, 460), radius=36, fill='#8fa4ad')
            centered(d, (x, 480, x + 220, 530), nm, font(34, True), '#28414d')
            centered(d, (x, 530, x + 220, 570), 'Cleaner' if nm == 'X. Chen' else 'Lifeguard', font(24), '#6b8590')
        else:
            d.rectangle((x + 20, 170, x + 200, 460), fill='#e4e8e6')                  # photo gone
    if level >= 2:   # pin marks and tide lines creep in
        d = ImageDraw.Draw(im)
        for k in range(4):
            y0 = 690 - k * 22
            d.line([(x_, y0 + 6 * ((x_ // 40) % 2)) for x_ in range(0, 1081, 40)], fill='#5f8aa0', width=4)
    im.save(OUT / name)


for lv in (1, 2, 3):
    staff_board('T_StaffBoard_L%d.png' % lv, lv)

# ---- signs
im = Image.new('RGB', (600, 200), '#3a7f5a')
d = ImageDraw.Draw(im)
centered(d, (0, 10, 600, 130), 'POOL HALL  ►', font(66, True), '#ffffff')
centered(d, (0, 125, 600, 190), 'STAFF ONLY', font(40, True), '#e4f2ea')
im.save(OUT / 'T_Sign_PoolHall.png')

im = Image.new('RGB', (500, 260), '#f4f2ea')
d = ImageDraw.Draw(im)
d.rectangle((0, 0, 500, 260), outline='#b33135', width=16)
centered(d, (0, 20, 500, 150), 'NO RUNNING', font(60, True), '#b33135')
centered(d, (0, 150, 500, 230), 'Wet floor', font(46), '#28414d')
im.save(OUT / 'T_Sign_NoRunning.png')

im = Image.new('RGB', (512, 128), '#e9e4d6')
d = ImageDraw.Draw(im)
for i, nm in enumerate(['WANG', 'LIU', 'ZHOU', 'CHEN', '']):
    centered(d, (i * 102, 0, (i + 1) * 102, 128), nm, font(28, True), '#30363a')
    d.line(((i + 1) * 102, 0, (i + 1) * 102, 128), fill='#9aa0a3', width=3)
im.save(OUT / 'T_LockerTags.png')

im = Image.new('RGB', (256, 256), '#7d868b')
d = ImageDraw.Draw(im)
for y in range(30, 230, 22):
    d.rounded_rectangle((40, y, 216, y + 10), radius=5, fill='#3c4245')
im.save(OUT / 'T_LockerVent.png')

print('TEXTURES_04_OK', OUT)
