"""What makes each base body itself. Change things here, then run build_body.py.

gender 0 = woman, 1 = man; muscle, weight, cup and firm go 0..1 with 0.5 the average; ideal is how far the
body is pulled toward long-legged "hero" proportions. `shape` holds MakeHuman's small sliders (0..1): a name
with * is done on both sides. Colours are sRGB like in a colour picker."""

LOOKS = {
    "female": dict(
        gender=0.0, height=1.72, muscle=0.55, weight=0.44, ideal=1.0, cup=0.62, firm=0.85, seed=7,
        race={"caucasian": 0.45, "asian": 0.25, "african": 0.30},
        tone=(0.80, 0.60, 0.49), lips=(0.69, 0.41, 0.39), iris=(0.36, 0.24, 0.13),
        hair_dark=(0.10, 0.07, 0.055), hair_light=(0.36, 0.26, 0.19), brow=(0.10, 0.07, 0.055), lash=(0.03, 0.025, 0.02),
        brow_thick=0.0046, hair="bob", scalp=1.0, lash_alpha=0.85,
        shape={
            # body: long legs, a clear waist, toned
            "armslegs/lowerlegs-height-incr": 0.3, "armslegs/*-upperleg-scale-vert-incr": 0.15, "stomach/stomach-tone-incr": 0.7,
            "bodyshapes/bodyshapes-elvs-fem-neat-hourglass": 0.5, "hip/hip-scale-horiz-incr": 0.25,
            "head/head-scale-vert-incr": 0.25, "head/head-scale-horiz-incr": 0.25, "head/head-scale-depth-incr": 0.25, "neck/neck-scale-horiz-decr": 0.2,
            "armslegs/*-upperarm-shoulder-muscle-incr": 0.2, "buttocks/buttocks-volume-incr": 0.15, "torso/torso-scale-horiz-decr": 0.1,
            # face
            "head/head-oval": 0.5, "head/head-age-incr": 0.2, "cheek/*-cheek-bones-incr": 0.5, "cheek/*-cheek-volume-decr": 0.45, "chin/chin-bones-incr": 0.15, "chin/chin-width-decr": 0.3,
            "chin/chin-height-decr": 0.1, "eyes/*-eye-scale-incr": 0.3, "eyes/*-eye-corner2-up": 0.3, "eyes/*-eye-bag-decr": 0.6,
            "nose/nose-scale-horiz-decr": 0.3, "nose/nose-width3-decr": 0.3, "nose/nose-point-up": 0.2, "nose/nose-hump-decr": 0.3,
            "nose/nose-scale-vert-decr": 0.15, "mouth/mouth-upperlip-volume-incr": 0.4, "mouth/mouth-lowerlip-volume-incr": 0.45,
            "mouth/mouth-cupidsbow-incr": 0.3, "mouth/mouth-scale-horiz-decr": 0.1, "eyebrows/eyebrows-angle-up": 0.2,
        },
        underwear=dict(color=(0.13, 0.14, 0.15), trim=(0.52, 0.53, 0.54), rise=0.17, legs="brief", cut=0.8,
                       top=dict(below=0.075, neck=0.03, v=0.75, neck_w=0.06, back=0.35, strap_out=0.04)),
    ),
    "male": dict(
        gender=1.0, height=1.84, muscle=0.76, weight=0.42, ideal=1.0, cup=0.5, firm=0.5, seed=19,
        race={"caucasian": 0.55, "asian": 0.15, "african": 0.30},
        tone=(0.74, 0.55, 0.44), lips=(0.60, 0.37, 0.34), iris=(0.30, 0.36, 0.34),
        hair_dark=(0.075, 0.055, 0.045), hair_light=(0.28, 0.20, 0.14), brow=(0.09, 0.065, 0.05), lash=(0.04, 0.03, 0.025),
        brow_thick=0.0056, brow_z=0.0145, hair="buzz", scalp=0.9, hairline=0.056, stubble=0.5,
        shape={
            "armslegs/lowerlegs-height-incr": 0.35, "armslegs/*-upperleg-scale-vert-incr": 0.2, "stomach/stomach-tone-incr": 0.8,
            "torso/torso-vshape-incr": 0.5, "armslegs/*-upperarm-shoulder-muscle-incr": 0.45, "torso/torso-muscle-pectoral-incr": 0.3,
            "torso/torso-muscle-dorsi-incr": 0.3,
            "head/head-scale-vert-incr": 0.2, "head/head-scale-horiz-incr": 0.2, "head/head-scale-depth-incr": 0.2, "hip/hip-scale-horiz-decr": 0.15,
            "head/head-square": 0.3, "chin/chin-width-incr": 0.35, "chin/chin-bones-incr": 0.5, "chin/chin-prominent-incr": 0.2,
            "cheek/*-cheek-bones-incr": 0.35, "cheek/*-cheek-volume-decr": 0.3, "eyes/*-eye-bag-decr": 0.4, "eyebrows/eyebrows-trans-down": 0.3,
            "nose/nose-hump-decr": 0.2, "nose/nose-width3-decr": 0.15, "mouth/mouth-lowerlip-volume-incr": 0.15,
            "forehead/forehead-temple-decr": 0.2,
        },
        underwear=dict(color=(0.13, 0.14, 0.15), trim=(0.52, 0.53, 0.54), rise=0.19, legs="short", leg=0.11),
    ),
}
