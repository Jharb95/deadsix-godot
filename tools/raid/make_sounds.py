"""
Makes the sounds that only raids use, from scratch (nothing recorded, so nothing to license):
  python3 tools/raid/make_sounds.py assets/sounds
Modelled on how the real things work: an electronic burglar siren sweeping 1.5-3 kHz twice a second through a horn;
a pea whistle (two close tones that flutter); handcuff pawls clicking over their teeth; hands in a nylon bag;
a safe dial's wheels dropping into place; the edge of a coin on a scratch-off, a dry hiss with a fine crackle in it.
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


def drill():
    """Two seconds of a drill in a steel door, made to go round and round: a motor's whine that sinks under the load, and the bit chattering."""
    x = t(2.0)
    load = 1 + .05 * np.sin(2 * np.pi * x * 1.5) + .03 * np.sin(2 * np.pi * x * 4 + 1)
    ph = 2 * np.pi * np.cumsum(210 * load) / R
    s = sum(np.sin(ph * k + k) / k ** .8 for k in (1, 2, 3, 5, 8, 13)) * .32
    n = rng.normal(size=len(x))
    s += band(n, 1800, 7500) * (.55 + .45 * np.sin(ph / 4)) * .9
    s += np.sin(2 * np.pi * 3150 * x + 2 * np.sin(2 * np.pi * 27 * x)) * .16 * (.6 + .4 * np.sin(2 * np.pi * .5 * x))
    k = int(.15 * R)                    # the end fades into the start, so you don't hear where it goes round
    fade = np.linspace(0, 1, k)
    s[:k] = s[:k] * fade + s[-k:] * (1 - fade)
    return np.tanh(s[:-k])


def unlock():
    out = np.zeros(int(.8 * R))
    for a in (.02, .06, .11):           # the key slides over the pins
        put(out, click(.03, (3300, 5200, 7600), 240, .5), a, .4)
    put(out, click(.12, (900, 1900, 3300), 70, .8), .32, .8)
    put(out, click(.3, (190, 420, 1050), 26, .7), .46, 1.2)          # the bolt falls back
    return out


def vault_open():
    """The bank's vault, in time with City/VaultDoor.cs: the lock gives way, the wheel spins over its ratchet, two dozen bolts pull
    back, the seal lets go, and tons of steel roll around on their hinge until they hit the stop."""
    out = np.zeros(int(11.5 * R))
    put(out, click(.9, (62, 118, 240, 610), 9, .6), .02, 1.1)
    k = .35
    while k < 2.1:                      # the wheel: slow, fast, slow
        put(out, click(.09, (720, 1450, 2600), 60, .5), k, .28)
        k += .05 + .09 * abs((k - 1.22) / .87) ** 2
    for i in range(24):                 # the bolts, nearly together
        put(out, click(.25, (180, 390, 900, 1700), 24, .6), 1.75 + i * .026 + rng.uniform(0, .02), .3)
    put(out, click(1.1, (48, 96, 190, 430), 7, .5), 2.45, 1.2)
    x = t(1.5)
    put(out, band(rng.normal(size=len(x)), 1800, 7000) * np.exp(-x * 3.2) * np.minimum(1, x / .03), 2.78, .55)      # air
    x = t(6.3)                          # the swing: loudest while it's quickest
    u = x / x[-1]
    speed = np.gradient(1 - (1 - u ** 1.35) ** 2.4)
    speed = (speed / speed.max()) ** .6
    rumble = band(rng.normal(size=len(x)), 28, 120) * 5 + band(rng.normal(size=len(x)), 160, 520) * .7
    f = 74 + 60 * speed + 5 * np.sin(2 * np.pi * .9 * x)
    groan = np.tanh(3 * np.sin(2 * np.pi * np.cumsum(f) / R)) * (.5 + .5 * np.sin(2 * np.pi * 11 * x + 3 * np.sin(2 * np.pi * .6 * x))) * band(rng.normal(size=len(x)), 1, 14) * 14
    creak = np.sin(2 * np.pi * np.cumsum(410 + 90 * np.sin(2 * np.pi * .37 * x) + 40 * band(rng.normal(size=len(x)), 1, 9) * 30) / R) * np.maximum(0, np.sin(2 * np.pi * .31 * x + 1)) ** 3
    put(out, (rumble * .55 + band(groan, 60, 900) * .3 + creak * .10) * speed * np.minimum(1, x / .15), 2.8, .9)
    put(out, click(1.8, (41, 83, 167, 350), 4.5, .5), 9.0, 1.3)
    put(out, click(.5, (520, 1210, 2050), 16, .4), 9.02, .3)
    for d, g in ((.043, .3), (.089, .22), (.151, .16)):       # a hall of stone
        n = int(d * R)
        out[n:] += out[:-n] * g
    return np.tanh(out * .8)


