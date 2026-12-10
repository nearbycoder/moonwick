#!/bin/zsh
# Scripted climbs that check splits and personal bests (Dev/SplitsTest.cs), in the resident editor at the title.
cd "${0:A:h}/.."
./u.sh mark
./u.sh eval 'MW.Game.I.gameObject.AddComponent<MW.SplitsTest>(); return "go";' 30 >/dev/null
until tail -n +$(cat game/Logs/.mark) game/Logs/editor.log | grep -aq "MW SPLITS done"; do sleep 2; done
tail -n +$(cat game/Logs/.mark) game/Logs/editor.log | grep -a "^MW SPLITS" | sort -u -k3
