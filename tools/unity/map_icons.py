"""Draws the little signs for the map: Resources/Raid/map_<kind>.png. The kinds are the ones in tools/city/rooms.gd (NAMES, SMALL).

    python3 tools/unity/map_icons.py [SHEET.png]        SHEET.png: all of them next to each other, to look at

Our own drawings, after how such maps work elsewhere: a white shape you know at once, on a color that says what sort of place it is.
Needs pillow.
"""
import math
import os
import sys

from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "unity", "Assets", "Resources", "Raid")
SIZE, BIG = 128, 1024                                   # drawn at BIG, from -50 to 50 with y up, then made smaller
WHITE, DARK = (250, 250, 248, 255), (16, 18, 22, 255)
MONEY, FOOD, HEALTH, NIGHT, SHOP, TRADE, HOME = (38, 142, 74), (222, 122, 24), (206, 44, 48), (206, 40, 128), (108, 74, 190), (176, 120, 20), (70, 88, 108)


class Pen:
    def __init__(self, color):
        self.image = Image.new("RGBA", (BIG, BIG), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.image)
        self.back = color + (255,)

    def at(self, *p):
        return [(BIG / 2 + x * BIG / 100, BIG / 2 - y * BIG / 100) for x, y in p]

    def shape(self, *p, c=WHITE):
        self.d.polygon(self.at(*p), fill=c)

    def box(self, x0, y0, x1, y1, c=WHITE, r=0.0):
        (a, b), (e, f) = self.at((min(x0, x1), max(y0, y1)), (max(x0, x1), min(y0, y1)))
        self.d.rounded_rectangle((a, b, e, f), r * BIG / 100, fill=c)

    def disc(self, x, y, r, c=WHITE, ry=None):
        ry = ry or r
        (a, b), (e, f) = self.at((x - r, y + ry), (x + r, y - ry))
        self.d.ellipse((a, b, e, f), fill=c)

    def ring(self, x, y, r, wide, c=WHITE, start=0, end=360):
        (a, b), (e, f) = self.at((x - r, y + r), (x + r, y - r))
        self.d.arc((a, b, e, f), start, end, fill=c, width=int(wide * BIG / 100))

    def line(self, *p, wide=5.0, c=WHITE):
        p = self.at(*p)
        w = wide * BIG / 100
        self.d.line(p, fill=c, width=int(w), joint="curve")
        for x, y in (p[0], p[-1]):
            self.d.ellipse((x - w / 2, y - w / 2, x + w / 2, y + w / 2), fill=c)

    def star(self, x, y, r, c=WHITE, inner=0.42):
        self.shape(*[(x + math.sin(i * math.pi / 5) * r * (1 if i % 2 == 0 else inner), y + math.cos(i * math.pi / 5) * r * (1 if i % 2 == 0 else inner)) for i in range(10)], c=c)


# ---------------------------------------------------------------- one for each kind of place
def police(p):                                          # the badge itself, without a round back
    def badge(k, c):
        half = [(0, 45), (9, 39), (20, 37), (31, 41), (39, 31), (36, 18), (38, 4), (33, -14), (20, -30), (0, -45)]
        p.shape(*[(x * k, y * k) for x, y in half + [(-x, y) for x, y in half[-2:0:-1]]], c=c)
    badge(1.06, DARK)
    badge(1.0, (190, 212, 246, 255))
    badge(0.89, (24, 78, 196, 255))
    p.disc(0, 3, 22.5, (190, 212, 246, 255))
    p.disc(0, 3, 20, (15, 52, 140, 255))
    p.star(0, 3, 18)


def bank(p):
    p.shape((-29, 10), (0, 28), (29, 10))
    p.box(-29, 5, 29, 11)
    for x in (-20, -6.7, 6.7, 20):
        p.box(x - 3.4, -15, x + 3.4, 3)
    p.box(-28, -20, 28, -15)
    p.box(-31, -26, 31, -20)
    p.disc(0, 16, 4, p.back)


def hospital(p):
    p.box(-8.5, -27, 8.5, 27, r=2)
    p.box(-27, -8.5, 27, 8.5, r=2)