def c4_beep():
    """The timer of the C4: a small piezo buzzer, square and thin, in a plastic case."""
    x = t(.11)
    s = np.tanh(4 * np.sin(2 * np.pi * 2730 * x)) + .25 * np.sin(2 * np.pi * 5460 * x)
    s = band(s, 1800, 9000)
    return s * np.minimum(1, x / .002) * np.minimum(1, (x[-1] - x) / .012)


def c4_blast():
    """The bank's front door going up, in time with City/BankDoor.cs. Measured on the prologue of GTA 5: a crack, then almost everything
    under 120 Hz for a second and a half, a second thump when the door lands, rubble ringing over the floor for two seconds after."""
    long = 6.2
    out = np.zeros(int(long * R))
    x = t(long)
    n = lambda: rng.normal(size=len(x))
    unit = lambda s: s / np.abs(s).max()
    put(out, unit(band(n(), 900, 12000) * np.exp(-x * 34)), 0, 1.0)                                  # the crack
    f = 34 + 62 * np.exp(-x * 7)
    put(out, np.sin(2 * np.pi * np.cumsum(f) / R) * np.exp(-x * 2.1) * np.minimum(1, x / .004), 0, 1.25)      # the push
    put(out, unit(band(n(), 24, 130) * (np.exp(-x * 1.7) + .16 * np.exp(-x * .7))), .012, 1.1)
    put(out, unit(band(n(), 130, 900) * np.exp(-x * 3.0)), .010, .75)
    put(out, unit(band(n(), 900, 5200) * np.exp(-x * 4.2)), .02, .42)                                # fire and torn air
    for a, g in ((.62, .9), (.74, .7), (1.02, .34)):                                                 # the two doors land on marble
        put(out, click(1.2, (58, 131, 272, 611, 1240), 8, .5), a, g)
        put(out, click(.8, (930, 1610, 2740, 4300), 13, .25), a + .004, g * .4)
    for i in range(120):                                                                             # stones and glass coming down
        a = .5 + rng.gamma(2.2, .55)
        if a < long - .4:
            small = rng.uniform()
            put(out, click(rng.uniform(.05, .16), tuple(rng.uniform(300, 1500, 3) * (1 + 3 * small)), rng.uniform(40, 110), .9), a, rng.uniform(.03, .20) * np.exp(-(a - .5) * .42))
    for d, g in ((.061, .32), (.127, .25), (.236, .2), (.41, .13)):                                  # the street sends it back
        k = int(d * R)
        out[k:] += out[:-k] * g
    return np.tanh(out * 1.5) * np.minimum(1, (long - x) / .8)


def scratch():
    """A second and a half of a coin's edge rubbing silver off card, made to go round and round. The game makes it louder with the hand."""
    x = t(1.5)
    n = rng.normal(size=len(x))
    s = band(n, 2300, 6800) * .8 + band(n, 900, 2100) * .45 + band(rng.normal(size=len(x)), 7000, 13000) * .25
    s *= .62 + 2.2 * np.abs(band(rng.normal(size=len(x)), 25, 160))           # it sticks and slips
    grit = np.zeros(len(x))
    for a in rng.uniform(0, 1.45, 170):
        put(grit, click(.012, (3600, 5900, 8300), 620, .9), a, rng.uniform(.1, .7))
    s = s + grit
    k = int(.12 * R)
    fade = np.linspace(0, 1, k)
    s[:k] = s[:k] * np.sqrt(fade) + s[-k:] * np.sqrt(1 - fade)
    return np.tanh(s[:-k] * .9)


