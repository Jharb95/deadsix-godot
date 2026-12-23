# Generates DEAD SIX's sound effects as WAV files (synthesized, no samples needed). The guns are real recordings: see make_gun_sounds.py.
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

os.makedirs(OUT, exist_ok=True)

def click(f=3000, d=0.02, amt=1.0):
    n = int(SR * d); return (hp(noise(n), f) * env(n, 0.0003, d / 4) + np.sin(2 * np.pi * f * 0.6 * t(d)) * env(n, 0.0003, d / 6) * 0.5) * amt
def seq(parts, total):
    out = np.zeros(int(SR * total))
    for at, x in parts:
        i = int(at * SR); out[i:i + len(x)] += x[:len(out) - i]
    return out

# body armor: plate pulled out, plate pushed home, armor hit, armor broken
def cloth(d, c=1600): m = int(SR * d); return lp_fast(noise(m), c) * np.sin(np.pi * np.arange(m) / m) ** 1.5
def clack(f, d=0.12):
    x = t(d); return (np.sin(2 * np.pi * f * x) * 0.6 + np.sin(2 * np.pi * f * 2.37 * x) * 0.3) * env(len(x), 0.0005, d / 6) + lp_fast(noise(len(x)), 2600) * env(len(x), 0.0005, 0.012)
save('plate_out', seq([(0, cloth(0.28) * 2.0), (0.2, clack(620) * 0.5)], 0.4), 0.5)
save('plate_in', seq([(0, cloth(0.12) * 1.5), (0.06, clack(260, 0.2) * 1.4), (0.2, clack(900, 0.08) * 0.6)], 0.4), 0.8)
save('armor_hit', seq([(0, clack(330, 0.2) * 1.2), (0, lp_fast(noise(int(SR * 0.15)), 500) * env(int(SR * 0.15), 0.001, 0.05) * 2.0)], 0.3), 0.8)
save('armor_break', seq([(0, clack(300, 0.2) * 1.4)] + [(0.02 + 0.035 * i, hp(noise(int(SR * 0.09)), 1800) * env(int(SR * 0.09), 0.0005, 0.018) * (0.9 - 0.12 * i) + clack(1500 + 420 * i, 0.09) * 0.4) for i in range(6)], 0.5), 0.85)

# Temper Press. The clang is a real one: the Barrett's bolt closing (CC0, see assets/sounds/guns/CREDITS.md), slowed down to the
# size of a machine, over a thud. The rest is a pump motor winding up, and hot steel hissing.
def gun_part(name, slower):
    with wave.open(os.path.join(OUT, 'guns', name + '.wav')) as w:
        y = np.frombuffer(w.readframes(w.getnframes()), '<i2').reshape(-1, w.getnchannels()).mean(1) / 32768; r = w.getframerate()
    return np.interp(np.arange(int(len(y) * SR / r * slower)) * r / SR / slower, np.arange(len(y)), y)
x = t(0.9); thud = np.sin(2 * np.pi * np.cumsum(75 * np.exp(-x / 0.12) + 38) / SR) * env(len(x), 0.001, 0.16)
ring = sum(np.sin(2 * np.pi * f * x) * k * np.exp(-x / d) for f, k, d in [(311, .30, .30), (742, .20, .22), (1187, .12, .15), (1933, .07, .10)])
clang = pad(norm(gun_part('barrett_bolt', 1.9), 1.0), len(x))
save('press_hit', np.tanh(thud * 1.6 + ring * 0.7 + clang * 0.9), 0.95)
x = t(3.0); rev = 1 - np.exp(-x / 0.25); ph = 2 * np.pi * np.cumsum(46 + 52 * rev) / SR
motor = np.tanh(2 * np.sin(ph)) * 0.5 + np.sin(ph * 6.02) * 0.16 + lp_fast(noise(len(x)), 900) * 0.8
save('press_start', motor * np.minimum(1, x / 0.08) * np.clip((3.0 - x) / 0.6, 0, 1), 0.45)
x = t(1.6); hiss = hp(lp_fast(noise(len(x)), 7000), 1800) * (np.minimum(1, x / 0.03) * np.exp(-x / 0.45)) * (0.8 + 0.2 * np.sin(2 * np.pi * 23 * x + 3 * np.sin(11 * x)))
steel = sum(np.sin(2 * np.pi * f * x) * k * np.exp(-x / d) for f, k, d in [(880, .5, .5), (2210, .3, .35), (3480, .15, .2)])
save('press_done', hiss * 1.6 + steel * 0.45, 0.7)

# hitmarker / headshot
x = t(0.06); save('hitmarker', np.sin(2 * np.pi * 1900 * x) * env(len(x), 0.0005, 0.015) + hp(noise(len(x)), 5000) * env(len(x), 0.0002, 0.004) * 0.5, 0.6)
x = t(0.18); save('headshot', np.sin(2 * np.pi * 2600 * x) * env(len(x), 0.0005, 0.04) * 0.8 + np.sin(2 * np.pi * 1300 * x) * env(len(x), 0.001, 0.08) * 0.6 + lp_fast(noise(len(x)), 900) * env(len(x), 0.001, 0.04), 0.7)
x = t(0.25); save('kill', np.sin(2 * np.pi * 1700 * x) * env(len(x), 0.0005, 0.03) + np.sin(2 * np.pi * 1200 * x) * env(len(x), 0.04, 0.06) * 0.6, 0.55)

# zombie voices live in tools/make_zombie_voice.py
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
