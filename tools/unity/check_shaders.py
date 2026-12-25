"""Compiles the Unity version's shaders without Unity, to find mistakes before anyone opens it.

    python3 tools/unity/check_shaders.py --fetch      the first time: gets the shader libraries of Unity 6.7 (downloads about 1 GB)
    python3 tools/unity/check_shaders.py [names]      every .shader in unity/Assets, or only those with these words in their path

Needs cpp and glslangValidator (apt: cpp glslang-tools). It isn't Unity's own compiler, and it can't tell how something looks.
"""
import glob
import os
import re
import shutil
import subprocess
import sys
import tempfile

import check

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(HERE, "..", "..", "unity", "Assets")
KEPT = os.path.expanduser("~/.cache/deadsix-urp")
LIBRARIES = os.path.join(KEPT, "Packages")
ALWAYS = ["SHADER_API_D3D11 1", "SHADER_API_DESKTOP 1", "SHADER_TARGET 45", "UNITY_VERSION 60007", "UNITY_COMPILER_HLSL 1", "UNITY_REVERSED_Z 1",
          "UNITY_UV_STARTS_AT_TOP 1", "INTRINSIC_WAVEREADFIRSTLANE 1"]
FULL = ["_MAIN_LIGHT_SHADOWS_CASCADE", "_ADDITIONAL_LIGHTS", "_CLUSTER_LIGHT_LOOP", "_SHADOWS_SOFT", "_SCREEN_SPACE_OCCLUSION", "FOG_EXP",
        "_REFLECTION_PROBE_BLENDING", "_REFLECTION_PROBE_BOX_PROJECTION", "_REFLECTION_PROBE_ATLAS", "_LIGHT_LAYERS"]


def fetch():
    parts = [f"com.unity.render-pipelines.{p}" for p in ("core/ShaderLibrary", "universal/ShaderLibrary", "universal/Shaders", "universal-config")]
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


def one_kind(m):
    lines = [x for x in m[0].split("\n")[1:-1] if "min16" not in x]
    return m[0].split("\n")[0] + "\n" + "\n".join(lines).rstrip().rstrip("\\") + "\n"


def compile(code, here, stage, start, defines, work):
    a, b = os.path.join(work, "a.hlsl"), os.path.join(work, "b.hlsl")
    open(a, "w").write("".join(f"#define {d}\n" for d in ALWAYS + [f"SHADER_STAGE_{'VERTEX' if stage == 'vert' else 'FRAGMENT'} 1"] + [d + " 1" for d in defines]) + code)
    c = subprocess.run(["cpp", "-P", "-undef", "-w", "-I" + KEPT, "-I" + here, "-I" + os.path.join(HERE, "mini/shaders"), a], capture_output=True, text=True)
    lines = [x for x in c.stdout.splitlines() if not x.startswith("#pragma")]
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
    wrong = [x for x in c.stderr.splitlines() if "error" in x] + [x for x in r.stdout.splitlines() if "ERROR" in x]
    at = [int(x) for x in re.findall(r"b\.hlsl:(\d+)", "\n".join(wrong))]
    return wrong and [w.replace(b, "") for w in wrong[:4]] + [f"    {n}: {lines[n - 1].strip()[:160]}" for n in at[:4] if n <= len(lines)]


def main():
    if "--fetch" in sys.argv:
        return fetch()
    names, bad, work = [a for a in sys.argv[1:]], 0, tempfile.mkdtemp()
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
                    wrong += compile(code, os.path.dirname(path), stage, re.search(rf"#pragma {word} (\w+)", b)[1], defines, work) or []
        bad += bool(wrong)
        print(f"{os.path.relpath(path, ASSETS)}: {len(passes)} passes, {'fine' if not wrong else 'WRONG'}")
        print("".join(x + "\n" for x in dict.fromkeys(wrong)), end="")
    sys.exit(bad > 0)


if __name__ == "__main__":
    main()
