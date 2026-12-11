#!/bin/bash
# Builds every Moonwick download from the current checkout into Builds/:
#
#   Moonwick-Mac.zip, Moonwick-Mac.dmg   signed with your Developer ID; notarized only if you pass --notarize PROFILE
#   Moonwick-Windows.zip                 64-bit Windows, Mono
#   Moonwick-Linux.tar.gz                64-bit Linux, Mono
#   Moonwick-x86_64.AppImage             the same, as one file (needs mksquashfs: brew install squashfs)
#   Moonwick-Android.apk                 arm64, IL2CPP, signed with the Moonwick release key
#   Moonwick-iOS-Development.ipa         iPhone and iPad, IL2CPP, signed with the team's development profile
#   iOS/, Moonwick-iOS.zip               the Xcode project, for TestFlight and the App Store
#   Web/, Moonwick-Web.zip               the browser build (WebGL 2); the website serves it at /play
#   release.txt                          what was built, from which commit, with sizes and checksums
#
#   tools/release_build.sh [mac] [windows] [linux] [android] [ios] [web] [--notarize PROFILE [--keychain KEYCHAIN]]
#
# With no targets it builds all six, in parallel: the Mac app in game/, every other platform in its own copy of the
# project under build/platforms/<target>, so the Unity instances don't fight over Library/. Logs go to build/logs/.
#
# Versions: MW_VERSION (default from `git describe`, see ProjectSetup.Version) and MW_BUILD (default: the commit count).
# Mac signing: MAC_SIGN_IDENTITY (default: the first "Developer ID Application" identity in the keychain).
# Android: the release key lives in ~/.moonwick/android (moonwick.keystore, alias moonwick, password in keystore.pass,
#   all 0600). The first run makes it. Keep a backup: Android only takes an update signed with the same key.
# iOS: MW_TEAM (default 4F2YLTHL8T). The .ipa installs on the devices in the team's development profile. Uploading to
#   TestFlight needs an Apple sign-in, so it isn't done here (see docs/PLAYBOOK.md, "iOS and TestFlight").
# Notarizing sends the app to Apple. Only do it with an explicit yes for this release.
set -euo pipefail

ROOT=$(cd "$(dirname "$0")/.." && pwd)
cd "$ROOT"
U=${UNITY:-/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity}
PB="$(cd "$(dirname "$U")/../../.." && pwd)/PlaybackEngines"
OUT="$ROOT/Builds"
LOGS="$ROOT/build/logs"
TEAM=${MW_TEAM:-4F2YLTHL8T}
KEYDIR="$HOME/.moonwick/android"

targets=(); notary=()
while [ $# -gt 0 ]; do
  case "$1" in
    mac|windows|linux|android|ios|web) targets+=("$1") ;;
    --notarize) notary+=(--keychain-profile "$2"); shift ;;
    --keychain) notary+=(--keychain "$2"); shift ;;
    *) echo "unknown argument: $1" >&2; exit 2 ;;
  esac
  shift
