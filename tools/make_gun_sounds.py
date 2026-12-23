# Cuts DEAD SIX's gun sounds out of recordings of real guns.
#
# The recordings are The Free Firearm Sound Library (CC0, public domain). To run this again:
#   git clone https://github.com/buddingmonkey/FreeFirearmsSFXLibrary
#   pip install numpy scipy soundfile
#   python3 tools/make_gun_sounds.py path/to/FreeFirearmsSFXLibrary [gun ...]
# The list of recordings used is written to assets/sounds/guns/CREDITS.md.
#
# For every gun it writes to assets/sounds/guns:
#   <gun>_shot1..3    your own shots (stereo)
#   <gun>_far1..2     the same gun from the mics further away, for teammates (mono)
#   <gun>_out, _in    magazine out, magazine in (m870: _shell1.._shell2 instead)
#   <gun>_bolt        bolt or slide, when you reload an empty gun (m870: _pump, and its two halves _open, _close)
#   <gun>_dry         trigger pull on an empty gun
import os, sys, wave
import numpy as np
import soundfile as sf
from scipy.ndimage import minimum_filter1d, uniform_filter1d
from scipy.signal import butter, resample_poly, sosfilt

SR = 48000
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'assets', 'sounds', 'guns')

FOLDER = {'A': '1911', 'B': '1917', 'C': 'AK-47', 'D': 'AR-15', 'G': 'Carl Gustav M45_Swedish K', 'H': 'Charles Daly',
          'K': 'Model 12', 'M': 'Mosin Nagant', 'N': 'Mossberg', 'O': 'Nova', 'P': 'PPSh', 'U': 'SKS', 'W': 'Tikka', 'X': 'Walther PPQ'}
NAMES = {'A': 'M1911 (.45)', 'B': 'Springfield 1917 (.30-06)', 'C': 'AK-47 (7.62x39)', 'D': 'AR-15 / M4 (5.56)',
         'G': 'Carl Gustav M45 (9mm)', 'H': 'Charles Daly 12 gauge', 'K': 'Winchester Model 12 (12 gauge)',
         'M': 'Mosin Nagant (7.62x54R)', 'N': 'Mossberg 190 (12 gauge)', 'O': 'Benelli Nova (12 gauge)',
         'P': 'PPSh-41 (7.62x25)', 'U': 'SKS (7.62x39)', 'W': 'Tikka T3 (.30-06)', 'X': 'Walther PPQ (9mm)'}

