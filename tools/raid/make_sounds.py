"""
Makes the sounds that only raids use, from scratch (nothing recorded, so nothing to license):
  python3 tools/raid/make_sounds.py assets/sounds
Modelled on how the real things work: an electronic burglar siren sweeping 1.5-3 kHz twice a second through a horn;
a pea whistle (two close tones that flutter); handcuff pawls clicking over their teeth; hands in a nylon bag;
a safe dial's wheels dropping into place.
"""
import sys, os, wave
import numpy as np
from scipy.signal import butter, sosfilt

R = 44100
rng = np.random.default_rng(6)


def band(x, lo, hi, order=2):
    return sosfilt(butter(order, [lo, hi], "band", fs=R, output="sos"), x)


def t(sec):
    return np.arange(int(sec * R)) / R


def click(sec, freqs, decay, noise=.5):
    x = t(sec)
    out = sum(np.sin(2 * np.pi * f * x + rng.uniform(0, 6)) * np.exp(-x * decay * rng.uniform(.7, 1.4)) for f in freqs) / len(freqs)
    return out + noise * rng.normal(size=len(x)) * np.exp(-x * decay * 4)


def put(out, x, at, gain=1.0):
    i = int(at * R)
    n = min(len(x), len(out) - i)
    out[i:i + n] += x[:n] * gain


def alarm():
    x = t(1.95)
    f = 1500 + 1500 * (.5 - .5 * np.cos(2 * np.pi * 2.0 * x / 1.0)) ** .8
    ph = 2 * np.pi * np.cumsum(f) / R
    s = np.tanh(2.2 * np.sin(ph)) + .25 * np.sin(2 * ph)
    s = band(s, 700, 6500)
    # the street it's mounted on
    for d, g in ((.031, .35), (.067, .28), (.113, .20), (.190, .13)):
        k = int(d * R)
        s[k:] += s[:-k] * g
    return s * np.minimum(1, np.minimum(x / .01, (x[-1] - x) / .04))


def whistle():
    x = t(.62)
    trill = .5 + .5 * np.sin(2 * np.pi * 34 * x + .6 * np.sin(2 * np.pi * 5 * x))
    s = (np.sin(2 * np.pi * 2870 * x) + .8 * np.sin(2 * np.pi * 3070 * x)) * (.35 + .65 * trill)
    s += .35 * band(rng.normal(size=len(x)), 2200, 5200)
    return s * np.minimum(1, x / .018) * np.minimum(1, (x[-1] - x) / .09)


def cuffs():
    out = np.zeros(int(1.0 * R))
    for start, n, gap in ((.03, 9, .021), (.52, 11, .019)):
        at = start
        for i in range(n):
            put(out, click(.05, (3100, 4700, 6900, 9200), 190), at, rng.uniform(.6, 1))
            at += gap * rng.uniform(.85, 1.2)
        put(out, click(.16, (1500, 2350, 3900, 5600), 48, .9), at + .01, 1.3)
    return out


def rustle():
    out = np.zeros(int(.75 * R))
    for i in range(15):                 # short strokes of cloth on cloth
        d = rng.uniform(.05, .16)
        x = t(d)
        env = np.sin(np.pi * x / d) ** 1.5
        n = band(rng.normal(size=len(x)), rng.uniform(500, 1600), rng.uniform(3500, 9000)) * env
        n *= .6 + .4 * np.abs(band(rng.normal(size=len(x)), 20, 130)) * 6
        put(out, n, rng.uniform(0, .56), rng.uniform(.25, 1))
    x = t(.75)
    return out * np.minimum(1, (x[-1] - x) / .1)


def dial():
    out = np.zeros(int(1.6 * R))
    at = .02
    while at < 1.2:                     # the dial turning over its marks
        put(out, click(.03, (2600, 4100, 6100), 260, .7), at, rng.uniform(.25, .4))
        at += .045 + .03 * np.sin(at * 4)
    for a in (.42, .86, 1.25):          # a wheel falls in
        put(out, click(.18, (420, 980, 1700, 2900), 55, .8), a, 1.0)
    return out


if __name__ == "__main__":
    for f in (alarm, whistle, cuffs, rustle, dial):
        s = f()
        s = s / np.abs(s).max() * .85
        w = wave.open(os.path.join(sys.argv[1], f.__name__ + ".wav"), "wb")
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(R)
        w.writeframes((s * 32767).astype("<i2").tobytes())
        w.close()
        print(f.__name__, round(len(s) / R, 2), "s")
