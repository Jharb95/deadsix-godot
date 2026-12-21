# Generates DEAD SIX's sound effects as WAV files (synthesized, no samples needed).
# Run:  python3 tools/make_sounds.py
import numpy as np, wave, os
SR = 44100
OUT = os.path.join(os.path.dirname(__file__), '..', 'assets', 'sounds')
rng = np.random.default_rng(7)

def t(d): return np.arange(int(SR * d)) / SR
def env(n, a=0.002, d=0.2, s=0.0, r=0.0):
    x = np.arange(n) / SR
    e = np.minimum(1, x / max(a, 1e-4)) * np.exp(-x / max(d, 1e-4))
    return e
def lp(x, c):  # one-pole low-pass, c in Hz
    a = np.exp(-2 * np.pi * c / SR); y = np.zeros_like(x); p = 0.0
    for i in range(len(x)): p = (1 - a) * x[i] + a * p; y[i] = p
    return y
def lp_fast(x, c, passes=2):
    a = np.exp(-2 * np.pi * c / SR)
    from scipy.signal import lfilter
    for _ in range(passes): x = lfilter([1 - a], [1, -a], x)
    return x
def hp(x, c):
    return x - lp_fast(x, c, 1)
def noise(n): return rng.uniform(-1, 1, n)
def sine_sweep(d, f0, f1):
    x = t(d); f = f0 * (f1 / f0) ** (x / d); return np.sin(2 * np.pi * np.cumsum(f) / SR)
def norm(x, peak=0.9): m = np.max(np.abs(x)) or 1; return x / m * peak
def save(name, x, peak=0.9):
    x = norm(x, peak); x = np.concatenate([x, np.zeros(int(SR * 0.01))])
    with wave.open(os.path.join(OUT, name + '.wav'), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype('<i2').tobytes())
def pad(x, n): return np.pad(x, (0, max(0, n - len(x))))[:n]

def gunshot(name, body_hz, crack_d, body_d, tail_d, thump=1.0, crack=1.0, ring=0.0):
    n = int(SR * (tail_d + 0.05))
    cr = hp(noise(n), 1800) * env(n, 0.0005, crack_d) * crack
    bd = lp_fast(noise(n), body_hz) * env(n, 0.001, body_d) * 2.5
    th = sine_sweep(n / SR, 140 * thump, 40) * env(n, 0.001, body_d * 0.8) * 0.9 * thump
    tail = lp_fast(noise(n), 900) * env(n, 0.01, tail_d) * 0.35
    rg = np.sin(2 * np.pi * 2300 * t(n / SR)) * env(n, 0.001, 0.05) * 0.08 * ring
    x = cr + bd + th + tail + rg
    save(name, np.tanh(x * 1.6))

os.makedirs(OUT, exist_ok=True)
gunshot('shot_pistol', 2400, 0.012, 0.05, 0.35, thump=0.7, crack=1.0, ring=1)
gunshot('shot_rifle', 1800, 0.015, 0.07, 0.55, thump=1.0, crack=1.1)
gunshot('shot_smg', 2600, 0.01, 0.04, 0.3, thump=0.6, crack=0.9)
gunshot('shot_shotgun', 1100, 0.02, 0.12, 0.8, thump=1.4, crack=0.8)
gunshot('shot_sniper', 1300, 0.02, 0.14, 1.3, thump=1.6, crack=1.3, ring=0.6)

def click(f=3000, d=0.02, amt=1.0):
    n = int(SR * d); return (hp(noise(n), f) * env(n, 0.0003, d / 4) + np.sin(2 * np.pi * f * 0.6 * t(d)) * env(n, 0.0003, d / 6) * 0.5) * amt
def seq(parts, total):
    out = np.zeros(int(SR * total))
    for at, x in parts:
        i = int(at * SR); out[i:i + len(x)] += x[:len(out) - i]
    return out
save('reload_out', seq([(0, click(2500, 0.05)), (0.06, lp_fast(noise(int(SR * 0.12)), 3000) * env(int(SR * 0.12), 0.01, 0.04) * 0.5)], 0.25))
save('reload_in', seq([(0, lp_fast(noise(int(SR * 0.08)), 2500) * env(int(SR * 0.08), 0.005, 0.03) * 0.5), (0.09, click(2200, 0.06) * 1.3)], 0.22))
save('reload_bolt', seq([(0, click(1800, 0.05)), (0.12, click(2600, 0.06) * 1.2)], 0.25))
save('dry_fire', click(4000, 0.03), 0.5)
save('pump', seq([(0, lp_fast(noise(int(SR * 0.1)), 1500) * env(int(SR * 0.1), 0.005, 0.05)), (0.16, click(1500, 0.07) * 1.4)], 0.3))

# hitmarker / headshot
x = t(0.06); save('hitmarker', np.sin(2 * np.pi * 1900 * x) * env(len(x), 0.0005, 0.015) + hp(noise(len(x)), 5000) * env(len(x), 0.0002, 0.004) * 0.5, 0.6)
x = t(0.18); save('headshot', np.sin(2 * np.pi * 2600 * x) * env(len(x), 0.0005, 0.04) * 0.8 + np.sin(2 * np.pi * 1300 * x) * env(len(x), 0.001, 0.08) * 0.6 + lp_fast(noise(len(x)), 900) * env(len(x), 0.001, 0.04), 0.7)
x = t(0.25); save('kill', np.sin(2 * np.pi * 1700 * x) * env(len(x), 0.0005, 0.03) + np.sin(2 * np.pi * 1200 * x) * env(len(x), 0.04, 0.06) * 0.6, 0.55)

