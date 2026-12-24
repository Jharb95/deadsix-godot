"""What makes each zombie itself: face, skin, wounds, hair and clothes. Change things here, then run remodel.py.

Skin tones are measured from the zombies' first textures; Muzz wants to keep them. Face shapes are MakeHuman sliders (0..1).
Wounds: ("face", metres from the mouth, size) or ("body", fractions of the height, size); x is the
zombie's left, y is behind it (so -y is in front), z is up."""
import copy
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
        seed=11, height=1.95, tone=(0.31, 0.335, 0.25), gore=1.35, lost_teeth=0.05, iris=(0.66, 0.60, 0.42),
        hair_dark=(0.17, 0.15, 0.12), hair_light=(0.40, 0.34, 0.27), scalp=patchy(0.30, 8), brow=0.15,
        face={"cheek/*-cheek-bones-incr": 0.9, "cheek/*-cheek-volume-decr": 0.9, "cheek/*-cheek-inner-decr": 0.7, "eyes/*-eye-bag-incr": 0.9,
              "eyes/*-eye-push1-in": 0.7, "eyes/*-eye-corner1-down": 0.6, "forehead/forehead-nubian-decr": 0.5, "forehead/forehead-temple-decr": 0.8,
              "chin/chin-prominent-incr": 0.6, "chin/chin-width-incr": 0.9, "chin/chin-bones-incr": 0.9, "chin/chin-prognathism-incr": 0.5,
              "expression/units/caucasian/eyebrows-*-down": 1.0, "eyebrows/eyebrows-trans-forward": 0.9, "eyebrows/eyebrows-angle-down": 0.7,
              "nose/nose-volume-decr": 0.9, "nose/nose-scale-depth-decr": 0.7, "nose/nose-flaring-incr": 0.8, "nose/nose-point-up": 0.7, "nose/nose-width2-incr": 0.6,
              "expression/units/caucasian/nose-*-elevation": 0.8, "mouth/mouth-scale-horiz-incr": 1.0,
              "mouth/mouth-lowerlip-volume-decr": 0.9, "mouth/mouth-upperlip-volume-decr": 0.9,
              "expression/units/caucasian/mouth-upward-retraction": 1.0, "expression/units/caucasian/mouth-depression": 0.8,
              "expression/units/caucasian/mouth-retraction": 0.6},
        wounds=[("body", (0.13, -0.05, 0.775), 0.02), ("body", (-0.17, -0.06, 0.76), 0.018), ("body", (0.06, -0.08, 0.60), 0.022)],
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
    shirt=dict(kind="cotton", color=(0.41, 0.32, 0.13), fade=(0.50, 0.42, 0.24), offset=0.016, hem=0.545, top=0.655, sleeve=0.30, collar=None, moth=0.98, fray=0.02,
               baggy=0.06, check=(0.06, 0.055, 0.05),
               tears=[((None, (0.05, -0.07, 0.55)), (0.2, 0, 1), 0.12, 0.030, FRONT), ((None, (-0.07, -0.07, 0.56)), (-0.2, 0, 1), 0.12, 0.038, FRONT),
                      ((None, (-0.04, 0.07, 0.56)), (0.2, 0, 1), 0.12, 0.034, BACK), ((None, (0.08, 0.07, 0.55)), (-0.1, 0, 1), 0.11, 0.026, BACK)],
               blood=[((None, (-0.06, -0.07, 0.60)), 0.09), ((None, (0.06, 0.07, 0.55)), 0.07)]),
    pants=dict(kind="canvas", color=(0.19, 0.16, 0.125), fade=(0.34, 0.30, 0.235), offset=0.018, baggy=0.09, loosen=60, cuffs=dict(L=0.15, R=0.30), spikes=dict(L=0.10, R=0.09),
               moth=1.1, fray=0.014, bridge=0.3,
               tears=[(("lowerleg01.L", (0.0, -0.06, 0.02)), ACROSS, 0.07, 0.036, FRONT), (("upperleg02.R", (0.0, -0.07, 0.02)), (0.4, 0, 1), 0.10, 0.024, FRONT),
                      (("upperleg02.L", (0.03, -0.09, 0.0)), UP, 0.15, 0.085, FRONT),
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

# ================================================================ hair (lengths in metres; the brute is bald)
LOOKS["walker"].update(cards=dict(inner=230, outer=130, stray=45, length=(0.05, 0.13), width=0.017, style="back", steps=6))
LOOKS["runner"].update(cards=dict(inner=270, outer=230, stray=60, length=(0.24, 0.40), width=0.024, style="part", steps=11, bones=5))

# ================================================================ the brute's body (see brute.py)
LOOKS["brute"]["tuck"] = 0.014         # how far the skin under the clothes is pulled in
# Turned this much in every animation, in degrees: (tips forward, out to the side).
LOOKS["brute"]["posture"] = {"spine03": (-4, 0), "spine02": (-5, 0), "neck01": (-4, 0), "clavicle": (0, 3), "upperarm01": (0, 19), "lowerarm01": (0, -9)}
LOOKS["brute"]["macro"] = dict(muscle=1.0, weight=0.62, age=0.55)
LOOKS["brute"]["build"] = dict(
    # bone: (thick, long) or (wide, deep, tall), compared with a normal very strong man
    size={"root": (1.06, 1.08, 1.0), "pelvis": (1.0, 1.0), "spine05": (1.10, 1.16, 1.0), "spine04": (1.16, 1.18, 1.03), "spine03": (1.2, 1.2, 1.05),
          "spine02": (1.30, 1.30, 1.05), "spine01": (1.32, 1.34, 1.0), "breast": (1.32, 1.34, 1.05), "clavicle": (1.45, 1.34), "shoulder01": (1.55, 1.2),
          "upperarm": (1.50, 1.07), "lowerarm": (1.58, 1.12), "wrist": (1.60, 1.42), "metacarpal": (1.60, 1.42), "finger": (1.62, 1.36),
          "neck": (1.55, 0.66), "head": (0.95, 0.95, 0.95), "jaw": (0.98, 0.98, 0.98),
          "upperleg": (1.08, 0.98), "lowerleg": (1.18, 0.98), "lowerleg02": (1.42, 0.98), "foot": (1.30, 1.16), "toe": (1.25, 1.16)},
    move={"neck01": (0, -0.06, -0.025), "head": (0, -0.012, 0)},
    blend=10, muscle=1.0,
    cut=[(12, 0.9), (3, 0.5)],
    cut_where={"spine": 1.0, "breast": 0.8, "clavicle": 0.7, "shoulder01": 0.9, "upperarm": 1.0, "lowerarm": 0.9, "upperleg": 0.9, "lowerleg": 0.8, "neck": 0.6, "pelvis": 0.3, "root": 0.6},
    lumps=[((-0.12, 0.09, 0.83), 0.06, 0.042), ((-0.17, 0.06, 0.80), 0.05, 0.036), ((-0.08, 0.10, 0.79), 0.045, 0.030),
           ((0.05, 0.11, 0.80), 0.035, 0.016), ((-0.13, 0.11, 0.75), 0.03, 0.014)],
    rags=0.565)
# Skin torn off in big areas: bone, metres from it, size (x, y, z), how deep, how ragged.
LOOKS["brute"]["flayed"] = [
    ("upperarm01.L", (0.03, -0.03, 0.03), (0.13, 0.13, 0.12), 0.010, 1.1), ("spine04", (-0.13, -0.16, 0.02), (0.10, 0.13, 0.125), 0.011, 1.2),
    ("upperleg02.L", (0.03, -0.09, 0.00), (0.095, 0.10, 0.13), 0.010, 1.1), ("lowerarm01.R", (-0.05, -0.02, -0.06), (0.075, 0.08, 0.095), 0.007, 1.2),
    ("spine02", (-0.10, 0.17, 0.02), (0.095, 0.10, 0.14), 0.010, 1.2), ("lowerleg01.R", (-0.01, -0.05, -0.12), (0.055, 0.07, 0.08), 0.006, 1.1),
    ("mouth", (0.052, -0.02, 0.012), (0.026, 0.05, 0.017), 0.004, 0.8), ("mouth", (-0.050, -0.02, 0.008), (0.022, 0.05, 0.014), 0.004, 0.8),
    ("mouth", (0.004, -0.05, 0.052), (0.015, 0.03, 0.018), 0.003, 0.9),
    ("head", (-0.045, -0.02, 0.17), (0.045, 0.06, 0.045), 0.004, 1.1)]
# How many ends the veins have in each place (per side); thick: 1 = up to 4.6 mm from the middle to the edge.
LOOKS["brute"]["veins"] = dict(arm=34, chest=20, neck=12, head=8, leg=22, back=16, belly=12, thick=1.35)
LOOKS["brute"]["claws"] = dict(finger=0.062, toe=0.028, curl=1.15)
LOOKS["brute"]["fangs"] = (1.15, 1.25, 1.9, 1.35, 1.45, 1.0, 0.8)

# ================================================================ the boss: "The Welder"
# The brute's body grown further: thicker arms and neck, a heavier hump, burns instead of raw muscle on the front (his
# apron covers that), and a head that still looks human once the mask is shot off. Mask and apron: boss_gear.py.
LOOKS["boss"] = copy.deepcopy(LOOKS["brute"])
LOOKS["boss"].update(
    seed=37, tone=(0.36, 0.335, 0.265), gore=1.0, iris=(0.72, 0.70, 0.62), lost_teeth=0.12,
    posture={"spine03": (-1, 0), "spine02": (-2, 0), "neck01": (-2, 0), "clavicle": (0, 4), "upperarm01": (0, 23), "lowerarm01": (0, -10)},
    macro=dict(muscle=1.0, weight=0.80, age=0.72),
    wounds=[("body", (0.20, -0.02, 0.80), 0.024), ("body", (-0.17, -0.06, 0.76), 0.018)],
    flayed=[
        ("upperarm01.L", (0.03, -0.03, 0.03), (0.15, 0.14, 0.12), 0.011, 1.2), ("lowerarm01.R", (-0.05, -0.02, -0.06), (0.085, 0.09, 0.12), 0.008, 1.2),
        ("spine02", (0.12, 0.17, 0.02), (0.10, 0.10, 0.15), 0.011, 1.2), ("head", (0.035, -0.06, 0.09), (0.040, 0.05, 0.055), 0.004, 1.1),
        ("mouth", (0.052, -0.02, 0.012), (0.026, 0.05, 0.020), 0.005, 0.8), ("head", (-0.045, 0.02, 0.17), (0.05, 0.06, 0.045), 0.004, 1.1)],
    claws=dict(finger=0.040, toe=0.024, curl=0.9), fangs=(1.0, 1.05, 1.35, 1.1, 1.1, 0.9, 0.8),
)
LOOKS["boss"]["build"].update(
    muscle=1.05,
    lumps=[((-0.13, 0.09, 0.83), 0.085, 0.060), ((-0.18, 0.06, 0.80), 0.065, 0.045), ((-0.07, 0.10, 0.80), 0.06, 0.040),
           ((0.06, 0.11, 0.81), 0.05, 0.026), ((0.14, 0.09, 0.80), 0.045, 0.024), ((-0.13, 0.11, 0.74), 0.04, 0.020)])
LOOKS["boss"]["build"]["size"].update({
    "spine05": (1.24, 1.34, 1.0), "spine04": (1.34, 1.40, 1.0), "spine03": (1.36, 1.38, 1.02), "spine02": (1.44, 1.42, 1.04), "spine01": (1.46, 1.46, 1.0),
    "breast": (1.42, 1.40, 1.05), "clavicle": (1.60, 1.48), "shoulder01": (1.78, 1.25), "upperarm": (1.74, 1.08), "lowerarm": (1.86, 1.16),
    "wrist": (1.84, 1.50), "metacarpal": (1.84, 1.50), "finger": (1.90, 1.36), "neck": (1.85, 0.60), "root": (1.18, 1.20, 1.0),
    "upperleg": (1.22, 0.96), "lowerleg": (1.32, 0.96), "lowerleg02": (1.55, 0.96), "foot": (1.42, 1.18), "toe": (1.36, 1.16)})
LOOKS["boss"]["shirt"].update(color=(0.085, 0.075, 0.066), fade=(0.20, 0.175, 0.15), moth=0.96)
del LOOKS["boss"]["shirt"]["check"]
LOOKS["boss"]["pants"].update(color=(0.075, 0.080, 0.092), fade=(0.21, 0.215, 0.23), blood=[(("upperleg02.R", (0, -0.06, 0.02)), 0.10), (("lowerleg01.L", (0, -0.05, -0.05)), 0.07)])
