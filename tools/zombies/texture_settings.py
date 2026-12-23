"""Run once after Godot has imported new zombie models: tells Godot to keep their textures compressed on
the graphics card (about 200 MB less memory) and to keep thin hair and threads visible from far away.
  python3 tools/zombies/texture_settings.py      (then let Godot import again)"""
import glob, os, re
HERE = os.path.dirname(os.path.abspath(__file__))
for p in glob.glob(f"{HERE}/../../assets/zombies/*.import"):
    if p.endswith(".glb.import"):
        continue
    s = open(p).read()
    cut = "_albedo.png" in p
    for k, v in {"compress/mode": 2, "compress/normal_map": 1 if "_normal." in p else 2, "detect_3d/compress_to": 0,
                 "mipmaps/preserve_alpha_test_coverage": str(cut).lower(), "mipmaps/alpha_test_threshold": 0.4 if cut else 0.5}.items():
        s = re.sub(rf"(?m)^{re.escape(k)}=.*$", f"{k}={v}", s)
    open(p, "w", newline="\n").write(s)
