#!/bin/zsh
# Restarts play mode without recompiling (statics set by eval survive, as domain reload on play is off) and waits for the
# title, so the course is rebuilt from the current code and Resources. tools/replay.sh
cd "${0:A:h}/.."
./u.sh stop >/dev/null 2>&1
./u.sh eval 'UnityEditor.AssetDatabase.Refresh(); return "refreshed";' 60 >/dev/null 2>&1
./u.sh play >/dev/null 2>&1
for i in $(seq 150); do
  s=$(./u.sh eval 'return MW.Game.I==null?"x":MW.Game.I.state.ToString();' 20 2>/dev/null | tail -1)
  [ "$s" = "Title" ] && { echo ready; exit 0; }
  sleep 2
done
echo "never reached title ($s)"; exit 1
