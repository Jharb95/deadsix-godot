"""Makes the brute's heavy footsteps, assets/sounds/brute_step1..4.wav (synthesized, no samples needed).
    pip install numpy scipy;  python3 tools/make_brute_steps.py
"""
import os, wave
import numpy as np
from scipy.signal import lfilter

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "sounds")
LENGTH = 0.6
n = int(SR * LENGTH)
x = np.arange(n) / SR


def low_pass(v, hz):
    a = np.exp(-2 * np.pi * hz / SR)
    return lfilter([1 - a], [1, -a], lfilter([1 - a], [1, -a], v))


def hit(rise, fade):
    return np.minimum(1, x / rise) * np.exp(-x / fade)


def level(v):
    return v / np.max(np.abs(v))


for i in range(4):
    r = np.random.default_rng(60 + i)
    # a deep boom that drops in pitch as the weight comes down
    top = 96 + 6 * r.uniform(-1, 1)
    boom = np.sin(2 * np.pi * (46 * x + (top - 46) * 0.07 * (1 - np.exp(-x / 0.07)))) * hit(0.004, 0.17)
    # a dull knock, so small speakers have something to play too
    knock = level(low_pass(r.uniform(-1, 1, n), 420) * hit(0.002, 0.05)) \
        + 0.5 * np.sin(2 * np.pi * (128 + 9 * i) * x) * hit(0.002, 0.05)
    # grit under the foot
    crunch = np.repeat(r.uniform(0.4, 1, n // 300 + 1), 300)[:n]
    grit = low_pass(r.uniform(-1, 1, n), 2600)
    grit = level((grit - low_pass(grit, 700)) * hit(0.012, 0.07) * crunch)
    v = np.tanh(1.7 * (boom + 1.1 * knock + 0.16 * grit)) * np.clip((LENGTH - x) / 0.1, 0, 1)
    with wave.open(os.path.join(OUT, "brute_step%d.wav" % (i + 1)), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((level(v) * 0.92 * 32767).astype("<i2").tobytes())
