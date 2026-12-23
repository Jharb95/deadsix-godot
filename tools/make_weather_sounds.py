# Generates thunder and rain for the level builder's weather (synthesized, no samples needed).
# Run:  python3 tools/make_weather_sounds.py      (needs numpy and scipy)
import numpy as np, wave, os
from scipy.signal import butter, sosfilt
SR = 32000
OUT = os.path.join(os.path.dirname(__file__), '..', 'assets', 'sounds')

def band(x, lo, hi):
    return sosfilt(butter(2, [lo, hi], 'bandpass', fs=SR, output='sos'), x)

def save(name, x, peak):
    x = x / np.max(np.abs(x)) * peak
    with wave.open(os.path.join(OUT, name + '.wav'), 'wb') as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((x * 32767).astype('<i2').tobytes())

def thunder(seed, d, crack):
    """A crack (if close), then rumbles that roll in one after the other and get darker."""
    r = np.random.default_rng(seed); n = int(SR * d); x = np.arange(n) / SR
    out = np.zeros(n)
    for i in range(9):
        at = 0.0 if i == 0 else r.uniform(0.1, d * 0.55)
        k = np.clip(x - at, 0, None)
        swell = (1 - np.exp(-k / r.uniform(0.03, 0.18))) * np.exp(-k / r.uniform(0.5, 1.3)) * (x >= at)
        out += band(r.normal(size=n), 24, r.uniform(90, 260)) * swell * r.uniform(0.5, 1.0) * np.exp(-at / 2.5)
    out /= np.max(np.abs(out))
    if crack:
        for at in np.cumsum(r.uniform(0.0, 0.07, 7)):
            k = np.clip(x - at, 0, None)
            out += band(r.normal(size=n), 300, 5000) * np.exp(-k / r.uniform(0.02, 0.09)) * (x >= at) * r.uniform(0.1, 0.35)
    return np.tanh(out * 1.6) * np.minimum(1, (d - x) / 0.6)

save('thunder1', thunder(3, 5.0, True), 0.9)
save('thunder2', thunder(8, 5.5, False), 0.85)
save('thunder3', thunder(21, 6.0, False), 0.85)

# rain: a steady hiss with thousands of single drops in it. The end is blended into the start so it loops
r = np.random.default_rng(5); d, blend = 6.0, 0.5
n = int(SR * (d + blend))
x = band(r.normal(size=n), 500, 6500) * 0.5 + band(r.normal(size=n), 120, 500) * 0.35
drops = np.zeros(n); drops[r.integers(0, n, 2600)] = r.exponential(1.0, 2600)
x += band(drops, 1500, 7000) * 6
b = int(SR * blend); f = np.linspace(0, 1, b)
x[:b] = x[:b] * np.sqrt(f) + x[-b:] * np.sqrt(1 - f)
save('ambience_rain', x[:int(SR * d)], 0.5)
