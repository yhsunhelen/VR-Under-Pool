"""Corridor posters from Ernst Haeckel, Kunstformen der Natur (1904), public domain. Three stages of decay."""
import numpy as np, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageOps
SRC = "/mnt/user-data/uploads/Downloads/"
W, H = 1024, 1536
SERIF = "/usr/share/fonts/truetype/crosextra/Caladea-Bold.ttf"; SERIF_I = "/usr/share/fonts/truetype/crosextra/Caladea-Italic.ttf"
SANS = "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"; SANSB = "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf"
POSTERS = [  # name, plate, title, latin, line, stage
    ("Ferns", "Filicinae", "FERNS", "Filicinae", "They love the warm, wet air of the pool hall.", 0),
    ("Orchids", "Orchidae", "ORCHIDS", "Orchidaceae", "Our lobby orchids are watered every Monday.", 0),
    ("Mosses", "Muscinae", "MOSSES", "Muscinae", "A carpet of moss holds twenty times its weight in water.", 0),
    ("Lichens", "Lichenes", "LICHENS", "Lichenes", "Two lives grown into one. Please do not touch.", 0),
    ("CupFungi", "Ascomycetes", "CUP FUNGI", "Ascomycetes", "Report any growth on tiles to the duty attendant.", 1),
    ("Mosses_Damp", "Muscinae", "MOSSES", "Muscinae", "A carpet of moss holds twenty times its weight in water.", 1),
    ("Mushrooms", "Basimycetes", "MUSHROOMS", "Basidiomycetes", "It came from the water. It remembers the water.", 2),
    ("Lichens_Bloom", "Lichenes", "LICHENS", "Lichenes", "Two lives grown into one. Please do not leave.", 2),
]
rng = np.random.default_rng(29)

def fbm(h, w, scale, oct=5, seed=0):
    r = np.random.default_rng(seed); out = np.zeros((h, w)); amp = 1
    for o in range(oct):
        s = max(2, int(scale * 2 ** o)); n = r.random((s, int(s * w / h) + 2))
        n = np.array(Image.fromarray((n * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)) / 255.0
        out += n * amp; amp *= .5
    return out / out.max()

def poster(name, plate, title, latin, line, stage, seed):
    paper = np.ones((H, W, 3)) * np.array([236, 229, 212]) / 255
    paper *= (0.94 + 0.06 * fbm(H, W, 6, seed=seed))[..., None]
    im = Image.fromarray((paper * 255).astype(np.uint8)); d = ImageDraw.Draw(im)
    # header band
    d.rectangle([0, 0, W, 118], fill=(32, 92, 104))
    f = ImageFont.truetype(SANSB, 30); t = "DAWN AQUATIC CENTER"; d.text(((W - d.textlength(t, font=f)) / 2, 26), t, font=f, fill=(236, 240, 232))
    f = ImageFont.truetype(SANS, 20); t = "INDOOR GREENERY PROGRAMME  ·  1999"; d.text(((W - d.textlength(t, font=f)) / 2, 72), t, font=f, fill=(190, 222, 220))
    # plate
    p = Image.open(SRC + "Haeckel_" + plate + ".jpg").convert("RGB")
    p = ImageOps.crop(p, border=int(p.size[0] * 0.035))
    pw = 820; ph = int(p.size[1] * pw / p.size[0]); ph = min(ph, 1060); p = ImageOps.fit(p, (pw, ph), Image.LANCZOS)
    x0, y0 = (W - pw) // 2, 150
    d.rectangle([x0 - 10, y0 - 10, x0 + pw + 10, y0 + ph + 10], fill=(40, 46, 44))
    im.paste(p, (x0, y0))
    y = y0 + ph + 30
    f = ImageFont.truetype(SERIF, 96); d.text(((W - d.textlength(title, font=f)) / 2, y), title, font=f, fill=(30, 52, 56)); y += 106
    f = ImageFont.truetype(SERIF_I, 34); t = latin; d.text(((W - d.textlength(t, font=f)) / 2, y), t, font=f, fill=(92, 110, 108)); y += 52
    f = ImageFont.truetype(SANS, 24); d.text(((W - d.textlength(line, font=f)) / 2, y), line, font=f, fill=(60, 70, 70))
    f = ImageFont.truetype(SANS, 15); t = "Plate: Ernst Haeckel, Kunstformen der Natur (1904). Public domain."
    d.text(((W - d.textlength(t, font=f)) / 2, H - 34), t, font=f, fill=(120, 126, 122))
    a = np.asarray(im).astype(np.float32) / 255
    yy, xx = np.mgrid[0:H, 0:W] / np.array([H, W])[:, None, None]
    if stage >= 1:   # water damage: tide lines from the bottom, faded ink, foxing, sag shadow
        n = fbm(H, W, 3, seed=seed + 1)
        tide = np.clip((yy - 0.55 - 0.18 * n) * 5, 0, 1)
        a = a * (1 - 0.18 * tide[..., None]) + np.array([0.55, 0.48, 0.32]) * 0.18 * tide[..., None]
        edge = np.abs(np.gradient(tide)[0]) * 40; a -= np.clip(edge, 0, .35)[..., None] * np.array([.25, .3, .4])
        a = a * 0.9 + 0.1 * a.mean(2, keepdims=True)
        for _ in range(140):
            cy, cx, r = rng.integers(0, H), rng.integers(0, W), rng.uniform(2, 9)
            m = ((yy * H - cy) ** 2 + (xx * W - cx) ** 2) < r * r
            a[m] = a[m] * 0.75 + np.array([.42, .32, .18]) * .25
        # mould creeping in from the corners
        mold = fbm(H, W, 18, seed=seed + 2) * np.clip(1 - np.minimum.reduce([xx, 1 - xx, 1 - yy]) * (9 if stage == 1 else 5), 0, 1)
        mm = np.clip((mold - .3) * 3, 0, 1)[..., None] * (0.85 if stage == 1 else 1)
        a = a * (1 - mm) + mm * np.array([.20, .30, .18])
    if stage >= 2:   # the colour: oil-film sheen bleeding through the paper, magenta shift, heavy moss
        n = fbm(H, W, 4, seed=seed + 3)
        ph = (n * 6 + yy * 3) * 2 * np.pi
        film = np.stack([np.sin(ph) * .5 + .5, np.sin(ph + 2.1) * .5 + .5, np.sin(ph + 4.2) * .5 + .5], -1)
        amt = np.clip((n - .5) * 2.2, 0, 1)[..., None] * 0.35
        a = a * (1 - amt) + (a * 0.4 + film * 0.75) * amt
        moss = fbm(H, W, 30, seed=seed + 4) * np.clip(1 - np.minimum.reduce([xx, 1 - xx, yy * 1.6, 1 - yy]) * 6, 0, 1)
        mm = np.clip((moss - .25) * 4, 0, 1)[..., None]
        a = a * (1 - mm) + mm * (np.array([.12, .26, .12]) + .1 * fbm(H, W, 60, 3, seed + 5)[..., None])
        a = a * np.array([1.0, .92, 1.04])
    a = np.clip(a, 0, 1)
    out = Image.fromarray((a * 255).astype(np.uint8))
    out.save(f"Poster_{name}.jpg", quality=90)
    return out

ims = [poster(*p, seed=i * 11) for i, p in enumerate(POSTERS)]
sheet = Image.new("RGB", (256 * 8, 384)); [sheet.paste(im.resize((256, 384)), (256 * i, 0)) for i, im in enumerate(ims)]
sheet.save("poster_sheet.jpg")
