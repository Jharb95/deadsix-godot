"""
Builds the game's guns.   python3 build.py ak47 [m4 ...] --out ../../assets/guns
  --draft PREFIX [views]   only a quick picture of the shape, no textures
  --pics PREFIX            also save pictures of the finished gun
"""
import sys, os, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gunkit as K
from split_rounds import split

GUNS = {}
for m in ("ak47", "ak", "svd", "m4", "smg", "pistol", "shotgun", "sniper"):
    if os.path.exists(os.path.join(os.path.dirname(os.path.abspath(__file__)), m + ".py")):
        GUNS.update(importlib.import_module(m).GUNS)

if __name__ == "__main__":
    a = sys.argv[1:]

    def opt(k, d=None):
        return a[a.index(k) + 1] if k in a else d
    ids = [x for x in a if x in GUNS] or list(GUNS)
    for g in ids:
        K.reset()
        GUNS[g]()
        d = opt("--draft")
        if d:
            f = opt("--focus")
            K.preview(d + g, opt("--views", "R,RQ").split(","), focus=[float(x) for x in f.split(",")] if f else None)
        else:
            K.finish(g, os.path.abspath(opt("--out", "assets/guns")), int(opt("--tex", K.TEX.get(g, 2048))),
                     (opt("--pics") + g) if opt("--pics") else None)
            if not opt("--out"):
                split(g)
