# Zombie voices for DEAD SIX, synthesized from scratch (no recordings used).
#   python3 tools/make_zombie_voice.py
#
# How it works: a rough, irregular "vocal fry" voice (glottal pulses with jitter,
# shimmer and skipped / doubled beats) plus raspy breath noise, shaped by a vocal
# tract (moving formant filters for uh / ah / oh / rr), with a throat rattle,
# wet gurgles and a bit of saturation. Every file uses a different random seed.
import numpy as np, wave, os
from scipy.signal import lfilter, butter

SR = 44100
OUT = os.path.join(os.path.dirname(__file__), '..', 'assets', 'sounds')

VOWELS = {               # formants (Hz) for a large, dark adult voice
    'uh': [(520, 90), (1050, 110), (2350, 160), (3300, 250)],
    'ah': [(720, 110), (1180, 120), (2450, 170), (3400, 260)],
    'oh': [(480, 90), (800, 100), (2300, 160), (3200, 250)],
    'rr': [(450, 120), (1250, 140), (1650, 160), (3000, 260)],
    'eh': [(560, 100), (1700, 130), (2500, 170), (3500, 260)],
}


def curve(n, pts):
    """Piecewise-linear curve through (time 0..1, value) points, n samples long."""
    xs = np.array([p[0] for p in pts]) * (n - 1)
    ys = np.array([p[1] for p in pts], dtype=float)
    return np.interp(np.arange(n), xs, ys)


def smooth_noise(rng, n, rate_hz, amount):
    k = max(2, int(n / SR * rate_hz) + 2)
    pts = rng.uniform(-1, 1, k)
    return np.interp(np.arange(n), np.linspace(0, n - 1, k), pts) * amount


def glottal(rng, f0, fry=0.3, jitter=0.08, shimmer=0.25, skip=0.05):
    """Pulse train following the pitch curve f0 (per sample), rough and irregular."""
    n = len(f0)
    out = np.zeros(n)
    i = 0.0
    while i < n:
        idx = int(i)
        f = max(25.0, f0[idx])
        period = SR / f * (1 + rng.normal(0, jitter))
        if rng.random() < fry:                   # creaky voice: long irregular gaps
            period *= rng.uniform(1.3, 2.4)
        if rng.random() > skip:
            amp = max(0.05, 1 + rng.normal(0, shimmer))
            w = int(max(8, period * rng.uniform(0.35, 0.6)))
            k = np.arange(w)
            pulse = -np.sin(np.pi * k / w) * np.sin(2 * np.pi * k / w) * amp   # glottal flow derivative
            e = min(n, idx + w)
            out[idx:e] += pulse[:e - idx]
        i += max(period, 20)
    return out


def tract(x, rng, vowel_path, n_blocks=None, shift=1.0):
    """Time-varying formant filter. vowel_path: list of (time 0..1, vowel name)."""
    n = len(x)
    block = 512
    nb = (n + block - 1) // block
    times = np.linspace(0, 1, nb)
    names = [v for _, v in vowel_path]
    tpts = [t for t, _ in vowel_path]
    y = np.zeros(n)
    nf = 4
    states = [np.zeros(2) for _ in range(nf)]
    for b in range(nb):
        t = times[b]
        j = np.searchsorted(tpts, t, side='right') - 1
        j = min(max(j, 0), len(tpts) - 1)
        j2 = min(j + 1, len(tpts) - 1)
        span = (tpts[j2] - tpts[j]) or 1
        k = 0 if j2 == j else (t - tpts[j]) / span
        seg = x[b * block:(b + 1) * block]
        acc = np.zeros(len(seg))
        for fi in range(nf):
            f1, bw1 = VOWELS[names[j]][fi]
            f2, bw2 = VOWELS[names[j2]][fi]
            f = (f1 + (f2 - f1) * k) * shift
            bw = bw1 + (bw2 - bw1) * k
            r = np.exp(-np.pi * bw / SR)
            th = 2 * np.pi * f / SR
            a = [1, -2 * r * np.cos(th), r * r]
            bcoef = [1 - r]
            seg_y, states[fi] = lfilter(bcoef, a, seg, zi=states[fi])
            acc += seg_y * (1.0, 0.7, 0.35, 0.2)[fi]
        y[b * block:(b + 1) * block] = acc
    return y


