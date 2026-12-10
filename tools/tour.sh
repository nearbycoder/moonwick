#!/bin/zsh
# Screenshot tour in the resident editor (play mode must be up at the title): tools/tour.sh OUTDIR [zones e.g. 1,9,12]
cd "${0:A:h}/.."
rm -rf "$1"; mkdir -p "$1"
./u.sh mark
z=""; [ -n "$2" ] && z="$2"
./u.sh eval "MW.Shots.OutDir=\"$1\"; MW.Shots.Only=\"$z\"; MW.Shots.Mode=\"${MODE:-}\"; MW.Game.I.gameObject.AddComponent<MW.Shots>(); return \"go\";" 30
until tail -n +$(cat game/Logs/.mark) game/Logs/editor.log | grep -aq "MW SHOTS done"; do sleep 3; done
ls "$1"
