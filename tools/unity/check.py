"""Compiles the Unity version's scripts without the Unity editor, to find mistakes before anyone opens it.

    python3 tools/unity/check.py --fetch      the first time: gets the parts of Unity 6.7 it compiles against (about 1 GB)
    python3 tools/unity/check.py              compiles unity/Assets/Scripts; no messages means no errors
    python3 tools/unity/check.py --rules      plays the rules of zombies mode (rules/RulesTest.cs) without Unity

The parts come out of GameCI's public Unity image on Docker Hub (unityci/editor). Only the compiler and the libraries are
taken: the editor itself isn't started, so this can't tell you whether shaders, models or scenes work.
"""
import argparse
import glob
import json
import os
import re
import subprocess
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPTS = os.path.join(HERE, "..", "..", "unity", "Assets", "Scripts")
IMAGE, TAG = "unityci/editor", "ubuntu-6000.7.1f1-base-4.0.0"
DATA = "opt/unity/Editor/Data/"
PACKAGES = DATA + "Resources/PackageManager/BuiltInPackages/"
PARTS = ["Managed/UnityEngine", "NetStandard", "DotNetSdk"]
MINORS = {2017: [1], 2018: [1, 2, 3, 4], 2019: [1, 2, 3, 4], 2020: [1, 2, 3], 2021: [1, 2, 3], 2022: [1, 2, 3], 2023: [1, 2, 3], 6000: range(8)}
DEFINES = ["UNITY_6000", "UNITY_6000_7", "UNITY_6000_7_1", "UNITY_STANDALONE_WIN", "UNITY_STANDALONE", "ENABLE_INPUT_SYSTEM", "NET_STANDARD",
           "NET_STANDARD_2_1", "CSHARP_7_3_OR_NEWER", "ENABLE_MONO", "UNITY_64", "TRACE", "DEBUG", "UNITY_ASSERTIONS"] + \
          [f"UNITY_{y}_{m}_OR_NEWER" for y, all_ in MINORS.items() for m in all_]
EDITOR = ["UNITY_EDITOR", "UNITY_EDITOR_WIN"]


def fetch(to):
    login = json.load(urllib.request.urlopen(f"https://auth.docker.io/token?service=registry.docker.io&scope=repository:{IMAGE}:pull"))["token"]

    def get(path):
        kinds = "application/vnd.oci.image.index.v1+json,application/vnd.docker.distribution.manifest.list.v2+json," \
                "application/vnd.oci.image.manifest.v1+json,application/vnd.docker.distribution.manifest.v2+json"
        ask = urllib.request.Request(f"https://registry-1.docker.io/v2/{IMAGE}/{path}", headers={"Authorization": "Bearer " + login, "Accept": kinds})
        return json.load(urllib.request.urlopen(ask))

    m = get("manifests/" + TAG)
    if "manifests" in m:
        m = get("manifests/" + next(x["digest"] for x in m["manifests"] if x["platform"]["architecture"] == "amd64"))
    big = max(m["layers"], key=lambda x: x["size"])["digest"]           # the editor is in the biggest layer
    os.makedirs(to, exist_ok=True)
    want = [DATA + p for p in PARTS] + [PACKAGES + "com.unity.inputsystem", PACKAGES + "com.unity.ugui"]
    pull = subprocess.Popen(["curl", "-sSfL", "-H", "Authorization: Bearer " + login, f"https://registry-1.docker.io/v2/{IMAGE}/blobs/{big}"],
                            stdout=subprocess.PIPE)
    subprocess.run(["tar", "-xzf", "-", "-C", to, "--no-same-owner"] + want, stdin=pull.stdout, check=True)
    pull.stdout.close()


def sources(folder):
    """Every script in a folder, without the ones that belong to another assembly."""
    found = []
    for at, folders, files in os.walk(folder):
        if at != folder and any(f.endswith((".asmdef", ".asmref")) for f in files):
            folders[:] = []
            continue
        folders[:] = [x for x in folders if not x.endswith("~") and not x.startswith(".")]
        found += [os.path.join(at, f) for f in files if f.endswith(".cs")]
    return found


