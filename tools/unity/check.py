"""Compiles the Unity version's scripts without the Unity editor, to find mistakes before anyone opens it.

    python3 tools/unity/check.py --fetch      the first time: gets the parts of Unity 6.7 it compiles against (about 1 GB)
    python3 tools/unity/check.py              compiles unity/Assets/Scripts; no messages means no errors
    python3 tools/unity/check.py --rules      plays the rules of zombies mode (rules/RulesTest.cs) without Unity
    python3 tools/unity/check.py --play       runs the real game with a stand-in for Unity (mini/): zombies mode, the range, PvP
                                              against bots, and PvP with three friends joining. Needs the .NET 8 SDK. A minute.
    python3 tools/unity/check.py --play FOLDER    writes down a few moments of a PvP match there, for picture.mjs to draw

The parts come out of GameCI's public Unity image on Docker Hub (unityci/editor). Only the compiler and the libraries are
taken: the editor itself isn't started, so this can't tell you whether shaders, models or scenes work.
"""
import argparse
import glob
import json
import os
import re
import shutil
import subprocess
import threading
import urllib.request

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPTS = os.path.join(HERE, "..", "..", "unity", "Assets", "Scripts")
IMAGE, TAG = "unityci/editor", "ubuntu-6000.7.1f1-base-4.0.0"
DATA = "opt/unity/Editor/Data/"
PACKAGES = DATA + "Resources/PackageManager/BuiltInPackages/"
PARTS = ["Managed/UnityEngine", "NetStandard", "DotNetSdk"]
MINORS = {2017: [1], 2018: [1, 2, 3, 4], 2019: [1, 2, 3, 4], 2020: [1, 2, 3], 2021: [1, 2, 3], 2022: [1, 2, 3], 2023: [1, 2, 3], 6000: range(8)}
DEFINES = ["UNITY_5_3_OR_NEWER", "UNITY_6000", "UNITY_6000_7", "UNITY_6000_7_1", "UNITY_STANDALONE_WIN", "UNITY_STANDALONE", "ENABLE_INPUT_SYSTEM", "NET_STANDARD",
           "NET_STANDARD_2_1", "CSHARP_7_3_OR_NEWER", "ENABLE_MONO", "UNITY_64", "TRACE", "DEBUG", "UNITY_ASSERTIONS"] + \
          [f"UNITY_{y}_{m}_OR_NEWER" for y, all_ in MINORS.items() for m in all_]
EDITOR = ["UNITY_EDITOR", "UNITY_EDITOR_WIN"]


def fetch(to, want=None):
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
    want = want or [DATA + p for p in PARTS] + [PACKAGES + "com.unity.inputsystem", PACKAGES + "com.unity.ugui"]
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


# built-in parts of Unity that a project has to ask for
OPTIONAL = {"vehicles", "cloth", "video", "wind", "terrain", "terrainphysics", "tilemap", "physics2d", "screencapture", "assetbundle", "vr", "xr",
            "umbra", "unityanalytics", "accessibility", "androidjni", "ai", "animation", "audio", "director", "imageconversion", "imgui",
            "jsonserialize", "particlesystem", "physics", "ui", "uielements", "unitywebrequest", "unitywebrequestassetbundle",
            "unitywebrequestaudio", "unitywebrequesttexture", "unitywebrequestwww", "vectorgraphics"}

def compile(name, files, libraries, defines, ours):
    data = os.path.join(ARGS.unity, DATA)
    out = os.path.join(ARGS.unity, "out", name + ".dll")
    system = glob.glob(data + "NetStandard/ref/2.1.0/*.dll") + glob.glob(data + "NetStandard/compat/2.1.0/shims/**/*.dll", recursive=True)
    lines = ["-nologo", "-target:library", "-unsafe", "-nostdlib", "-out:" + out, "-define:" + ";".join(defines),
             "-langversion:" + ("9.0" if ours else "preview"), "-nowarn:0169,0649,0414,0618,1701,1702,0436,8632"]
    engine = glob.glob(data + "Managed/UnityEngine/*.dll")
    if ours:
        # Unity only gives the game the built-in parts that Packages/manifest.json names. Using WheelCollider without "vehicles" there
        # compiled here and stopped Muzz's project from opening (PR 155)
        with open(os.path.join(SCRIPTS, "..", "..", "Packages", "manifest.json")) as f:
            named = {k.split(".")[-1] for k in json.load(f)["dependencies"] if k.startswith("com.unity.modules.")}
        engine = [x for x in engine if (m := re.match(r"UnityEngine\.(\w+)Module\.dll$", os.path.basename(x))) is None
                  or m.group(1).lower() not in OPTIONAL or m.group(1).lower() in named]
    lines += [f'-r:"{x}"' for x in system + engine + libraries] + [f'"{f}"' for f in files]
    os.makedirs(os.path.dirname(out), exist_ok=True)
    with open(out + ".rsp", "w") as f:
        f.write("\n".join(lines))
    csc = [data + "DotNetSdk/dotnet", glob.glob(data + "DotNetSdk/sdk/*/Roslyn/bincore/csc.dll")[0]]
    said = subprocess.run(csc + ["@" + out + ".rsp"], capture_output=True, text=True).stdout.splitlines()
    said = [re.sub(r"^.*/(Scripts/\.\./|Scripts|BuiltInPackages)/", "", x) for x in said if ": error" in x or ours and ": warning" in x]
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


