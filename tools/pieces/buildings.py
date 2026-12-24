"""
Gives the city buildings and streets the same real brick, concrete, asphalt and tiles as the level builder's walls (assets/surfaces).
  python3 tools/pieces/buildings.py assets/downtown
Only the pictures are swapped; the shapes and everything else (windows, trims, doors) stay.
"""
import glob, json, sys

SURFACE = {"MI_RedBrick": "brick", "MI_RedBrick_Pale": "brick", "MI_Asphalt": "asphalt", "MI_Concrete": "concrete", "MI_InteriorFloor": "tiles"}
SWAP = {"T_RedBrick": "brick", "T_MetalConcrete": "trim_concrete", "T_Trim": "trim_stone"}
KIND = {"BaseColor": "albedo", "Normal": "normal", "ORM": "orm"}

for path in glob.glob(sys.argv[1] + "/*.gltf"):
    d = json.load(open(path))
    todo = [(m, SURFACE[m["name"]]) for m in d.get("materials", []) if m["name"] in SURFACE]
    n = 0
    for i in d.get("images", []):
        name, _, kind = i.get("uri", "").removesuffix(".png").rpartition("_")
        if name in SWAP:
            i.update(uri=f"../surfaces/{SWAP[name]}_{KIND[kind]}.jpg", mimeType="image/jpeg")
            n += 1
    if not todo and not n:
        continue
    for m, surface in todo:
        at = {}
        for kind in ("albedo", "normal", "orm"):
            d["images"].append({"mimeType": "image/jpeg", "uri": f"../surfaces/{surface}_{kind}.jpg"})
            d["textures"].append({"sampler": 0, "source": len(d["images"]) - 1})
            at[kind] = len(d["textures"]) - 1
        p = m["pbrMetallicRoughness"]
        p["baseColorTexture"] = {"index": at["albedo"]}
        p["metallicRoughnessTexture"] = {"index": at["orm"]}
        m["normalTexture"] = {"index": at["normal"]}
        if "occlusionTexture" in m:
            m["occlusionTexture"] = {"index": at["orm"]}
    # leave out the pictures nobody uses any more
    used = set()
    def walk(o):
        if isinstance(o, dict):
            for k, v in o.items():
                if k.endswith("Texture") and "index" in v:
                    used.add(v["index"])
                walk(v)
        elif isinstance(o, list):
            for v in o:
                walk(v)
    walk(d["materials"])
    order = sorted(used)
    images = sorted({d["textures"][i]["source"] for i in order})
    def fix(o):
        if isinstance(o, dict):
            for k, v in o.items():
                if k.endswith("Texture") and "index" in v:
                    v["index"] = order.index(v["index"])
                else:
                    fix(v)
        elif isinstance(o, list):
            for v in o:
                fix(v)
    fix(d["materials"])
    d["textures"] = [dict(d["textures"][i], source=images.index(d["textures"][i]["source"])) for i in order]
    d["images"] = [d["images"][i] for i in images]
    json.dump(d, open(path, "w"), indent=1)
    print(path, [m["name"] for m, _ in todo], n)
