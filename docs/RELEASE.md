# Releasing Moonwick

How the downloads are built, checked and signed on a Mac, with the soundtrack and a signed Mac app. The file names are the
ones the website links to (README, "Release a version"); `.github/workflows/build.yml` makes the unsigned ones on GitHub.
docs/PLAYBOOK.md has the longer story of how the earlier game shipped.

## Build everything

```sh
tools/release_build.sh                      # all five platforms, in parallel, into Builds/
tools/release_build.sh mac android          # just some
```

| File in Builds/ | What | Signed with |
|---|---|---|
| `Moonwick-Mac.dmg`, `Moonwick-Mac.zip` | Universal (arm64 + x86_64), Mono | Developer ID Application, hardened runtime. **Not notarized** unless you pass `--notarize PROFILE` |
| `Moonwick-Windows.zip` | x86-64, Mono; the files sit at the zip's root (Explorer's Extract All makes the folder) | not signed |
| `Moonwick-Linux.tar.gz` | x86-64, Mono, in one `Moonwick/` folder | not signed |
| `Moonwick-x86_64.AppImage` | the same as one runnable file, made as `.github/workflows/build.yml` makes it (needs `brew install squashfs`) | not signed |
| `Moonwick-Android.apk` | arm64, IL2CPP, Android 7.1+ | the Moonwick release key |
| `Moonwick-iOS-Development.ipa` | iPhone and iPad, IL2CPP | the team's development profile (installs on its registered devices) |
| `iOS/`, `Moonwick-iOS.zip` | the Xcode project, and the same zipped for the website's download | for TestFlight and the App Store |
| `release.txt` | commit, build number, sizes, SHA-256 of what this run built; older files left in Builds/ are listed apart, with their dates | |

- The Mac app builds in `game/`. Every other platform builds in its own copy, `build/platforms/<target>/game`, so the Unity
  instances don't fight over `Library/`. Logs are in `build/logs/`.
- The soundtrack (`game/Assets/Score`) is gitignored. Copy it in before building, or the builds get the synthesized fallback.
- **Versions** come from git (`ProjectSetup.Version`): a tag `v1.2` plus 5 commits makes 1.2.5; before the first tag it is
  0.9.<commits>. The build number (Android versionCode, iOS and macOS build) is the commit count. `MW_VERSION` and
  `MW_BUILD` override them. The builder puts neutral values back afterwards, so ProjectSettings doesn't change.
- **Identity**: product Moonwick, company Saltlantern, bundle id `com.nearbycoder.moonwick` on every platform. Unity's
  Windows player keeps the engine's version information, so after a Windows build `Editor/WinVersion.cs` writes
  Moonwick's own into `Moonwick.exe` (product, company, description, copyright, version and build number), which is
  what Explorer's Properties and Task Manager show. It's plain C#, so CI stamps it too; `tools/smoke.sh static` checks it.

## Keys

- **Android**: `~/.moonwick/android/moonwick.keystore`, alias `moonwick`, password in `keystore.pass` beside it (both 0600).
  The first `release_build.sh` made it. **Back it up**: Android only installs an update signed with the same key.
  The script hands the password to Unity in `MW_KEYSTORE_PASS` (environment, not arguments), and Unity copies it into
  the Gradle files under `build/platforms/android`, which the script keeps private (0700). Don't sync or share `build/`.
- **Mac**: the first "Developer ID Application" identity in your keychains (`security find-identity`), or
  `MAC_SIGN_IDENTITY`. `macos/release.sh` also writes Moonwick's copyright over Unity's in the Info.plist before signing.
- **iOS**: team `4F2YLTHL8T` (`MW_TEAM`), development profile "iOS Team Provisioning Profile: *".

## Smoke test and determinism

```sh
tools/smoke.sh                  # mac, mac-x64 (Rosetta), ios (simulator), android (emulator), static
tools/smoke.sh mac static       # just some
```

It exits 1 when anything fails: a static check, a build, a timeout, a player that logged an exception or error or missed
more than one bot hop (one hop near a moving piece depends on its timing), or a course that differs from the Mac's. Until
the course is baked (below), `ios` and `android` fail on that last point.