def club(p):                                            # a dancer's heel and a pole
    p.box(17, -30, 21, 32, r=2)
    p.shape((-27, 13), (-20, 17), (-13, 7), (-3, -4), (9, -13), (13, -19), (12, -22), (-5, -22), (-13, -13), (-19, -4), (-21, -4), (-22, -22), (-25, -22), (-27, -3))
    p.disc(-1, 22, 5.5)
    p.star(-1, 22, 9, inner=0.5)


def supermarket(p):
    p.line((-29, 20), (-20, 20), (-11, -10), (18, -10), wide=5)
    p.shape((-19, 15), (28, 15), (20, -5), (-12, -5))
    for x in (-7, 14):
        p.disc(x, -20, 5)
    for x in (-6, 4, 14):
        p.box(x - 1.1, -3, x + 1.1, 13, p.back)


def grocery(p):                                         # an apple
    p.disc(-8, -4, 17, ry=20)
    p.disc(8, -4, 17, ry=20)
    p.disc(0, 17, 5, p.back)
    p.line((0, 13), (3, 25), wide=4)
    p.shape((4, 18), (10, 27), (21, 27), (15, 18))


def pharmacy(p):                                        # a capsule
    p.line((-13, -13), (13, 13), wide=26)
    p.line((-13, -13), (1, 1), wide=18, c=p.back)
    p.shape((-9, 9), (9, -9), (13, -5), (-5, 13), c=WHITE)


def electronics(p):
    p.box(-28, -12, 28, 24, r=3)
    p.box(-23, -7, 23, 19, p.back)
    p.box(-5, -20, 5, -12)
    p.box(-15, -25, 15, -20, r=1.5)
    p.shape((3, 18), (-9, 4), (-1, 4), (-4, -6), (9, 8), (1, 8))


def cafe(p):
    p.box(-22, -20, 13, 8, r=8)
    p.box(-22, -4, 13, 8)
    p.ring(14, -4, 11, 4.5)
    p.box(-26, -27, 18, -23, r=2)
    for x in (-13, -4, 5):
        p.line((x, 14), (x + 3, 19), (x, 24), (x + 3, 29), wide=3)


def pawnshop(p):                                        # the three balls that hang over a pawnbroker's door
    p.box(-27, 22, 27, 27, r=1)
    for x, y in ((-17, 0), (17, 0), (0, -17)):
        p.line((x, 22), (x, y), wide=3)
        p.disc(x, y, 10)


def jewelry(p):                                         # a cut stone
    p.shape((-17, 22), (17, 22), (29, 7), (0, -27), (-29, 7))
    for a, b in (((-29, 7), (29, 7)), ((-17, 22), (-9, 7)), ((17, 22), (9, 7)), ((0, 22), (-9, 7)), ((0, 22), (9, 7)), ((-9, 7), (0, -27)), ((9, 7), (0, -27))):
        p.line(a, b, wide=2.2, c=p.back)


def autoshop(p):                                        # a spanner
    p.line((-17, -17), (13, 13), wide=11)
    p.disc(15, 15, 14)
    p.shape((15, 15), (24, 34), (34, 24), c=p.back)
    p.shape((9.5, 20.5), (20.5, 9.5), (31, 20), (20, 31), c=p.back)
    p.disc(13, 13, 7)
    p.shape((12, 23), (23, 12), (31, 20), (20, 31), c=p.back)
    p.disc(-18, -18, 9)
    p.disc(-18, -18, 4, p.back)


def minimart(p):                                        # a petrol pump
    p.box(-22, -27, 8, 26, r=3)
    p.box(-17, 8, 3, 20, p.back)
    p.box(-26, -29, 12, -24, r=1)
    p.line((8, -4), (16, -4), (16, -17), (23, -17), (23, 10), (15, 19), wide=4)


def garage(p):
    p.box(-16, -27, -6, 27)
    p.disc(2, 11, 16)
    p.box(-16, -5, 2, 27)
    p.disc(2, 11, 7, p.back)
    p.box(-6, 4, 2, 18, p.back)


def hotel(p):                                           # a bed
    p.box(-29, -20, -24, 18, r=1)
    p.box(-29, -12, 29, -3)
    p.box(24, -20, 29, -3, r=1)
    p.disc(-15, 5, 6)
    p.shape((-6, -2), (-6, 11), (18, 11), (29, 3), (29, -2))


