#!/bin/zsh
# Iteration 12 checks in the resident editor (play mode up at the title): tools/vista.sh OUTDIR
#   1. shot tours with the Updraft off (OUTDIR/before) and on (OUTDIR/after)
#   2. Dev/VistaCheck: cover check in every zone, perf at zones 1, 6 and 12 (on vs off), the air mote peak
#   3. tools/vista_metrics.py: horizon-band structure before/after, top-of-frame colour per zone
#   4. contact sheets of the after shots (OUTDIR/after_play.png, OUTDIR/after_wide.png) for the eye check
cd "${0:A:h}/.."
out="${1:?usage: tools/vista.sh OUTDIR}"; mkdir -p "$out"; out="${out:A}"
./u.sh eval 'MW.Vista.On = false; return "off";' 30 >/dev/null
tools/tour.sh "$out/before" >/dev/null
./u.sh eval 'MW.Vista.On = true; return "on";' 30 >/dev/null
tools/tour.sh "$out/after" >/dev/null
./u.sh mark
./u.sh eval 'MW.Game.I.gameObject.AddComponent<MW.VistaCheck>(); return "go";' 30 >/dev/null
until tail -n +$(cat game/Logs/.mark) game/Logs/editor.log | grep -aq "MW VISTA done"; do sleep 3; done
tail -n +$(cat game/Logs/.mark) game/Logs/editor.log | grep -a "MW VISTA" | tee "$out/check.txt"
python3 tools/vista_metrics.py "$out/before" "$out/after" | tee "$out/metrics.txt"
for k in play wide; do
  ffmpeg -v error -y -pattern_type glob -i "$out/after/[01][0-9]_*_$k.png" -vf "scale=640:-1,tile=4x3:padding=4" -frames:v 1 "$out/after_$k.png"
done
ls "$out"
