"""Run after Godot has imported new PLO or armband pictures: keeps them compressed on the graphics card and makes the
smaller copies used far away (a 4096 picture takes 85 MB without). Then let Godot import again.
  python3 tools/soldier/texture_settings.py"""
import glob, os, re
HERE = os.path.dirname(os.path.abspath(__file__))
for p in glob.glob(f"{HERE}/../../assets/characters/*.jpg.import"):
    if not os.path.basename(p).startswith(("Plo", "BlueArmbands")):
        continue
    s = open(p).read()
    for k, v in {"compress/mode": 2, "compress/high_quality": "true", "compress/normal_map": 1 if "_normal." in p else 2,
                 "mipmaps/generate": "true", "detect_3d/compress_to": 0}.items():
        s = re.sub(rf"(?m)^{re.escape(k)}=.*$", f"{k}={v}", s)
    open(p, "w", newline="\n").write(s)
