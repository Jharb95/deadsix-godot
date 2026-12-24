"""
Run after Godot has imported new pictures of pieces or surfaces: turns on graphics card compression and the smaller
copies used far away (without those, brick shimmers and a 4096 picture takes 85 MB). Then import again.
  python3 tools/pieces/texture_settings.py
"""
import glob, os, re

HERE = os.path.dirname(os.path.abspath(__file__))
for folder in ("props", "downtown", "lab", "surfaces", "raid", "city/surfaces", "city/props", "city/furniture/*", "perks"):
    for p in glob.glob(f"{HERE}/../../assets/{folder}/*.import"):
        if not re.search(r"\.(jpg|png)\.import$", p) or "/icon_" in p:
            continue
        s = old = open(p).read()
<<<<<<< HEAD
        if not (folder.endswith("surfaces") or p.endswith(".jpg.import") or "Couch" in p):
=======
        if not (folder in ("surfaces", "perks") or p.endswith(".jpg.import") or "Couch" in p):
>>>>>>> origin/main
            continue
        cut = any(w in p for w in ("chain_link", "road_paint", "fringe"))
        for k, v in {"compress/mode": 2, "mipmaps/generate": "true", "detect_3d/compress_to": 0,
                     "compress/normal_map": 1 if "_nor" in p else 0,
                     "mipmaps/preserve_alpha_test_coverage": str(cut).lower()}.items():
            s = re.sub(rf"^{re.escape(k)}=.*$", f"{k}={v}", s, flags=re.M)
        if s != old:
            open(p, "w").write(s)
