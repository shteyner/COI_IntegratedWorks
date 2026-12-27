"""Compares the mill with vanilla buildings: puts PerfProbe.cs into the Unity project for one run and takes it out again. After mod/bundle.py."""
import os
import shutil
import subprocess
import sys

ROOT = "C:/work/COI_mods/IntegratedWorks/"
PROJECT = "C:/Users/admin/Documents/kimi/Workspaces/Self/Captain-of-industry-modding/src/ExampleMod.Unity"
UNITY = "C:/Program Files/Unity/Hub/Editor/6000.0.66f1/Editor/Unity.exe"
script, log = PROJECT + "/Assets/Editor/PerfProbe.cs", ROOT + "concept/raw/perf.log"
shutil.copy2(ROOT + "stand/PerfProbe.cs", script)
try:
    code = subprocess.run([UNITY, "-batchmode", "-quit", "-projectPath", PROJECT, "-executeMethod", "IntegratedWorks.Editor.PerfProbe.Run", "-logFile", log],
                          env={**os.environ, "COI_ROOT": "C:/Program Files (x86)/Steam/steamapps/common/Captain of Industry", "PERF_OUT": ROOT + "concept/raw"}).returncode
finally:
    for path in (script, script + ".meta"):
        if os.path.exists(path):
            os.remove(path)
with open(log, encoding="utf-8", errors="replace") as f:
    print("".join(line for line in f if line.startswith("PERF ") or "error CS" in line or "Exception" in line)[:16000])
sys.exit(code)
