"""The sounds of driving, made by computer: writes car_engine_low/mid/high, car_skid, car_turbo, car_turbo_off, car_start, car_land, car_crash1 and car_crash2 into
the Unity version's sounds. The engine is a row of small explosions in four cylinders, each a bit different, sent through the resonances
of an exhaust. The first four are loops: their end runs into their beginning without a click."""
import os, wave
import numpy as np
from scipy.signal import butter, sosfilt

R = 44100; OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "unity", "Assets", "Resources", "Sounds"); rng = np.random.default_rng(21)


def band(x, lo, hi, order=2): return sosfilt(butter(order, [lo, hi], "band", fs=R, output="sos"), x)
def low(x, hz): return sosfilt(butter(2, hz, "low", fs=R, output="sos"), x)
def fade(n, t): return np.exp(-np.arange(n) / R / t)
def put(a, at, x): i = int(at * R); x = x[:len(a) - i]; a[i:i + len(x)] += x


def ring(n, parts):
    """parts = (Hz, how loud, seconds until it is gone)"""
    t = np.arange(n) / R; return sum(a * np.sin(2 * np.pi * f * t + rng.uniform(0, 6)) * np.exp(-t / d) for f, a, d in parts)


def save(name, a, peak, drive=1.3):
    a = np.tanh(a / np.abs(a).max() * drive); a = a / np.abs(a).max() * peak
    with wave.open(f"{OUT}/{name}.wav", "wb") as f: f.setnchannels(1); f.setsampwidth(2); f.setframerate(R); f.writeframes((a * 32767).astype("<i2").tobytes())


def around(make):
    """Runs something with a memory (a filter) twice around a loop and keeps the second time, so the end fits the beginning."""
    return lambda x, *how: make(np.concatenate([x, x]), *how)[len(x):]


def engine(rpm, seconds, rough, bright):
    turns = round(rpm / 60 * seconds / 2) * 2; n = int(turns / (rpm / 60) * R)          # whole rounds of all four cylinders: two turns
    pulse = np.zeros(n); air = np.zeros(n); bangs = turns * 2; step = n / bangs
    cylinder = np.array([1., .86, .95, .80]); length = int(step * 1.6)
    t = np.arange(length) / R; blow = np.exp(-t / (step / R * .16)) - np.exp(-t / (step / R * .035))
    for i in range(bangs):
        at = int(i * step + rng.normal(0, step * .012 * rough)); much = cylinder[i % 4] * (1 + rng.normal(0, .10 * rough)); where = (at + np.arange(length)) % n
        pulse[where] += blow * much; air[where] += blow * much * rng.standard_normal(length)
    pulse -= pulse.mean(); f = around(band)
    body = 1.0 * f(pulse, 45, 160) + .85 * f(pulse, 160, 420) + 1.2 * f(pulse, 420, 900) + 3.2 * bright * f(pulse, 900, 2600) + 3. * bright * f(pulse, 2600, 6000)          # the exhaust
    intake = .16 * f(air, 250, 1400) + .10 * bright * f(air, 1400, 5000)
    whine = sum(a * np.sin(2 * np.pi * np.arange(n) / n * round(turns * k)) for k, a in ((9.5, .010), (13, .007), (21, .005))) * bright          # belts and gears
    body = body / np.abs(body).max(); return body + intake / np.abs(intake).max() * (.20 + .15 * bright) + whine


save("car_engine_low", engine(1100, 3.3, 1.2, .8), .62); save("car_engine_mid", engine(3000, 2.4, .7, .7), .66, 1.8); save("car_engine_high", engine(5800, 2.0, .5, .4), .70, 2.2)

# tires: rubber that sticks and lets go again, a few wavering tones close together and the hiss under them
n = int(2.4 * R); t = np.arange(n) / R; a = np.zeros(n); wobble = 2 * np.pi / (n / R)
for hz, much in ((710, 1.), (845, .7), (1015, .55), (1430, .3), (1690, .2)):
    phase = 2 * np.pi * round(hz * n / R) / (n / R) * t + sum(rng.uniform(.6, 2.2) / k ** .5 * np.sin(wobble * k * t + rng.uniform(0, 6)) for k in (2, 5, 9, 14, 23)); a += much * np.sin(phase) * (1 + .45 * np.sin(wobble * rng.integers(3, 17) * t + rng.uniform(0, 6)))
