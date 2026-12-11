#!/bin/bash
# Smoke-tests the built players (see game/Assets/Scripts/Dev/Smoke.cs) and checks they all build the same course.
#
#   tools/smoke.sh [mac] [mac-x64] [ios] [android] [static]       (default: all of them)
#
#   mac       the signed app from Builds/Moonwick-Mac.zip (the download itself, hardened runtime and all), run headless
#             on this Mac (-batchmode draws offscreen fine); Builds/Moonwick.app if there is no zip
#   mac-x64   the same app under Rosetta, as a stand-in for an Intel Mac's x64 Mono
#   ios       a simulator build (Builder.Ios with MW_SIM=1, in build/platforms/ios-sim), on the iPhone 17 simulator
#   android   Builds/Moonwick-Android.apk on an arm64 emulator (AVD MW_Phone, made from Unity's SDK if it's missing)
#   static    Windows and Linux can't run here: checks the executables' formats and the archives, the Mac icon and the
#             APK's package and icon
#
# Each run writes smoke.json, course.txt (every stop and piece at full precision), world.txt (every spawned piece, beacon
# and ember with its pose at full precision; see World/CourseBake.cs), smoke_bot.txt and four pictures to
# build/smoke/<platform>/. At the end it compares the course of every platform it ran with the Mac's. Run
# tools/release_build.sh first.
#
# It exits 1 if anything failed: a check, a build, a timeout, a player that logged an exception or error or missed more
# than one bot hop (one hop near a moving piece depends on its timing), or a course that differs from the Mac's.
set -uo pipefail

