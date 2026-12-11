#!/bin/zsh
# Calibrates the difficulty table: synthetic hops over a grid of gaps and rises (Dev/Calib.cs), each played N times by
# the forgiving bot, then fitted into game/Assets/Scripts/World/HopTable.cs. Play mode must be up at the title.
# tools/calib.sh OUTDIR [N]
cd "${0:A:h}/.."
D=${1:-${TMPDIR:-/tmp}/mw-calib}; mkdir -p "$D"; rm -f "$D/calib.txt" "$D/calib.csv"
./u.sh mark
for i in 1 2 3 4 5; do
  r=$(./u.sh eval "if (UnityEngine.Object.FindAnyObjectByType<MW.Bot>() != null) return \"go\"; return MW.Calib.Run(\"$D/calib.txt\", ${2:-8});" 60 2>&1)
  [[ "$r" == *calibrating* || "$r" == *go* ]] && break; sleep 3
done
echo "$r" | tail -1
until [ -f "$D/calib.csv" ]; do sleep 5; done
./u.sh eval 'MW.Bot.Forgive=-1; foreach (var f in UnityEngine.Object.FindObjectsByType<MW.Bot>(UnityEngine.FindObjectsSortMode.None)) UnityEngine.Object.Destroy(f); var c=UnityEngine.GameObject.Find("Calib"); if (c) UnityEngine.Object.Destroy(c); return "x";' 30 >/dev/null 2>&1
python3 tools/hoptable.py "$D/calib.csv" game/Assets/Scripts/World/HopTable.cs