hiss = around(band)(rng.standard_normal(n), 500, 3200); a = a / np.abs(a).max() * .55 + hiss / np.abs(hiss).max() * .60; save("car_skid", a, .55, 1.5)

# starting: the starter motor, and then it catches
a = np.zeros(int(1.5 * R)); n = int(.62 * R); t = np.arange(n) / R; churn = band(rng.standard_normal(n), 300, 2400) * (.55 + .45 * np.sin(2 * np.pi * 11 * t)) + 1.1 * np.sin(2 * np.pi * (185 + 22 * np.sin(2 * np.pi * 11 * t)) * t) * (.6 + .4 * np.sin(2 * np.pi * 11 * t))
put(a, 0, .30 * churn * np.minimum(1, np.arange(n)[::-1] / (.05 * R))); run = np.tile(engine(1700, .9, 1.4, .6), 2)[:int(.9 * R)]; put(a, .55, run * np.minimum(1, np.arange(len(run)) / (.06 * R)) * fade(len(run), .30)); save("car_start", a * np.minimum(1, np.arange(len(a))[::-1] / (.1 * R)), .7)

# coming down after a jump: the tires, the springs hitting their stops, and everything in the car that rattles
a = np.zeros(int(.8 * R)); n = int(.5 * R); put(a, 0, 1.6 * ring(n, [(52, 1, .09), (83, .8, .07), (131, .5, .05)]) + .9 * low(rng.standard_normal(n), 420) * fade(n, .035)); put(a, .035, .5 * ring(n, [(240, 1, .05), (395, .6, .04), (610, .4, .03)]))
for i in range(9): put(a, .05 + rng.uniform(0, .22), rng.uniform(.05, .16) * band(rng.standard_normal(int(.05 * R)), 1200, 5200) * fade(int(.05 * R), .008))
save("car_land", a * np.minimum(1, np.arange(len(a))[::-1] / (.1 * R)), .85)

# driving into something: sheet metal folding (a lot of small bangs that get rarer), plastic, and glass
for k in (1, 2):
    a = np.zeros(int(1.3 * R)); n = int(.6 * R); put(a, 0, 1.7 * ring(n, [(61, 1, .08), (97, .9, .07), (155, .6, .05)]) + 1.3 * low(rng.standard_normal(n), 900) * fade(n, .05))
    for i in range(46):
        at = rng.exponential(.10); m = int(rng.uniform(.03, .12) * R); hz = rng.uniform(280, 2100)
        if at < 1.: put(a, at, rng.uniform(.10, .5) * np.exp(-at / .22) * (ring(m, [(hz, 1, .012), (hz * 1.47, .7, .010), (hz * 2.13, .5, .007)]) + .6 * band(rng.standard_normal(m), 700, 5500) * fade(m, .009)))
    for i in range(30):
        at = .04 + rng.exponential(.16); m = int(.06 * R); hz = rng.uniform(3200, 8800)
        if at < 1.1: put(a, at, rng.uniform(.02, .09) * ring(m, [(hz, 1, .012), (hz * 1.31, .6, .009)]))
    save(f"car_crash{k}", a * np.minimum(1, np.arange(len(a))[::-1] / (.15 * R)), .92, 1.6)

# the turbo: a small wheel that whistles, and the air it lets go when you lift off. Its own dice, so the others stay as they are
dice = np.random.default_rng(5); n = int(1.6 * R); t = np.arange(n) / R; a = np.zeros(n); wobble = 2 * np.pi / (n / R)
for hz, much in ((2950, 1.), (3010, .4), (5900, .16)): a += much * np.sin(2 * np.pi * round(hz * n / R) / (n / R) * t + .8 * np.sin(wobble * 3 * t + much)) * (1 + .2 * np.sin(wobble * 7 * t))
air = around(band)(dice.standard_normal(n), 1800, 6500); save("car_turbo", a / np.abs(a).max() * .5 + air / np.abs(air).max() * .5, .5, 1.1)
n = int(.55 * R); t = np.arange(n) / R; air = band(dice.standard_normal(n), 900, 7000) * (.75 + .25 * np.sin(2 * np.pi * 31 * t)) * np.minimum(1, t / .012) * np.exp(-t / .13)
save("car_turbo_off", air * np.minimum(1, np.arange(n)[::-1] / (.05 * R)), .55, 1.2)
