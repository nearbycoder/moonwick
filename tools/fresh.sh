#!/bin/zsh
# Stops play mode, recompiles, enters play mode and waits until the course is built and the title is up.
cd "${0:A:h}/.."
./u.sh stop >/dev/null 2>&1
r=$(./u.sh recompile 2>&1 | tail -1); echo "$r"; [[ "$r" == *True* ]] && exit 1
./u.sh eval 'if (UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path != "Assets/Scenes/Main.unity") UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Main.unity"); return "scene";' 60 >/dev/null 2>&1
./u.sh play >/dev/null 2>&1
for i in $(seq 120); do
  s=$(./u.sh eval 'return MW.Game.I==null?"x":MW.Game.I.state.ToString();' 20 2>/dev/null | tail -1)
  [ "$s" = "Title" ] && { echo ready; exit 0; }
  sleep 2
done
echo "never reached title ($s)"; exit 1
