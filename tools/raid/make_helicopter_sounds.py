"""The sounds of the helicopter that pulls you out of the raid, into unity/Assets/Resources/Sounds.
The rotor is a real one, from two recordings in the public domain on archive.org:
  army.mp3     SoundOfAnArmyHelicopterFlyingBy (an army helicopter flying by, 2010): the blades
  takeoff.mp3  HelicopterTakeoff (Indianapolis Downtown Heliport, 2019), hovering: the turbine and the wind
Its blades pass 20.8 times a second, a Black Hawk's 17.2 (258 turns a minute, four blades), so it plays that much slower.
The rope, the winch and the gun's sling are made here.

    python3 tools/raid/make_helicopter_sounds.py <folder with the two recordings>
"""
import os, subprocess, sys, wave
import numpy as np
from scipy.signal import butter, sosfilt, sosfiltfilt

RATE = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../unity/Assets/Resources/Sounds")
rng = np.random.default_rng(11)


def load(path, start, length, slower=1.):
    rate = int(RATE * slower)                      # read as more samples a second, played at the usual rate: slower and lower
    raw = subprocess.run(["ffmpeg", "-v", "error", "-ss", str(start), "-t", str(length), "-i", path, "-ac", "1", "-ar", str(rate), "-f", "f32le", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, "<f4").astype(float)


def band(x, lo=None, hi=None, order=2, both=False):
    s = butter(order, [lo, hi] if lo and hi else lo or hi, "band" if lo and hi else "high" if lo else "low", fs=RATE, output="sos")
    return (sosfiltfilt if both else sosfilt)(s, x)


def level(x, seconds=1.5):
    """The same loudness all the way: it was flying by."""
    k = int(seconds * RATE); e = np.sqrt(np.convolve(np.pad(x * x, k // 2, "reflect"), np.ones(k) / k, "same")[k // 2:][:len(x)]); return x / np.maximum(e, 1e-4)


def loop(x, seconds, fade=.5):
    """Cuts a piece that goes round without a seam: as long as makes the blades line up at both ends."""
    f = int(fade * RATE); near = band(x, None, 200, both=True); best, at = -2, 0
    for n in range(int((seconds - .06) * RATE), int((seconds + .06) * RATE), 20):
        a, b = near[:f], near[n:n + f]; c = a @ b / np.sqrt((a @ a) * (b @ b)); best, at = (c, n) if c > best else (best, at)
    y = x[:at].copy(); w = np.linspace(0, 1, f); y[:f] = x[:f] * np.sqrt(w) + x[at:at + f] * np.sqrt(1 - w); print("  goes round after", round(at / RATE, 2), "s, alike", round(best, 2)); return y


def save(name, x, peak=.9):
    x = np.tanh(x / np.abs(x).max() * 1.15) / np.tanh(1.15) * peak
    with wave.open(f"{OUT}/{name}.wav", "wb") as w: w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE); w.writeframes((x * 32767).astype("<i2").tobytes())
    print(name, round(len(x) / RATE, 2), "s")


noise = lambda s: rng.standard_normal(int(s * RATE))
time = lambda s: np.arange(int(s * RATE)) / RATE
smooth = lambda t, a, b: np.clip((t - a) / (b - a), 0, 1) ** 2 * (3 - 2 * np.clip((t - a) / (b - a), 0, 1))


def rotor(folder):
    blades = level(load(f"{folder}/army.mp3", 8.5, 10, 20.8 / 17.2)); hover = level(load(f"{folder}/takeoff.mp3", 90, 12.5))[:len(blades)]; blades = blades[:len(hover)]
    beat = np.abs(band(blades, 60, 400, both=True)); beat = band(beat, None, 30, both=True); beat = np.clip(beat / np.percentile(beat, 92), 0, 1.4)
    wash = band(noise(len(blades) / RATE + 1)[:len(blades)], 180, 2600); wash /= wash.std()
    near = blades + .55 * band(hover, 250, 9000) + .55 * wash * beat ** 1.5 + 1.5 * band(blades, None, 90)          # under it, every blade is a slap of air
    save("heli_near", loop(near, 6.4))
    far = band(blades, 25, 420, 3) + .10 * band(hover, 300, 1500); save("heli_far", loop(far, 6.4), .8)


def rope():
    t = time(2.3); x = np.zeros(len(t))                       # it runs out of the bag, whistles down and slaps onto the ground, coil after coil
    x += band(noise(2.3), 700, 5200) * .20 * smooth(t, 0, .25) * (1 - smooth(t, 1.35, 1.5)) * (1 + .7 * np.sin(2 * np.pi * (6 * t + 4 * t * t)))
    for at, loud in ((1.42, 1.), (1.53, .5), (1.61, .65), (1.72, .35), (1.80, .4), (1.95, .2)):
        q = np.clip(t - at, 0, None); on = t >= at
        x += on * loud * (np.sin(2 * np.pi * (75 * q + 5 * (1 - np.exp(-q * 30)))) * np.exp(-q * 32) * .8 + band(noise(2.3), 250, 3000) * np.exp(-q * 45) * .55)
    save("rope_drop", x)
    t = time(.75); x = np.zeros(len(t))                       # two hands close on it, then it takes your weight: fibres creak
    for at, loud in ((.03, .8), (.20, 1.)):
        q = np.clip(t - at, 0, None); x += (t >= at) * loud * (band(noise(.75), 300, 2400) * np.exp(-q * 38) + .7 * np.sin(2 * np.pi * 95 * q) * np.exp(-q * 40))
    for at in np.sort(rng.uniform(.32, .66, 16)): q = np.clip(t - at, 0, None); x += (t >= at) * rng.uniform(.2, .5) * np.sin(2 * np.pi * rng.uniform(350, 900) * q) * np.exp(-q * 220)
    save("rope_grab", x, .8)
    t = time(2.0); turn = 1 + .25 * np.sin(2 * np.pi * 9 * t)      # the winch: an electric motor through gears. Whole turns only, so it goes round
    x = sum(a * np.sin(2 * np.pi * f * t + p) for f, a, p in ((180, .5, 0), (360, .35, 1), (540, .45, 2), (1260, .30, 0), (2520, .12, 1), (3780, .06, 2))) * turn
    n = band(np.tile(noise(2.0), 3), 900, 6000)[len(t):2 * len(t)]; save("rope_winch", x + .35 * n * turn, .6)
    t = time(.7); x = band(noise(.7), 500, 4200) * (.25 * smooth(t, 0, .12) * (1 - smooth(t, .28, .42)))      # webbing over a vest, then the buckle and the gun against your back
    for at, f, loud in ((.10, 2900, .35), (.36, 2300, .5), (.40, 3400, .3), (.47, 1700, .4)): q = np.clip(t - at, 0, None); x += (t >= at) * loud * (np.sin(2 * np.pi * f * q) + .5 * np.sin(2 * np.pi * f * 1.51 * q)) * np.exp(-q * 70)
    q = np.clip(t - .38, 0, None); x += (t >= .38) * (np.sin(2 * np.pi * 110 * q) * np.exp(-q * 45) * .9 + band(noise(.7), 200, 1500) * np.exp(-q * 60) * .6); save("gun_sling", x, .8)



def door():
    t = time(1.75); x = np.zeros(len(t))                      # a cabin door: rollers rumble along the rail, faster and faster, and it slams into its latch
    roll = smooth(t, .05, .3) * (1 - smooth(t, 1.36, 1.42)); speed = .5 + .5 * smooth(t, .1, 1.3)
    x += band(noise(1.75), 120, 900) * .5 * roll * speed * (1 + .5 * np.sin(2 * np.pi * np.cumsum(14 + 22 * speed) / RATE))
    x += band(noise(1.75), 1800, 5200) * .12 * roll * speed
    for at, f, loud in ((.04, 240, .5), (1.40, 95, 1.), (1.43, 620, .5), (1.47, 1750, .25), (1.56, 2600, .18)):
        q = np.clip(t - at, 0, None); x += (t >= at) * loud * (np.sin(2 * np.pi * f * q) * np.exp(-q * 34) + band(noise(1.75), f, f * 6) * np.exp(-q * 50) * .7)
    save("heli_door", x, .8)


rotor(sys.argv[1]); rope(); door()
