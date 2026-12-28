"""Package the three local Unity cars so Drive.html can run under file://."""
from base64 import b64encode
import json
from pathlib import Path
import re

HERE = Path(__file__).resolve().parent
SOURCE = HERE.parents[1] / "unity" / "Assets" / "Resources" / "Cars"
OUT = HERE / "Preview" / "Cars"


def data_url(name, mime):
    path = SOURCE / name
    if path.resolve().parent != SOURCE.resolve():
        raise ValueError(f"Expected an asset inside Cars, got {name!r}")
    raw = path.read_bytes()
    if raw.startswith(b"version https://git-lfs.github.com/spec/"):
        raise ValueError(f"Download the Git LFS asset for {name} first.")
    return f"data:{mime};base64," + b64encode(raw).decode("ascii")


def prepare():
    models, textures = {}, {}
    for car in ("falke", "kaze", "hoshi"):
        model = json.loads((SOURCE / (car + ".gltf")).read_text(encoding="utf-8"))
        for buffer in model["buffers"]:
            if buffer["uri"] != car + ".bin":
                raise ValueError(f"Unexpected buffer for {car}")
            buffer["uri"] = data_url(buffer["uri"], "application/octet-stream")
        for image in model["images"]:
            name = image["uri"]
            if not re.fullmatch(r"cars_[a-z0-9_]+\.(?:png|jpg)", name):
                raise ValueError(f"Unexpected texture for {car}: {name!r}")
            if name not in textures:
                textures[name] = data_url(name, "image/png" if name.endswith(".png") else "image/jpeg")
        models[car] = model

    OUT.mkdir(parents=True, exist_ok=True)
    for car, model in models.items():
        payload = json.dumps(model, separators=(",", ":"))
        (OUT / (car + ".js")).write_text(f"window.D6models.{car}={payload};\n", encoding="utf-8")
    payload = json.dumps(textures, separators=(",", ":"))
    (OUT / "textures.js").write_text(
        f"window.D6textures={payload};\nwindow.D6models={{}};\n", encoding="utf-8"
    )
    print(f"Prepared {len(models)} cars and {len(textures)} shared textures. Open {HERE / 'Drive.html'}")


if __name__ == "__main__":
    prepare()
