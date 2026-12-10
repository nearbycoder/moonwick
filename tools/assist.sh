#!/bin/zsh
# Regenerates Resources/assist.txt, the hops that get a stepping stone: builds the course with no stones
# (Course.NoAssists), runs the bot over every hop, writes the hops it failed, rebuilds with the stones and runs the bot
# again. Every generator change shifts hop numbers, so run this after each one. tools/assist.sh [outdir]
cd "${0:A:h}/.."
D=${1:-${TMPDIR:-/tmp}/mw-assist}; mkdir -p "$D"
A=game/Assets/Resources/assist.txt
./u.sh eval 'MW.Course.NoAssists = true; return "off";' 30 >/dev/null
tools/replay.sh || exit 1
tools/bot.sh 0 99999 "$D/raw.txt" "" 14
grep -a "^  failed:" "$D/raw.txt" | sed 's/^  failed: *//' | tr ',' '\n' | tr -d ' ' | grep -E '^[0-9]+$' > "$A"
echo "$(wc -l < $A | tr -d ' ') hops listed in $A"
./u.sh eval 'MW.Course.NoAssists = false; return "on";' 30 >/dev/null
tools/replay.sh || exit 1
grep -a "MW course: .* stepping stones\|no stepping stone" game/Logs/editor.log | tail -3
tools/bot.sh 0 99999 "$D/assisted.txt" "" 14