# shots: [(close mic, mic behind the shooter, which shot in those files)]     far: [(mid-distance mic, which shot)]
# size:  how long the boom hangs on (1 = rifle)     low: how much extra weight at the bottom
# pitch: below 1 = slowed down, to make a bigger gun out of the recording     peak: how loud
# out, into, bolt, dry, pump: recording to use the loudest sound of, or (recording, which sound, longest length)
GUNS = {
    'jericho': dict(shots=[('A_42', 'A_36', 0), ('A_42', 'A_36', 1), ('A_41', 'A_35', 0)], far=[('A_33', 0), ('A_34', 1)],
                    size=0.62, low=0.30, pitch=1.0, peak=0.80, out='A_5', into='A_4', bolt='A_17', dry='A_19'),
    'glock': dict(shots=[('X_39', 'X_38', 0), ('X_39', 'X_38', 1), ('X_41', 'X_40', 0)], far=[('X_31', 0), ('X_33', 1)],
                  size=0.55, low=0.22, pitch=1.0, peak=0.76, out='X_5', into='X_4', bolt='X_17', dry='X_18'),
    'mp5': dict(shots=[('G_25', 'G_26', 0), ('G_25', 'G_26', 1), ('G_31', 'G_32', 1)], far=[('G_14', 1), ('G_20', 0)],
                size=0.50, low=0.22, pitch=1.0, peak=0.74, out='G_9', into='G_8', bolt='G_10', dry='D_16'),
    'uzi': dict(shots=[('P_24', 'P_25', 0), ('P_24', 'P_25', 2), ('P_30', 'P_31', 1)], far=[('P_13', 1), ('P_13', 3)],
                size=0.50, low=0.28, pitch=0.97, peak=0.76, out='P_7', into='P_6', bolt='P_8', dry='P_1'),
    'm4': dict(shots=[('D_32', 'D_29', 0), ('D_32', 'D_29', 1), ('D_31', 'D_27', 1)], far=[('D_23', 0), ('D_24', 1)],
               size=0.85, low=0.35, pitch=1.0, peak=0.86, out='D_5', into='D_4', bolt='D_13', dry='D_16'),
    'ak47': dict(shots=[('C_25', 'C_39', 0), ('C_25', 'C_39', 2), ('C_28', 'C_42', 1)], far=[('C_31', 0), ('C_31', 1)],
                 size=0.95, low=0.50, pitch=1.0, peak=0.90, out='C_11', into='C_10', bolt='C_14', dry='C_7'),
    'scar': dict(shots=[('W_29', 'W_28', 0), ('W_29', 'W_28', 1), ('W_27', 'W_26', 0)], far=[('W_22', 0), ('W_24', 1)],
                 size=1.05, low=0.55, pitch=1.0, peak=0.93, out='W_5', into='W_4', bolt='D_14', dry='W_13'),
    'rpk': dict(shots=[('U_14', 'U_15', 0), ('U_14', 'U_15', 2), ('U_12', 'U_13', 1)], far=[('U_16', 1), ('U_18', 0)],
                size=1.0, low=0.60, pitch=0.97, peak=0.90, out='C_11', into='C_10', bolt='C_2', dry='U_6', mech_pitch=0.93),
    'm870': dict(shots=[('K_20', 'K_19', 0), ('K_22', 'K_21', 0), ('K_22', 'K_21', 1)], far=[('K_15', 0), ('K_17', 1)],
                 size=1.25, low=0.80, pitch=0.97, peak=0.95, shells=[('K_3', 0), ('K_3', 2)], pump='K_2', dry='K_7'),
    'saiga': dict(shots=[('H_19', 'H_18', 0), ('H_21', 'H_20', 0), ('H_21', 'H_20', 1)], far=[('H_14', 0), ('H_16', 1)],
                  size=1.1, low=0.70, pitch=1.0, peak=0.94, out='N_11', into='N_10', bolt='C_2', dry='N_18'),
    'aa12': dict(shots=[('O_19', 'O_18', 0), ('O_21', 'O_20', 0), ('O_21', 'O_20', 1)], far=[('O_14', 0), ('O_16', 1)],
                 size=0.95, low=0.75, pitch=0.95, peak=0.93, out='N_3', into='N_2', bolt='G_2', dry='G_3', mech_pitch=0.88),
    'svd': dict(shots=[('M_19', 'M_20', 0), ('M_19', 'M_20', 1), ('M_21', 'M_22', 1)], far=[('M_24', 0), ('M_26', 1)],
                size=1.5, low=0.60, pitch=1.0, peak=0.96, out='W_3', into='W_2', bolt='U_5', dry='M_10'),
    'barrett': dict(shots=[('B_24', 'B_18', 0), ('B_24', 'B_18', 1), ('B_23', 'B_17', 1)], far=[('B_15', 0), ('B_16', 1)],
                    size=2.1, low=1.10, pitch=0.76, peak=0.98, out='W_5', into='W_4', bolt=('C_2', 0, 0.75), dry='B_9', mech_pitch=0.78),
}

# how loud the sound should be after the shot (seconds at size 1, dB): a real shot is over in a few
# milliseconds and its echo is 40 dB quieter, so on speakers you would only hear a tick
DECAY_T = [0.0, 0.012, 0.04, 0.10, 0.22, 0.45, 0.80, 1.30]
DECAY_DB = [-6.0, -8.0, -13.0, -18.5, -25.0, -34.0, -46.0, -64.0]

LIB = ''
used = {}


def db(x):
    return 20 * np.log10(np.maximum(x, 1e-9))


def filt(x, kind, hz, order=2):
    return sosfilt(butter(order, hz, kind, fs=SR, output='sos'), x, axis=0)


def load(name, gun):
    """One recording at 48 kHz, stereo."""
    used.setdefault(gun, set()).add(name)
    path = os.path.join(LIB, 'Master Tracks', FOLDER[name[0]], name + '.wav')
    x, r = sf.read(path, dtype='float32', always_2d=True)
    return resample_poly(x, SR, r, axis=0) if r != SR else x