def apartments(p):
    p.box(-20, -26, 4, 27)
    p.box(7, -26, 23, 10)
    for y in (17, 6, -5):
        for x in (-15, -5):
            p.box(x, y - 3, x + 5, y + 3, p.back)
    for y in (2, -9):
        p.box(12.5, y - 3, 17.5, y + 3, p.back)
    p.box(-11, -26, -5, -14, p.back)


def warehouse(p):                                       # boxes on a pallet
    for x, y in ((-14, -9), (14, -9), (0, 14)):
        p.box(x - 12, y - 10, x + 12, y + 11, r=1)
        p.box(x - 2.5, y + 3, x + 2.5, y + 11, p.back)
    p.box(-29, -26, 29, -22)


def construction(p):                                    # a hard hat
    p.disc(0, -8, 24, ry=27)
    p.box(-24.5, -31, 24.5, -8, p.back)
    p.box(-32, -15, 32, -8, r=3)
    p.box(-5, 0, 5, 23, r=2)
    for x in (-8, 8):
        p.box(x - 1.3, -5, x + 1.3, 22, p.back)


def laundry(p):
    p.box(-22, -27, 22, 27, r=4)
    p.box(-17, 17, -5, 22, p.back)
    p.disc(14, 19.5, 3, p.back)
    p.disc(0, -6, 16, p.back)
    p.disc(0, -6, 12)
    p.shape((-13, -7), (-6, -3), (0, -8), (7, -3), (13, -7), (9, -16), (0, -20), (-9, -16), c=p.back)


def clothes(p):                                         # a T-shirt
    p.shape((-11, 23), (-30, 12), (-22, -3), (-15, 1), (-15, -25), (15, -25), (15, 1), (22, -3), (30, 12), (11, 23))
    p.disc(0, 24, 8, p.back)


def barber(p):                                          # scissors
    p.line((-9, -11), (13, 27), wide=6)
    p.line((9, -11), (-13, 27), wide=6)
    for x in (-13, 13):
        p.ring(x, -18, 9.5, 5)
    p.disc(0, 5, 2, p.back)


def books(p):
    p.shape((-2, 17), (-14, 21), (-29, 19), (-29, -17), (-14, -15), (-2, -20))
    p.shape((2, 17), (14, 21), (29, 19), (29, -17), (14, -15), (2, -20))
    for y in (10, 2, -6):
        p.line((-23, y), (-9, y - 1), wide=2.4, c=p.back)
        p.line((23, y), (9, y - 1), wide=2.4, c=p.back)


def hardware(p):                                        # a hammer
    p.line((-20, -24), (8, 9), wide=8)
    p.shape((-7, 17), (3, 26), (12, 27), (19, 21), (27, 13), (18, 3), (12, 9), (6, 4))
    p.shape((-7, 17), (3, 26), (-3, 30), (-14, 22))


def bar(p):                                             # a glass of beer
    p.box(-19, -26, 10, 14, r=3)
    p.ring(11, -5, 12, 5, start=-90, end=90)
    for x, y in ((-16, 16), (-6, 20), (5, 17)):
        p.disc(x, y, 8)
    for x in (-12, -4.5, 3):
        p.box(x - 1.5, -20, x + 1.5, 5, p.back)


def restaurant(p):
    p.box(-15, -28, -9, 8, r=3)
    for x in (-20, -12, -4):
        p.box(x - 1.8, 5, x + 1.8, 28, r=1.8)
    p.disc(-12, 6, 10)
    p.box(-24, 8, 0, 18, p.back)
    for x in (-20, -12, -4):
        p.box(x - 1.8, 5, x + 1.8, 28, r=1.8)
    p.shape((9, 28), (18, 22), (20, 8), (18, -4), (9, -4))
    p.box(9, -28, 15, 10, r=3)


def office(p):                                          # a briefcase
    p.box(-28, -21, 28, 13, r=4)
    p.line((-9, 13), (-9, 22), (9, 22), (9, 13), wide=5)
    p.box(-28, -5, 28, -2, p.back)
    p.box(-4, -8, 4, 1, p.back)
    p.box(-2, -6, 2, -1)


