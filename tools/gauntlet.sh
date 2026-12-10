#!/bin/zsh
# Phone checks: adaptive picture size, touch look and stick, allocation-free touch, culling (Dev/Gauntlet.cs). Resident editor at the title.
cd "${0:A:h}/.."
./u.sh mark
./u.sh eval 'MW.Game.I.gameObject.AddComponent<MW.Gauntlet>(); return "go";' 30 >/dev/null
until tail -n +$(cat game/Logs/.mark) game/Logs/editor.log | grep -aq "MW GAUNTLET done"; do sleep 2; done
tail -n +$(cat game/Logs/.mark) game/Logs/editor.log | grep -a "^MW GAUNTLET" | sort -u -k3
