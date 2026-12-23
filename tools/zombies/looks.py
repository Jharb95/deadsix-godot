"""What makes each zombie itself: face, skin, wounds, hair and clothes. Change things here, then run remodel.py.

Skin tones are measured from the zombies' first textures; Muzz wants to keep them. Face shapes are MakeHuman sliders (0..1).
Wounds: ("face", metres from the mouth, size) or ("body", fractions of the height, size); x is the
zombie's left, y is behind it (so -y is in front), z is up."""
import numpy as np


def patchy(amount, seed):
    """Hair that has fallen out in patches. amount 0..1 is how much is left."""
    def f(co, m, paint):
        n = paint.fbm(co.astype(np.float32), 14.0, 3, seed)
        return m * paint.step(0.55 - amount * 1.5, 0.95 - amount * 1.5, n)
    return f


LOOKS = {
    "walker": dict(
        seed=3, height=1.78, tone=(0.395, 0.43, 0.32), gore=1.0, lost_teeth=0.1, iris=(0.55, 0.58, 0.55),
        hair_dark=(0.17, 0.13, 0.095), hair_light=(0.46, 0.37, 0.27), scalp=patchy(0.62, 3), brow=0.55,
        ribs=(-0.075, -0.09, 1.225),
        face={"cheek/*-cheek-volume-decr": 0.9, "cheek/*-cheek-bones-incr": 0.6, "cheek/*-cheek-inner-decr": 0.5, "head/head-fat-decr": 0.5,
              "forehead/forehead-temple-decr": 0.7, "eyes/*-eye-bag-incr": 0.5, "eyes/*-eye-push1-in": 0.35, "chin/chin-bones-incr": 0.3,
              "expression/units/caucasian/eyebrows-*-down": 0.5, "nose/nose-septumangle-incr": 0.3, "nose/nose-volume-decr": 0.5,
              "mouth/mouth-lowerlip-volume-decr": 0.8, "mouth/mouth-upperlip-volume-decr": 0.8, "mouth/mouth-angles-down": 0.4,
              "expression/units/caucasian/mouth-upward-retraction": 0.8, "expression/units/caucasian/mouth-depression": 0.6},
        wounds=[("face", (0.047, 0.035, 0.018), 0.017), ("face", (-0.045, 0.02, 0.105), 0.013), ("body", (0.075, -0.02, 0.80), 0.026),
                ("body", (-0.21, 0.0, 0.66), 0.035), ("body", (0.075, -0.03, 0.20), 0.04)],
    ),
    "brute": dict(
        seed=11, height=1.95, tone=(0.31, 0.335, 0.25), gore=1.15, lost_teeth=0.07, iris=(0.5, 0.52, 0.47),
        hair_dark=(0.15, 0.125, 0.10), hair_light=(0.40, 0.34, 0.27), scalp=patchy(0.62, 8), brow=0.8,
        face={"cheek/*-cheek-bones-incr": 0.4, "cheek/*-cheek-volume-decr": 0.4, "eyes/*-eye-bag-incr": 0.7, "eyes/*-eye-push1-in": 0.3,
              "chin/chin-prominent-incr": 0.4, "expression/units/caucasian/eyebrows-*-down": 0.8, "nose/nose-hump-incr": 0.5,
              "mouth/mouth-lowerlip-volume-decr": 0.7, "mouth/mouth-upperlip-volume-decr": 0.7,
              "expression/units/caucasian/mouth-upward-retraction": 0.8, "expression/units/caucasian/mouth-depression": 0.6},
        wounds=[("face", (-0.05, 0.03, 0.012), 0.02), ("face", (0.035, 0.01, 0.125), 0.021), ("body", (0.13, -0.03, 0.775), 0.045),
                ("body", (-0.235, -0.01, 0.64), 0.042), ("body", (0.2, 0.0, 0.69), 0.028)],
    ),
    "runner": dict(
        seed=23, height=1.68, tone=(0.42, 0.45, 0.355), gore=1.25, lost_teeth=0.04, iris=(0.57, 0.6, 0.57),
        hair_dark=(0.14, 0.095, 0.065), hair_light=(0.42, 0.285, 0.18), scalp=patchy(1.0, 5), brow=0.7,
        face={"cheek/*-cheek-volume-decr": 0.6, "cheek/*-cheek-bones-incr": 0.45, "head/head-fat-decr": 0.3, "eyes/*-eye-bag-incr": 0.5,
              "eyes/*-eye-push1-in": 0.25, "expression/units/caucasian/eyebrows-*-down": 0.4, "mouth/mouth-lowerlip-volume-decr": 0.4,
              "mouth/mouth-upperlip-volume-decr": 0.4, "expression/units/caucasian/mouth-upward-retraction": 0.6},
        wounds=[("face", (0.045, 0.03, 0.03), 0.012), ("body", (-0.045, -0.025, 0.835), 0.028), ("body", (0.215, 0.0, 0.67), 0.032),
                ("body", (-0.27, -0.02, 0.6), 0.022)],
    ),
}

