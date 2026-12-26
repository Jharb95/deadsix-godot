# Makes the sounds of the perk machines and the boss.   python3 tools/make_perk_boss_sounds.py [name ...]
# The machine: a relay, a coil motor, a plastic tube tumbling into a steel hatch, and a fridge hum that loops.
# The injector follows a real spring injector: a sharp click, the spring's thump, then a short hiss.
# The boss's voice is our own zombie voice (tools/make_zombie_voice.py), slowed down to a much bigger throat, doubled an
# octave lower and driven hard. Everything else is made from scratch, no samples.
import os, sys, wave
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve, resample

SR = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets", "sounds")
rng = np.random.default_rng(1224)


def t(d): return np.arange(int(SR * d)) / SR
def noise(d): return rng.uniform(-1, 1, int(SR * d))
def band(x, lo, hi): return sosfilt(butter(2, [lo, hi], "bandpass", fs=SR, output="sos"), x)
def low(x, c): return sosfilt(butter(2, c, "lowpass", fs=SR, output="sos"), x)
def high(x, c): return sosfilt(butter(2, c, "highpass", fs=SR, output="sos"), x)
def hit(x, d, a=.0015): n = np.arange(len(x)) / SR; return x * np.minimum(1, n / a) * np.exp(-n / d)
def norm(x): return x / (np.abs(x).max() + 1e-9)


def mix(parts, total):
    out = np.zeros(int(SR * total))
    for at, x, g in parts:
        i = int(at * SR)
        x = x[:max(0, len(out) - i)]
        out[i:i + len(x)] += x * g
    return out


def room(x, d=.5, wet=.25, dark=4000):
    n = noise(d * 1.6) * np.exp(-t(d * 1.6) / (d / 4))
    r = fftconvolve(x, low(n, dark))
    return norm(np.concatenate([x, np.zeros(len(r) - len(x))])) + wet * norm(r)


def ring(freqs, d, seed=0):
    """Struck metal: partials that don't fit together, the high ones dying first."""
    g = np.random.default_rng(seed)
    x = t(d)
    return norm(sum(g.uniform(.4, 1) * np.sin(2 * np.pi * f * x + g.uniform(0, 6)) * np.exp(-x / (d * .28 * (freqs[0] / f) ** .6)) for f in freqs))


def sweep(d, f0, f1): return np.sin(2 * np.pi * np.cumsum(f0 * (f1 / f0) ** (t(d) / d)) / SR)
def thud(d, f0, f1): return hit(np.tanh(sweep(d, f0, f1) * 2.4), d / 4)


def load(name):
    with wave.open(os.path.join(OUT, name + ".wav")) as w:
        a = np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(float) / 32768
        if w.getnchannels() == 2:
            a = a.reshape(-1, 2).mean(1)
        return norm(resample(a, int(len(a) * SR / w.getframerate())))


def slow(x, k): return resample(x, int(len(x) * k))


def throat(name, k):
    v = load(name)
    a, b = slow(v, k), slow(v, k * 1.9)
    n = max(len(a), len(b))
    x = np.zeros(n)
    x[:len(a)] += a
    x[:len(b)] += b * .8
    env = low(np.abs(x), 18)
    rumble = low(noise(n / SR)[:n], 130) * 3 * env[:n]
    x = np.tanh((low(x, 3800) * 1.0 + rumble) * 2.6)
    return norm(room(x, .9, .35, 2600))


def save(name, x, peak=.9, fade=.05):
    x = norm(x) * peak
    if fade:
        n = int(SR * fade)
        x[-n:] *= np.linspace(1, 0, n)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1), w.setsampwidth(2), w.setframerate(SR)
        w.writeframes((x * 32767).astype("<i2").tobytes())


def perk_hum():
    # everything repeats a whole number of times in 2 s, so the loop has no seam
    x = t(2.0)
    s = sum(g * np.sin(2 * np.pi * f * x + p) for f, g, p in ((60, 1, 0), (120, .8, 1), (180, .25, 2), (240, .3, .5), (360, .14, 3), (480, .07, 1)))
    f = np.fft.rfft(rng.normal(size=len(x)))
    fr = np.fft.rfftfreq(len(x), 1 / SR)
    f *= np.exp(-((np.log(np.maximum(fr, 1) / 420)) / .8) ** 2)
    s = s + norm(np.fft.irfft(f, len(x))) * .9
    s *= 1 + .06 * np.sin(2 * np.pi * 1.5 * x)
    save("perk_hum", s, .5, 0)


