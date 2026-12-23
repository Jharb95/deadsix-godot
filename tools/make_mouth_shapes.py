"""Listens to the zombie voices and writes down how wide the mouth is open during each one.

  python3 tools/make_mouth_shapes.py          (run it again after changing a zombie voice)

Writes scripts/zombie_mouths.gd: one digit per 1/20 second, 0 = shut, 9 = wide open."""
import glob, os
import wave
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
RATE = 20
out = []
for path in sorted(glob.glob(f"{HERE}/../assets/sounds/zombie_*.wav")):
    name = os.path.basename(path)[7:-4]
    if name.startswith("hit"):
        continue                                    # that's the bullet, not the zombie
    w = wave.open(path)
    a = np.frombuffer(w.readframes(w.getnframes()), np.int16).astype(float) / 32768
    if w.getnchannels() == 2:
        a = a[::2]
    n = w.getframerate() // RATE
    a = np.pad(a, (0, -len(a) % n)).reshape(-1, n)
    loud = np.sqrt((a ** 2).mean(1))
    loud = np.convolve(loud, [0.25, 0.5, 0.25], "same") / loud.max()
    out.append(f'\t"zombie_{name}": "{"".join(str(int(x)) for x in np.clip(loud ** 0.6 * 9.9, 0, 9))}",')
with open(f"{HERE}/../scripts/zombie_mouths.gd", "w", newline="\n") as f:
    f.write("class_name ZombieMouths\n## How wide the mouth is open during each zombie voice, 20 digits a second (0 shut .. 9 wide).\n"
            "## Made by tools/make_mouth_shapes.py from the sound files; don't edit by hand.\n\n"
            f"const RATE := {RATE}.0\nconst OPEN := {{\n" + "\n".join(out) + "\n}\n")
