"""The round number's digits, smeared on with bloody fingers: python tools/unity/blood_digits.py

Each digit is a few strokes. A stroke starts with a full finger and runs dry: streaks open up along the way, thick blood
gathers at its rims, and where there's a lot of it, it runs down. Two of each digit (a and b), so 11 isn't twice the same.
Needs numpy, scipy and Pillow. Writes unity/Assets/Resources/Hud/round_{0..9}{a,b}.png.
"""
import pathlib
import sys

import numpy as np
from PIL import Image
from scipy.interpolate import splev, splprep
from scipy.ndimage import gaussian_filter, gaussian_filter1d
from scipy.spatial import cKDTree

OUT = pathlib.Path(__file__).resolve().parents[2] / 'unity/Assets/Resources/Hud'
WIDE, TALL, OVER = 256, 512, 2          # OVER: drawn this much bigger, then made smaller

# across 0..1, down 0..1.36 (1 is as far as the picture is wide); '-': corners stay sharp
STROKES = {
    0: [[(.62, .13), (.34, .16), (.20, .48), (.22, .92), (.42, 1.22), (.68, 1.12), (.80, .75), (.76, .34), (.58, .12), (.44, .13)]],
    1: [[(.27, .40), (.42, .27), (.56, .12)], [(.57, .10), (.56, .50), (.55, .90), (.56, 1.24)]],
    2: [[(.22, .38), (.34, .15), (.62, .13), (.75, .36), (.62, .68), (.38, .98), (.20, 1.19)], [(.18, 1.19), (.48, 1.17), (.83, 1.20)]],
    3: [[(.23, .24), (.45, .11), (.70, .20), (.70, .46), (.44, .62)], [(.42, .62), (.70, .68), (.80, .92), (.62, 1.18), (.36, 1.22), (.18, 1.07)]],
    4: [[(.54, .11), (.38, .46), (.17, .84)], [(.15, .85), (.50, .83), (.86, .85)], [(.66, .40), (.65, .80), (.66, 1.25)]],
    5: [[(.78, .15), (.52, .14), (.29, .16)], [(.30, .15), (.27, .38), (.25, .60)], [(.25, .60), (.52, .52), (.76, .68), (.77, .98), (.54, 1.21), (.20, 1.14)]],
    6: [[(.70, .13), (.42, .30), (.22, .68), (.24, 1.05), (.48, 1.23), (.73, 1.10), (.76, .82), (.55, .64), (.28, .78)]],
    7: [[(.18, .17), (.48, .15), (.80, .16)], [(.80, .16), (.64, .55), (.50, .90), (.42, 1.25)]],
    8: [[(.72, .24), (.48, .11), (.27, .27), (.36, .52), (.62, .72), (.76, .98), (.52, 1.23)], [(.72, .20), (.70, .40), (.50, .63), (.28, .86), (.26, 1.08), (.44, 1.23), (.58, 1.21)]],
    9: [[(.74, .36), (.50, .12), (.26, .28), (.27, .54), (.50, .68), (.72, .50), (.75, .30)], [(.76, .26), (.74, .62), (.66, .98), (.52, 1.25)]],
}


def noise(rng, shape, blur):
    """Soft noise, -1..1 or so."""
    n = gaussian_filter(rng.standard_normal(shape), blur, mode='wrap')
    return n / n.std() * 0.5


def smear(rng, points, wide, high, yy, xx, full):
    """One finger dragged through the points. Gives how much blood lies where."""
    p = np.array(points, float) + (0, .05) + rng.normal(0, 0.010, (len(points), 2))
    u = np.linspace(0, 1, 500)
    path = np.stack(splev(u, splprep(p.T, s=0, k=min(3, len(p) - 1))[0]), 1) * wide
    long = np.r_[0, np.cumsum(np.hypot(*np.diff(path, axis=0).T))]
    along = np.arange(0, long[-1], 1.0)
    path = np.stack([np.interp(along, long, path[:, i]) for i in (0, 1)], 1)
    way = np.gradient(path, axis=0)
    way /= np.hypot(*way.T)[:, None] + 1e-9

    far, at = cKDTree(path).query(np.stack([xx, yy], -1).reshape(-1, 2), distance_upper_bound=wide * 0.16)
    out = np.zeros(xx.size)
    ok = np.isfinite(far)
    at = at[ok]
    off = np.stack([xx, yy], -1).reshape(-1, 2)[ok] - path[at]
    side = way[at, 0] * off[:, 1] - way[at, 1] * off[:, 0]
    ahead = (way[at] * off).sum(1)                       # past the ends

    n = len(along)
    share = np.arange(n) / n
    # the finger: rolls a little, presses at the start, lifts at the end
    half = wide * full * (1 + 0.13 * gaussian_filter1d(rng.standard_normal(n), 30) * 5) * (1.10 - 0.28 * share)
    half *= np.interp(share, [0, .04, .9, 1], [.86, 1, 1, .72])
    across = side / half[at]

    # its ridges and the grit between them: lines that follow the way it went
    lanes = 150
    long_noise = noise(rng, (n + 400, lanes), (70, 1.0))[:n] + 0.8 * noise(rng, (n + 400, lanes), (16, 0.7))[:n]
    lane = np.clip((across * 0.5 / 1.25 + 0.5) * lanes, 0, lanes - 1).astype(int)
    streak = long_noise[at, lane]

    ragged = 0.16 * noise(rng, (n + 400, 2), (7, 0.01))[:n]
    edge = 1 + ragged[at, (across > 0).astype(int)] + 0.05 * streak
    body = np.clip((edge - np.abs(across)) * half[at] / (1.6 * OVER), 0, 1)
    # rounded, torn ends: single lanes stop sooner or go on for longer
    tear = (0.55 + 0.75 * np.clip(streak, -.6, 1)) * half[at] * np.sqrt(np.clip(1 - across ** 2, 0, 1))
    body *= np.where((at < 2) | (at > n - 3), np.clip((tear - np.abs(ahead)) / (2 * OVER) + 0.5, 0, 1), 1)

    dry = np.interp(share, [0, .25, .7, 1], [-1.3, -.75, -.30, .30])[at] + 0.35 * np.abs(across) ** 3
    left = np.clip((streak - dry + 0.25) * 2.2, 0, 1)
    rim = np.exp(-((np.abs(across) - 0.86) / 0.13) ** 2)
    out[ok] = body * (0.12 + 0.88 * left) * (0.62 + 0.38 * rim + 0.25 * np.clip(streak, -.5, 1))
    return out.reshape(xx.shape)


