#!/bin/zsh
# Camera check in the resident editor (play mode must be up, as for tools/bot.sh): tools/cam.sh OUTDIR [FROM TO]
#   1. a bot run over hops FROM..TO with CamProbe on the old rig, then the same on the new rig, and the before/after table
#   2. the recenter test (20 random stops) and the 60 m fall test, old rig then new
#   3. screenshot pairs (old and new rig) at the 10 worst hops of the old-rig probe
cd "${0:A:h}/.."
out=${1:-Builds/cam}; mkdir -p "$out"; out=${out:A}
from=${2:-0}; to=${3:-100000}
./u.sh mark
for rig in old new; do
  classic=false; [ $rig = old ] && classic=true
  rm -f "$out/probe_$rig.txt" "$out/bot_$rig.txt"
  ./u.sh eval "MW.Game.I.Begin(true); MW.CameraRig.Classic=$classic; MW.Bot.Verbose=false; MW.Bot.From=$from; MW.Bot.To=$to; MW.Bot.Out=\"$out/bot_$rig.txt\"; MW.CamProbe.Out=\"$out/probe_$rig.txt\"; var g = MW.Game.I.gameObject; g.AddComponent<MW.CamProbe>(); g.AddComponent<MW.Bot>(); return \"go\";" 30
  until [ -f "$out/probe_$rig.txt" ]; do sleep 3; done
  head -1 "$out/bot_$rig.txt"; head -1 "$out/probe_$rig.txt"
done
./u.sh eval "return MW.CamProbe.Compare(\"$out/probe_old.txt\", \"$out/probe_new.txt\");" 60
for rig in old new; do
  classic=false; [ $rig = old ] && classic=true
  rm -f "$out/tests_$rig.txt"
  ./u.sh eval "MW.CameraRig.Classic=$classic; MW.CamProbe.Tests(\"$out/tests_$rig.txt\", 20); return \"go\";" 30
  until [ -f "$out/tests_$rig.txt" ]; do sleep 2; done
  grep -aE "^MW CAM (recenter|fall) $rig:" "$out/tests_$rig.txt"; grep -a "FAIL" "$out/tests_$rig.txt"
done
rm -f "$out/shots/pairs.txt"
./u.sh eval "MW.CameraRig.Classic=false; MW.CamProbe.Pairs(\"$out/probe_old.txt\", \"$out/shots\"); return \"go\";" 30
until [ -f "$out/shots/pairs.txt" ]; do sleep 2; done
cat "$out/shots/pairs.txt"
./u.sh errors 10
