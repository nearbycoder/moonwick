#!/bin/zsh
# One screenshot pair per zone sequence (from the stop before its first hop), in the resident editor at the title:
# tools/seqshots.sh OUTDIR
cd "${0:A:h}/.."
rm -rf "$1"; mkdir -p "$1"
./u.sh mark
./u.sh eval "var c = MW.Game.I.course; var l = new System.Collections.Generic.List<(int, string)>(); var seen = new System.Collections.Generic.HashSet<string>();
foreach (var n in c.nodes) if (n.seq != null && seen.Add(n.zone.id + n.seq)) l.Add((n.index - 1, n.zone.id + \"_\" + n.seq.Replace(' ', '_')));
MW.Game.I.state = MW.Game.State.Play; MW.Game.I.ui.Hud();
MW.Shots.OutDir = \"$1\"; MW.Shots.Nodes = l; MW.Game.I.gameObject.AddComponent<MW.Shots>(); return \"go \" + l.Count;" 30
until tail -n +$(cat game/Logs/.mark) game/Logs/editor.log | grep -aq "MW SHOTS done"; do sleep 3; done
ls "$1"
