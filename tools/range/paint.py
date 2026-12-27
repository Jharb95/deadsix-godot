"""The red paint and the old bullet holes on the wooden targets, as a picture: red = paint, green = hole, blue = splintered wood around it.
It covers x from -0.6 to 0.6 and height from 0.35 to 1.95 metres, seen from the front."""
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as nd

X0, V0, WIDE, TALL = -600, 350, 1200, 1600      # mm
K = 1.6                                         # pixels a mm


def picture(outline, kind, path):
    size = (int(WIDE * K), int(TALL * K))
    P = lambda x, v: ((x - X0) * K, (V0 + TALL - v) * K)
    shape = Image.new("L", size)
    ImageDraw.Draw(shape).polygon([P(*p) for p in outline], fill=255)
    inside = nd.distance_transform_edt(np.asarray(shape) > 0) / K        # mm to the edge
    v = V0 + TALL - (np.arange(size[1]) + .5)[:, None] / K
    paint = np.zeros(size[::-1], bool)
    body, head = v < 1425, v > 1475
    for at in ((28, 42), (92, 104)):                         # lines that follow the body
        paint |= body & (inside > at[0]) & (inside < at[1])
    paint |= head & (inside > 20) & (inside < 33)
    m = Image.fromarray((paint * 255).astype(np.uint8))
    d = ImageDraw.Draw(m)

    def ring(x, v, r, w=None, sq=1.0):
        (a, b), (c, e) = P(x - r, v + r * sq), P(x + r, v - r * sq)
        d.ellipse((a, b, c, e), outline=255 if w else None, width=int(w * K) if w else 0, fill=None if w else 255)

    def clear(x, v, r, sq=1.0):
        (a, b), (c, e) = P(x - r, v + r * sq), P(x + r, v - r * sq)
        d.ellipse((a, b, c, e), fill=0)

    def line(x0, v0, x1, v1, w=11):
        d.line([P(x0, v0), P(x1, v1)], fill=255, width=int(w * K))

    def word(s, x, v, tall):
        f = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", int(tall * K * 1.35))
        clear(x, v, tall * .85)
        d.text(P(x, v), s, 255, font=f, anchor="mm")
        # the bridges of a stencil
        a, b = P(x - 4, v + tall), P(x + 4, v - tall)
        d.rectangle((a[0], a[1], b[0], b[1]), fill=0)
    # chest
    clear(0, 1170, 148)
    for r in (140, 95):
        ring(0, 1170, r, 13)
    ring(0, 1170, 48)
    line(0, 1325, 0, 1300); line(-155, 1170, -125, 1170); line(125, 1170, 155, 1170)
    # head: a ring, and a solid spot between the eyes
    ring(0, 1635, 72, 12, 1.12)
    ring(0, 1645, 30)
    line(-108, 1645, -72, 1645, 9); line(72, 1645, 108, 1645, 9)
    # belly and hips
    if kind == 1:
        clear(0, 835, 100)
        ring(0, 835, 92, 12); ring(0, 835, 30)
        d.line([P(-105, 660), P(105, 660), P(0, 520), P(-105, 660), P(105, 660)], fill=255, width=int(12 * K), joint="curve")
    else:
        d.rectangle((*P(-98, 925), *P(98, 745)), fill=0, outline=255, width=int(12 * K))
        line(-98, 925, 98, 745, 10); line(98, 925, -98, 745, 10)
        clear(0, 580, 62); ring(0, 580, 56, 12); ring(0, 580, 18)
    # shoulders
    for s in (-1, 1):
        clear(s * 212, 1290, 44)
        ring(s * 212, 1290, 38, 10); ring(s * 212, 1290, 12)
    for x, v2, t in ((0, 1010, 44), (-196, 1000, 40), (196, 1000, 40)):
        word("10" if x == 0 else "8", x, v2, t)
    for x, v2, t in ((-190, 700, 36), (190, 700, 36)):
        word("7", x, v2, t)
    mask = nd.gaussian_filter(np.asarray(m, np.float32) / 255 * (inside > 2), 1.2 * K)
    # old holes: mostly around the marks
    g = np.random.default_rng(40 + kind)
    yy, xx = np.mgrid[0:size[1], 0:size[0]].astype(np.float32)
    hole, torn = np.zeros(size[::-1], np.float32), np.zeros(size[::-1], np.float32)
    marks = [(0, 1170, 120)] * 11 + [(0, 1640, 70)] * 5 + [(0, 830, 110)] * 4 + [(0, 1000, 260)] * 5
    for x, v2, wide in marks:
        a, b = P(x + g.normal() * wide * .6, v2 + g.normal() * wide * .6)
        if not (0 < a < size[0] and 0 < b < size[1]) or inside[int(b), int(a)] < 14:
            continue
        dx, dy = (xx - a) / K, (yy - b) / K
        r, t = np.hypot(dx, dy), np.arctan2(dy, dx)
        ragged = 1 + .18 * np.sin(t * 3 + g.uniform(0, 6)) + .12 * np.sin(t * 7 + g.uniform(0, 6))
        size_ = g.uniform(3.6, 5.2)
        hole = np.maximum(hole, np.clip((size_ * ragged - r) / 1.2 + .5, 0, 1))
        along = np.hypot(dx * 1.5, dy * .62)                             # plywood tears along its grain, which runs up
        torn = np.maximum(torn, np.clip((size_ * 2.5 * ragged * (1 + .5 * np.sin(t * 13 + g.uniform(0, 6)) * .5) - along) / 1.6 + .5, 0, 1))
    Image.fromarray((np.clip(np.stack([mask, hole, torn], -1), 0, 1) * 255).astype(np.uint8)).save(path)