def play(folder):
    """The game's own scripts, compiled against mini/ instead of Unity. No pictures, sound or real physics, but everything moves."""
    out = os.path.join(ARGS.unity, "mini")
    project = os.path.join(out, "project")          # links to the real one: scenes that the builders make there stay out of it
    assets = os.path.abspath(os.path.join(SCRIPTS, ".."))
    shutil.rmtree(project, ignore_errors=True)
    os.makedirs(project + "/Assets/Range")
    for at in os.listdir(assets):
        if at != "Range":
            os.symlink(os.path.join(assets, at), os.path.join(project, "Assets", at))
    for at in os.listdir(assets + "/Range"):
        os.symlink(os.path.join(assets, "Range", at), os.path.join(project, "Assets/Range", at))
    dotnet = shutil.which("dotnet") or os.path.join(ARGS.unity, DATA, "DotNetSdk/dotnet")
    built = subprocess.run([dotnet, "build", "-v", "q", "--nologo", "-p:Out=" + out, f"-p:BaseIntermediateOutputPath={out}/obj/",
                            os.path.join(HERE, "mini/mini.csproj")], capture_output=True, text=True)
    if built.returncode:
        print("\n".join(sorted({x.split(" [")[0] for x in built.stdout.splitlines() if "error" in x})))
        return 1
    failed = []

    def run(tests):
        for t in tests:
            said = subprocess.run([dotnet, out + "/bin/mini.dll"] + t, cwd=project, capture_output=True, text=True, env={**os.environ, "DEADSIX_TOOLS": HERE, "DOTNET_ROLL_FORWARD": "LatestMajor"})     # Unity's own .NET can be newer than 8
            print(said.stdout[-6000:] if said.returncode else said.stdout.splitlines()[-1], flush=True)
            if said.returncode:
                failed.append(t)

    # the online ones all use the same port, so they take turns
    lanes = [[["picture", os.path.abspath(folder)]]] if folder else [[["zombies"], ["zombies-more"], ["zombies-feet"], ["range"], ["bullets"], ["again"], ["downtown"]], [["pvp"], ["cars"], ["garage"], ["track"], ["body"], ["drive"], ["tumble"], ["wild"], ["own-car"], ["redline"], ["car-glass"], ["raid-ends"]], [["casino-rules"], ["hub", "roulette"], ["hub", "blackjack"], ["hub", "poker"]], [["raid"], ["stash"], ["furniture"], ["limbs"]], [["raid-bots"], ["raid-apart"], ["raid-old"], ["hatch"], ["heli"]],
                                                                          [["pvp-host"], ["zombies-host"], ["raid-host"], ["net"], ["net-router"], ["net-nobody"]]]
    threads = [threading.Thread(target=run, args=(x,)) for x in lanes]
    for t in threads:
        t.start()
    for t in threads:
        t.join()
    return 1 if failed else 0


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
    ap.add_argument("--play", nargs="?", const="", metavar="FOLDER")
    ARGS = ap.parse_args()
    if ARGS.play is not None:
        raise SystemExit(play(ARGS.play))
    if ARGS.fetch:
        fetch(ARGS.unity)
    if ARGS.rules:
        raise SystemExit(rules())
    ui = library("UnityEngine.UI", "com.unity.ugui/Runtime/UGUI", [])
    keys = library("Unity.InputSystem", "com.unity.inputsystem/InputSystem", [ui])
    # the render pipeline is a big package; the few things we use from it are described in a file
    urp = compile("urp", [os.path.join(HERE, "check_urp.cs")], [], DEFINES, False)
    # Scripts, and the folders next to it that are part of the same game: DeadSixGraphics, Redline and StudioCheck.cs
    assets = os.path.join(SCRIPTS, "..")
    every = sources(SCRIPTS) + [f for x in sorted(os.listdir(assets)) if x not in ("Scripts", "Plugins") and os.path.isdir(os.path.join(assets, x))
                                for f in sources(os.path.join(assets, x))] + glob.glob(os.path.join(assets, "*.cs"))
    others = [ui, keys, urp] + glob.glob(os.path.join(SCRIPTS, "..", "Plugins", "**", "*.dll"), recursive=True)
    game = compile("game", [f for f in every if "/Editor/" not in f], others, DEFINES + EDITOR, True)
    compile("editor", [f for f in every if "/Editor/" in f], others + [game], DEFINES + EDITOR, True)