ROOT=$(cd "$(dirname "$0")/.." && pwd)
cd "$ROOT"
U=${UNITY:-/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity}
ED="$(cd "$(dirname "$U")/../../.." && pwd)"
SDK="$ED/PlaybackEngines/AndroidPlayer/SDK"
JDK="$ED/PlaybackEngines/AndroidPlayer/OpenJDK"
PKG=com.nearbycoder.moonwick
OUT="$ROOT/build/smoke"
SIM=${MW_SIM_DEVICE:-iPhone 17}
targets=("$@"); [ ${#targets[@]} -eq 0 ] && targets=(mac mac-x64 ios android static)
mkdir -p "$OUT" "$ROOT/build/logs"

wait_for() {   # wait_for SECONDS COMMAND...: polls until the command succeeds
  local until=$((SECONDS + $1)); shift
  until "$@" >/dev/null 2>&1; do [ $SECONDS -ge $until ] && return 1; sleep 3; done
}

summary() {   # one line from a smoke.json; fails if the run did
  python3 - "$1" <<'PY'
import json, sys
j = json.load(open(sys.argv[1])); g = lambda k: j.get(k, '?')
print(f"{g('platform')}/{g('arch')} {g('backend')}: load {g('load_seconds')}s, bot {g('bot_passed')}/{g('bot_total')}, "
      f"exceptions {g('exceptions')}, errors {g('errors')}, fingerprint {g('fingerprint_exact')} (cm {g('fingerprint_cm')}), "
      f"course {g('course_source')} {g('course_fingerprint')} world {g('world_print')} exact {g('world_exact')}, "
      f"shots " + ", ".join(f"{s['name']} pink {s.get('pink', '?')}" for s in j.get('shots', [])))
bad = []
if 'result' in j: bad.append(j['result'])
if j.get('exceptions', 1) or j.get('errors', 1): bad.append('first errors: ' + ' | '.join(j.get('first_errors', [])))
if 'bot_passed' not in j or j['bot_passed'] < j['bot_total'] - 1: bad.append('bot missed more than one hop')
if j.get('course_source') != 'baked': bad.append(f"the course was {j.get('course_source', '?')}, not loaded from the bake")
for b in bad: print('   FAIL ' + b)
sys.exit(1 if bad else 0)
PY
}

run_mac() {   # run_mac NAME [arch prefix...]
  local dir="$OUT/$1"; shift
  rm -rf "$dir" "$OUT/app.app" "$OUT/unzip"; mkdir -p "$dir"
  # a copy, so a rebuild can't pull the app out from under it
  if [ -f "$ROOT/Builds/Moonwick-Mac.zip" ]; then
    mkdir -p "$OUT/unzip" && ditto -x -k "$ROOT/Builds/Moonwick-Mac.zip" "$OUT/unzip" && mv "$OUT/unzip/Moonwick.app" "$OUT/app.app" || return 1
    rm -rf "$OUT/unzip"
  else ditto "$ROOT/Builds/Moonwick.app" "$OUT/app.app"; fi
  "$@" "$OUT/app.app/Contents/MacOS/Moonwick" -batchmode -mw-smoke "$dir" -logFile "$dir/log.txt" </dev/null >/dev/null 2>&1
  rm -rf "$OUT/app.app"
}

smoke_mac() { run_mac mac; }
smoke_mac-x64() { run_mac mac-x64 arch -x86_64; }

smoke_ios() {
  local dir="$OUT/ios" proj="$ROOT/build/platforms/ios-sim/game"
  rm -rf "$dir"; mkdir -p "$dir" "$proj"
  [ -d "$proj/Library" ] || rsync -a --exclude '*.lock' --exclude 'Bee/' --exclude 'ScriptAssemblies/' "$ROOT/game/Library/" "$proj/Library/"
  rsync -a --delete --exclude Library --exclude Temp --exclude Logs --exclude obj --exclude UserSettings "$ROOT/game/" "$proj/"
  rm -rf "$ROOT/build/platforms/ios-sim/out"   # so a failed build can't leave the last one to be tested
  MW_SIM=1 MW_OUT="$ROOT/build/platforms/ios-sim/out" "$U" -batchmode -quit -projectPath "$proj" -buildTarget iOS \
    -executeMethod MW.EditorTools.Builder.Ios -logFile "$ROOT/build/logs/ios-sim.log" </dev/null >/dev/null 2>&1
  grep -aE "MW BUILD" "$ROOT/build/logs/ios-sim.log"
  grep -aq "MW BUILD .* Succeeded" "$ROOT/build/logs/ios-sim.log" || { echo "the simulator build failed: build/logs/ios-sim.log"; return 1; }
  xcodebuild -project "$ROOT/build/platforms/ios-sim/out/iOS-Simulator/Unity-iPhone.xcodeproj" -scheme Unity-iPhone -configuration Release \
    -sdk iphonesimulator -destination 'generic/platform=iOS Simulator' -derivedDataPath "$ROOT/build/platforms/ios-sim/dd" \
    CODE_SIGNING_ALLOWED=NO build > "$ROOT/build/logs/ios-sim-xcode.log" 2>&1 || { grep -E "error:" "$ROOT/build/logs/ios-sim-xcode.log" | head; return 1; }
  local app; app=$(ls -d "$ROOT"/build/platforms/ios-sim/dd/Build/Products/Release-iphonesimulator/*.app | head -1)
  local udid; udid=$(xcrun simctl list devices available | grep -F "    $SIM (" | head -1 | grep -oE '[0-9A-F-]{36}')
  [ -n "$udid" ] || { echo "no simulator named $SIM"; return 1; }
  xcrun simctl boot "$udid" 2>/dev/null; xcrun simctl bootstatus "$udid" -b >/dev/null
  xcrun simctl uninstall "$udid" $PKG 2>/dev/null; xcrun simctl install "$udid" "$app" || return 1
  local data; data=$(xcrun simctl get_app_container "$udid" $PKG data)
  mkdir -p "$data/Documents"; rm -f "$data/Documents/smoke.json"; touch "$data/Documents/smoke.flag"
  local t0=$SECONDS
  xcrun simctl launch --stdout="$dir/log.txt" --stderr="$dir/log.txt" "$udid" $PKG >/dev/null
  local done=1; wait_for 900 test -f "$data/Documents/smoke.json" || { done=0; echo "no smoke.json after 900s"; }
  sleep 1
  cp "$data"/Documents/smoke* "$data"/Documents/course.txt "$data"/Documents/world.txt "$dir/" 2>/dev/null
  echo "simulator run took $((SECONDS - t0))s"
  xcrun simctl terminate "$udid" $PKG 2>/dev/null
  xcrun simctl launch "$udid" $PKG >/dev/null; sleep 25; xcrun simctl io "$udid" screenshot "$dir/simulator.png" >/dev/null 2>&1
  xcrun simctl terminate "$udid" $PKG 2>/dev/null; xcrun simctl shutdown "$udid"
  [ $done = 1 ]
}

smoke_android() {
  local dir="$OUT/android" adb="$SDK/platform-tools/adb" port=5650
  rm -rf "$dir"; mkdir -p "$dir"
  if [ ! -d "$HOME/.android/avd/MW_Phone.avd" ]; then
    local avdm; avdm=$(ls -d "$SDK"/cmdline-tools/*/bin/avdmanager | tail -1)
    echo no | JAVA_HOME="$JDK" ANDROID_SDK_ROOT="$SDK" "$avdm" create avd -n MW_Phone -k "system-images;android-36;default;arm64-v8a" \
      -d pixel_7 >/dev/null 2>&1 \
      || echo no | JAVA_HOME="$JDK" ANDROID_SDK_ROOT="$SDK" "$avdm" create avd -n MW_Phone -k "system-images;android-36;default;arm64-v8a"
  fi
  local emu=emulator-$port
  ANDROID_SDK_ROOT="$SDK" "$SDK/emulator/emulator" -avd MW_Phone -port $port -no-window -no-audio -no-boot-anim -no-snapshot \
    -gpu "${MW_EMU_GPU:-host}" -memory 4096 > "$ROOT/build/logs/emulator.log" 2>&1 &
  local epid=$!
  wait_for 300 sh -c "'$adb' -s $emu shell getprop sys.boot_completed | grep -q 1" || { echo "emulator didn't boot"; kill $epid; return 1; }
  "$adb" -s $emu install -r "$ROOT/Builds/Moonwick-Android.apk" >/dev/null \
    || { echo "couldn't install the APK"; "$adb" -s $emu emu kill >/dev/null 2>&1; wait $epid 2>/dev/null; return 1; }
  local files=/sdcard/Android/data/$PKG/files
  "$adb" -s $emu shell mkdir -p $files; "$adb" -s $emu shell rm -f $files/smoke.json $files/smoke_bot.txt $files/course.txt $files/world.txt; "$adb" -s $emu shell touch $files/smoke.flag
  # Android asks "Viewing full screen" the first time an app hides the bars, and the game waits behind that dialog
  "$adb" -s $emu shell settings put secure immersive_mode_confirmations confirmed
  "$adb" -s $emu logcat -c
  local t0=$SECONDS
  # monkey exits with -5 on recent images, so start the launcher activity by name
  local act; act=$("$adb" -s $emu shell cmd package resolve-activity --brief $PKG | tail -1 | tr -d '\r')
  "$adb" -s $emu shell am start -W -n "$act" >/dev/null 2>&1
  # A freshly booted emulator has twice paused and closed the game a few seconds after launch (no crash, nothing in the
  # game's log; ActivityManager's side goes to am.txt). If it's gone after half a minute, start it once more.
  sleep 30
  if [ -z "$("$adb" -s $emu shell pidof $PKG | tr -d '\r')" ] && ! "$adb" -s $emu shell ls $files/smoke.json >/dev/null 2>&1; then
    echo "the game stopped right after launch; starting it again"
    "$adb" -s $emu shell touch $files/smoke.flag   # the first launch used it up
    "$adb" -s $emu shell am start -W -n "$act" >/dev/null 2>&1
  fi
  local done=1; wait_for "${MW_SMOKE_WAIT:-2400}" sh -c "'$adb' -s $emu shell ls $files/smoke.json" \
    || { done=0; echo "no smoke.json after ${MW_SMOKE_WAIT:-2400}s (MW_SMOKE_WAIT)"; }
  sleep 2
  echo "emulator run took $((SECONDS - t0))s"
  for f in smoke.json course.txt world.txt smoke_bot.txt smoke_title.png smoke_harbour.png smoke_carnival.png smoke_moon.png; do
    "$adb" -s $emu pull $files/$f "$dir/" >/dev/null 2>&1
  done
  "$adb" -s $emu logcat -d -s Unity > "$dir/log.txt" 2>/dev/null
  "$adb" -s $emu logcat -d -s ActivityManager ActivityTaskManager > "$dir/am.txt" 2>/dev/null
  "$adb" -s $emu shell am force-stop $PKG
  "$adb" -s $emu shell am start -W -n "$act" >/dev/null 2>&1; sleep 30
  "$adb" -s $emu exec-out screencap -p > "$dir/emulator.png"
  "$adb" -s $emu emu kill >/dev/null 2>&1; wait $epid 2>/dev/null
  [ $done = 1 ]
}

smoke_static() {
  local B="$ROOT/Builds" ok=1
  check() { if eval "$2"; then echo "  ok    $1"; else echo "  FAIL  $1"; ok=0; fi; }
  # Each archive is listed once: under pipefail, `unzip -l x | grep -q y` fails at random when grep stops reading early.
  local zl tl; zl=$(unzip -l "$B/Moonwick-Windows.zip" 2>/dev/null); tl=$(tar -tvzf "$B/Moonwick-Linux.tar.gz" 2>/dev/null)
  has() { grep -qE "$2" <<<"$1"; }
  check "Windows exe is PE32+ x86-64" "file '$B/Windows/Moonwick.exe' | grep -q 'PE32+ executable.*x86-64'"
  check "Windows exe's version info names Moonwick and Saltlantern" "python3 -c 'import sys; d = open(sys.argv[1], \"rb\").read(); u = lambda s: s.encode(\"utf-16-le\"); sys.exit(0 if u(\"ProductName\\0\") in d and u(\"Moonwick\\0\") in d and u(\"Saltlantern\\0\") in d else 1)' '$B/Windows/Moonwick.exe'"
  check "Windows zip holds Moonwick.exe, UnityPlayer.dll and the data" 'has "$zl" " Moonwick.exe$" && has "$zl" UnityPlayer.dll && has "$zl" "Moonwick_Data/(data.unity3d|level0|globalgamemanagers)"' 
  check "Windows zip has no DoNotShip folder" '! has "$zl" DoNotShip' 
  check "Linux binary is ELF 64-bit x86-64" "file '$B/Linux/Moonwick.x86_64' | grep -q 'ELF 64-bit LSB.*x86-64'"
  check "Linux tarball holds the executable, UnityPlayer.so and the data" 'has "$tl" "Moonwick.x86_64$" && has "$tl" UnityPlayer.so && has "$tl" "Moonwick_Data/"' 
  check "Linux executable keeps its x bit" 'has "$tl" "^-rwx.*Moonwick.x86_64$"' 
  local rt=$(( $(stat -f %z "$ROOT/build/appimage/runtime-x86_64" 2>/dev/null || echo 0) ))
  check "AppImage is an x86-64 ELF with Moonwick inside" "file '$B/Moonwick-x86_64.AppImage' | grep -q 'ELF 64-bit LSB.*x86-64' && unsquashfs -o $rt -l '$B/Moonwick-x86_64.AppImage' > '$OUT/appimage.txt' 2>/dev/null; grep -qx 'squashfs-root/AppRun' '$OUT/appimage.txt' && grep -qx 'squashfs-root/Moonwick.x86_64' '$OUT/appimage.txt'"
  check "iOS zip holds the Xcode project" "unzip -l '$B/Moonwick-iOS.zip' 2>/dev/null > '$OUT/ioszip.txt'; grep -q 'iOS/Unity-iPhone.xcodeproj/project.pbxproj' '$OUT/ioszip.txt'"
  check "Mac app has PlayerIcon.icns" "test -s '$B/Moonwick.app/Contents/Resources/PlayerIcon.icns'"
  check "Mac app's bundle id is $PKG" "[ \"\$(plutil -extract CFBundleIdentifier raw -o - '$B/Moonwick.app/Contents/Info.plist')\" = $PKG ]"
  check "Mac zip's app is signed and verifies" "rm -rf '$OUT/zipcheck' && mkdir -p '$OUT/zipcheck' && ditto -x -k '$B/Moonwick-Mac.zip' '$OUT/zipcheck' && codesign --verify --deep --strict '$OUT/zipcheck/Moonwick.app'"
  check "Mac dmg is signed" "codesign --verify --strict '$B/Moonwick-Mac.dmg'"
  local aapt; aapt=$(ls -d "$SDK"/build-tools/*/aapt 2>/dev/null | tail -1)
  check "APK package is $PKG" "'$aapt' dump badging '$B/Moonwick-Android.apk' | grep -q \"package: name='$PKG'\""
  check "APK has a launcher icon" "'$aapt' dump badging '$B/Moonwick-Android.apk' | grep -q \"application: label='Moonwick' icon='\""
  local apksigner; apksigner=$(ls -d "$SDK"/build-tools/*/apksigner 2>/dev/null | tail -1)
  check "APK is signed with the Moonwick key" "JAVA_HOME='$JDK' PATH='$JDK/bin':\$PATH '$apksigner' verify --print-certs '$B/Moonwick-Android.apk' 2>/dev/null | grep -q 'certificate DN: CN=Moonwick'"
  check "iOS project exists" "test -d '$B/iOS/Unity-iPhone.xcodeproj'"
  [ $ok = 1 ]
}

fail=0
for t in "${targets[@]}"; do
  echo "== $t"
  t0=$SECONDS
  "smoke_$t" || fail=1
  if [ "$t" != static ]; then
    if [ -f "$OUT/$t/smoke.json" ]; then summary "$OUT/$t/smoke.json" || fail=1; else echo "   FAIL no smoke.json"; fail=1; fi
  fi
  echo "   ($((SECONDS - t0))s)"
done
[ $fail = 1 ] && echo "== something FAILED (above)"

# Same course everywhere? Compare this run's platforms with the Mac (arm64) course; a course left from an earlier run of
# another platform may come from another build, so it isn't compared.
ran=" ${targets[*]} "
if [ -f "$OUT/mac/course.txt" ]; then
  echo "== determinism (against mac$([[ $ran == *" mac "* ]] || echo ", from an earlier run"))"
  for t in mac-x64 ios android; do
    [[ $ran == *" $t "* ]] && [ -f "$OUT/$t/course.txt" ] || continue
    w0=$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1])).get("world_exact","?"))' "$OUT/mac/smoke.json" 2>/dev/null)
    w1=$(python3 -c 'import json,sys; print(json.load(open(sys.argv[1])).get("world_exact","?"))' "$OUT/$t/smoke.json" 2>/dev/null)
    if [ "$w0" = "$w1" ] && cmp -s "$OUT/mac/world.txt" "$OUT/$t/world.txt"; then echo "  $t: the same world as the Mac's to the bit ($w1)"
    else echo "  $t: world $w1 differs from the Mac's $w0"; fail=1; fi
    if cmp -s "$OUT/mac/course.txt" "$OUT/$t/course.txt"; then echo "  $t: identical to the last bit"
    else
      python3 - "$OUT/mac/course.txt" "$OUT/$t/course.txt" "$t" <<'PY'
import re, sys
a, b = (open(p).read().splitlines() for p in sys.argv[1:3])
nums = lambda l: [float(x) for x in re.findall(r'-?\d+(?:\.\d+)?(?:[eE][-+]?\d+)?', l.split(' ', 4)[-1])]
diff = [i for i, (x, y) in enumerate(zip(a, b)) if x != y]
worst = max((abs(p - q) for i in diff for p, q in zip(nums(a[i]), nums(b[i]))), default=0)
names = lambda l: l.split(' ')[:2] if l.startswith('piece ') else l.split(' ')[:1] if l.startswith(('beacon ', 'ember ')) else l.split(' ')[:4]   # which, not where
same_shape = len(a) == len(b) and all(names(x) == names(y) for x, y in zip(a, b))
print(f"  {sys.argv[3]}: {len(diff)} of {len(a)} lines differ in the last bits, largest difference {worst:.2e} m"
      f"{'' if same_shape else ', AND THE STOPS OR PIECES DIFFER'}; first: {a[diff[0]] if diff else '-'}")
sys.exit(0 if same_shape and worst < .005 else 1)
PY
      [ $? = 0 ] || fail=1
    fi
  done
fi
exit $fail