`Dev/Smoke.cs` runs when the game gets `-mw-smoke [dir]`, or finds `smoke.flag` in its save folder (phones). It waits for
the title, logs the course fingerprint (`Dev/CourseHash.cs`, taken on the first frame after loading, before any mechanic
moves; smoke.json also carries the save's `Course.Fingerprint`) and load time, runs the bot over hops 0-60 and three hops early in
every later zone, photographs the title, harbour, carnival and moon, and writes `smoke.json` and `course.txt` (every stop and
piece at full precision). `tools/smoke.sh` collects them in `build/smoke/<platform>/` and diffs each course against the
Mac's. The Mac runs are the signed app from `Moonwick-Mac.zip`, hardened runtime and all. The simulator's console goes to
`build/smoke/ios/log.txt`, the emulator's logcat to `build/smoke/android/log.txt`; the emulator draws in software, so its
run takes 20-30 minutes (`MW_SMOKE_WAIT`, default 2400 s). Windows and Linux can't run on this Mac, so `static` checks
their executables and archives instead.

The fingerprint has two parts: `exact` hashes the raw float bits, `cm` hashes positions rounded to centimetres. If `cm`
ever differs between platforms, the course itself is different and players on that platform would climb an untested
course. The fallback then is to build the course once in the editor, serialise nodes, pieces and transforms to
`Resources/course.bytes`, and load that in players instead of generating it.

### What the check found (December 2026, build 34 from main's atmosphere merge): the course is NOT the same everywhere

| Player | Backend | Hops | Pieces | Beacons / embers | `Course.Fingerprint` | Fingerprint (cm) | Bot (93 hops) | Errors |
|---|---|---|---|---|---|---|---|---|
| Mac arm64 | Mono | 1598 | 2012 | 97 / 154 | `652e4c0e` | `0be4831a126d25c2` | 93/93 | 0 |
| Mac x86_64 (Rosetta) | Mono | 1598 | 2012 | 97 / 154 | `652e4c0e` | `0be4831a126d25c2` | 93/93 | 0 |
| iOS simulator (arm64) | IL2CPP | 1759 | 2233 | 104 / 164 | `228812fb` | `685f53ddd28e856e` | 92/93 | 3, see below |
| Android emulator (arm64) | IL2CPP | 1697 | 2170 | 99 / 162 | `2bff027c` | `e71fb53e06d56ca6` | 93/93 | 0 |
| Mac arm64 (diagnostic, build 9, older hash) | IL2CPP | 1665 | 2110 | 97 / 158 | | differs | 91/93 | 0 |

The bot's 91-93 moves between runs on the same player: a hop or two near moving pieces depend on their timing. The iOS
simulator logs three errors once, on its first frame, while URP sets up its render graph ("RenderPass: Attachment 0 was
created with 1 samples but 4 samples were requested", then two "Not inside a Renderpass"); nothing of the game has drawn
yet, and nothing looks wrong after. Check on a device before reading more into it.

The two Mono runs build the same course: the same stops and pieces, with 55 of 3862 course.txt lines off by at most 2e-6 m (so
their bit-exact hashes differ, their centimetre hashes don't). Every IL2CPP player builds a different one, and they differ
from each other too. They split at the very first stop: on the lighthouse, every probe spot in the column facing the
first heading scores exactly the same in `PickDepart` (`Best` keeps the first strictly better score), and noise of
about 1e-7 m in the PhysX hit points decides between them. Mac Mono picks z = -0.675, Mac IL2CPP z = 0.256, iOS
z = -0.210, Android z = 0.256, and everything after follows. Turning off fused multiply-adds in IL2CPP's C++
(`MW_IL2CPP_ARGS=--compiler-flags=-ffp-contract=off`) gives a bit-identical course to the plain IL2CPP build, so the noise
is in the engine's native code (physics, bounds, libm), not in how C# is compiled. No build setting fixes it.

A second, smaller cause showed up on Android. `GameObject.CreatePrimitive` gives every beacon, ember and round piece a
collider, which the code removes with `Destroy`, and `Destroy` only acts at the end of the frame. Until then the course
builder's probes can hit those colliders. Build 15's Android player had lost `SphereCollider` to IL2CPP's engine-code
stripping (fixed by `game/Assets/link.xml`), so those spheres never had colliders, and it built a different course (1645
hops) from build 18's (1542 hops) on the same platform. `DestroyImmediate`, or turning the collider off before the course
is probed, would take them out of the picture; that changes the course everywhere, so it belongs with the bake.

So phones (and anything else on IL2CPP) get a course that nobody has tested, and Windows and Linux (Mono, but with
Microsoft's and glibc's maths libraries) may as well; they can't run here to check. Breaking ties more carefully would
only make the splits rarer. The fix is the fallback above: bake the course once in the editor and load it everywhere.

`Builder.MacIl2cpp` (into Builds/Mac-IL2CPP) is the quickest way to check a fix: it reproduces the phone backend on this
Mac and smoke-tests headless in about 20 seconds (the IL2CPP build itself takes about 12 minutes).

## Needs you

- **Notarizing the Mac download** sends it to Apple: only with an explicit yes for each release. Then
  `tools/release_build.sh mac --notarize <profile> --keychain <keychain>` (see the playbook for the throwaway keychain).
- **TestFlight / App Store**: create the app record for `com.nearbycoder.moonwick` in App Store Connect, then archive
  `Builds/iOS` with an App Store Connect API key or a signed-in Xcode (`-allowProvisioningUpdates`), which also registers
  the bundle id. The playbook's `xcodebuild … archive` and `-exportArchive` steps apply unchanged.
- **Google Play**, if wanted: Play App Signing with the Moonwick key as the upload key.
