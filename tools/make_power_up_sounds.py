# Makes the power-up sounds (synthesized, no samples). Run:  python3 tools/make_power_up_sounds.py
# What the timing follows: in zombies games a pickup call is one hard hit at once, about 1.5 s of
# body, then a 1 s tail, and the last seconds of a power-up tick once a second, low then high.
import os, wave
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "sounds")
rng = np.random.default_rng(66)


def t(d): return np.arange(int(SR * d)) / SR
def noise(d): return rng.uniform(-1, 1, int(SR * d))
def band(x, lo, hi): return sosfilt(butter(2, [lo, hi], "bandpass", fs=SR, output="sos"), x)
def low(x, c): return sosfilt(butter(2, c, "lowpass", fs=SR, output="sos"), x)
def hit(x, d, a=.002): n = np.arange(len(x)) / SR; return x * np.minimum(1, n / a) * np.exp(-n / d)


def mix(parts, total):
    out = np.zeros(int(SR * total))
    for at, x, g in parts:
        i = int(at * SR)
        out[i:i + len(x)] += x[:len(out) - i] * g
    return out


def room(x, d=1.0, wet=.3):
    n = noise(d * 1.6) * np.exp(-t(d * 1.6) / (d / 4))
    r = fftconvolve(x, low(n, 4500))
    x = np.concatenate([x, np.zeros(len(r) - len(x))])
    return x / np.abs(x).max() + wet * r / np.abs(r).max()


def bell(f, d, ratios=(1, 2.0, 2.76, 5.40), gains=(1, .5, .35, .15)):
    x = t(d * 4)
    return sum(g * np.sin(2 * np.pi * f * r * x + k) * np.exp(-x / (d / (1 + .6 * k))) for k, (r, g) in enumerate(zip(ratios, gains))) * np.minimum(1, x / .001)


def sweep(d, f0, f1): return np.sin(2 * np.pi * np.cumsum(f0 * (f1 / f0) ** (t(d) / d)) / SR)
def boom(d, f0=110, f1=34): return hit(np.tanh(sweep(d, f0, f1) * 2.2), d / 4)


def growl(f, d):
    """A dark, slightly sour chord, like a low choir."""
    x = t(d)
    out = 0
    for r, g in ((1, 1), (1.189, .8), (1.498, .7), (2.0, .4)):
        for det in (-.006, 0, .007):
            ph = 2 * np.pi * f * r * (1 + det) * x + .25 * np.sin(2 * np.pi * 4.7 * x + 9 * det * 100)
            out = out + g * sum(np.sin(k * ph) / k ** 1.3 for k in range(1, 9))
    vowel = band(out, 380, 760) * 1.3 + band(out, 900, 1300) * .5 + low(out, 240)
    return vowel * np.minimum(1, x / .06) * np.minimum(1, (d - x) / (d * .5))


def save(name, x, peak, tail=True):
    x = x / np.abs(x).max() * peak
    if tail:
        n = int(SR * .05)
        x[-n:] *= np.linspace(1, 0, n)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype("<i2").tobytes())
    print(name, "%.2f s" % (len(x) / SR))


strike = mix([(0, boom(.9), 1), (0, hit(band(noise(.3), 900, 5000), .03), .8)], 1.0)

# it appears where the zombie fell: a breath in, then a small chord of bells
breath = band(noise(.35), 500, 3000) * (t(.35) / .35) ** 2
save("power_drop", room(mix([(0, breath, .5), (.3, boom(.6, 90, 45), .6)] + [(.3 + .07 * i, bell(f, .35), .35) for i, f in enumerate((392, 466, 587, 784))], 1.6), 1.0, .35), .7)

# the hum it makes while it floats there. Whole numbers of waves in 4 s, so it loops without a click
x = t(4.0)
hum = sum(g * np.sin(2 * np.pi * f * x + p) for f, g, p in ((98, 1, 0), (98.5, .8, 1), (147, .5, 2), (196.25, .45, 0), (293.5, .2, 1), (392.25, .16, 2), (588, .07, 0)))
save("power_hum", hum * (1 + .25 * np.sin(2 * np.pi * .5 * x)), .5, tail=False)

# Max Ammo: the hit, then rounds and a lid slamming home
def clank(f, d=.05): return mix([(0, bell(f, d, (1, 2.37, 3.9, 6.1), (1, .7, .5, .3)), 1), (0, hit(band(noise(.1), 1500, 7000), .012), 1)], .5)
save("power_ammo", room(mix([(0, strike, 1.2), (.10, clank(410), .5), (.20, clank(520), .5), (.27, clank(470), .45), (.46, clank(230, .09), 1.0), (.46, boom(.4, 160, 60), .7),
    (.02, growl(73.4, 1.3), .10)], 1.7), 1.0, .3), .85)

# Double Points: the hit, then two rising bursts of coins
coins = [(.08 + at, bell(f, .16, (1, 2.4, 4.1, 6.2), (1, .6, .4, .2)), .32) for at, f in ((0, 1175), (.06, 1480), (.12, 1760), (.38, 1480), (.44, 1865), (.50, 2217), (.56, 2349))]
save("power_double", room(mix([(0, strike, 1.0), (.02, growl(82.4, 1.2), .08)] + coins, 1.7), 1.0, .3), .8)

# Instant Kill: the hit, a tolling bell and the low choir
save("power_skull", room(mix([(0, strike, 1.3), (0, bell(116.5, 1.1, (1, 1.19, 2.0, 2.51), (1, .7, .6, .3)), .55), (.05, growl(58.3, 1.9), .20)], 2.2), 1.6, .4), .9)

# Nuke: a crack, a very low blast and rubble rolling away
d = 3.6
roll = low(noise(d), 260) * np.exp(-t(d) / .9) * (1 + .5 * low(noise(d), 8) / .03).clip(.3, 2)
save("power_nuke", room(np.tanh(mix([(0, hit(band(noise(.5), 300, 8000), .09), 1.4), (0, boom(3.2, 95, 22), 1.6), (.03, roll / np.abs(roll).max(), 1.3), (.05, hit(band(noise(3), 150, 1200), .5, .05), .8)], d) * 1.4), 1.8, .35), .95)

# the last seconds of a timed power-up: tick, tock. Then it's over
save("power_tick", hit(sweep(.12, 392, 385), .035) + mix([(.0, hit(band(noise(.02), 2000, 6000), .004), .3)], .12), .6)
save("power_tock", hit(sweep(.12, 784, 770), .035) + mix([(.0, hit(band(noise(.02), 2000, 6000), .004), .3)], .12), .6)
save("power_end", room(mix([(0, hit(sweep(.7, 392, 98), .25, .01), 1), (0, hit(sweep(.7, 466, 116), .25, .01), .6)], .8), .7, .3), .6)
