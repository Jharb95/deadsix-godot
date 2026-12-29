"""Compiles the Unity version's shaders without Unity, to find mistakes before anyone opens it.

    python3 tools/unity/check_shaders.py --fetch      the first time: gets the shader libraries of Unity 6.7 (downloads about 1 GB)
    python3 tools/unity/check_shaders.py [names]      every .shader in unity/Assets, or only those with these words in their path
    python3 tools/unity/check_shaders.py --quick ...  without the compiler of Windows

Every shader goes through two compilers: glslang, and Microsoft's own (d3dcompiler_47.dll, in Wine), which is what Unity uses on
Windows. The second one is stricter: glslang let a half filled in struct through, and the whole loot city was pink on Muzz's PC.
Needs cpp, glslangValidator, wine64 and MinGW (apt: cpp glslang-tools wine64 gcc-mingw-w64-x86-64). It can't tell how something looks.
"""
import glob
import os
import re
import shutil
import subprocess
import sys
import tempfile
import urllib.request

import check

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, "..", "..", "unity", "Assets")
KEPT = os.path.expanduser("~/.cache/deadsix-urp")
LIBRARIES = os.path.join(KEPT, "Packages")
ALWAYS = ["SHADER_API_D3D11 1", "SHADER_API_DESKTOP 1", "SHADER_TARGET 45", "UNITY_VERSION 60007", "UNITY_COMPILER_HLSL 1", "UNITY_REVERSED_Z 1",
          "UNITY_UV_STARTS_AT_TOP 1", "INTRINSIC_WAVEREADFIRSTLANE 1"]
FULL = ["_MAIN_LIGHT_SHADOWS_CASCADE", "_ADDITIONAL_LIGHTS", "_CLUSTER_LIGHT_LOOP", "_SHADOWS_SOFT", "_SCREEN_SPACE_OCCLUSION", "FOG_EXP",
        "_REFLECTION_PROBE_BLENDING", "_REFLECTION_PROBE_BOX_PROJECTION", "_REFLECTION_PROBE_ATLAS", "_LIGHT_LAYERS"]


DLL = "https://raw.githubusercontent.com/mozilla/fxc2/master/dll/d3dcompiler_47.dll"
WINE = "/usr/lib/wine/wine64"
CLEAN = {"HOME": os.path.expanduser("~"), "PATH": os.environ["PATH"], "WINEDEBUG": "-all"}         # Wine falls over some of our settings


def fetch():
    parts = [f"com.unity.render-pipelines.{p}" for p in ("core/ShaderLibrary", "core/Runtime/Utilities", "universal/ShaderLibrary", "universal/Shaders", "universal-config")]
    check.fetch(os.path.join(KEPT, "raw"), [check.PACKAGES + p for p in parts])
    shutil.copytree(os.path.join(KEPT, "raw", check.PACKAGES), LIBRARIES, dirs_exist_ok=True)
    # to this compiler half and float are the same, so functions written for both would be there twice
    f = os.path.join(LIBRARIES, "com.unity.render-pipelines.core/ShaderLibrary/Macros.hlsl")
    s = open(f).read()
    s = re.sub(r"(?m)^(#define TEMPLATE_\d_FLT_HALF\(.*\\\n)((?:.*\\\n)*?)((?: *float.*\\\n)+)((?:.*\\\n)*)( .*\n)", one_kind, s)
    s = re.sub(r"(?m)^(#define TEMPLATE_\d_HALF\(.*?\)) *\\\n(?:.*\\\n)*.*\n", r"\1\n", s)
    s = re.sub(r"(?m)^.*inout min16float.*\n", "", s)
    open(f, "w").write(s)
    for f in glob.glob(LIBRARIES + "/**/*.hlsl", recursive=True):
        with open(f, "a") as o:
            o.write("\n")
    urllib.request.urlretrieve(DLL, os.path.join(KEPT, "d3dcompiler_47.dll"))
    subprocess.run(["x86_64-w64-mingw32-gcc", os.path.join(HERE, "mini/shaders/windows.c"), "-o", os.path.join(KEPT, "windows.exe")], check=True)


def one_kind(m):
    lines = [x for x in m[0].split("\n")[1:-1] if "min16" not in x]
    return m[0].split("\n")[0] + "\n" + "\n".join(lines).rstrip().rstrip("\\") + "\n"