done
[ ${#targets[@]} -eq 0 ] && targets=(mac windows linux android ios web)

export MW_VERSION=${MW_VERSION:-}
export MW_BUILD=${MW_BUILD:-$(git rev-list --count HEAD)}
COMMIT=$(git describe --always --dirty --abbrev=10)
mkdir -p "$OUT" "$LOGS"
[ -n "$(git status --porcelain -- game art macos tools)" ] && echo "warning: the checkout has uncommitted changes ($COMMIT)"
[ -d game/Assets/Score/Resources ] || echo "warning: game/Assets/Score is missing, so the builds get the synthesized fallback music"

# One-off Unity run. $1 project, $2 build target, $3 method, $4 log name; extra environment goes before the call.
unity() {
  local log="$LOGS/$4.log"
  "$U" -batchmode -quit -projectPath "$1" -buildTarget "$2" -executeMethod "MW.EditorTools.Builder.$3" -logFile "$log" </dev/null >/dev/null 2>&1 || true
  grep -aE "MW BUILD|error CS|Shader error|Exception:" "$log" | head -20 | sed "s/^/  [$4] /"
  grep -aq "MW BUILD .* Succeeded" "$log"
}

# A copy of the project for one platform, in build/platforms/<target>/game. Library/ stays between runs; the first copy
# starts from game/Library.
copy() {
  local dir="$ROOT/build/platforms/$1/game"
  mkdir -p "$dir"
  if [ ! -d "$dir/Library" ] && [ -d game/Library ]; then
    rsync -a --exclude '*.lock' --exclude 'Bee/' --exclude 'ScriptAssemblies/' game/Library/ "$dir/Library/"
  fi
  rsync -a --delete --exclude Library --exclude Temp --exclude Logs --exclude obj --exclude UserSettings game/ "$dir/"
  echo "$dir"
}

build_mac() {
  rm -rf "$OUT/Moonwick.app"
  MW_OUT="$OUT" unity "$ROOT/game" OSXUniversal Mac mac || return 1
  local id=${MAC_SIGN_IDENTITY:-$(security find-identity -v -p codesigning | grep -o '"Developer ID Application: [^"]*"' | head -1 | tr -d '"')}
  [ -n "$id" ] || { echo "  [mac] no Developer ID Application identity, so the app is unsigned"; return 1; }
  MAC_SIGN_IDENTITY="$id" bash macos/release.sh "$OUT/Moonwick.app" "$OUT" ${notary[@]+"${notary[@]}"} > "$LOGS/mac-sign.log" 2>&1 \
    || { tail -20 "$LOGS/mac-sign.log"; return 1; }
  tail -2 "$LOGS/mac-sign.log" | sed 's/^/  [mac] /'
}

build_windows() {
  local p="$ROOT/build/platforms/windows/game"
  rm -rf "$OUT/Windows"
  MW_OUT="$OUT" unity "$p" Win64 Windows windows || return 1
  rm -rf "$OUT"/Windows/*DoNotShip
  rm -f "$OUT/Moonwick-Windows.zip"
  (cd "$OUT/Windows" && zip -qr -X "$OUT/Moonwick-Windows.zip" .) || return 1
}

build_linux() {
  local p="$ROOT/build/platforms/linux/game"
  rm -rf "$OUT/Linux"
  MW_OUT="$OUT" unity "$p" Linux64 Linux linux || return 1
  rm -rf "$OUT"/Linux/*DoNotShip
  # Everything under one Moonwick/ folder, owned by root, so `tar -xzf` neither spills files nor keeps this Mac's uid
  tar --uid 0 --gid 0 --uname root --gname root -s ',^\.,Moonwick,' -czf "$OUT/Moonwick-Linux.tar.gz" -C "$OUT/Linux" . || return 1
  # The AppImage, made the way .github/workflows/build.yml makes it: an AppDir in squashfs behind AppImage's type-2 runtime
  command -v mksquashfs >/dev/null || { echo "  [linux] no mksquashfs (brew install squashfs), so no AppImage"; return 1; }
  local ai="$ROOT/build/appimage"; rm -rf "$ai/AppDir" "$ai/payload.squashfs"; mkdir -p "$ai"
  cp -a "$OUT/Linux" "$ai/AppDir" && chmod +x "$ai/AppDir/Moonwick.x86_64"
  printf '%s\n' '#!/bin/sh' 'HERE="${APPDIR:-$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)}"' 'cd "$HERE" || exit 1' \
    'exec "$HERE/Moonwick.x86_64" "$@"' > "$ai/AppDir/AppRun"
  chmod +x "$ai/AppDir/AppRun"
  printf '%s\n' '[Desktop Entry]' 'Type=Application' 'Name=Moonwick' 'Comment=Climb the junk of the world. Light the moon.' \
    'Exec=Moonwick.x86_64' 'Icon=moonwick' 'Categories=Game;' 'Terminal=false' > "$ai/AppDir/moonwick.desktop"
  cp site/img/icon.png "$ai/AppDir/moonwick.png"; cp site/img/icon.png "$ai/AppDir/.DirIcon"
  [ -s "$ai/runtime-x86_64" ] || curl -fsSL -o "$ai/runtime-x86_64" \
    https://github.com/AppImage/type2-runtime/releases/download/continuous/runtime-x86_64 || return 1
  mksquashfs "$ai/AppDir" "$ai/payload.squashfs" -root-owned -noappend -no-xattrs -comp gzip -b 131072 -quiet || return 1
  cat "$ai/runtime-x86_64" "$ai/payload.squashfs" > "$OUT/Moonwick-x86_64.AppImage" && chmod +x "$OUT/Moonwick-x86_64.AppImage"
  rm -rf "$ai/AppDir" "$ai/payload.squashfs"
}

build_android() {
  local p="$ROOT/build/platforms/android/game"
  if [ ! -f "$KEYDIR/moonwick.keystore" ]; then
    echo "  [android] making the release key in $KEYDIR (back it up)"
    mkdir -p "$KEYDIR"; chmod 700 "$KEYDIR" "$(dirname "$KEYDIR")"
    (umask 077; openssl rand -base64 24 | tr -d '/+=\n' > "$KEYDIR/keystore.pass")
    "$PB/AndroidPlayer/OpenJDK/bin/keytool" -genkeypair -storetype PKCS12 -keyalg RSA -keysize 4096 -validity 12000 \
      -keystore "$KEYDIR/moonwick.keystore" -alias moonwick -dname "CN=Moonwick, O=Saltlantern" \
      -storepass:file "$KEYDIR/keystore.pass" -keypass:file "$KEYDIR/keystore.pass" > "$LOGS/keytool.log" 2>&1 || return 1
    chmod 600 "$KEYDIR/moonwick.keystore" "$KEYDIR/keystore.pass"
  fi
  rm -rf "$OUT/Android"
  # Unity writes the key's password into the Gradle files under this copy, so keep the copy private
  chmod 700 "$ROOT/build/platforms/android"
  MW_OUT="$OUT" MW_KEYSTORE="$KEYDIR/moonwick.keystore" MW_KEY_ALIAS=moonwick MW_KEYSTORE_PASS="$(cat "$KEYDIR/keystore.pass")" \
    unity "$p" Android Android android || return 1
  cp -f "$OUT/Android/Moonwick.apk" "$OUT/Moonwick-Android.apk" || return 1
}

build_ios() {
  local p="$ROOT/build/platforms/ios/game"
  rm -rf "$OUT/iOS"
  MW_OUT="$OUT" MW_TEAM="$TEAM" unity "$p" iOS Ios ios || return 1
  (cd "$OUT" && zip -qry -X Moonwick-iOS.zip iOS) || return 1   # the Xcode project, as the website links it
  # The development profile for every app id on the team, made by Xcode. Without it there is only the Xcode project.
  local profile="" f
  for f in "$HOME/Library/Developer/Xcode/UserData/Provisioning Profiles"/*.mobileprovision \
           "$HOME/Library/MobileDevice/Provisioning Profiles"/*.mobileprovision; do
    [ -f "$f" ] || continue
    if [ "$(security cms -D -i "$f" 2>/dev/null | plutil -extract Entitlements.application-identifier raw -o - - 2>/dev/null)" = "$TEAM.*" ]; then
      profile=$f; break
    fi
  done
  [ -n "$profile" ] || { echo "  [ios] no development profile for team $TEAM: open Builds/iOS in Xcode to sign it"; return 0; }
  local work="$ROOT/build/ios-archive"; rm -rf "$work"; mkdir -p "$work"
  xcodebuild -project "$OUT/iOS/Unity-iPhone.xcodeproj" -scheme Unity-iPhone -configuration Release -destination 'generic/platform=iOS' \
    -archivePath "$work/Moonwick.xcarchive" archive CODE_SIGNING_ALLOWED=NO > "$LOGS/ios-xcode.log" 2>&1 \
    || { grep -E "error:" "$LOGS/ios-xcode.log" | head -10; return 1; }
  local app; app=$(ls -d "$work"/Moonwick.xcarchive/Products/Applications/*.app | head -1)
  local identity; identity=$(security find-identity -v -p codesigning | grep -o '"Apple Development: [^"]*"' | head -1 | tr -d '"')
  cp "$profile" "$app/embedded.mobileprovision"
  security cms -D -i "$profile" > "$work/profile.plist"
  plutil -extract Entitlements xml1 -o "$work/ent.plist" "$work/profile.plist"
  plutil -replace application-identifier -string "$TEAM.com.nearbycoder.moonwick" "$work/ent.plist"
  find "$app" -depth \( -name '*.framework' -o -name '*.dylib' \) -print0 | while IFS= read -r -d '' lib; do
    codesign --force --sign "$identity" --timestamp=none "$lib"
  done
  codesign --force --sign "$identity" --entitlements "$work/ent.plist" --timestamp=none "$app"
  codesign --verify --deep --strict "$app" || return 1
  mkdir -p "$work/ipa/Payload"; cp -R "$app" "$work/ipa/Payload/"
  rm -f "$OUT/Moonwick-iOS-Development.ipa"
  (cd "$work/ipa" && zip -qry -X "$OUT/Moonwick-iOS-Development.ipa" Payload) || return 1
}

build_web() {
  local p="$ROOT/build/platforms/web/game"
  rm -rf "$OUT/Web"
  MW_OUT="$OUT" unity "$p" WebGL Web web || return 1
  rm -f "$OUT/Moonwick-Web.zip"
  (cd "$OUT/Web" && zip -qr -X "$OUT/Moonwick-Web.zip" .) || return 1
}

artifacts() {   # the downloads a target makes
  case "$1" in
    mac) echo Moonwick-Mac.dmg Moonwick-Mac.zip ;;  windows) echo Moonwick-Windows.zip ;;  linux) echo Moonwick-Linux.tar.gz Moonwick-x86_64.AppImage ;;
    android) echo Moonwick-Android.apk ;;  ios) echo Moonwick-iOS.zip Moonwick-iOS-Development.ipa ;;  web) echo Moonwick-Web.zip ;;
  esac
}

echo "Moonwick ${MW_VERSION:-(version from git)} build $MW_BUILD from $COMMIT: ${targets[*]}"
# A target that fails, or (iOS) can't sign, must not leave an older download behind under this build's name
for t in "${targets[@]}"; do for f in $(artifacts "$t"); do rm -f "$OUT/$f"; done; done
# Copy the project for each platform before any Unity starts, so nothing changes game/Library while it's copied.
for t in "${targets[@]}"; do [ "$t" = mac ] || copy "$t" >/dev/null; done
pids=()
for t in "${targets[@]}"; do
  ( set -e; t0=$SECONDS; "build_$t" && echo "  [$t] done in $((SECONDS - t0))s" || { echo "  [$t] FAILED, see build/logs/$t.log"; exit 1; } ) &
  pids+=($!)
done
fail=0
for pid in "${pids[@]}"; do wait "$pid" || fail=1; done

line() { printf '%-30s %6s MB  sha256 %s%s\n' "$1" "$(( $(stat -f %z "$OUT/$1") / 1000000 ))" "$(shasum -a 256 "$OUT/$1" | cut -c1-64)" "${2:-}"; }
{
  echo "Moonwick build $MW_BUILD from $COMMIT, $(date -u +%Y-%m-%dT%H:%MZ)"
  for t in "${targets[@]}"; do for f in $(artifacts "$t"); do
    if [ -f "$OUT/$f" ]; then line "$f"; else printf '%-30s not built (%s failed or could not sign)\n' "$f" "$t"; fi
  done; done
  older=()
  for t in mac windows linux android ios web; do
    [[ " ${targets[*]} " == *" $t "* ]] && continue
    for f in $(artifacts "$t"); do [ -f "$OUT/$f" ] && older+=("$f"); done
  done
  if [ ${#older[@]} -gt 0 ]; then
    echo "Not rebuilt this time (from an earlier run):"
    for f in "${older[@]}"; do line "$f" "  made $(date -r "$OUT/$f" +%Y-%m-%dT%H:%M)"; done
  fi
} > "$OUT/release.txt"
cat "$OUT/release.txt"
exit $fail
