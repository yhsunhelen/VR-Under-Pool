"""Texture helpers shared by the make_*_textures.py scripts."""
import math
import numpy as np
from PIL import Image, ImageFilter


def tileable_noise(N, scale, seed):
    """Smooth tileable noise in [0,1]: blurred random field wrapped before blurring."""
    r = np.random.default_rng(seed)
    small = r.random((N // scale, N // scale)).astype(np.float32)
    im = Image.fromarray((small * 255).astype(np.uint8)).resize((N, N), Image.BICUBIC)
    tiled = Image.new('L', (N * 3, N * 3))
    for i in range(3):
        for j in range(3):
            tiled.paste(im, (i * N, j * N))
    tiled = tiled.filter(ImageFilter.GaussianBlur(scale / 2))
    return np.asarray(tiled.crop((N, N, 2 * N, 2 * N)), np.float32) / 255


def sky(zenith, horizon, glow, ground, cloud_col, u_sun=.84, sun_el=6., cloud_amt=.55, seed=7, W=4096, Hh=2048):
    """360-degree sky as a float RGB array (equirectangular: u = azimuth, v = elevation, top = zenith).
    The sun (or its after-glow, if sun_el < 0) sits at azimuth u_sun. Also returns the elevation and the
    angular distance to the sun per pixel, so callers can add stars or other overlays."""
    v = (np.arange(Hh, dtype=np.float32)[:, None] + .5) / Hh
    u = (np.arange(W, dtype=np.float32)[None, :] + .5) / W
    elev = (.5 - v) * math.pi                                   # +pi/2 up ... -pi/2 down
    t = np.clip(np.sin(np.maximum(elev, 0)), 0, 1) ** .55
    col = np.array(horizon)[None, None] * (1 - t[..., None]) + np.array(zenith)[None, None] * t[..., None]
    col = np.broadcast_to(col, (Hh, W, 3)).copy()
    # sun glow: angular distance to the sun direction
    az = (u - u_sun) * 2 * math.pi
    se = math.radians(sun_el)
    cosang = np.sin(elev) * math.sin(se) + np.cos(elev) * math.cos(se) * np.cos(az)
    ang = np.arccos(np.clip(cosang, -1, 1))
    disc = 1.5 if sun_el > 0 else 0.                            # no visible disc once the sun has set
    col += np.array(glow)[None, None] * (np.exp(-(ang / .35) ** 2) * .9 + np.exp(-(ang / .05) ** 2) * disc)[..., None]
    # soft clouds: horizontal streaks, thicker near the horizon, fading below it
    r = np.random.default_rng(seed)
    cl = Image.fromarray((r.random((64, 256)) * 255).astype(np.uint8)).resize((W, Hh // 2), Image.BICUBIC)
    cl = np.asarray(cl.filter(ImageFilter.GaussianBlur(22 * W / 4096)), np.float32) / 255
    cl = np.vstack([cl, np.zeros((Hh - Hh // 2, W), np.float32)])
    band = np.clip(1 - np.abs(elev - .25) / .45, 0, 1)
    a = np.clip((cl - .45) * 3, 0, 1) * band * cloud_amt
    cc = np.array(cloud_col)[None, None] + np.array(glow)[None, None] * np.exp(-(ang / .6) ** 2)[..., None] * .5
    col = col * (1 - a[..., None]) + cc * a[..., None]
    fade = np.clip(-elev / .15, 0, 1)[..., None]              # below the horizon: hazy ground colour
    col = np.where((elev < 0)[..., None], col * (1 - fade) + np.array(ground)[None, None] * fade, col)
    return col, elev, ang


def save_rgb(arr, path):
    Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8), 'RGB').save(path)