def bandpass(x, lo, hi, order=2):
    b, a = butter(order, [lo / (SR / 2), hi / (SR / 2)], 'band')
    return lfilter(b, a, x)


def lowpass(x, c, order=2):
    b, a = butter(order, c / (SR / 2))
    return lfilter(b, a, x)


def highpass(x, c, order=2):
    b, a = butter(order, c / (SR / 2), 'high')
    return lfilter(b, a, x)


def rattle(rng, n, rate=(22, 45), depth=0.6):
    """Throat rattle: fast, wobbly amplitude modulation."""
    f = curve(n, [(0, rng.uniform(*rate)), (1, rng.uniform(*rate))]) + smooth_noise(rng, n, 6, 6)
    ph = np.cumsum(f) / SR * 2 * np.pi
    return 1 - depth * (0.5 + 0.5 * np.sin(ph)) ** 2


def gurgle(rng, n, density=12):
    """Wet bubbly clicks (saliva / blood in the throat)."""
    out = np.zeros(n)
    count = int(n / SR * density)
    for _ in range(count):
        p = rng.integers(0, max(1, n - 2000))
        L = rng.integers(200, 900)
        f = rng.uniform(300, 1200)
        k = np.arange(L)
        out[p:p + L] += np.sin(2 * np.pi * f * k / SR * (1 + k / L * rng.uniform(0.5, 1.5))) * np.exp(-k / (L / 4)) * rng.uniform(0.3, 1)
    return out


def saturate(x, drive):
    return np.tanh(x * drive) / np.tanh(drive)


def voice(seed, dur, f0_pts, amp_pts, vowels, fry=0.35, breath=0.35, rasp=0.5, rat=0.4, gurg=0.0,
          drive=2.5, shift=1.0, jitter=0.08, bright=0.0):
    rng = np.random.default_rng(seed)
    n = int(SR * dur)
    f0 = curve(n, f0_pts) * (1 + smooth_noise(rng, n, 5, 0.06))
    src = glottal(rng, f0, fry=fry, jitter=jitter)
    src /= (np.max(np.abs(src)) or 1)
    # breath / rasp: noise that rides on the voice + constant airflow
    nz = rng.normal(0, 1, n)
    env_src = lowpass(np.abs(src), 60, 1)
    env_src /= (np.max(env_src) or 1)
    asp = nz * (breath * 0.4 + rasp * env_src)
    x = src + asp * 0.6
    y = tract(x, rng, vowels, shift=shift)
    # add a little unshaped high rasp (throat friction)
    y += highpass(bandpass(nz, 1800, 6000), 1500) * rasp * 0.08 * (0.3 + env_src)
    if bright:
        y += highpass(y, 1500) * bright
    y *= rattle(rng, n, depth=rat) if rat > 0 else 1
    if gurg:
        y += gurgle(rng, n) * gurg * 0.25
    a = curve(n, amp_pts)
    y = y * a
    y /= (np.max(np.abs(y)) or 1)
    y = saturate(y, drive)
    y = highpass(y, 70)
    fade = int(SR * 0.02)
    y[:fade] *= np.linspace(0, 1, fade)
    y[-fade * 3:] *= np.linspace(1, 0, fade * 3)
    return y


def save(name, x, peak=0.89):
    x = x / (np.max(np.abs(x)) or 1) * peak
    x = np.concatenate([x, np.zeros(int(SR * 0.02))])
    with wave.open(os.path.join(OUT, name + '.wav'), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype('<i2').tobytes())
    print('wrote', name, f'{len(x) / SR:.2f}s')


rng = np.random.default_rng(2026)
R = lambda a, b: float(rng.uniform(a, b))

