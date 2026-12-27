"""The sounds of a car door, made by computer: writes car_door_open.wav and car_door_shut.wav into the Unity version's sounds.
A real door is a latch (short bright clicks of steel) and then a big sheet of metal with padding, a dull thump that rings for a moment."""
import os, wave
import numpy as np
from scipy.signal import butter, sosfilt

R = 44100; OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "unity", "Assets", "Resources", "Sounds"); rng = np.random.default_rng(8)


def band(x, lo, hi): return sosfilt(butter(2, [lo, hi], "band", fs=R, output="sos"), x)
def fade(n, t): return np.exp(-np.arange(n) / R / t)


def ring(n, parts):
    """parts = (Hz, how loud, seconds until it is gone)"""
    t = np.arange(n) / R; return sum(a * np.sin(2 * np.pi * f * t + rng.uniform(0, 6)) * np.exp(-t / d) for f, a, d in parts)


def put(a, at, x): i = int(at * R); x = x[:len(a) - i]; a[i:i + len(x)] += x


def click(loud, bright=1.):
    n = int(.07 * R); return loud * (band(rng.standard_normal(n), 1400 * bright, 6500) * fade(n, .004) + .35 * ring(n, [(2350 * bright, 1, .010), (3720 * bright, .7, .007), (1180, .8, .014)]))


def save(name, a, peak):
    a = a * np.minimum(1, np.arange(len(a))[::-1] / (.03 * R)); a = np.tanh(a / np.abs(a).max() * 1.3); a = a / np.abs(a).max() * peak
    with wave.open(f"{OUT}/{name}.wav", "wb") as f: f.setnchannels(1); f.setsampwidth(2); f.setframerate(R); f.writeframes((a * 32767).astype("<i2").tobytes())


a = np.zeros(int(.55 * R)); put(a, .0, click(.55, .9)); put(a, .035, click(1.)); n = int(.25 * R); put(a, .04, .55 * ring(n, [(112, 1, .05), (187, .6, .035), (420, .25, .02)]))
n = int(.40 * R); put(a, .09, .10 * band(rng.standard_normal(n), 250, 1100) * np.sin(np.linspace(0, np.pi, n)) ** 2)          # the hinge and the rubber letting go
save("car_door_open", a, .55)
a = np.zeros(int(.60 * R)); n = int(.18 * R); put(a, 0, .10 * band(rng.standard_normal(n), 180, 900) * np.linspace(0, 1, n) ** 2); put(a, .175, click(.7, .8)); n = int(.40 * R)
put(a, .18, 1.5 * ring(n, [(68, 1, .075), (104, .9, .060), (163, .55, .045), (238, .3, .035), (410, .16, .022)]) + 1.1 * band(rng.standard_normal(n), 60, 700) * fade(n, .022)); put(a, .20, click(.35, 1.1)); save("car_door_shut", a, .85)