def dealership(p):                                      # a car from the front
    p.shape((-15, 22), (15, 22), (23, 3), (-23, 3))
    p.shape((-11.5, 17.5), (11.5, 17.5), (16.5, 4), (-16.5, 4), c=p.back)
    p.box(-28, -13, 28, 6, r=5)
    for s in (-1, 1):
        p.box(s * 16, -23, s * 25, -8, r=2.5)
        p.disc(s * 19, -2.5, 4.2, p.back)
        p.box(s * 23, 6, s * 29, 11, r=2)
    p.box(-10, -7, 10, -3, p.back, r=1.5)


def hatch(p):                                           # the secret way out: an open door with the light on behind it, and somebody leaving
    neon, ink = (64, 242, 102, 255), (5, 13, 8, 255)    # ExitZone.green, as the hatch itself glows
    p.disc(0, 0, 47, ink)
    p.disc(0, 0, 43, neon)
    p.disc(0, 0, 37, ink)
    p.box(-2, -30, 26, 31, neon, r=1.5)                                         # the lit doorway
    p.shape((-2, 31), (-18, 24), (-18, -34), (-2, -30), c=(30, 128, 58, 255))   # the door, swung open
    p.disc(-13.5, -4, 2.2, ink)
    x, y, k, w = 9, -5, 0.78, 8.5                       # his hips, his size, how thick his legs are

    def limb(*q, wide):
        q = [(x + a * k, y + b * k) for a, b in q]
        p.line(*q, wide=wide * k, c=ink)
        for a, b in q[1:-1]:
            p.disc(a, b, wide * k / 2, ink)
    p.disc(x + 9 * k, y + 31 * k, 7.2 * k, ink)                                 # head
    limb((5, 20), (0, 0), wide=w * 1.25)                                        # body, leaning into it
    limb((5, 19), (15, 11), (23, 16), wide=w * 0.8)                             # arm ahead
    limb((4, 19), (-8, 15), (-13, 5), wide=w * 0.8)                             # arm behind
    limb((0, 0), (12, -6), (11, -24), wide=w)                                   # leg ahead
    limb((0, 0), (-8, -13), (-22, -15), wide=w)                                 # leg behind


KINDS = {police: (24, 78, 196), hatch: (64, 242, 102), bank: MONEY, hospital: HEALTH, club: NIGHT, bar: NIGHT, supermarket: FOOD, grocery: FOOD, cafe: FOOD, restaurant: FOOD, pharmacy: HEALTH,
         electronics: SHOP, clothes: SHOP, books: SHOP, barber: SHOP, laundry: SHOP, pawnshop: MONEY, jewelry: MONEY, autoshop: TRADE, dealership: TRADE, minimart: TRADE, hardware: TRADE,
         construction: TRADE, warehouse: HOME, garage: HOME, hotel: HOME, apartments: HOME, office: HOME}


def main():
    done = []
    for draw, color in KINDS.items():
        p = Pen(color)
        if draw not in (police, hatch):                  # these two bring their own shape
            p.disc(0, 0, 47, DARK)
            p.disc(0, 0, 43.5, WHITE)
            p.disc(0, 0, 40.5, p.back)
        draw(p)
        # where it's see-through it keeps the dark of the rim, so smaller sizes get no light edge
        back = Image.new("RGBA", p.image.size, DARK[:3] + (0,))
        back.paste(p.image, (0, 0), p.image.getchannel("A"))
        back.putalpha(p.image.getchannel("A"))
        small = back.resize((SIZE, SIZE), Image.LANCZOS)
        small.save(os.path.join(OUT, f"map_{draw.__name__}.png"))
        done.append(small)
    if len(sys.argv) > 1:
        sheet = Image.new("RGB", (9 * 140, 4 * 180), (92, 96, 100))
        for i, im in enumerate(done):
            sheet.paste(im, (i % 9 * 140 + 6, i // 9 * 180 + 6), im)
            tiny = im.resize((34, 34), Image.LANCZOS)
            sheet.paste(tiny, (i % 9 * 140 + 53, i // 9 * 180 + 138), tiny)
        sheet.save(sys.argv[1])


if __name__ == "__main__":
    main()