def expand(code, here, stage, defines, work):
    """What Unity does first: puts in the #includes and the macros."""
    a = os.path.join(work, "a.hlsl")
    open(a, "w").write("".join(f"#define {d}\n" for d in ALWAYS + [f"SHADER_STAGE_{'VERTEX' if stage == 'vert' else 'FRAGMENT'} 1"] + [d + " 1" for d in defines]) + code)
    c = subprocess.run(["cpp", "-P", "-undef", "-w", "-I" + KEPT, "-I" + here, "-I" + os.path.join(ASSETS, ".."), "-I" + os.path.join(HERE, "mini/shaders"), a], capture_output=True, text=True)
    return [x for x in c.stdout.splitlines() if not x.startswith("#pragma")], [x for x in c.stderr.splitlines() if "error" in x]


def windows(code, here, stage, start, defines, work):
    lines, wrong = expand(code, here, stage, defines + ["MICROSOFT"], work)
    open(os.path.join(work, "w.hlsl"), "w").write("\n".join(lines))
    r = subprocess.run([WINE, os.path.join(KEPT, "windows.exe"), "w.hlsl", start, "vs_5_0" if stage == "vert" else "ps_5_0"],
                       capture_output=True, text=True, env=CLEAN, cwd=work)
    wrong += [x for x in r.stdout.splitlines() if "error" in x]
    # Unity refuses a sampler that's named after a picture if this piece of the shader doesn't look at that picture
    used = dict(re.findall(r"^// (\w+) +(texture|sampler)\w* ", r.stdout, re.M))
    for name in [n for n, kind in used.items() if kind == "sampler" and n.startswith("sampler")]:
        by_what = re.fullmatch(r"sampler_?(Point|Linear|Trilinear)(Clamp|Repeat|Mirror)(Compare)?|sampler_?(Linear|Point)Clamp(Compare)?", name)
        if not by_what and name[len("sampler"):] not in used:
            wrong.append(f"error: {name} is used without its picture")
    if not wrong and "fine" not in r.stdout:
        wrong = ["error: Windows' compiler didn't run: " + (r.stdout + r.stderr)[-300:]]
    at = [int(x) for x in re.findall(r"\((\d+),\d", "\n".join(wrong))]
    return wrong and ["Windows: " + w for w in wrong[:4]] + [f"    {n}: {lines[n - 1].strip()[:160]}" for n in at[:4] if n <= len(lines)]


def compile(code, here, stage, start, defines, work):
    b = os.path.join(work, "b.hlsl")
    lines, wrong = expand(code, here, stage, defines, work)
    for _ in range(60):
        open(b, "w").write("\n".join(lines))
        r = subprocess.run(["glslangValidator", "-D", "-V", "-S", stage, "-e", start, "--auto-map-bindings", "--auto-map-locations", "-o", os.path.join(work, "o.spv"), b],
                           capture_output=True, text=True)
        twice = re.search(r"b\.hlsl:(\d+): '(\w+)' : function already has a body", r.stdout)
        if not twice:
            break
        n = int(twice[1])
        while n > 0 and not re.match(rf"\s*[\w ]*\b{twice[2]}\s*\(", lines[n - 1]):
            n -= 1
        lines[n - 1] = re.sub(rf"\b{twice[2]}\b", f"{twice[2]}_again{_}", lines[n - 1], count=1)
    wrong += [x for x in r.stdout.splitlines() if "ERROR" in x]
    at = [int(x) for x in re.findall(r"b\.hlsl:(\d+)", "\n".join(wrong))]
    return wrong and [w.replace(b, "") for w in wrong[:4]] + [f"    {n}: {lines[n - 1].strip()[:160]}" for n in at[:4] if n <= len(lines)]


def main():
    if "--fetch" in sys.argv:
        return fetch()
    names, bad, work = [a for a in sys.argv[1:] if a != "--quick"], 0, tempfile.mkdtemp()
    for path in sorted(glob.glob(ASSETS + "/**/*.shader", recursive=True)):
        if names and not any(n in path for n in names):
            continue
        s = open(path).read()
        shared = "".join(re.findall(r"HLSLINCLUDE(.*?)ENDHLSL", s, re.S))
        wrong = []
        passes = re.findall(r"HLSLPROGRAM(.*?)ENDHLSL", s, re.S)
        for b in passes:
            code = (shared + b).replace("#include_with_pragmas", "#include")
            for stage, word in (("vert", "vertex"), ("frag", "fragment")):
                for defines in ([], FULL):
                    for compiler in [compile] if "--quick" in sys.argv else [compile, windows]:
                        wrong += compiler(code, os.path.dirname(path), stage, re.search(rf"#pragma {word} (\w+)", b)[1], defines, work) or []
        bad += bool(wrong)
        print(f"{os.path.relpath(path, ASSETS)}: {len(passes)} passes, {'fine' if not wrong else 'WRONG'}")
        print("".join(x + "\n" for x in dict.fromkeys(wrong)), end="")
    sys.exit(bad > 0)


if __name__ == "__main__":
    main()
