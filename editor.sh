#!/bin/zsh
# Starts a resident batch-mode Unity editor for the game (no window). Drive it with ./u.sh.
cd "${0:A:h}"
exec /Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath "$PWD/game" -logFile "$PWD/game/Logs/editor.log"
