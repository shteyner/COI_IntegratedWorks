#!/bin/bash
# Drives a train into the mill without the game: [SCENE=rail|station] [TURNS=1|WORK=1|UPGRADE=1|KEEP=1|OLD=1|NUMBERS=0..3|SYSTEMS=1|STORAGE=1|DUMP=1|RESEARCH=1|PERF=1|2] [PARTS=4] [MILL=IntegratedWorks_Copper] [MILL_DLL=file] run.sh <file.save>
HERE="$(cd "$(dirname "$0")" && pwd -W)"
DIST="C:/work/COI_mods/BucketWheelExcavator/dist/BucketWheelExcavator"
OUT="$HERE/bin"; SCENE="${SCENE:-rail}"; TURNS="$TURNS"; RUN="$SCENE${TURNS:+_turns}${WORK:+_work}${UPGRADE:+_upgrade$UPGRADE}${KEEP:+_keep}${SCRAP:+_scrap}${ELEC:+_elec}${NUMBERS:+_numbers$NUMBERS}${SYSTEMS:+_systems}${STORAGE:+_storage}${DUMP:+_dump}${RESEARCH:+_research}${MILL:+_$MILL}${OLD:+_old}${PERF:+_perf$PERF}"; EXE="sim_$RUN.exe"; mkdir -p "$OUT"; cp "$HERE/stubs.txt" "$OUT/"
GAME="C:/Program Files (x86)/Steam/steamapps/common/Captain of Industry"
M="$GAME/Captain of Industry_Data/Managed"
CSC=$(ls "C:/Program Files (x86)/Microsoft Visual Studio"/*/*/MSBuild/Current/Bin/Roslyn/csc.exe | tail -1)
MONO=$(ls "C:/Program Files/Unity/Hub/Editor"/*/Editor/Data/MonoBleedingEdge/bin/mono.exe | tail -1)
rm -f "$OUT/$EXE"
"$CSC" -nologo -langversion:latest -optimize+ -unsafe "-out:$OUT/$EXE" -preferreduilang:en-US "-r:$M/Mafi.dll" "-r:$M/Mafi.Core.dll" \
  "-r:$M/Mafi.Base.dll" "-r:$M/netstandard.dll" "-r:$M/UnityEngine.CoreModule.dll" -r:System.Runtime.Remoting.dll \
  "$HERE/sim.cs" "$HERE/stub.cs" "$HERE/$SCENE.cs" | grep -a "error"
[ -f "$OUT/$EXE" ] || exit 1
cd "$OUT" && LOG=$RUN timeout 900 "$MONO" $EXE "$1" "$M" "$DIST" "$GAME/DLCs/Mafi.TrainsDlc" 2>&1 | grep -a -v "internal call"
echo "--- errors in the log"; grep -aE "^(Error|Exception|Assert)" $RUN.log | cut -c1-300 | sort | uniq -c | sort -rn | head -12
