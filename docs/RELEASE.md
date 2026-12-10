# Releasing Moonwick

How the downloads are built, checked and signed. docs/PLAYBOOK.md has the longer story of how the earlier game shipped.

## Build everything

```sh
tools/release_build.sh                      # all five platforms, in parallel, into Builds/
tools/release_build.sh mac android          # just some
```

| File in Builds/ | What | Signed with |
|---|---|---|
| `Moonwick-Mac.dmg`, `Moonwick-Mac.zip` | Universal (arm64 + x86_64), Mono | Developer ID Application, hardened runtime. **Not notarized** unless you pass `--notarize PROFILE` |
| `Moonwick-Windows.zip` | x86-64, Mono | not signed |
| `Moonwick-Linux.tar.gz` | x86-64, Mono | not signed |
| `Moonwick-Android.apk` | arm64, IL2CPP, Android 7.1+ | the Moonwick release key |
| `Moonwick-iOS-Development.ipa` | iPhone and iPad, IL2CPP | the team's development profile (installs on its registered devices) |
| `iOS/` | the Xcode project | for TestFlight and the App Store |
| `release.txt` | commit, build number, sizes, SHA-256 | |

- The Mac app builds in `game/`. Every other platform builds in its own copy, `build/platforms/<target>/game`, so the Unity
  instances don't fight over `Library/`. Logs are in `build/logs/`.
- The soundtrack (`game/Assets/Score`) is gitignored. Copy it in before building, or the builds get the synthesized fallback.
- **Versions** come from git (`ProjectSetup.Version`): a tag `v1.2` plus 5 commits makes 1.2.5; before the first tag it is
  0.9.<commits>. The build number (Android versionCode, iOS and macOS build) is the commit count. `MW_VERSION` and
  `MW_BUILD` override them. The builder puts neutral values back afterwards, so ProjectSettings doesn't change.
- **Identity**: product Moonwick, company Saltlantern, bundle id `com.nearbycoder.moonwick` on every platform.

## Keys

- **Android**: `~/.moonwick/android/moonwick.keystore`, alias `moonwick`, password in `keystore.pass` beside it (both 0600).
  The first `release_build.sh` made it. **Back it up**: Android only installs an update signed with the same key.
- **Mac**: the first "Developer ID Application" identity in the login keychain, or `MAC_SIGN_IDENTITY`.
- **iOS**: team `4F2YLTHL8T` (`MW_TEAM`), development profile "iOS Team Provisioning Profile: *".

## Smoke test and determinism

```sh
tools/smoke.sh                  # mac, mac-x64 (Rosetta), ios (simulator), android (emulator), static
```

`Dev/Smoke.cs` runs when the game gets `-mw-smoke [dir]`, or finds `smoke.flag` in its save folder (phones). It waits for
the title, logs the course fingerprint (`Dev/CourseHash.cs`, taken on the first frame after loading, before any mechanic
moves; smoke.json also carries the save's `Course.Fingerprint`) and load time, runs the bot over hops 0-60 and three hops in
each zone, photographs the title, harbour, carnival and moon, and writes `smoke.json` and `course.txt` (every stop and
piece at full precision). `tools/smoke.sh` collects them in `build/smoke/<platform>/` and diffs each course against the
Mac's. Windows and Linux can't run on this Mac, so `static` checks their executables and archives instead.

The fingerprint has two parts: `exact` hashes the raw float bits, `cm` hashes positions rounded to centimetres. If `cm`
ever differs between platforms, the course itself is different and players on that platform would climb an untested
course. The fallback then is to build the course once in the editor, serialise nodes, pieces and transforms to
`Resources/course.bytes`, and load that in players instead of generating it.

### What the check found (December 2026): the course is NOT the same on every platform

| Player | Backend | Hops | Pieces | Beacons / embers | `Course.Fingerprint` | Fingerprint (cm) | Bot (93 hops) |
|---|---|---|---|---|---|---|---|
| Mac arm64 | Mono | 1666 | 2090 | 97 / 162 | `f2857c56` | `99fc0361af518054` | 93/93 |
| Mac x86_64 (Rosetta) | Mono | 1666 | 2090 | 97 / 162 | `f2857c56` | `99fc0361af518054` | 92/93 |
| Mac arm64 (diagnostic, build 9) | IL2CPP | 1665 | 2110 | | | differs | 91/93 |
| iOS simulator (arm64) | IL2CPP | 1675 | 2070 | 97 / 162 | `5c91e59d` | `d1479d18a55d9a1b` | 92/93 |
| Android emulator (arm64) | IL2CPP | 1645 | 2069 | 98 / 158 | | differs | every range it reached passed |

The bot's 92 vs 93 moves between runs on the same player: one hop near a moving piece depends on its timing. The
Android emulator renders in software, so it builds the course in about six minutes and had not finished the photographs
after 20 (`MW_SMOKE_WAIT` raises the wait); its course.txt was written and is what is compared here.

The two Mono runs build the same course: the same stops and pieces, with 43 of 4016 positions off by at most 2e-6 m (so
their bit-exact hashes differ, their centimetre hashes don't). Every IL2CPP player builds a different one, and they differ
from each other too. They split at the very first stop: on the lighthouse, every probe spot in the column facing the
first heading scores exactly the same in `PickDepart` (`Best` keeps the first strictly better score), and noise of
about 1e-7 m in the PhysX hit points decides between them. Mac Mono picks z = -0.675, Mac IL2CPP z = 0.256, iOS
z = -0.210, Android z = 0.256, and everything after follows. Turning off fused multiply-adds in IL2CPP's C++
(`MW_IL2CPP_ARGS=--compiler-flags=-ffp-contract=off`) gives a bit-identical course to the plain IL2CPP build, so the noise
is in the engine's native code (physics, bounds, libm), not in how C# is compiled. No build setting fixes it.

So phones (and anything else on IL2CPP) get a course that nobody has tested, and Windows and Linux (Mono, but with
Microsoft's and glibc's maths libraries) may as well; they can't run here to check. Breaking ties more carefully would
only make the splits rarer. The fix is the fallback above: bake the course once in the editor and load it everywhere.

`Builder.MacIl2cpp` (into Builds/Mac-IL2CPP) is the quickest way to check a fix: it reproduces the phone backend on this
Mac and smoke-tests headless in about 40 seconds.

## Needs you

- **Notarizing the Mac download** sends it to Apple: only with an explicit yes for each release. Then
  `tools/release_build.sh mac --notarize <profile> --keychain <keychain>` (see the playbook for the throwaway keychain).
- **TestFlight / App Store**: create the app record for `com.nearbycoder.moonwick` in App Store Connect, then archive
  `Builds/iOS` with an App Store Connect API key or a signed-in Xcode (`-allowProvisioningUpdates`), which also registers
  the bundle id. The playbook's `xcodebuild … archive` and `-exportArchive` steps apply unchanged.
- **Google Play**, if wanted: Play App Signing with the Moonwick key as the upload key.
