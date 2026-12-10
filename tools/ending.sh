#!/bin/zsh
# Plays the ending in the resident editor (play mode at the title) and grabs frames: tools/ending.sh OUT.png
cd "${0:A:h}/.."
D=$(mktemp -d)
./u.sh eval 'MW.Game.I.Begin(false); var c=MW.Course.I; MW.Wick.I.Teleport(c.moonWick.position+new UnityEngine.Vector3(2.6f,.3f,0), -90); return "ok";' 30 >/dev/null
for i in 1 2 3 4 5 6; do sleep 4.5; ./u.sh eval "return MW.Shot.Take(\"$D/e$i.png\");" 30 >/dev/null; done
ffmpeg -loglevel error -y -i $D/e1.png -i $D/e2.png -i $D/e3.png -i $D/e4.png -i $D/e5.png -i $D/e6.png -filter_complex "[0]scale=960:540[a];[1]scale=960:540[b];[2]scale=960:540[c];[3]scale=960:540[d];[4]scale=960:540[e];[5]scale=960:540[f];[a][b][c][d][e][f]xstack=inputs=6:layout=0_0|w0_0|0_h0|w0_h0|0_h0+h0|w0_h0+h0" "$1"
echo "$1"