# ================================================================ clothes
# Places: ("bone", (x, y, z) metres from that bone) or (None, fractions of the height).
# A tear: place, the way it runs, half its length, half its width, the way the cloth faces.
FRONT, BACK, LEFT, RIGHT = (0, -1, 0), (0, 1, 0), (1, 0, 0), (-1, 0, 0)
UP, ACROSS = (0.12, 0, 1), (1, 0, 0.15)

LOOKS["walker"].update(
    shirt=dict(kind="cotton", color=(0.20, 0.30, 0.41), fade=(0.40, 0.49, 0.57), offset=0.019, hem=0.53, sleeve=0.62, collar="shirt",
               open_front=True, moth=1.0, fray=0.013, baggy=0.10, pocket=True,
               tears=[((None, (-0.045, -0.05, 0.685)), UP, 0.13, 0.062, FRONT), ((None, (0.075, -0.05, 0.62)), UP, 0.085, 0.02, FRONT),
                      ((None, (0.05, 0.05, 0.70)), UP, 0.12, 0.028, BACK), ((None, (-0.06, 0.05, 0.60)), (0.5, 0, 1), 0.09, 0.022, BACK),
                      (("upperarm01.L", (0.05, -0.03, -0.02)), ACROSS, 0.06, 0.018, FRONT)],
               blood=[((None, (0.0, -0.06, 0.79)), 0.075), ((None, (-0.05, -0.05, 0.63)), 0.07), ((None, (0.07, 0.04, 0.74)), 0.05)]),
    pants=dict(kind="denim", color=(0.125, 0.135, 0.155), fade=(0.30, 0.31, 0.33), offset=0.018, baggy=0.09, cuffs=dict(L=0.215, R=0.065), spikes=dict(L=0.10, R=0.03),
               moth=1.08, fray=0.016, bridge=0.5,
               tears=[(("lowerleg01.R", (0.0, -0.05, 0.01)), ACROSS, 0.062, 0.034, FRONT), (("upperleg02.L", (0.0, -0.06, 0.0)), ACROSS, 0.07, 0.02, FRONT),
                      (("upperleg02.R", (-0.03, 0.05, 0.05)), ACROSS, 0.05, 0.016, BACK), (("lowerleg01.R", (-0.02, -0.03, -0.2)), UP, 0.08, 0.018, FRONT),
                      (("lowerleg01.L", (0.0, 0.05, -0.02)), ACROSS, 0.06, 0.02, BACK)],
               blood=[(("lowerleg01.R", (0, -0.04, 0.02)), 0.06), ((None, (0.05, -0.05, 0.47)), 0.07)]),
)
LOOKS["brute"].update(
    shirt=dict(kind="cotton", color=(0.41, 0.32, 0.13), fade=(0.50, 0.42, 0.24), offset=0.016, hem=0.525, sleeve=0.30, collar="shirt", placket=True, moth=1.02, fray=0.015,
               baggy=0.05, pocket=True, check=(0.06, 0.055, 0.05),
               tears=[((None, (0.05, -0.05, 0.665)), (0.4, 0, 1), 0.13, 0.034, FRONT), ((None, (-0.07, -0.05, 0.60)), (-0.5, 0, 1), 0.08, 0.024, FRONT),
                      ((None, (-0.05, -0.05, 0.75)), ACROSS, 0.05, 0.02, FRONT), ((None, (-0.04, 0.05, 0.69)), (0.3, 0, 1), 0.16, 0.04, BACK),
                      ((None, (0.08, 0.05, 0.61)), ACROSS, 0.07, 0.022, BACK)],
               blood=[((None, (0.01, -0.05, 0.785)), 0.09), ((None, (0.06, -0.05, 0.66)), 0.085), ((None, (-0.06, 0.05, 0.70)), 0.07)]),
    pants=dict(kind="canvas", color=(0.19, 0.16, 0.125), fade=(0.34, 0.30, 0.235), offset=0.018, baggy=0.09, loosen=60, cuffs=dict(L=0.06, R=0.13), spikes=dict(L=0.03, R=0.075),
               moth=1.1, fray=0.014, bridge=0.3,
               tears=[(("lowerleg01.L", (0.0, -0.06, 0.02)), ACROSS, 0.07, 0.036, FRONT), (("upperleg02.R", (0.0, -0.07, 0.02)), (0.4, 0, 1), 0.10, 0.024, FRONT),
                      (("lowerleg01.R", (0.02, -0.05, -0.05)), ACROSS, 0.05, 0.02, FRONT), (("upperleg02.L", (0.02, 0.07, 0.04)), ACROSS, 0.07, 0.022, BACK)],
               blood=[(("upperleg02.R", (0, -0.06, 0.02)), 0.075), ((None, (-0.05, -0.05, 0.49)), 0.08)]),
)
LOOKS["runner"].update(
    shirt=dict(kind="cotton", color=(0.26, 0.075, 0.07), fade=(0.35, 0.155, 0.14), offset=0.015, loosen=40, hem=0.55, sleeve=0.66, collar="tee", moth=1.04, fray=0.012, baggy=0.09,
               tears=[((None, (0.052, -0.05, 0.60)), UP, 0.085, 0.024, FRONT), ((None, (-0.06, -0.05, 0.665)), (0.8, 0, 0.6), 0.055, 0.016, FRONT),
                      ((None, (-0.045, -0.02, 0.81)), (1, 0, 0.3), 0.055, 0.026, FRONT), ((None, (0.0, 0.05, 0.68)), (0.6, 0, 1), 0.12, 0.024, BACK),
                      ((None, (0.02, 0.05, 0.655)), (0.6, 0, 1), 0.10, 0.013, BACK), (("upperarm01.R", (-0.04, -0.03, -0.02)), ACROSS, 0.05, 0.02, FRONT)],
               blood=[((None, (0.0, -0.06, 0.785)), 0.095), ((None, (-0.03, -0.05, 0.69)), 0.06)]),
    pants=dict(kind="denim", color=(0.115, 0.125, 0.165), fade=(0.31, 0.33, 0.38), offset=0.009, baggy=0.035, cuffs=dict(L=0.06, R=0.085), spikes=dict(L=0.025, R=0.05),
               moth=1.1, fray=0.014, bridge=0.6,
               tears=[(("lowerleg01.L", (0.0, -0.05, 0.01)), ACROSS, 0.055, 0.03, FRONT), (("lowerleg01.R", (0.0, -0.05, 0.04)), ACROSS, 0.055, 0.02, FRONT),
                      (("upperleg02.R", (0.0, -0.06, 0.04)), ACROSS, 0.06, 0.018, FRONT), (("upperleg02.L", (0.0, -0.06, -0.06)), ACROSS, 0.045, 0.012, FRONT),
                      (("upperleg02.L", (0.0, 0.06, 0.05)), ACROSS, 0.06, 0.016, BACK), (("lowerleg01.R", (0.03, -0.02, -0.18)), UP, 0.09, 0.016, FRONT)],
               blood=[(("upperleg02.R", (0, -0.06, 0.0)), 0.06), (("lowerleg01.L", (0, -0.04, -0.04)), 0.05)]),
)

# ================================================================ hair (lengths in metres)
LOOKS["walker"].update(cards=dict(inner=230, outer=130, stray=45, length=(0.05, 0.13), width=0.017, style="back", steps=6))
LOOKS["brute"].update(cards=dict(inner=520, outer=160, stray=30, length=(0.022, 0.045), width=0.0085, style="short", steps=3))
LOOKS["runner"].update(cards=dict(inner=270, outer=230, stray=60, length=(0.24, 0.40), width=0.024, style="part", steps=11, bones=5))
