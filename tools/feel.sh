#!/bin/zsh
# Jump-feel tests in the resident editor (play mode must be up, see tools/fresh.sh):
#   tools/feel.sh OUT      runs Dev/FeelTests (landing jumps, clamber jumps, low lips, held-jump floats), prints OUT, fails on any FAIL
#   tools/feel.sh reset    zeroes the landing marker's counters (run just before tools/bot.sh)
#   tools/feel.sh stats    prints the marker's hit rate since the reset and what it costs to render (run after tools/bot.sh)
cd "${0:A:h}/.."
case "$1" in
  reset) ./u.sh eval 'MW.FeelTests.ResetMarkerStats(); return "marker counters reset";' 30 ;;
  stats) ./u.sh eval 'return MW.FeelTests.MarkerStats() + "\n" + MW.FeelTests.MarkerCost();' 120 ;;
  ""|-*) echo "usage: tools/feel.sh OUT | reset | stats"; exit 1 ;;
  *)
    rm -f "$1"
    ./u.sh mark
    ./u.sh eval "MW.FeelTests.Out=\"$1\"; MW.Game.I.gameObject.AddComponent<MW.FeelTests>(); return \"go\";" 30
    for i in $(seq 120); do [ -f "$1" ] && break; sleep 2; done
    [ -f "$1" ] || { echo "feel tests never finished"; ./u.sh since 40; exit 1; }
    cat "$1"
    grep -q "FAIL" "$1" && exit 1 || exit 0 ;;
esac
