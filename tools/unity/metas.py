"""Gives every new file and folder in the Unity project its .meta file, with an id made from its path.

    python tools/unity/metas.py

Unity makes these files too, but with random ids: then things that point at each other would break on another computer.
Files that already have one are left alone. Run it after pack.py.
"""
import hashlib
import os

ASSETS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "unity", "Assets")

made = 0
for folder, folders, files in os.walk(ASSETS):
    folders[:] = [f for f in folders if not f.startswith(".") and not f.endswith("~")]
    for name in folders + files:
        path = os.path.join(folder, name)
        if name.endswith(".meta") or name.startswith(".") or os.path.exists(path + ".meta"):
            continue
        short = "Assets/" + os.path.relpath(path, ASSETS).replace(os.sep, "/")
        with open(path + ".meta", "w") as f:
            f.write("fileFormatVersion: 2\nguid: " + hashlib.md5(("deadsix/" + short).encode()).hexdigest() + "\n")
            if os.path.isdir(path):
                f.write("folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n")
        made += 1
print(made, "new")