# --- long moans while shambling around (far away)
for i in range(8):
    d = R(1.4, 2.6)
    base = R(62, 92)
    vow = rng.choice([['uh', 'ah', 'uh'], ['oh', 'ah', 'rr'], ['uh', 'oh', 'uh'], ['rr', 'ah', 'uh'], ['ah', 'oh', 'rr']])
    save(f'zombie_groan{i + 1}', voice(100 + i, d,
         [(0, base * 0.85), (0.25, base * R(1.1, 1.35)), (0.6, base * R(0.9, 1.1)), (1, base * 0.7)],
         [(0, 0), (0.12, 0.8), (0.4, 1.0), (0.75, 0.7), (1, 0)],
         [(0, vow[0]), (0.45, vow[1]), (1, vow[2])], fry=R(0.25, 0.5), breath=R(0.25, 0.45), rasp=R(0.4, 0.7),
         rat=R(0.2, 0.55), gurg=R(0.0, 0.5), drive=R(1.8, 3.0), shift=R(0.88, 1.02)))

# --- close-range snarls / growls (when it's near you)
for i in range(5):
    d = R(0.6, 1.1)
    base = R(85, 120)
    save(f'zombie_growl{i + 1}', voice(200 + i, d,
         [(0, base), (0.3, base * R(1.3, 1.6)), (1, base * 0.8)],
         [(0, 0), (0.06, 1.0), (0.5, 0.85), (1, 0)],
         [(0, 'rr'), (0.3, 'ah'), (1, 'uh')], fry=0.45, breath=0.3, rasp=0.9, rat=R(0.5, 0.8), gurg=0.6,
         drive=R(4, 6), shift=R(0.9, 1.0)))

# --- sprinter screams (high, harsh, torn)
for i in range(4):
    d = R(0.8, 1.3)
    base = R(260, 360)
    save(f'zombie_scream{i + 1}', voice(300 + i, d,
         [(0, base * 0.7), (0.15, base * R(1.4, 1.8)), (0.6, base * R(1.1, 1.4)), (1, base * 0.6)],
         [(0, 0), (0.07, 1.0), (0.6, 0.9), (1, 0)],
         [(0, 'ah'), (0.5, 'eh'), (1, 'ah')], fry=0.15, breath=0.6, rasp=1.0, rat=R(0.15, 0.35), gurg=0.2,
         drive=R(6, 9), shift=R(1.1, 1.25), jitter=0.12, bright=0.6))

# --- raspy breathing (idle, standing around)
for i in range(3):
    d = R(1.2, 1.8)
    save(f'zombie_breath{i + 1}', voice(400 + i, d,
         [(0, 55), (1, 50)],
         [(0, 0), (0.25, 0.7), (0.45, 0.2), (0.6, 0.9), (1, 0)],
         [(0, 'uh'), (0.5, 'oh'), (1, 'rr')], fry=0.8, breath=1.0, rasp=0.6, rat=0.7, gurg=0.8,
         drive=1.5, shift=0.95))

# --- attack: lunge snarl
for i in range(3):
    base = R(110, 150)
    save(f'zombie_attack{i + 1}', voice(500 + i, R(0.45, 0.6),
         [(0, base * 0.9), (0.2, base * 1.7), (1, base)],
         [(0, 0), (0.05, 1.0), (0.6, 0.8), (1, 0)],
         [(0, 'rr'), (0.25, 'ah'), (1, 'ah')], fry=0.2, breath=0.5, rasp=1.0, rat=0.5, gurg=0.4,
         drive=7, shift=1.0, bright=0.3))

# --- hit: short grunt
for i in range(3):
    base = R(95, 130)
    save(f'zombie_hit{i + 1}', voice(600 + i, R(0.22, 0.32),
         [(0, base * 1.3), (1, base * 0.8)],
         [(0, 0), (0.04, 1.0), (1, 0)],
         [(0, 'uh'), (1, 'uh')], fry=0.3, breath=0.4, rasp=0.8, rat=0.3, gurg=0.5, drive=4))

# --- death: falling gurgle into a dying rattle
for i in range(3):
    base = R(90, 120)
    save(f'zombie_death{i + 1}', voice(700 + i, R(1.1, 1.5),
         [(0, base * 1.4), (0.3, base), (0.7, base * 0.55), (1, 35)],
         [(0, 0), (0.05, 1.0), (0.4, 0.8), (0.75, 0.45), (1, 0)],
         [(0, 'ah'), (0.4, 'oh'), (1, 'uh')], fry=0.6, breath=0.5, rasp=0.8, rat=0.8, gurg=1.0, drive=3.5))