def runs(rng, blood, wide, yy, xx, count):
    """Where a lot of it hangs, it runs down in thin lines with a drop at the end."""
    low = np.zeros_like(blood)
    solid = gaussian_filter(blood, 3) > 0.55
    columns = np.flatnonzero(solid.any(0))
    for x in rng.choice(columns, count, replace=False):
        rows = np.flatnonzero(solid[:, x])
        top = rows[-1] if rng.random() < .75 else rng.choice(rows)
        length = min(wide * rng.uniform(.10, .46), blood.shape[0] * .955 - top)
        if length < 20:
            continue
        thin = wide * rng.uniform(.008, .015)
        t = np.clip((yy - top) / length, 0, 1)
        middle = x + wide * 0.006 * np.sin(yy / wide * rng.uniform(5, 11) + rng.uniform(0, 6))
        half = thin * (1.5 - 0.9 * np.sqrt(t)) + thin * 0.75 * np.exp(-((t - .97) / (.35 * wide * .1 / length)) ** 2)
        inside = np.clip((half - np.abs(xx - middle)) / (1.3 * OVER), 0, 1) * (yy > top - 6)
        end = top + length
        inside = np.where(yy > end, np.clip((half - np.hypot(xx - middle, yy - end)) / (1.3 * OVER), 0, 1), inside)
        low = np.maximum(low, inside * (0.72 + 0.28 * t))
    return low


def drops(rng, blood, wide, high, yy, xx):
    """Small spatters around it."""
    out = np.zeros_like(blood)
    rows, cols = np.nonzero(blood > .5)
    for _ in range(26):
        i = rng.integers(len(rows))
        a, d = rng.uniform(0, 2 * np.pi), wide * rng.uniform(.07, .17)
        x, y = cols[i] + np.cos(a) * d, rows[i] + np.sin(a) * d
        r = wide * (.003 + .009 * rng.random() ** 3)
        if not (12 < x < wide - 12 and 12 < y < high - 12):
            continue
        turn = np.hypot((xx - x) * np.cos(a) + (yy - y) * np.sin(a), 1.5 * (-(xx - x) * np.sin(a) + (yy - y) * np.cos(a)))
        out = np.maximum(out, np.clip((r - turn) / (1.3 * OVER) + .5, 0, 1) * .85)
    return out


def digit(what, seed):
    rng = np.random.default_rng(seed)
    wide, high = WIDE * OVER, TALL * OVER
    yy, xx = np.mgrid[0:high, 0:wide].astype(float)
    blood = np.zeros((high, wide))
    for s in STROKES[what]:
        one = smear(rng, s, wide, high, yy, xx, .098)
        blood = np.maximum(blood, one) + 0.25 * np.minimum(blood, one)
    ran = runs(rng, blood, wide, yy, xx, int(rng.integers(3, 6)))
    blood = np.maximum(np.maximum(blood, ran), drops(rng, blood, wide, high, yy, xx))
    blood *= 1 + 0.10 * noise(rng, blood.shape, 5)

    # thin blood is bright and lets the picture behind through, thick blood is dark; wet, so its slopes catch some light
    thick = np.clip(blood, 0, 1.2)
    alpha = np.clip(thick * 1.75, 0, 1) ** 1.1
    soft = gaussian_filter(thick, 2.2 * OVER)
    slope = np.clip((np.roll(soft, -3 * OVER, 0) - np.roll(soft, 3 * OVER, 0)) + 0.5 * (np.roll(soft, -3 * OVER, 1) - np.roll(soft, 3 * OVER, 1)), -1, 1)
    deep = np.clip((thick - .35) / .75, 0, 1)[..., None]
    color = np.array([.76, .035, .025]) * (1 - deep) + np.array([.47, .008, .010]) * deep
    color = color * (1 + 0.38 * slope[..., None]) + np.array([1, .45, .38]) * (np.clip(slope - .25, 0, 1) ** 1.5 * .55)[..., None]
    # no blood: still red, or a dark line would show around the digits
    clear = alpha < .02
    color[clear] = (.60, .02, .018)

    def down(a):
        return a.reshape(TALL, OVER, WIDE, OVER, -1).mean((1, 3))
    a = down(alpha)
    c = down(color * alpha[..., None]) / np.maximum(a, 1e-3)
    c = np.where(a < .02, (.60, .02, .018), c)
    a[:3] = a[-3:] = 0
    a[:, :3] = a[:, -3:] = 0                             # nothing comes in from the other side
    return Image.fromarray((np.clip(np.concatenate([c, a], -1), 0, 1) * 255 + .5).astype(np.uint8), 'RGBA')


if __name__ == '__main__':
    OUT.mkdir(parents=True, exist_ok=True)
    for n in [int(a) for a in sys.argv[1:]] or range(10):
        for i, kind in enumerate('ab'):
            digit(n, n * 10 + i + 1 + 100 * (n == 0)).save(OUT / f'round_{n}{kind}.png')
