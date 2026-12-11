#!/bin/zsh
# Forgiveness report: every hop played N times with human-like noise (Bot -mw-forgive), summarised by tools/forgive.py.
# tools/forgive.sh OUT.txt [N] [from] [to]   (writes OUT.txt, OUT.csv and OUT.report)
cd "${0:A:h}/.."
./u.sh eval "MW.Bot.Forgive=${2:-8}; return \"f\";" 30 >/dev/null
tools/bot.sh ${3:-0} ${4:-99999} "$1" "" 16
./u.sh eval 'MW.Bot.Forgive=-1; return "f";' 30 >/dev/null
python3 tools/forgive.py "${1:r}.csv" > "${1:r}.report"; cat "${1:r}.report"
