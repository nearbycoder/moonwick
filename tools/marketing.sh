#!/bin/zsh
# Re-captures every marketing picture and clip from the game, then rebuilds the website's media, the README pictures and
# the trailer. Run it on the final build:
#
#   tools/marketing.sh                 everything (stills, clips, the hero reel, then media.py and trailer.py)
#   tools/marketing.sh stills          only the stills (also: clips, reel, ascent, spire, or a mix such as "stills,clips")
#   tools/marketing.sh all 3,7         only zones 3 and 7 (the title, spire and moon stills need every zone)
#   NO_MEDIA=1 tools/marketing.sh      capture only; skip media.py and trailer.py
#
# It needs the resident editor (./editor.sh). If none is running for this checkout it starts one, waits for it, and
# stops it again at the end. Captures go to build/marketing/ (gitignored); media.py turns them into site/img and
# site/media, and trailer.py cuts build/trailer/trailer.mp4 with the recorded score.
cd "${0:A:h}/.."
MODE=${1:-all} ZONES=${2:-}
OUT="$PWD/build/marketing"
mkdir -p "$OUT"

started=""
if ! pgrep -f "projectPath $PWD/game" >/dev/null; then
  echo "starting the editor for $PWD/game"
  mkdir -p game/Logs
  (nohup ./editor.sh >/dev/null 2>&1 &)
  started=1
  sleep 5
  unity status --until-ready --timeout 900 --project-path "$PWD/game" >/dev/null || { echo "the editor never became ready"; exit 1; }
fi

./tools/fresh.sh || exit 1
./u.sh mark
./u.sh eval "MW.Promo.OutDir=\"$OUT\"; MW.Promo.Mode=\"$MODE\"; MW.Promo.Only=\"$ZONES\"; MW.Game.I.gameObject.AddComponent<MW.Promo>(); return \"capturing\";" 30
until tail -n +$(cat game/Logs/.mark) game/Logs/editor.log | grep -aq "MW PROMO done"; do
  sleep 4
  if tail -n +$(cat game/Logs/.mark) game/Logs/editor.log | grep -aqE "NullReferenceException|MW PROMO.*Exception"; then
    ./u.sh since 40; echo "capture failed"; exit 1
  fi
done
./u.sh since 200 | grep -a "MW PROMO" | sed "s|$OUT/||" | tail -80
./u.sh stop >/dev/null 2>&1

if [ -n "$started" ]; then pkill -f "projectPath $PWD/game"; fi

if [ -z "$NO_MEDIA" ]; then
  uv run art/site/media.py || exit 1
  uv run art/trailer/trailer.py || exit 1
fi
echo "done: $OUT"
