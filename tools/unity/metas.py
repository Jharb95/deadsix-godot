"""Gives every new script, .asset file, material and folder in the Unity project its .meta file, with an id made from its path.

    python tools/unity/metas.py

Unity makes these files too, but with random ids: then things that point at each other would break on another computer.
Pictures, sounds, models and everything else must NOT have one here. Unity 6.7 reads a .meta without import settings as "all
settings are zero", and then a picture isn't a picture any more. Nothing points at those by id, so Unity makes good ones itself.
This also removes the ones that shouldn't be there.
Files that already have one are left alone. Run it after pack.py.
"""
import hashlib
import os

ASSETS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "unity", "Assets")

NATIVE = {".asset": 11400000, ".mat": 2100000}        # Unity's own files, and the number of the main thing in them
KEEP = (".cs", *NATIVE)
made = removed = 0
for folder, folders, files in os.walk(ASSETS):
    folders[:] = [f for f in folders if not f.startswith(".") and not f.endswith("~")]
    for name in folders + files:
        path = os.path.join(folder, name)
        if not os.path.isdir(path) and not name.endswith(KEEP + tuple(k + ".meta" for k in KEEP)):
            if name.endswith(".meta") and os.path.isfile(path[:-5]):
                os.remove(path)
                removed += 1
            continue
        if name.endswith(".meta") or name.startswith(".") or os.path.exists(path + ".meta"):
            continue
        short = "Assets/" + os.path.relpath(path, ASSETS).replace(os.sep, "/")
        with open(path + ".meta", "w") as f:
            f.write("fileFormatVersion: 2\nguid: " + hashlib.md5(("deadsix/" + short).encode()).hexdigest() + "\n")
            if os.path.isdir(path):
                f.write("folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n")
            elif os.path.splitext(name)[1] in NATIVE:
                f.write(f"NativeFormatImporter:\n  externalObjects: {{}}\n  mainObjectFileID: {NATIVE[os.path.splitext(name)[1]]}\n  userData: \n")
        made += 1
print(made, "new,", removed, "removed")
