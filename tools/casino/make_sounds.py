"""
Makes the sounds of the casino, from scratch (nothing recorded, so nothing to license):
  python3 tools/casino/make_sounds.py unity/Assets/Resources/Sounds
Modelled on how the real things work: a card is a dry hiss over cloth that ends with a small slap; a riffle shuffle is two
packs falling together card by card, and then the bridge; a clay chip is a few short, high clacks close together; the ball
rolls over wood with a low rumble and a whir, and ticks against brass.
"""
import os, sys, wave
import numpy as np
from scipy.signal import butter, sosfilt

R = 44100
rng = np.random.default_rng(66)


def band(x, lo, hi, order=2): return sosfilt(butter(order, [lo, hi], "band", fs=R, output="sos"), x)
def t(sec): return np.arange(int(sec * R)) / R
def noise(x): return rng.normal(size=len(x))


def put(out, x, at, gain=1.):
    i = int(at * R); n = min(len(x), len(out) - i)
    if n > 0: out[i:i + n] += x[:n] * gain


def save(name, s, peak):
    s = s / np.max(np.abs(s)) * peak
    with wave.open(os.path.join(sys.argv[1], name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(R)
        w.writeframes((np.clip(s, -1, 1) * 32767).astype("<i2").tobytes())


def card(long, slap):
    x = t(long + .12)
    s = band(noise(x), 1800, 7500) * np.sin(np.clip(x / long, 0, 1) * np.pi) ** 1.3 * (.8 + .2 * np.sin(x * 160)) * .5
    y = t(.06)
    put(s, band(noise(y), 700, 5200) * np.exp(-y * 130) * slap, long * .86)
    return s


def flip():
    x = t(.26)
    s = band(noise(x), 2500, 9000) * np.exp(-((x - .05) / .03) ** 2) * .5
    y = t(.08); put(s, (band(noise(y), 500, 4200) + .4 * np.sin(2 * np.pi * 210 * y)) * np.exp(-y * 95) * 1.3, .13)
    return s


def shuffle():
    out = np.zeros(int(2.5 * R))
    for start in (.05, 1.1):
        at = start
        for i in range(44):                                     # the riffle: faster and faster
            y = t(.02)
            put(out, band(noise(y), 1500, 7000) * np.exp(-y * 420), at, .5 + .5 * rng.random())
            at += .0155 - .009 * i / 44 + rng.uniform(0, .004)
        y = t(.28); put(out, band(noise(y), 2200, 8000) * np.sin(y / .28 * np.pi) ** 1.5 * (.6 + .4 * np.sign(np.sin(y * 2 * np.pi * 95))), at + .05, .35)     # the bridge
        y = t(.05); put(out, band(noise(y), 350, 3500) * np.exp(-y * 110), at + .36, 1.1)
    return out


def clack(size=1.):
    x = t(.11)
    s = sum(a * np.sin(2 * np.pi * f * size * rng.uniform(.96, 1.04) * x + rng.uniform(0, 6)) * np.exp(-x * d) for f, a, d in ((2350, 1., 95), (3900, .8, 120), (5800, .55, 160), (8200, .3, 210), (900, .35, 150)))
    return s + .5 * band(noise(x), 1500, 9000) * np.exp(-x * 400)


def chips(n, over, last=.16):
    out = np.zeros(int((over + last) * R))
    for i in range(n): put(out, clack(rng.uniform(.88, 1.12)), .004 + over * (i / max(n, 1)) ** .85 + rng.uniform(0, .008), rng.uniform(.45, 1.) * (1 if i else .9))
    return out


def rolling():
    """Goes round without a seam: made of whole turns of a wave with random phases."""
    n = 3 * R
    f = np.fft.rfftfreq(n, 1 / R)
    size = np.exp(-((np.log2(np.maximum(f, 1) / 190)) / .9) ** 2) + .42 * np.exp(-((np.log2(np.maximum(f, 1) / 1150)) / .55) ** 2) + .10 * np.exp(-((np.log2(np.maximum(f, 1) / 3600)) / .6) ** 2)
    s = np.fft.irfft(size * np.exp(2j * np.pi * rng.random(len(f))) * rng.rayleigh(size=len(f)), n)
    x = np.arange(n) / R
    return s * (1 + .22 * np.sin(2 * np.pi * x * 4 / 3) + .10 * np.sin(2 * np.pi * x * 13 / 3))


def tick(low, decay):
    x = t(.12)
    s = sum(a * np.sin(2 * np.pi * f * x + rng.uniform(0, 6)) * np.exp(-x * d) for f, a, d in ((low, 1., decay), (low * 2.3, .7, decay * 1.3), (low * 3.9, .45, decay * 1.7), (low * 6.1, .2, decay * 2)))
    return s + .6 * band(noise(x), 1000, 8000) * np.exp(-x * 500)


if __name__ == "__main__":
    for i, (a, b) in enumerate(((.15, 1.), (.18, .8), (.13, 1.2)), 1): save(f"card{i}", card(a, b), .55)
    save("card_flip", flip(), .6); save("card_shuffle", shuffle(), .5)
    for i, n in enumerate((2, 3, 3), 1): save(f"chip{i}", chips(n, .035 * n), .6)
    save("chips_push", chips(16, .42), .6)
    save("ball_roll", rolling(), .5)
    save("ball_hit1", tick(1450, 70), .6); save("ball_hit2", tick(1750, 80), .6); save("ball_rest", tick(620, 60), .55)