def perk_vend():
    motor = band(np.sign(np.sin(2 * np.pi * 92 * t(.42))) * .6 + noise(.42) * .5, 160, 1900) * np.minimum(1, t(.42) / .03) * np.minimum(1, (.42 - t(.42)) / .03)
    drop = lambda k: hit(ring([430 * k, 1010 * k, 1730 * k, 2480 * k], .3, 3), .05) + hit(low(noise(.3), 900), .03) * 1.5
    plastic = lambda: hit(band(noise(.08), 1800, 6000), .008)
    flap = hit(ring([260, 610, 1130, 1870, 3010], .7, 8), .13) + hit(low(noise(.7), 500), .05) * 2
    save("perk_vend", room(mix([(0, hit(band(noise(.05), 900, 5000), .006), .8), (.03, motor, .35), (.44, drop(1), .8), (.45, plastic(), .7), (.53, drop(1.12), .45), (.535, plastic(), .5),
                                (.60, plastic(), .3), (.30 + .42, flap, 1.0), (.98, flap[:int(SR * .4)], .4)], 1.7), .3, .18), .9)


def perk_cap():
    save("perk_cap", mix([(0, hit(band(noise(.06), 1500, 7000), .006), 1), (.012, hit(sweep(.05, 900, 420), .012), .9), (.16, hit(band(noise(.05), 2500, 8000), .005), .25), (.23, hit(band(noise(.05), 2500, 8000), .005), .14)], .4), .7)


def perk_jab():
    hiss = band(noise(.62), 3200, 9500) * np.exp(-t(.62) / .24) * np.minimum(1, t(.62) / .03)
    beat = lambda: thud(.26, 78, 42)
    save("perk_jab", mix([(0, hit(band(noise(.05), 1200, 8000), .004), 1), (.004, thud(.16, 190, 70), .9), (.012, hit(ring([2100, 3370, 5200], .25, 5), .05), .25), (.03, hiss, .38),
                          (.55, beat(), .7), (.73, beat(), .5), (1.15, beat(), .7), (1.33, beat(), .5)], 1.8), .85)


def perk_lost():
    x = t(1.5)
    s = np.sin(2 * np.pi * np.cumsum(330 * (.35 ** (x / 1.5))) / SR) * np.exp(-x / .5)
    save("perk_lost", room(low(np.tanh(s * 1.5), 1600) + low(noise(1.5), 300) * np.exp(-x / .4), .6, .4), .6)


def power_perk():
    s = mix([(0, thud(.5, 150, 45), 1), (0, ring([523, 1046.5, 1570, 2093], 1.6, 2), .5), (.14, ring([659, 1318, 1977], 1.5, 3), .45), (.28, ring([784, 1568, 2352], 1.6, 4), .5),
             (.02, band(noise(.7), 3000, 9000) * np.exp(-t(.7) / .2), .3)], 2.2)
    save("power_perk", room(s, 1.0, .35), .9)


def boss_roar1(): save("boss_roar1", throat("zombie_scream2", 2.0), .97)
def boss_roar2(): save("boss_roar2", throat("zombie_scream4", 1.7), .97)
def boss_throw(): save("boss_throw", throat("zombie_attack2", 1.6), .9)


def rubble(d, many, seed):
    g = np.random.default_rng(seed)
    parts = []
    for _ in range(many):
        at = g.exponential(d * .22)
        parts.append((at, hit(band(noise(.09), g.uniform(300, 1200), g.uniform(1800, 5200)), g.uniform(.006, .03)), g.uniform(.1, .6) * np.exp(-at / d)))
    return mix(parts, d)


def boss_slam():
    s = mix([(0, thud(1.1, 92, 26), 1.3), (0, hit(low(noise(.8), 700), .12), 1.3), (0, hit(band(noise(.2), 900, 5000), .012), .8), (.03, rubble(1.5, 60, 4), .8)], 1.9)
    save("boss_slam", room(np.tanh(s * 1.3), .9, .3, 1800), .98)


def boss_crash():
    s = mix([(0, thud(.9, 120, 32), 1.2), (0, hit(low(noise(.6), 1600), .09), 1.2), (.01, hit(ring([180, 410, 770, 1290, 2100], 1.0, 9), .2), .5), (.05, rubble(1.6, 80, 7), .9)], 2.0)
    save("boss_crash", room(np.tanh(s * 1.3), .8, .3, 2400), .98)


def boss_rubble():
    s = mix([(0, thud(.5, 130, 45), 1), (0, hit(low(noise(.5), 1800), .06), 1), (.01, rubble(1.2, 70, 12), 1)], 1.4)
    save("boss_rubble", room(np.tanh(s * 1.2), .5, .22, 3000), .95)


def boss_in():
    # the ground breaking open: a rumble that grows, then the burst
    x = t(1.3)
    grow = low(noise(1.3), 160) * (x / 1.3) ** 1.5 * 4
    s = mix([(0, grow, 1), (.1, rubble(1.3, 50, 21), .5), (1.15, thud(1.2, 80, 24), 1.4), (1.15, hit(low(noise(.9), 900), .16), 1.3), (1.18, rubble(1.8, 110, 22), 1)], 3.2)
    save("boss_in", room(np.tanh(s * 1.2), 1.0, .3, 2000), .98)