def compile(name, files, libraries, defines, ours):
    data = os.path.join(ARGS.unity, DATA)
    out = os.path.join(ARGS.unity, "out", name + ".dll")
    system = glob.glob(data + "NetStandard/ref/2.1.0/*.dll") + glob.glob(data + "NetStandard/compat/2.1.0/shims/**/*.dll", recursive=True)
    lines = ["-nologo", "-target:library", "-unsafe", "-nostdlib", "-out:" + out, "-define:" + ";".join(defines),
             "-langversion:" + ("9.0" if ours else "preview"), "-nowarn:0169,0649,0414,0618,1701,1702,0436,8632"]
    lines += [f'-r:"{x}"' for x in system + glob.glob(data + "Managed/UnityEngine/*.dll") + libraries] + [f'"{f}"' for f in files]
    os.makedirs(os.path.dirname(out), exist_ok=True)
    with open(out + ".rsp", "w") as f:
        f.write("\n".join(lines))
    csc = [data + "DotNetSdk/dotnet", glob.glob(data + "DotNetSdk/sdk/*/Roslyn/bincore/csc.dll")[0]]
    said = subprocess.run(csc + ["@" + out + ".rsp"], capture_output=True, text=True).stdout.splitlines()
    said = [re.sub(r"^.*/(Scripts|BuiltInPackages)/", "", x) for x in said if ": error" in x or ours and ": warning" in x]
    print(f"{name}: {len(files)} files, {len(said)} messages")
    print("".join(x[:250] + "\n" for x in said[:60]), end="")
    return out


def rules():
    """The Rules folder doesn't need Unity, so its test is a normal program."""
    sdk = os.path.join(ARGS.unity, DATA, "DotNetSdk")
    runtime = sorted(glob.glob(sdk + "/shared/Microsoft.NETCore.App/*"))[-1]
    out = os.path.join(ARGS.unity, "out", "rules.dll")
    os.makedirs(os.path.dirname(out), exist_ok=True)
    files = glob.glob(os.path.join(SCRIPTS, "Rules", "*.cs")) + [os.path.join(HERE, "rules", "RulesTest.cs")]
    csc = [sdk + "/dotnet", glob.glob(sdk + "/sdk/*/Roslyn/bincore/csc.dll")[0], "-nologo", "-nowarn:1701,1702", "-out:" + out]
    parts = [f"-r:{x}" for x in glob.glob(runtime + "/*.dll") if re.match(r"(System|Microsoft|mscorlib|netstandard)", os.path.basename(x)) and "Native" not in x]
    if subprocess.run(csc + parts + files).returncode:
        return 1
    with open(out[:-3] + "runtimeconfig.json", "w") as f:
        json.dump({"runtimeOptions": {"framework": {"name": "Microsoft.NETCore.App", "version": os.path.basename(runtime)}}}, f)
    return subprocess.run([sdk + "/dotnet", out]).returncode


def library(name, folder, needs):
    """One of Unity's own packages. Only once: these don't change."""
    out = os.path.join(ARGS.unity, "out", name + ".dll")
    if os.path.exists(out):
        return out
    folder = os.path.join(ARGS.unity, PACKAGES, folder)
    files = [f for f in sources(folder) if "/Editor/" not in f[len(folder):] and not f.endswith("InputModuleEditor.cs")]
    return compile(name, files, needs, DEFINES + ["PACKAGE_PHYSICS", "PACKAGE_PHYSICS2D", "PACKAGE_ANIMATION", "PACKAGE_UITOOLKIT",
                                                 "UNITY_INPUT_SYSTEM_ENABLE_UI", "UNITY_INPUT_SYSTEM_ENABLE_PHYSICS"], False)


if __name__ == "__main__":
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--unity", default=os.path.expanduser("~/.cache/deadsix-unity"), help="where those parts are kept")
    ap.add_argument("--fetch", action="store_true")
    ap.add_argument("--rules", action="store_true")
    ARGS = ap.parse_args()
    if ARGS.fetch:
        fetch(ARGS.unity)
    if ARGS.rules:
        raise SystemExit(rules())
    ui = library("UnityEngine.UI", "com.unity.ugui/Runtime/UGUI", [])
    keys = library("Unity.InputSystem", "com.unity.inputsystem/InputSystem", [ui])
    # the render pipeline is a big package; the few things we use from it are described in a file
    urp = compile("urp", [os.path.join(HERE, "check_urp.cs")], [], DEFINES, False)
    every = sources(SCRIPTS)
    others = [ui, keys, urp] + glob.glob(os.path.join(SCRIPTS, "..", "Plugins", "**", "*.dll"), recursive=True)
    game = compile("game", [f for f in every if "/Editor/" not in f], others, DEFINES + EDITOR, True)
    compile("editor", [f for f in every if "/Editor/" in f], others + [game], DEFINES + EDITOR, True)
