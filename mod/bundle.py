"""Our files into the Unity project of the modding example, prefab and bundle there, our bundle back. As model/make.py of the excavator mod."""
import os
import shutil
import subprocess
import sys

ROOT = "C:/work/COI_mods/IntegratedWorks/"
PROJECT = "C:/Users/admin/Documents/kimi/Workspaces/Self/Captain-of-industry-modding/src/ExampleMod.Unity"
UNITY = "C:/Program Files/Unity/Hub/Editor/6000.0.66f1/Editor/Unity.exe"
GAME = "C:/Program Files (x86)/Steam/steamapps/common/Captain of Industry"



def ours():
    """Bundles in the shared project that hold our assets."""
    for name in os.listdir(PROJECT + "/AssetBundles"):
        path = PROJECT + "/AssetBundles/" + name
        if name.endswith(".manifest"):
            with open(path, encoding="utf-8", errors="replace") as f:
                found = "- Assets/IntegratedWorks/" in f.read()
            if found:
                yield path


for path in list(ours()):                                            # an old one must not come along
    os.remove(path)
    if os.path.exists(path[:-len(".manifest")]):
        os.remove(path[:-len(".manifest")])
shutil.copytree(ROOT + "unity", PROJECT, dirs_exist_ok=True)
for name in ("MillPoses.cs", "MillLods.cs"):
    shutil.copy2(ROOT + "mod/" + name, PROJECT + "/Assets/Editor/")
for name in os.listdir(PROJECT + "/Assets/IntegratedWorks/Textures"):      # those we do not have any more
    if not os.path.exists(ROOT + "unity/Assets/IntegratedWorks/Textures/" + name.removesuffix(".meta")):
        os.remove(PROJECT + "/Assets/IntegratedWorks/Textures/" + name)
log = ROOT + "concept/raw/unity.log"
code = subprocess.run([UNITY, "-batchmode", "-quit", "-projectPath", PROJECT, "-executeMethod", "IntegratedWorks.Editor.MillBundleBuild.Build", "-logFile", log],
                      env={**os.environ, "COI_ROOT": GAME, "MILL_PREVIEW": ROOT + "concept/raw"}).returncode
with open(log, encoding="utf-8", errors="replace") as f:
    print("".join(line for line in f if line.startswith("MILL ") or "error CS" in line or "Exception" in line)[:3000])
if code:
    sys.exit(f"Unity failed ({code}), see {log}")
out = ROOT + "mod/AssetBundles/"
shutil.rmtree(out, ignore_errors=True)
os.makedirs(out)
for path in ours():
    shutil.copy2(path, out)
    shutil.copy2(path[:-len(".manifest")], out)
print("bundles:", {n: os.path.getsize(out + n) for n in os.listdir(out)})
