#!/bin/bash
# Makes both Mac downloads, Moonwick-Mac.zip and Moonwick-Mac.dmg: signed with your Developer ID, and notarized by Apple
# only if you add notarytool's sign-in options (e.g. --keychain-profile PROFILE --keychain KEYCHAIN).
set -euo pipefail

if [[ $# -lt 2 ]]; then
  echo "Usage: MAC_SIGN_IDENTITY='Developer ID Application: …' bash macos/release.sh APP OUTPUT_DIR [notarytool options]" >&2
  exit 2
fi
: "${MAC_SIGN_IDENTITY:?Set MAC_SIGN_IDENTITY to your Developer ID Application identity}"
source_app=$1
mkdir -p "$2"
output=$(cd "$2" && pwd)
shift 2
scripts=$(cd "$(dirname "$0")" && pwd)
work=$(mktemp -d "$output/.mac-release.XXXXXXXX")
trap 'rm -rf "$work"' EXIT
app="$work/Moonwick.app"
dmg="$work/Moonwick-Mac.dmg"
zip="$work/Moonwick-Mac.zip"

notarize() {
  local file=$1 id
  shift
  xcrun notarytool submit "$file" "$@" --wait --output-format plist > "$work/result.plist"
  id=$(plutil -extract id raw -o - "$work/result.plist")
  if [[ $(plutil -extract status raw -o - "$work/result.plist") != Accepted ]]; then
    xcrun notarytool log "$id" "$@" >&2 || true
    return 1
  fi
}

ditto "$source_app" "$app"
# Unity leaves its own copyright in the Info.plist, so Get Info and About would credit Unity. Name the game instead.
plist="$app/Contents/Info.plist"
year=$(git -C "$scripts" log -1 --format=%cd --date=format:%Y 2>/dev/null || date +%Y)
version=$(plutil -extract CFBundleShortVersionString raw -o - "$plist")
plutil -replace NSHumanReadableCopyright -string "© $year Saltlantern" "$plist"
plutil -replace CFBundleGetInfoString -string "Moonwick $version, © $year Saltlantern" "$plist"
python3 "$scripts/sign_app.py" "$app" "$MAC_SIGN_IDENTITY"
if [[ $# -gt 0 ]]; then
  ditto -c -k --keepParent "$app" "$work/game.zip"
  notarize "$work/game.zip" "$@"
  xcrun stapler staple "$app"
fi
ditto -c -k --sequesterRsrc --keepParent "$app" "$zip"
uv run --script "$scripts/installer.py" "$app" "$dmg"
codesign --force --timestamp --identifier com.nearbycoder.moonwick.dmg --sign "$MAC_SIGN_IDENTITY" "$dmg"
if [[ $# -gt 0 ]]; then
  notarize "$dmg" "$@"
  xcrun stapler staple "$dmg"
  spctl --assess --type open --context context:primary-signature --verbose=2 "$dmg"
else
  echo "Signed, but not notarized. Macs will warn people the first time they open it."
fi
codesign --verify --strict "$dmg"
mv -f "$zip" "$dmg" "$output/"
echo "Mac downloads are ready in $output"