def events(x, level, gap):
    """Where each separate sound in a recording starts."""
    hop = SR // 200
    m = np.abs(x).max(1)
    e = m[:len(m) // hop * hop].reshape(-1, hop).max(1)
    hits, last = [], -10 ** 9
    for i in np.where(e > e.max() * level)[0]:
        if i - last > gap * 200:
            first = max(0, (i - 1) * hop)
            hits.append(first + int(np.argmax(m[first:first + 2 * hop] > e.max() * level)))
        last = i
    return hits


def repitch(x, pitch):
    return x if pitch == 1.0 else resample_poly(x, 1000, int(round(1000 * pitch)), axis=0)


def shot(name, gun, which, pre, length):
    x = load(name, gun)
    at = events(x, 0.3, 0.7)[which]
    y = x[max(0, at - pre):at + length]
    y = np.pad(y, ((max(0, pre - at), max(0, length - len(x) + at)), (0, 0)))
    return filt(y, 'highpass', 28) / np.abs(y).max()


def shape(x, pre, size):
    """Bring the echo up so the shot fades the way it does when you stand there."""
    env = db(np.sqrt(uniform_filter1d((x ** 2).mean(1), int(SR * 0.012))))
    t = (np.arange(len(x)) - pre) / SR
    want = np.interp(t, np.array(DECAY_T) * size, DECAY_DB)
    gain = np.clip(0.88 * (want - env), 0, 50)
    gain[:pre + int(SR * 0.002)] = 0.0
    gain = uniform_filter1d(minimum_filter1d(gain, int(SR * 0.006)), int(SR * 0.008))
    return x * (10 ** (gain / 20))[:, None]


def finish(x, pre, peak, drive):
    x = np.tanh(x / np.abs(x).max() * drive)
    n = int(SR * 0.12)
    x[-n:] *= (np.cos(np.linspace(0, np.pi, n)) * 0.5 + 0.5)[:, None]
    x[:pre] *= np.linspace(0, 1, pre)[:, None]
    return x / np.abs(x).max() * peak


def make_shot(gun, g, near, behind, which):
    size, pitch, pre = g['size'], g['pitch'], int(SR * 0.0015)
    length = int(SR * (1.30 * size + 0.05))
    a = shot(near, gun, which, pre, length)
    b = shot(behind, gun, which, pre, length)
    mid = a.mean(1, keepdims=True)
    a = mid + (a - mid) * 0.45                   # the close mics are far apart: pull them in
    x = repitch(a * 0.75 + b * 0.6, pitch)[:length]
    x = np.pad(x, ((0, length - len(x)), (0, 0)))
    x = shape(x, pre, size)
    # weight: the same shot an octave down, only the bottom of it
    deep = repitch(b, 0.5)[:length].mean(1, keepdims=True)
    deep = filt(shape(deep, pre, size * 0.45), 'lowpass', 170)
    x = x / np.abs(x).max() + deep / np.abs(deep).max() * g['low'] * 0.6
    return finish(x, pre, g['peak'], 3.6)


def make_far(gun, g, name, which):
    size, pre = g['size'] * 1.1, int(SR * 0.0015)
    length = int(SR * (1.30 * size + 0.05))
    x = shot(name, gun, which, pre, length).mean(1, keepdims=True)
    x = repitch(x, g['pitch'])[:length]
    x = np.pad(x, ((0, length - len(x)), (0, 0)))
    x = filt(shape(x, pre, size), 'lowpass', 9000, 1)
    return finish(x, pre, g['peak'], 2.6)


def make_mech(gun, g, name, which=None, longest=0.5, peak=0.8):
    """A click or clack: from just before it starts until it has died away."""
    x = filt(repitch(load(name, gun), g.get('mech_pitch', 1.0)).mean(1, keepdims=True), 'highpass', 90)
    ev = events(x, 0.25, 0.30)
    if which is None:                            # the loudest one in the recording
        which = int(np.argmax([np.abs(x[e:e + SR // 4]).max() for e in ev]))
    at = max(0, ev[which] - int(SR * 0.03))
    end = at + int(SR * longest)
    if which + 1 < len(ev) and longest < 0.6:    # leave out the next sound
        end = min(end, ev[which + 1] - int(SR * 0.04))
    y = x[at:end].copy()
    loud = np.where(np.abs(y[:, 0]) > np.abs(y).max() * 0.004)[0]
    y = y[:loud[-1] + int(SR * 0.03)]
    n = min(int(SR * 0.06), len(y) // 3)
    y[-n:] *= np.linspace(1, 0, n)[:, None]
    y[:240] *= np.linspace(0, 1, 240)[:, None]
    return np.tanh(y / np.abs(y).max() * 1.5) / np.tanh(1.5) * peak


def save(name, x):
    x = np.clip(x, -1, 1)
    with wave.open(os.path.join(OUT, name + '.wav'), 'wb') as w:
        w.setnchannels(x.shape[1])
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes((x * 32767).astype('<i2').tobytes())


def save_halves(gun, pump):
    """The pump going back and the pump going forward, cut in the silence between them."""
    cut = int(SR * 0.15)
    fade = np.linspace(0, 1, 240)[:, None]
    back, forward = pump[:cut].copy(), pump[cut:].copy()
    back[-240:] *= fade[::-1]
    forward[:240] *= fade
    save(f'{gun}_open', back)
    save(f'{gun}_close', forward)


def make(gun):
    g = GUNS[gun]
    for i, (near, behind, which) in enumerate(g['shots']):
        save(f'{gun}_shot{i + 1}', make_shot(gun, g, near, behind, which))
    for i, (name, which) in enumerate(g['far']):
        save(f'{gun}_far{i + 1}', make_far(gun, g, name, which))
    if 'shells' in g:
        for i, (name, which) in enumerate(g['shells']):
            save(f'{gun}_shell{i + 1}', make_mech(gun, g, name, which, 0.36))
        pump = make_mech(gun, g, g['pump'], None, 0.55)
        save(f'{gun}_pump', pump)
        save_halves(gun, pump)
    else:
        save(f'{gun}_out', make_mech(gun, g, g['out'], None, 0.45, 0.7))
        save(f'{gun}_in', make_mech(gun, g, g['into']))
        name, which, longest = g['bolt'] if isinstance(g['bolt'], tuple) else (g['bolt'], None, 0.55)
        save(f'{gun}_bolt', make_mech(gun, g, name, which, longest))
    save(f'{gun}_dry', make_mech(gun, g, g['dry'], None, 0.25, 0.6))


def write_credits():
    rows = []
    for gun in GUNS:
        rows.append('| %s | %s | %s |' % (gun, NAMES[GUNS[gun]['shots'][0][0][0]],
                                          ', '.join(sorted(used[gun], key=lambda n: (n[0], int(n[2:]))))))
    letters = sorted({n[0] for s in used.values() for n in s})
    text = """# Where the gun sounds come from

Every sound in this folder was cut from **The Free Firearm Sound Library**: recordings of real guns by
Ben Jaszczak, Brian Nelson, Kevin Heras and Matthew Nanney (Still North Media).

- License: **CC0 1.0** (public domain). Free to use in anything, including public or paid games. Credit is not required.
  <https://creativecommons.org/publicdomain/zero/1.0/>
- Library: <https://opengameart.org/content/the-free-firearm-sound-library>
- Files taken from this copy: <https://github.com/buddingmonkey/FreeFirearmsSFXLibrary> (`Master Tracks`)
- Cut and mixed by `tools/make_gun_sounds.py`

The library doesn't have all 13 guns. Where a gun is missing, the closest real one stands in for it.

| Gun in the game | Gun you hear firing | Recordings used |
|---|---|---|
%s

Recording letters: %s.
""" % ('\n'.join(rows), ', '.join(f'{c} = {NAMES[c]}' for c in letters))
    with open(os.path.join(OUT, 'CREDITS.md'), 'w') as f:
        f.write(text)


if __name__ == '__main__':
    LIB = sys.argv[1]
    os.makedirs(OUT, exist_ok=True)
    todo = sys.argv[2:] or list(GUNS)
    for one in todo:
        make(one)
        print(one, 'done')
    if len(todo) == len(GUNS):
        write_credits()
