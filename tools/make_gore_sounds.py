# Makes the sounds of a limb that is shot off and lands.   python3 tools/make_gore_sounds.py
# All from scratch, no samples: a bone that cracks (a few very short, dry snaps), flesh and cloth that tear (noise in grains
# that get closer together), and wet drops afterwards. Landing: a dull thump of meat, a slap, and a bit of squelch.
import os, wave
import numpy as np
from scipy.signal import butter, sosfilt

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "sounds")
rng = np.random.default_rng(1227)


def t(d): return np.arange(int(SR * d)) / SR
def noise(d): return rng.uniform(-1, 1, int(SR * d))
def band(x, lo, hi): return sosfilt(butter(2, [lo, hi], "bandpass", fs=SR, output="sos"), x)
def hit(x, d, a=.001): n = np.arange(len(x)) / SR; return x * np.minimum(1, n / a) * np.exp(-n / d)
def norm(x): return x / (np.abs(x).max() + 1e-9)
def sweep(d, f0, f1): return np.sin(2 * np.pi * np.cumsum(f0 * (f1 / f0) ** (t(d) / d)) / SR)


def put(out, at, x, gain):
    i = int(at * SR)
    x = x[:max(0, len(out) - i)]
    out[i:i + len(x)] += x * gain


def drop(size):
    """A wet blob: a short tone that jumps up, like a bubble closing, with a bit of splash."""
    f = rng.uniform(380, 900) / size
    return hit(sweep(.05, f, f * rng.uniform(1.5, 2.4)), .010 * size, .003) * .6 + hit(norm(band(noise(.05), 700, 3800)), .007 * size) * .6


def wet(out, start, length, many, gain):
    for _ in range(many):
        at = start + length * rng.random() ** 1.7
        put(out, at, drop(rng.uniform(.7, 1.8)), gain * rng.uniform(.25, 1) * (1 - .6 * (at - start) / length))


def save(name, x, peak):
    x = norm(np.tanh(norm(x) * 1.7)) * peak
    n = int(SR * .05)
    x[-n:] *= np.linspace(1, 0, n)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1), w.setsampwidth(2), w.setframerate(SR)
        w.writeframes((x * 32767).astype("<i2").tobytes())
    print(name)


for k in (1, 2, 3):
    out = np.zeros(int(SR * .85))
    put(out, 0, hit(sweep(.18, 170, 55), .045), .9)
    for at in np.cumsum(rng.uniform(.004, .022, 4)):                            # the bone
        put(out, at, hit(norm(band(noise(.04), 900, rng.uniform(3500, 6500))), .0035), rng.uniform(.5, 1))
        put(out, at, hit(np.sin(2 * np.pi * rng.uniform(700, 1300) * t(.05)), .006), .35)
    at = .02
    while at < .24:                                                             # the tearing
        put(out, at, hit(norm(band(noise(.03), 350, 2600)), rng.uniform(.004, .012), .002), .55 * (1 - at / .3))
        at += rng.uniform(.003, .011)
    wet(out, .05, .65, 26, .4)
    save(f"limb_off{k}", out, .92)

for k in (1, 2):
    out = np.zeros(int(SR * .5))
    put(out, 0, hit(sweep(.2, 130, 48), .05, .003), 1)
    put(out, .002, hit(norm(band(noise(.12), 250, 1500)), .022, .002), .7)
    put(out, .09 + .02 * k, hit(sweep(.12, 110, 55), .03, .003), .35)
    wet(out, .01, .3, 12, .3)
    save(f"limb_land{k}", out, .8)