# zombies: growly vocal = sawtooth with vibrato through formant-ish filtering + noise
def growl(d, f0, f1, rough=0.6, seed=0):
    r = np.random.default_rng(seed); x = t(d)
    f = np.interp(x, [0, d], [f0, f1]) * (1 + 0.08 * np.sin(2 * np.pi * (5 + 3 * r.random()) * x)) * (1 + 0.05 * r.standard_normal(len(x)).cumsum() / np.sqrt(len(x)) * 0.0)
    ph = np.cumsum(f) / SR; saw = 2 * (ph % 1) - 1
    src = saw + rough * r.uniform(-1, 1, len(x)) * np.abs(np.sin(2 * np.pi * f * x / 2))
    v = lp_fast(src, 700 + 400 * r.random()) + 0.4 * lp_fast(hp(src, 900), 1800)
    e = np.sin(np.pi * np.clip(x / d, 0, 1)) ** 0.6 * (0.6 + 0.4 * np.abs(np.sin(2 * np.pi * 3.3 * x)))
    return np.tanh(v * e * 3)
for i, (d, a, b) in enumerate([(1.1, 95, 70), (0.9, 120, 80), (1.4, 80, 60), (0.8, 140, 100), (1.2, 100, 130)]):
    save(f'zombie_groan{i + 1}', growl(d, a, b, seed=i), 0.8)
save('zombie_attack', growl(0.45, 170, 110, rough=1.0, seed=11), 0.9)
save('zombie_death', growl(0.9, 130, 50, rough=0.8, seed=12), 0.85)
n = int(SR * 0.35); save('zombie_hit', lp_fast(noise(n), 700) * env(n, 0.001, 0.05) + growl(0.35, 150, 120, seed=13) * 0.4, 0.7)
n = int(SR * 0.6); save('dirt_rise', lp_fast(noise(n), 500) * env(n, 0.05, 0.25) * (1 + 0.5 * np.sin(2 * np.pi * 9 * t(0.6))), 0.7)

# player
save('player_hurt', growl(0.3, 210, 160, rough=0.3, seed=20) * 0.6 + lp_fast(noise(int(SR * 0.3)), 400) * env(int(SR * 0.3), 0.001, 0.05), 0.8)
for i in range(4):
    n = int(SR * 0.12); r = np.random.default_rng(30 + i)
    save(f'step{i + 1}', lp_fast(r.uniform(-1, 1, n), 1200 + 300 * i) * env(n, 0.002, 0.025) + hp(r.uniform(-1, 1, n), 3000) * env(n, 0.001, 0.008) * 0.3, 0.5)
n = int(SR * 0.3); save('land', lp_fast(noise(n), 600) * env(n, 0.002, 0.06), 0.7)
n = int(SR * 0.28); save('knife_swing', hp(lp_fast(noise(n), 3500), 600) * np.sin(np.pi * np.clip(t(0.28) / 0.22, 0, 1)) ** 2, 0.6)
n = int(SR * 0.25); save('knife_hit', lp_fast(noise(n), 1200) * env(n, 0.001, 0.04) + click(900, 0.08) * 0.6 if False else lp_fast(noise(n), 1200) * env(n, 0.001, 0.04), 0.8)

# economy / rounds
def chime(freqs, d, decay=0.4):
    x = t(d); s = sum(np.sin(2 * np.pi * f * x) * (0.8 ** k) for k, f in enumerate(freqs)); return s * env(len(x), 0.002, decay)
save('buy', seq([(0, chime([880, 1760], 0.4, 0.15)), (0.09, chime([1320, 2640], 0.5, 0.25)), (0, click(3000, 0.05))], 0.6), 0.6)
save('deny', seq([(0, chime([180, 360], 0.18, 0.08)), (0.12, chime([150, 300], 0.22, 0.1))], 0.4), 0.6)
save('points', chime([1500], 0.08, 0.02), 0.35)
x = t(3.0)
bell = sum(np.sin(2 * np.pi * f * x) * a * np.exp(-x / dd) for f, a, dd in [(98, 1, 1.6), (196.5, 0.6, 1.1), (293, 0.35, 0.8), (412, 0.25, 0.5), (523, 0.12, 0.35)])
drum = lp_fast(noise(len(x)), 200) * np.exp(-x / 0.25) * 1.5
save('round_start', np.tanh(bell + drum), 0.85)
x = t(2.5); save('round_end', np.tanh(sum(np.sin(2 * np.pi * f * x) * a * np.exp(-x / dd) for f, a, dd in [(130.8, 1, 1.2), (196, 0.7, 1.0), (261.6, 0.5, 0.8)]) * (x > 0) + 0), 0.7)
x = t(4.0); save('game_over', np.tanh(sum(np.sin(2 * np.pi * f * x) * a * np.exp(-x / 1.5) for f, a in [(65.4, 1), (77.8, 0.8), (98, 0.6)]) * 1.5 + lp_fast(noise(len(x)), 120) * np.exp(-x / 0.6)), 0.85)
save('ui_click', click(2500, 0.03), 0.4)
x = t(0.12); save('ui_hover', np.sin(2 * np.pi * 1200 * x) * env(len(x), 0.001, 0.02), 0.2)
# ambience: wind loop
x = t(8.0); w = lp_fast(noise(len(x)), 300) * (0.6 + 0.4 * np.sin(2 * np.pi * x / 8.0 * 2)); fade = int(SR * 0.5)
w[:fade] = w[:fade] * np.linspace(0, 1, fade) + w[-fade:] * np.linspace(1, 0, fade); w = w[:-fade]
save('ambience_wind', w, 0.35)
print('ok', len(os.listdir(OUT)))