def clang(n, f):
    s = mix([(0, hit(band(noise(.03), 2500, 9000), .003), 1), (0, ring([f, f * 1.53, f * 2.31, f * 3.17, f * 4.7, f * 6.1], .55, n), .8)], .6)
    save(f"boss_clang{n}", s, .8)


def boss_clang1(): clang(1, 610)
def boss_clang2(): clang(2, 700)
def boss_clang3(): clang(3, 545)


def boss_mask():
    big = ring([240, 391, 612, 988, 1510, 2330, 3600], 1.6, 31)
    b = lambda k, s: ring([310 * k, 520 * k, 905 * k, 1480 * k, 2300 * k], .7, s)
    s = mix([(0, hit(band(noise(.05), 1500, 8000), .008), 1.2), (0, big, 1), (0, thud(.3, 160, 60), .6), (.62, b(1, 2), .6), (.86, b(1.05, 3), .4), (1.0, b(1.1, 4), .28), (1.09, b(1.13, 5), .18)], 2.2)
    save("boss_mask", room(s, .6, .22), .95)


# ------------------------------------------------------------------ Big Weld's blowtorch
def endless(d, shape):
    """Noise with this loudness per frequency that repeats without a seam."""
    f = np.fft.rfft(rng.normal(size=int(SR * d)))
    fr = np.maximum(np.fft.rfftfreq(int(SR * d), 1 / SR), 1)
    return norm(np.fft.irfft(f * shape(fr), int(SR * d)))


def bump(fr, at, wide): return np.exp(-(np.log(fr / at) / wide) ** 2)


def torch_hiss():
    # gas through a jet, and the small flame's own flutter
    s = endless(2.0, lambda f: bump(f, 5200, .55) + .35 * bump(f, 900, .5)) * (1 + .25 * endless(2.0, lambda f: bump(f, 11, .5)))
    save("torch_hiss", s, .5, 0)


def torch_fire():
    # a deep, tearing roar under the jet: the burning gas flutters 10 to 40 times a second
    flutter = 1 + .55 * endless(4.0, lambda f: bump(f, 16, .6)) + .25 * endless(4.0, lambda f: bump(f, 3, .5))
    roar = endless(4.0, lambda f: bump(f, 95, .8) + .5 * bump(f, 320, .7)) * flutter
    jet = endless(4.0, lambda f: .6 * bump(f, 1500, .8) + .5 * bump(f, 5500, .6)) * (.75 + .25 * flutter)
    save("torch_fire", np.tanh((roar * 1.5 + jet * .55) * 1.6), .92, 0)


def torch_valve():
    # the knob squeaks open, the gas starts, the striker clicks twice
    x = t(.8)
    squeak = np.sin(2 * np.pi * np.cumsum(900 + 260 * x + 40 * np.sin(2 * np.pi * 31 * x)) / SR) * np.exp(-((x - .12) / .06) ** 2) * .25
    gas = band(noise(.8), 2500, 9500) * np.clip((x - .15) / .4, 0, 1) * .5
    click = hit(band(noise(.03), 1800, 8000), .004) + hit(ring([2300, 3650, 5200], .03, 4), .008)
    s = mix([(0, squeak, 1), (0, gas, 1), (.38, click, .9), (.62, click, 1)], .8)
    save("torch_valve", room(s, .3, .15), .85)


def torch_light():
    # whoomp: the gas that had gathered burns at once
    puff = low(noise(.9), 420) * np.minimum(1, t(.9) / .03) * np.exp(-t(.9) / .16)
    s = mix([(0, thud(.6, 105, 42), .9), (0, norm(puff), 1), (.01, hit(band(noise(.6), 700, 5000), .12, .02), .45)], 1.1)
    save("torch_light", room(np.tanh(s * 1.4), .6, .22, 3000), .95)


def torch_off():
    # the valve shuts: a pop, and the last gas flutters out
    x = t(.5)
    rest = band(noise(.5), 500, 4500) * np.exp(-x / .09) * (1 + .7 * np.sin(2 * np.pi * 26 * x))
    s = mix([(0, rest, .7), (.16, thud(.18, 210, 90), .8), (.16, hit(band(noise(.05), 900, 5000), .01), .8)], .7)
    save("torch_off", room(s, .35, .18), .8)


ALL = [torch_hiss, torch_fire, torch_valve, torch_light, torch_off, perk_hum, perk_vend, perk_cap, perk_jab, perk_lost, power_perk, boss_roar1, boss_roar2, boss_throw, boss_slam, boss_crash, boss_rubble, boss_in, boss_clang1, boss_clang2, boss_clang3, boss_mask]
for f in ALL:
    if len(sys.argv) < 2 or f.__name__ in sys.argv[1:]:
        f()
        print(f.__name__)
