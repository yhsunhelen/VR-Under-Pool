"""Procedural placeholder audio for the Unity scenes (no downloads): seamless loops plus a PA chime.
Usage: python tools/make_unity_audio.py <out_dir>"""
import numpy as np, wave, sys, os
SR = 44100
OUT = sys.argv[1]
r = np.random.default_rng(7)

def save(name, x):
    x = x / (np.abs(x).max() + 1e-9) * .8
    with wave.open(os.path.join(OUT, name), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype(np.int16).tobytes())
    print(name, round(len(x) / SR, 1), 's')

def loop_noise(sec, lo, hi):
    """Band-limited noise built in the frequency domain, so it loops without a seam."""
    n = int(SR * sec)
    f = np.fft.rfftfreq(n, 1 / SR)
    spec = (r.normal(size=f.size) + 1j * r.normal(size=f.size)) * ((f > lo) & (f < hi)) / np.maximum(f, 1) ** .5
    return np.fft.irfft(spec, n)

def loop_env(sec, rate_hz, seed):
    """Slow seamless amplitude wobble: sum of sines with an integer number of cycles per loop."""
    t = np.arange(int(SR * sec)) / SR
    g = np.random.default_rng(seed)
    e = sum(g.uniform(.3, 1) * np.sin(2 * np.pi * round(rate_hz * k * sec) / sec * t + g.uniform(0, 6))
            for k in (1, 1.7, 2.9))
    return e

# Indoor pool: low wash plus lapping at the gutters.
sec = 20
wash = loop_noise(sec, 60, 900) * (1.2 + .35 * loop_env(sec, .15, 1))
lap = loop_noise(sec, 300, 3000) * np.clip(loop_env(sec, .6, 2), 0, None) ** 2
save('A_PoolAmbience_Loop.wav', wash + .5 * lap)

# Fluorescent ceiling hum: 60 Hz mains plus harmonics and a little buzz.
sec = 8
t = np.arange(SR * sec) / SR
hum = sum(a * np.sin(2 * np.pi * f * t) for f, a in ((120, 1), (240, .5), (360, .25), (480, .15)))
save('A_LightHum_Loop.wav', hum + .15 * loop_noise(sec, 2000, 6000))

# PA chime: three descending bell tones, the kind that comes before a closing announcement.
t = np.arange(int(SR * 3.2)) / SR
x = np.zeros_like(t)
for i, f in enumerate((784, 659, 523)):
    s = t - i * .55
    m = s >= 0
    x[m] += (np.sin(2 * np.pi * f * s[m]) + .3 * np.sin(2 * np.pi * 2 * f * s[m])) * np.exp(-s[m] * 2.2)
x = np.convolve(x, np.r_[1, np.zeros(2205), .35, np.zeros(4410), .15])[:len(t)]   # small-room echo
save('A_PA_Chime.wav', x)
