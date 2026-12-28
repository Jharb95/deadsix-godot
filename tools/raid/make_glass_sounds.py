"""The sounds of a window that's shot: a crack for the first bullet, the whole pane coming down for the second. Into unity/Assets/Resources/Sounds.
All of it is real glass, cut from one recording in the public domain on archive.org:
  Bigglassbin.mp3  aporee_73035_85263, "Nantes, Pays de la Loire, France - Broken bottles and jars" by Toto Godefroy
                   (somebody throwing bottles and jars into a big glass bin), Public Domain Mark 1.0
The breaks are three of the loudest smashes, without the boom of the bin under them. The cracks are three short, bright clinks.

    python3 tools/raid/make_glass_sounds.py <folder with the recording>
"""
import os, subprocess, sys, wave
import numpy as np
from scipy.signal import butter, sosfiltfilt

RATE = 44100
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../unity/Assets/Resources/Sounds")
# where in the recording, in seconds, and how long
BREAKS = [(7.22, 1.3), (62.57, 1.5), (67.77, 1.5)]
CRACKS = [(10.58, 0.22), (34.08, 0.26), (46.18, 0.26)]


def load(path, start, length):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-ss", str(start), "-t", str(length), "-i", path, "-ac", "1", "-ar", str(RATE), "-f", "f32le", "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, "<f4").astype(float)


def cut(path, start, length, above, fade, loud):
    x = load(path, start - 0.03, length + 0.03)
    x = sosfiltfilt(butter(2, above, "high", fs=RATE, output="sos"), x)
    first = np.argmax(np.abs(x) > 0.25 * np.abs(x).max())             # starts right at the hit
    x = x[max(first - int(0.002 * RATE), 0):]
    t = np.arange(len(x)) / RATE
    x = x * np.minimum(1, t / 0.001) * np.minimum(1, (t[-1] - t) / fade)
    return x / np.abs(x).max() * loud


def save(name, x):
    w = wave.open(os.path.join(OUT, name + ".wav"), "wb")
    w.setnchannels(1); w.setsampwidth(2); w.setframerate(RATE)
    w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())
    w.close()
    print(name, round(len(x) / RATE, 2), "s, loudest", round(float(np.abs(x).max()), 2), "rms", round(float(np.sqrt(np.mean(x ** 2))), 3))


if __name__ == "__main__":
    source = os.path.join(sys.argv[1], "Bigglassbin.mp3")
    for i, (at, long) in enumerate(BREAKS):
        save(f"glass_break{i + 1}", cut(source, at, long, 350, 0.5, 0.9))
    for i, (at, long) in enumerate(CRACKS):
        save(f"glass_crack{i + 1}", cut(source, at, long, 1800, 0.12, 0.7))
