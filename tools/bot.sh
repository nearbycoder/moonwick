#!/bin/zsh
# Runs the hop-testing bot in the resident editor: tools/bot.sh FROM TO OUT [verbose]
cd "${0:A:h}/.."
rm -f "$3"
v=false; [ -n "$4" ] && v=true
./u.sh mark
./u.sh eval "MW.Game.I.Begin(true); MW.Bot.Verbose=$v; MW.Bot.From=$1; MW.Bot.To=$2; MW.Bot.Out=\"$3\"; MW.Game.I.gameObject.AddComponent<MW.Bot>(); return \"go\";" 30
until [ -f "$3" ]; do sleep 3; done
head -${5:-30} "$3"
