#!/bin/zsh
# Runs the save tests (Dev/SaveTest.cs) in the resident editor, play mode up at the title (tools/fresh.sh):
#   tools/savetest.sh [OUT]
# It saves to test_save.json only, and puts the real save back at the title when it's done. Exits 1 if any case failed.
# The build-failure page can also be seen in a player or a fresh editor launched with -mw-breakbuild.
cd "${0:A:h}/.."
out="${1:-$PWD/game/Logs/savetest.txt}"
rm -f "$out"
./u.sh mark
./u.sh eval "MW.SaveTest.Out=\"$out\"; MW.Game.I.gameObject.AddComponent<MW.SaveTest>(); return \"go\";" 30
for i in $(seq 200); do [ -f "$out" ] && break; sleep 3; done
[ -f "$out" ] || { echo "savetest never finished"; ./u.sh since 40; exit 1; }
cat "$out"
grep -q "FAIL" "$out" && exit 1
grep -q "^MW SAVETEST done" "$out" || exit 1
exit 0
