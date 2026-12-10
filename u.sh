#!/bin/zsh
# Drives the resident editor started by editor.sh.
#   ./u.sh eval '<C#>' [timeout]   ./u.sh recompile   ./u.sh errors   ./u.sh play   ./u.sh stop   ./u.sh mark   ./u.sh since
cd "${0:A:h}"
export UNITY_PROJECT_PATH="$PWD/game"
LOG="$PWD/game/Logs/editor.log"
case "$1" in
  eval) unity command script eval --code "$2" --timeout "${3:-120}" --project-path "$UNITY_PROJECT_PATH" ;;
  recompile) unity recompile "$UNITY_PROJECT_PATH"; unity command script eval --code 'return "compileFailed=" + UnityEditor.EditorUtility.scriptCompilationFailed;' --project-path "$UNITY_PROJECT_PATH" ;;
  errors) grep -naE "error CS|Shader error|Exception|NullRef" "$LOG" | tail -${2:-40} ;;
  play) unity command editor set_auto_tick --project-path "$UNITY_PROJECT_PATH" >/dev/null 2>&1; unity command editor.playmode start --project-path "$UNITY_PROJECT_PATH"; unity status --until-ready --timeout 120 --project-path "$UNITY_PROJECT_PATH" >/dev/null ;;
  stop) unity command editor.playmode stop --project-path "$UNITY_PROJECT_PATH" ;;
  mark) wc -l < "$LOG" | tr -d " " > "$PWD/game/Logs/.mark" ;;
  since) tail -n +$(( $(cat "$PWD/game/Logs/.mark" 2>/dev/null || echo 0) + 1 )) "$LOG" | grep -avE "^\s*$|\(at |^(UnityEngine|System|Unity\.Pipeline|Script|MW\.EditorTools)[.:<]|^\(Filename" | tail -${2:-60} ;;
  *) echo "usage: u.sh eval|recompile|errors|play|stop|mark|since"; exit 1 ;;
esac
