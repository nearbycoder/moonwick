#!/bin/zsh
# Draw cost at every zone's middle on the Phone level at 2556x1179 and on Ultra (Dev/PhonePerf.cs); writes build/perf.txt.
# tools/perf.sh [zones e.g. 2,4] [extra C# run first]
cd "${0:A:h}/.."
./u.sh mark
only=null; [ -n "$1" ] && only="\"$1\""
./u.sh eval "$2 MW.PhonePerf.Only=$only; MW.PhonePerf.OutFile=\"$PWD/build/perf.txt\"; MW.Game.I.gameObject.AddComponent<MW.PhonePerf>(); return \"go\";" 30 >/dev/null
until tail -n +$(cat game/Logs/.mark) game/Logs/editor.log | grep -aq "MW PERF done"; do sleep 2; done
tail -n +$(cat game/Logs/.mark) game/Logs/editor.log | grep -a "^MW PERF"
