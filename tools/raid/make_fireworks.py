"""
Makes the sounds of the WHALE fireworks (City/Fireworks.cs):
  python3 tools/raid/make_fireworks.py RECORDING.mp3 assets/sounds
RECORDING: "Rotterdam, Pieter de Hoochweg - New Year's eve fireworks", 1 January 2022, from radio aporee, marked as public domain:
https://archive.org/details/aporee_55326_63223 (the file fireworks20220101141115.mp3).
The bangs and the crackle are cut from it. Only the deep push under them is made here, because the recording is thin below 100 Hz.
"""
import subprocess, sys, os, wave
import numpy as np
from scipy.signal import butter, sosfilt, resample_poly

R = 44100
rng = np.random.default_rng(3)
band = lambda x, lo, hi: sosfilt(butter(2, [lo, hi], "band", fs=R, output="sos"), x)
unit = lambda x: x / np.abs(x).max()
raw = subprocess.run(["ffmpeg", "-v", "error", "-i", sys.argv[1], "-ac", "1", "-ar", str(R), "-f", "f32le", "-"], capture_output=True, check=True).stdout
tape = np.frombuffer(raw, np.float32).astype(float)


def cut(at, long, out=.3):
    """From just before the bang that's near this moment, faded out at the end."""
    i = int((at - .06) * R)
    near = np.abs(tape[i:i + int(.2 * R)])
    i += max(int(np.argmax(near > near.max() * .25)) - int(.004 * R), 0)
    x = tape[i:i + int(long * R)].copy()
    n = int(out * R)
    x[-n:] *= np.linspace(1, 0, n) ** 2
    x[:88] *= np.linspace(0, 1, 88)
    return x


def push(long, high, low, fades):
    x = np.arange(int(long * R)) / R
    s = np.sin(2 * np.pi * np.cumsum(low + (high - low) * np.exp(-x * 9)) / R) * np.exp(-x * fades)
    return (s + 1.6 * unit(band(rng.normal(size=len(x)), 28, 140)) * np.exp(-x * fades * .8)) * np.minimum(1, x / .004) * np.minimum(1, (long - x) / .3)


def burst(at):
    out = push(2.4, 92, 36, 2.6) * .75
    x = unit(cut(at, 1.35, .5))
    out[:len(x)] += x
    for d, g in ((.21, .22), (.47, .15), (.83, .10)):       # the street sends it back, duller each time
        n = int(d * R)
        out[n:] += band(out, 40, 1400)[:-n] * g
    return np.tanh(out * 1.3) * np.minimum(1, np.arange(len(out))[::-1] / (.4 * R))


def lift():
    out = push(.9, 120, 48, 8)
    air = band(rng.normal(size=len(out)), 250, 1500)
    x = np.arange(len(out)) / R
    return out + .22 * unit(air) * np.exp(-x * 11)


def crackle():
    """A hundred and forty of the recording's bangs, tiny: played faster and cut off at once."""
    out = np.zeros(int(2.6 * R))
    pops = [unit(resample_poly(cut(at, .16, .1), 2, 5)) for at in BANGS]
    for a in rng.gamma(3.0, .27, 140):
        x = pops[rng.integers(len(pops))]
        i = int(a * R)
        if i + len(x) < len(out):
            out[i:i + len(x)] += x * rng.uniform(.15, 1) * np.exp(-a * .7)
    return band(out, 500, 14000)


BANGS = (62.66, 50.88, 34.22, 37.86, 66.12, 52.20)
for name, s in (("firework_burst1", burst(BANGS[0])), ("firework_burst2", burst(BANGS[1])), ("firework_burst3", burst(BANGS[3])), ("firework_lift", lift()), ("firework_crackle", crackle())):
    with wave.open(os.path.join(sys.argv[2], name + ".wav"), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(R)
        w.writeframes((unit(s) * .88 * 32767).astype("<i2").tobytes())
    print(name, round(len(s) / R, 2), "s, loudness", round(20 * np.log10(np.sqrt(np.mean(unit(s)[:R] ** 2))), 1))
