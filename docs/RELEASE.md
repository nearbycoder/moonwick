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
more than one bot hop (one hop near a moving piece depends on its timing), a player that generated its course instead of
loading the bake, or a course or world that differs from the Mac's.

`Dev/Smoke.cs` runs when the game gets `-mw-smoke [dir]`, or finds `smoke.flag` in its save folder (phones). It waits for
the title, logs the course fingerprint (`Dev/CourseHash.cs`, taken on the first frame after loading, before any mechanic
moves; smoke.json also carries the save's `Course.Fingerprint`) and load time, runs the bot over hops 0-60 and three hops early in
every later zone, photographs the title, harbour, carnival and moon, and writes `smoke.json`, `course.txt` (every stop and
piece at full precision) and `world.txt` (every spawned piece, beacon and ember with its pose at full precision).
`tools/smoke.sh` collects them in `build/smoke/<platform>/` and compares each course and world with the Mac's. The Mac runs are the signed app from `Moonwick-Mac.zip`, hardened runtime and all. The simulator's console goes to
`build/smoke/ios/log.txt`, the emulator's logcat to `build/smoke/android/log.txt`; the emulator draws in software, so its
run took 20-30 minutes while players generated the course, about 6 with the bake (`MW_SMOKE_WAIT`, default 2400 s). A freshly booted emulator sometimes closes the game a second after launch (ActivityManager's side of it goes to `am.txt`); if it's gone after half a minute, smoke.sh starts it once more. Windows and Linux can't run on this Mac, so `static` checks
their executables and archives instead.

The fingerprint has two parts: `exact` hashes the raw float bits (rotations as quaternions: `eulerAngles` is a native conversion whose last bits differ on Android even when the rotation is the same), `cm` hashes positions rounded to centimetres. If `cm`
ever differs between platforms, the course itself is different and players on that platform would climb an untested
course. smoke.json also has `course_source` (`baked` on every player) and the world print (below).

### The baked course

Players don't generate the course. The editor does, and `World/CourseBake.cs` writes what came out to
`game/Assets/Resources/course.bytes` (about 680 KB): every piece that survived, with its model, zone, pose and model tilt
to the bit, how its mechanic was set up and in what order the pieces were started, and every stop, beacon, ember, catch
route and stepping stone. A player rebuilds exactly that, with no probes and no decisions, so every platform plays the
climb the editor generated and the bot tested. It's also much quicker: about 0.1-0.2 s instead of 2-4 s.

- **Every player build re-bakes.** `Builder` calls `CourseBaker.ForBuild()` first: it generates the course from the seed
  (outside play mode, in a scratch scene), writes the bake, rebuilds a second course from those bytes the way a player
  does, and stops the build unless the two agree on `Course.Fingerprint`, the world print (to the bit) and CourseHash
  (every stop and piece, to the bit). A build that skips Builder (Unity's own Build window) stops too, unless
  **Moonwick > Bake course** ran just before. With `MW_BAKE_STRICT=1`, or `CI` set, a fresh bake that differs from the
  committed one also stops the build: a machine whose editor generates differently (another OS) can't ship a climb
  nobody tested. Bake and run the bot on the Mac, and commit `course.bytes`.
- **The editor generates live**, for working on the generator, and logs `MW BAKE matches the live course` or
  `MW BAKE STALE` after each build. `MW.Course.UseBakeInEditor = true` (kept for the editor session) loads the bake in
  play mode instead, the way players do; `-mw-live` makes a player generate (for comparing). Gauntlet checks the bake is
  the course in play.
- **After changing the generator, the kits or assist.txt**, re-bake (the menu item, or
  `./u.sh eval 'return MW.EditorTools.CourseBaker.Bake();'` outside play mode) and commit `course.bytes` with the change.
- **The world print** (`MW WORLD` in the log) is FNV-1a over every zone root's children in order: name, local position,
  rotation and scale, and for a piece its model tilt, id, stop, mechanic and collider count, rounded to the millimetre
  (rotations to 1e-4) and again over the raw bits (`exact`). When the generator finishes, every piece's rotations are set
  again until they read back as set, because Unity normalises a rotation on every set and twice isn't always the same bit.
- Primitive colliders (beacons, embers, stand-in shapes) are now removed at once (`DestroyImmediate`), and so are the
  pieces the generator rejects, so nothing left over can be hit by a later probe. That changed the course from `60a5d3f1`
  (1612 stops) to `7aa2da63` (1623), and assist.txt was regenerated for it.

### What the check found after the bake (December 2026, iter/bake rebased on main's polish merge)

Every player loads `course.bytes` and builds the same world to the bit: world print `14bfd96c7e9aff13` (mm) /
`a5fe560f278ff5f7` (exact), `Course.Fingerprint` `7aa2da63` (1623 stops), 2162 pieces, 90 beacons, 154 embers, 64 stepping
stones, CourseHash `56f0550cecbfa73e` (cm `b798abba75273d02`).

| Player | Backend | Course | World (exact) | CourseHash exact | Course build | Smoke load | Bot |
|---|---|---|---|---|---|---|---|
| Editor (live) | Mono | generated | `a5fe560f278ff5f7` | `56f0550cecbfa73e` | 3.6-4.7 s | | 1609-1610/1622 full climb (99.2-99.3%) |
| Editor (bake) | Mono | baked | `a5fe560f278ff5f7` | `56f0550cecbfa73e` | 0.2 s | | |
| Mac arm64 | Mono | baked | `a5fe560f278ff5f7` | `56f0550cecbfa73e` | 0.2 s | 0.69 s (was 3.7 s) | 93/93 smoke, 120/120 hops 0-120 |
| Mac arm64 | IL2CPP | baked | `a5fe560f278ff5f7` | `56f0550cecbfa73e` | 0.1 s | 0.5 s (was 2.0 s) | 93/93 smoke, 120/120 hops 0-120 |
| iOS simulator (arm64) | IL2CPP | baked | `a5fe560f278ff5f7` | `56f0550cecbfa73e` | 0.6 s | 4.95 s | 93/93 smoke (the 3 URP errors below) |
| Android emulator (arm64) | IL2CPP | baked | `a5fe560f278ff5f7` | `56f0550cecbfa73e` | 0.6 s | 1.31 s | 93/93 smoke, 0 errors |
| Mac arm64, `-mw-live` | IL2CPP | generated | `a236654692307307` (`f0c6d0a4`, 1534 stops) | `981247ce298a6b19` | 1.9 s | | 92-93/93 |

All four players' `world.txt` and `course.txt` are byte-identical. Android's course.txt (before the rebase) first differed only in the Euler angles of 170 pieces, in the last digit
(`34.9990273` against `34.9990311`): `Transform.eulerAngles` is a native atan2/asin conversion and Android's libm rounds
differently, while the rotations themselves are the same to the bit. CourseHash now hashes and lists rotations as
quaternions. Generating live on IL2CPP still builds another climb (the last row), which is why players load the bake.

### What the check found before the bake (December 2026, build 34 from main's atmosphere merge): the course was NOT the same everywhere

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

So phones (and anything else on IL2CPP) got a course that nobody had tested, and Windows and Linux (Mono, but with
Microsoft's and glibc's maths libraries) may as well; they can't run here to check. Breaking ties more carefully would
only make the splits rarer. The fix was the bake ("The baked course", above); Windows and Linux load it too.

`Builder.MacIl2cpp` (into Builds/Mac-IL2CPP) is the quickest way to check a fix: it reproduces the phone backend on this
Mac and smoke-tests headless in about 20 seconds (the IL2CPP build itself takes about 12 minutes).

## Needs you

- **Notarizing the Mac download** sends it to Apple: only with an explicit yes for each release. Then
  `tools/release_build.sh mac --notarize <profile> --keychain <keychain>` (see the playbook for the throwaway keychain).
- **TestFlight / App Store**: create the app record for `com.nearbycoder.moonwick` in App Store Connect, then archive
  `Builds/iOS` with an App Store Connect API key or a signed-in Xcode (`-allowProvisioningUpdates`), which also registers
  the bundle id. The playbook's `xcodebuild … archive` and `-exportArchive` steps apply unchanged.
- **Google Play**, if wanted: Play App Signing with the Moonwick key as the upload key.
