# Makes the sounds of the wooden targets on the shooting range.   python3 tools/make_range_sounds.py
# A bullet through plywood is a short, dry crack (the fibres), the panel's own dull knock (free bending modes of a sheet, a few
# hundred hertz, gone in a tenth of a second) and splinters pattering down. Everything is made from scratch, no samples.
import os, wave
import numpy as np
from scipy.signal import butter, sosfilt

SR = 44100
HERE = os.path.dirname(os.path.abspath(__file__))
rng = np.random.default_rng(100)


def t(d): return np.arange(int(SR * d)) / SR
def band(x, lo, hi): return sosfilt(butter(2, [lo, hi], "bandpass", fs=SR, output="sos"), x)
def noise(d): return rng.uniform(-1, 1, int(SR * d))
def fade(x, d, a=.0006): n = np.arange(len(x)) / SR; return x * np.minimum(1, n / a) * np.exp(-n / d)
def norm(x): return x / (np.abs(x).max() + 1e-9)


def panel(low, d):
    """A knocked sheet of wood: the modes of a plate that hangs free, the higher the shorter."""
    x = t(d)
    out = np.zeros_like(x)
    for k, g in ((1, 1), (1.47, .8), (2.09, .7), (2.56, .45), (3.9, .3), (5.3, .22)):
        f = low * k * rng.uniform(.97, 1.03)
        out += g * np.sin(2 * np.pi * f * x + rng.uniform(0, 6)) * np.exp(-x / (.055 / k ** .6))
    return norm(out) * np.minimum(1, x / .0008)


def splinters(d, n, first):
    out = np.zeros(int(SR * d))
    for _ in range(n):
        at = int(SR * min(first + rng.exponential(.07), d - .03))
        f = rng.uniform(1800, 5200)
        bit = fade(band(noise(.02), f * .7, f * 1.3), .003) * rng.uniform(.1, 1)
        out[at:at + len(bit)] += bit
    return norm(out)


def mix(total, *parts):
    out = np.zeros(int(SR * total))
    for at, x, g in parts:
        i = int(at * SR)
        x = x[:len(out) - i]
        out[i:i + len(x)] += x * g
    return out


def save(name, x, loud):
    x = np.tanh(norm(x) * 1.3)
    x[-400:] *= np.linspace(1, 0, 400)
    data = (norm(x) * loud * 32767).astype(np.int16).tobytes()
    for folder in ("assets/sounds", "unity/Assets/Resources/Sounds"):
        with wave.open(os.path.join(HERE, "..", folder, name + ".wav"), "wb") as w:
            w.setnchannels(1), w.setsampwidth(2), w.setframerate(SR)
            w.writeframes(data)


for i, low in enumerate((235, 270, 210)):
    save(f"wood_hit{i + 1}", mix(.42, (0, fade(band(noise(.06), 900, 7500), .007), 1), (.001, panel(low, .3), .8),
                                 (.004, fade(band(noise(.09), 300, 1400), .022), .5), (0, splinters(.42, 9, .05), .16)), .85)
# flat on its back: the whole sheet slaps the dirt, bounces once, the hinge rattles
save("wood_fall", mix(.9, (0, fade(band(noise(.25), 60, 500), .06), 1), (0, panel(92, .5), .9), (.002, fade(band(noise(.1), 700, 3500), .015), .45),
                      (.17, panel(110, .3), .35), (.17, fade(band(noise(.12), 80, 900), .03), .35), (.2, splinters(.5, 12, .02), .1)), .85)
# pulled up again: a dry creak, then the stop
creak = sum(np.sin(2 * np.pi * np.cumsum(f * (1 + .25 * t(.55) / .55 + .02 * np.sin(2 * np.pi * 9 * t(.55)))) / SR) * g for f, g in ((310, 1), (655, .6), (1240, .35), (2110, .2)))
grip = (np.sin(2 * np.pi * np.cumsum(38 + 30 * t(.55) / .55) / SR) > .55) * np.sin(np.pi * t(.55) / .55)
save("wood_up", mix(.95, (0, band(creak * grip, 250, 4000), .35), (.6, panel(180, .25), 1), (.6, fade(band(noise(.08), 300, 3000), .012), .7)), .6)