def garage_door():
    """An electric opener: the motor hums at twice the mains' 60 Hz and its gears whine, the chain rattles, steel rollers clack over
    the joints of the tracks as each section goes around the bend, and the door knocks when it starts and stops. As long as GarageGate.Takes."""
    long, x = 4.75, t(4.75)
    go = np.clip(x / .35, 0, 1) * np.clip((4.45 - x) / .25, 0, 1)              # how fast the motor turns
    ph = 2 * np.pi * np.cumsum(.86 + .14 * go) / R
    s = sum(g * np.sin(k * 60 * ph + p) for k, g, p in ((2, .55, 0), (4, .34, 1), (6, .20, 2), (8, .13, .4), (11.6, .10, 3), (23.2, .05, 1)))
    s *= 1 + .16 * np.sin(2 * np.pi * 6.3 * x)
    n = rng.normal(size=len(x))
    s += band(n, 180, 900) * .55 * (1 + 1.4 * np.abs(band(rng.normal(size=len(x)), 8, 40)) * 4)       # rolling
    s = s * go * .30
    for a in np.arange(.15, 4.4, 1 / 15.5):                                     # the chain over its sprocket
        put(s, click(.05, (1450, 2300, 3700, 5200), 95, .5), a + rng.uniform(0, .012), rng.uniform(.05, .13))
    for a in (.55, 1.3, 1.95, 2.55, 3.2, 3.9):                                  # rollers over a joint, left and right not quite together
        for d in (0, rng.uniform(.02, .05)):
            put(s, click(.22, (310, 690, 1240, 2650), 26, .8), a + d, rng.uniform(.22, .36))
    for a, g in ((.02, .6), (4.42, .9)):                                        # it starts, it stops: the whole door shakes
        put(s, click(.30, (74, 128, 205, 420), 13, .5), a, g)
        put(s, click(.25, (820, 1370, 2900), 24, .8), a + .03, g * .35)
    k = int(.043 * R)
    s[k:] += s[:-k] * .22                                                       # bare walls
    return np.tanh(s * 1.3) * np.minimum(1, (long - x) / .1)


def cone_hit():
    """A bumper hits a hollow cone of soft plastic: a dull slap, a short low boom inside it, then it bounces over the asphalt."""
    s = np.zeros(int(.95 * R))
    slap = band(rng.normal(size=int(.09 * R)), 250, 2600) * np.exp(-t(.09) * 75)
    put(s, slap, 0, 3.2)
    put(s, click(.22, (138, 215, 340, 560), 30, .15), 0, 1.0)
    for a, g in ((.31, .30), (.47, .20), (.60, .14), (.68, .08)):
        put(s, click(.12, (260, 430, 760, 1150), 60, .7), a, g)
        put(s, band(rng.normal(size=int(.07 * R)), 900, 5200) * np.exp(-t(.07) * 60), a, g * .5)
    return np.tanh(s * 1.2)


if __name__ == "__main__":
    for f in (alarm, whistle, cuffs, rustle, dial, drill, unlock, vault_open, c4_beep, c4_blast, scratch, garage_door, cone_hit):
        if len(sys.argv) > 2 and f.__name__ not in sys.argv[2:]:
            continue
        s = f()
        s = s / np.abs(s).max() * .85
        w = wave.open(os.path.join(sys.argv[1], f.__name__ + ".wav"), "wb")
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(R)
        w.writeframes((s * 32767).astype("<i2").tobytes())
        w.close()
        print(f.__name__, round(len(s) / R, 2), "s")
