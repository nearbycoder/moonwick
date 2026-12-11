#!/bin/zsh
# Runs the fall audit in the resident editor (play mode at the title): tools/falls.sh OUT.csv [every] [from] [to]
# Writes OUT.csv (one row per fall) and OUT.txt (per-zone summary).
cd "${0:A:h}/.."
rm -f "$1" "${1:r}.txt"
./u.sh mark
for i in 1 2 3 4 5; do
  r=$(./u.sh eval "if (UnityEngine.Object.FindAnyObjectByType<MW.FallBot>() != null) return \"go\"; MW.Save.Sandbox=true; MW.Game.I.Begin(true); MW.FallBot.Every=${2:-3}; MW.FallBot.From=${3:-1}; MW.FallBot.To=${4:--1}; MW.FallBot.Out=\"$1\"; MW.Game.I.gameObject.AddComponent<MW.FallBot>(); return \"go\";" 30 2>&1)
  [[ "$r" == *go* ]] && break; sleep 3
done
until [ -f "${1:r}.txt" ]; do sleep 3; done
./u.sh eval 'foreach (var f in UnityEngine.Object.FindObjectsByType<MW.FallBot>(UnityEngine.FindObjectsSortMode.None)) UnityEngine.Object.Destroy(f); return "x";' 30 >/dev/null 2>&1
cat "${1:r}.txt"
