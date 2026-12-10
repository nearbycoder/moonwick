<!-- How the earlier game (Legal Tenderizer, /Users/nearby/.t3/projects/shred-a-trillion) was built and shipped. Reference for Moonwick's release. -->

# Legal Tenderizer build playbook (from thread 3e3f2810, runs 1–18)

**Sources.** I read the T3 thread and the local transcripts: the Claude session `~/.claude/projects/-Users-nearby--t3-projects-shred-a-trillion/eadf209c-….jsonl` and the Codex rollouts in `~/.codex/sessions/2026/12/0{4,5}`. I also read the repo at `/Users/nearby/.t3/projects/shred-a-trillion` and the project memory in `~/.claude/projects/-Users-nearby--t3-projects-shred-a-trillion/memory/*.md`. Anything marked **[inferred]** is my reading, not something the thread shows directly. I changed nothing.

`$S` below is the old session scratchpad, `/private/tmp/claude-501/-Users-nearby--t3-projects-shred-a-trillion/eadf209c-…/scratchpad`. The helper scripts in `$S/t/` were never committed, so copy them out of the transcript if you want them.

---

## 0. What you asked for, in order

1. **Run 1:** clone "Shred a Billion" (YouTube MSifpGAkb1Y) in Unity and Blender, with a unique name, single player only, AAA-looking models, and keep going until it plays the same.
2. **Run 2:** go through the whole game and fix the bugs and UI problems. Add Xbox controller support for everything and touch for the web build. Copy the polish from the beets ("Quadrillion Beets") thread: GitHub page, open source, a trailer. Use the ElevenLabs key from that thread for voices, sound effects and music, and hold the trailer until everything is polished.
   - **Steering message during run 2:** before making any of that, polish every Blender asset and rename the game because the name felt bland. Cold Hard Confetti became Legal Tenderizer.
3. **12-05, 01:55:**
   - "Need to optimize better for mobile on my iPhone duo the frame rate drops down a lot."
   - Build an optimized iOS version for iPhone, the Duo and iPad, with controller support, and send a TestFlight invite.
4. "Yes please": approval to notarize the Mac download with your Apple sign-in.
5. **Codex, run 9:** "For finishing up the test flight use open code browse, the developer apple site should be logged in."
6. **Codex, run 11:**
   - Prepare everything needed to submit to the App Store for free.
   - Get screenshots for all the required devices.
   - Answered Apple's ElevenLabs question: "Yes, I have the distribution rights."
7. **Codex, run 12:**
   - The top-right HUD keeps folding and unfolding while you feed the shredder.
   - Not every menu is reachable with a controller; you couldn't move to the side and pick a submenu.
8. **Run 13:** "Some of the menus for upgrades are overflowing a bit."
9. **Run 14, interrupted:** upload to TestFlight and swap build 5 in for build 2 so build 5 is the one App Review sees.
10. **Codex, run 15:** Apple's "Guideline 2.1 – Information Needed" rejection, plus a screen recording from your phone.
11. **Codex, run 16:** post an X thread in the "Sam Lear vein" used for beets, with the video and all links, using OpenCode Browse.
12. **Run 17 (12-08):** "add an Android APK download to the marketing site as well as the GitHub."
    - Run 18 had no new message. It was started by a finished background build.
    - The DroidDeck commit `7a6ad48` (12-07 23:21) was made outside every run of this thread **[inferred: another session]**.

---

## 1. Driving Unity without a window

**Tools and versions**
- Unity **6000.3.29f1**, installed at `/Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity`.
- URP 17.3 with Forward+, and the Input System package.
- The project lives in `game/`, not `assets/`, to avoid a case clash on macOS.
- **Unity CLI** is `/opt/homebrew/bin/unity` (version 1.3.0 now).
  - Its guide is `unity skill show`, plus `unity skill show --path references/integration-advanced.md`.
  - Search commands with `unity commands --grep X`; don't grep the help text.
  - Check the licence with `unity license --json`.

**Starting the resident batch-mode editor.** Install the Pipeline package once (`com.unity.pipeline` 1.0.1 ends up in `manifest.json`):
```sh
unity pipeline install --project-path $PWD/game
```
Then boot the editor with `editor.sh`, started as a background task:
```sh
#!/bin/zsh
cd "${0:A:h}"
exec /Applications/Unity/Hub/Editor/6000.3.29f1/Unity.app/Contents/MacOS/Unity -batchmode -projectPath "$PWD/game" -logFile "$PWD/game/Logs/editor.log"
```
Leave out `-quit` so the editor stays resident. Then wait for it:
```sh
unity status --until-ready --timeout 560 --project-path $PWD/game --format json
```
It rendered on the GPU (Metal, M5 Max) even in batch mode.

**The `u.sh` wrapper.** Set `UNITY_PROJECT_PATH=…/game` first.

| Subcommand | What it runs |
|---|---|
| `eval '<C#>' [timeout]` | `unity command script eval "<C#>" --timeout 120`. Each round trip takes about 200–600 ms with no recompile. |
| `play [secs]` | `unity command editor set_auto_tick; unity command editor.playmode start`, then `unity status --until-ready` |
| `stop` | `unity command editor.playmode stop` |
| `recompile` | `unity recompile $UNITY_PROJECT_PATH`, which reports compile errors |
| `errors` | `grep -nE "error CS\|Shader error\|Exception\|NullRef" Logs/editor.log` |
| `mark` / `since N` | Logs only the new lines in `editor.log` |

**Screenshots**
- In play mode: `./u.sh eval 'return CHC.Shot.Take("/path.png");'`. `Shot.cs` renders the main camera to a RenderTexture at 2× and downsamples.
- `shots.sh out.png "x,y,z|pitch,yaw" …` moves the camera to each pose and tiles the captures with `ffmpeg hstack/vstack`.
- `snap.sh out.png '<C# snippet>;;<wait secs>' …` runs gameplay snippets (e.g. `In.bFire=true`) and tiles the captures.

**Rebuilding the scene.** Run `CHC.EditorTools.SceneBuilder.BuildGame()` through eval; it is `LT.EditorTools…` after the rename. The menu item is **Legal Tenderizer > Build Game Scene**. The whole scene is generated from code, so hand edits are lost. Related one-offs:
- `ProjectSetup.Run()` sets URP, linear colour and player settings.
- `Palette.Build()` maps Blender material names to Unity materials. Run `pal.sh` first to regenerate `game/Assets/Art/palette.json` from the `PALETTE` dict in the Blender library.

**One-off command-line builds.** These replaced the resident editor once it died.
```sh
$U -batchmode -quit -projectPath "$PWD/game" -executeMethod LT.EditorTools.Builder.Cli -logFile $L >/dev/null 2>&1 </dev/null
grep -aE "LT BUILD|error CS|Shader error|Exception:" $L
```
`Builder.Cli` runs `BuildGame()`, builds the Mac app and exits 0 or 1. It was wrapped as `$S/t/build.sh [Method]`.

> **Gotcha:** keep `</dev/null` on the command. A stray `cat` once sat waiting for input and blocked a build.

**Building other targets.** Web, iOS and Android builds ran from **rsync'd copies** of the project, so they didn't fight the Mac build over `Library/`:
```sh
rsync -a --delete --exclude Library --exclude Temp --exclude Logs --exclude obj --exclude UserSettings game/ $S/webp/game/
```

---

## 2. Blender (`/opt/homebrew/bin/blender`, Blender 5.x)

- Every model is a Python script: `art/blender/*.py`. The shared library was `chc.py` and is now `common.py`. It holds the palette, bevel and blob helpers, vertex AO baking, `export()` to FBX with Unity axes into `game/Assets/Art/Models`, and `preview()` (EEVEE).
- Build a model:
  ```sh
  blender -b --factory-startup -P art/blender/vault.py 2>&1 | grep -E "EXPORTED|Error|Traceback"
  ```
- Environment variables:
  - `ONLY=FloorLobby,Stair` rebuilds only those parts.
  - `CHC_PREVIEW=$S/env` writes preview PNGs.
  - `VIEW=…` makes `gus.py` render previews.
- **Checking renders:** previews were tiled with `ffmpeg -filter_complex hstack` and looked at with Read. The models were then photographed in Unity's own renderer with `"$GAME" -batchmode -lt-models <dir>` (the album mode). Portraits go to `game/Assets/Resources/Portraits`.
- **Polishing in parallel (run 2):** three `delegate_task` helpers (characters, props and tools, the vault) on the default provider. Each worked on separate files and none touched Unity.
- **Other generated art:**
  - Bill atlas: `art/textures/bill_atlas.py` writes SVG/HTML, and `render_html.sh` screenshots it with headless Google Chrome (`--headless=new --screenshot`).
  - Surfaces: `uv run art/textures/surfaces.py`.
  - UI: `uv run --with pillow --with resvg-py art/ui/*.py`.

---

## 3. Audio

**Where the ElevenLabs key lives.** It is a T3 secret file you entered through `request_secret` in the beets thread: `/Users/nearby/.t3/userdata/secrets/files/a2a70c85…`. It was passed only at the command line:
```sh
ELEVENLABS_API_KEY="$(cat /Users/nearby/.t3/userdata/secrets/files/<id>)" python3 art/trailer/voice.py
```

**Key limits**
- No `user_read`, no `models_read`, and **no voice design**. The characters were cast from premade voices and then processed in `voices.py mix`:
  - Nickel: pitched up and high-passed.
  - Gus: brass-horn formant.
  - Tannoy: two chimes and a tinny speaker.
- TTS, sound generation and music all work.

**Scripts in `art/audio/`**

| Script | Command | What it does |
|---|---|---|
| `voices.py` | `uv run python art/audio/voices.py check` | Checks that every line still matches the game code |
| | `ELEVENLABS_API_KEY=… uv run python art/audio/voices.py record` | Records missing lines (`eleven_v3`, `/v1/text-to-speech/{voice}`); takes go to `build/voice` |
| | `uv run --python 3.12 --with librosa --with soundfile --with scipy --with mlx-whisper python art/audio/voices.py mix` | Picks the best take with Whisper and writes `game/Assets/Resources/Voice/<hash>` |
| `lines.py` | | Every spoken line. Clips are looked up by an FNV hash of the text, which is also in `Voice.Id()` |
| `sfx.py` | `ELEVENLABS_API_KEY=… uv run --with numpy --with librosa --with soundfile --with scipy python art/audio/sfx.py [names]` | Sound effects via `/v1/sound-generation`, `eleven_text_to_sound_v2`, with a loop flag |
| `score.py` | `… score.py record vault temple` | `/v1/music`, `music_v2_5` with a composition plan; takes go to `build/score` |
| | `… score.py loop` | Cuts seamless loops into `game/Assets/Score/Resources/Score/` (118 MB, **gitignored**) |
| `music.py`, `kit.py` | `uv run --with numpy --with scipy --with soundfile python art/audio/music.py` | The **non-ElevenLabs fallback**: synthesized heist jazz and effects from run 1. The game plays these when `Score/` is missing, for example in CI builds. |

---

## 4. Logo, icon and key art

- Made with **Codex's built-in ImageGen**, through `mcp__t3-code__delegate_task`:
  ```json
  {"role":"design","mode":"async","target":{"providerInstanceId":"codex","model":"gpt-6.2-sol","options":{"reasoningEffort":"medium"}}}
  ```
  The task text began: "Use your imagegen skill (built-in image generation)… start no subagents." It passed **in-game renders as reference images**: Gus's face and Nickel, exported to the scratchpad.
- No API key. Codex's own account was used, and images landed in `~/.codex/generated_images/…`.
- Results:
  - `logo_a` (chosen), `logo_b`, `icon.png` (1024², opaque) and `keyart.png` (1664×936).
  - All saved in `art/logo/`.
  - Re-commissioned once, because the first icon and key art showed the old Gus.
- `art/ui/appicon.py` makes the rounded tile.

---

## 5. Trailer pipeline (`art/trailer/`)

1. **Voices:**
   ```sh
   ELEVENLABS_API_KEY=… python3 art/trailer/voice.py [05 12]
   uv run --python 3.12 --with librosa --with mlx-whisper python art/trailer/judge.py build/trailer/takes
   ```
   `voice.py` records several takes per line using `/with-timestamps`; `judge.py` checks words, pitch movement and loudness.
2. **Music:** `ELEVENLABS_API_KEY=… python3 art/trailer/music.py 1 2 3 4`, one part per act. The edit was locked to its beats: 120 bpm, with the drop at 26.05 s.
3. **Impacts:** `ELEVENLABS_API_KEY=… python3 art/trailer/sfx.py`.
4. **Mouth movement:** `uv run art/trailer/lips.py` measures line loudness at 60 Hz so the characters' mouths follow while filming.
5. **Filming in the built game:**
   ```sh
   "$APP/Contents/MacOS/"* -batchmode -lt-film build/trailer/film [-only S01,S02] [-draft] -logFile film.log
   ```
   Shots are defined in `game/Assets/Scripts/Dev/Film.Shots.cs`: 1440p with real motion blur, logging the game's sounds for the mix. 30 draft shots film in about 25 s.
6. **Edit and mix:**
   ```sh
   uv run art/trailer/edit.py [draft]
   uv run art/trailer/mix.py [draft]
   ```
   The result is `build/trailer/trailer.mp4`.
7. **Encoding for the web:**
   ```sh
   X="-c:v libx264 -preset slow -profile:v high -pix_fmt yuv420p -g 60 -tune film"
   ffmpeg … -vf scale=1920:1080:flags=lanczos $=X -b:v 8200k -maxrate 14M -bufsize 20M -pass 1/2 -c:a aac -b:a 256k -movflags +faststart trailer.mp4
   ffmpeg … $=X -crf 17 … trailer-1440p.mp4
   ```
   Uploaded to a separate **`trailer` release**, which `site.yml` downloads. The site also has `site/media/trailer.vtt` captions.

---

## 6. Bot playtesting and EconomySim

- **EconomySim** is `game/Assets/Editor/EconomySim.cs`.
  - `Design()` turns per-upgrade target time windows, written in `Content.cs`, into prices and XP saved in `Resources/balance.json`.
  - `Run(skill, verbose)` is a greedy simulated player.
  - Run it with `./u.sh eval 'return CHC.EditorTools.EconomySim.Design()+EconomySim.Run(0.6,false);' 120 80`.
  - Re-run it after changing any stat.
- **In-editor bot:** `bot.sh` enters play mode, then evals `Game.NoSave=true; … Bot.Run("bot.txt"); vSyncCount=0; targetFrameRate=-1; Time.captureDeltaTime=1/30f; Camera.main.enabled=false;`.
- **Bot in the built game** (added after the editor was killed):
  ```sh
  "$GAME" -batchmode -lt-bot log.txt
  ```
  Run it on a **copy** of the app (`$S/botapp.app`) so rebuilds don't clobber it. A full clear took about 1:12–1:16.
- **Other self-test flags:** `-lt-pad log` (virtual Xbox pad; 55–145 checks), `-lt-smoke dir`, `-lt-models`/`-lt-screens dir` (album), `-lt-phone`, `-lt-ui 1.3`, `-size WxH`, `-lt-hold`.
- **iOS simulator:** `SIMCTL_CHILD_LT_ARGS="-lt-bot f.txt" xcrun simctl launch …`.
- `Game.Govern()` nudges payouts toward the plan every 40 s.

---

## 7. Builds

| Target | Command | Output |
|---|---|---|
| Mac | `… -executeMethod LT.EditorTools.Builder.Mac` (or `Builder.Cli`) | `Builds/LegalTenderizer.app` |
| Windows / Linux | `-buildTarget StandaloneWindows64 … Builder.Windows`; `StandaloneLinux64 … Builder.Linux`, with `LT_OUT=$S/relout` | zip / tar.gz |
| Web | `-buildTarget WebGL -projectPath $S/webp/game … Builder.Web` (`$S/t/web.sh`) | about 50 MB; template `game/Assets/WebGLTemplates/LegalTenderizer` |
| iOS | `LT_OUT=… LT_TEAM=4F2YLTHL8T LT_BUILD=n [LT_SIM=1] … -buildTarget iOS … Builder.Ios` (`$S/t/ios.sh`) | Xcode project |
| Android | `LT_BUILD=1 LT_KEYSTORE=… LT_KEY_ALIAS=legaltenderizer LT_KEYSTORE_PASS="$(cat …/keystore.pass)" … -buildTarget Android … Builder.Android` (`$S/t/and.sh`) | 89 MB APK, arm64, Android 7.1+ |

**Packing for release** (in `build/release/`):
```sh
rm -rf relout/*/*DoNotShip
(cd Windows && zip -qr LegalTenderizer-Windows.zip .)
tar -czf LegalTenderizer-Linux.tar.gz -C Linux .
(cd Web && zip -qr LegalTenderizer-Web.zip .)
```
The AppImage recipe is in `build.yml`.

**Mac signing**
```sh
ID=$(security find-identity -v -p codesigning | grep -o '"Developer ID Application: [^"]*"' | head -1 | tr -d '"')
MAC_SIGN_IDENTITY="$ID" bash macos/release.sh Builds/LegalTenderizer.app build/release [--keychain-profile lt-release --keychain <tmp>]
```
`release.sh` signs with `sign_app.py` and `Mono.entitlements`, notarizes with `notarytool submit --wait`, staples, and makes the `-Mac.zip` and `-Mac.dmg`.

**Notarization flow (`$S/t/notarize.py`, run with `uv run --no-project --with pexpect python -I`)**
1. Read your Apple ID and app-specific password from **two T3 secret files**.
2. Make a throwaway keychain: `security create-keychain` / `unlock-keychain`.
3. Run `xcrun notarytool store-credentials lt-release --keychain <tmp> --apple-id … --team-id 4F2YLTHL8T`, typing the password into the prompt with pexpect.
4. Run `release.sh`.
5. `security delete-keychain`.

**Approval rule (saved to memory):** ship signed but **not** notarized, then ask. Each game and each release needs an explicit yes from you.

**iOS and TestFlight**
- App Store Connect API key: entered through `request_secret` with **issuer, key ID and .p8** as three T3 secret files.
- `$S/t/xc.sh` writes a temporary 0600 .p8 and runs:
  ```sh
  xcodebuild … -allowProvisioningUpdates -authenticationKeyPath/ID/IssuerID
  ```
  Archive with:
  ```sh
  -project Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Release -destination 'generic/platform=iOS' archive DEVELOPMENT_TEAM=4F2YLTHL8T CODE_SIGN_STYLE=Automatic
  ```
  Then `-exportArchive` with `export.plist` set to `method=app-store-connect`, `destination=upload`.
- `$S/t/tf.py APPID BUILD "notes"` polls `processingState`, sets "what to test", adds the build to the internal group "Night Deposit" and invites you.
- Identifiers: bundle `com.nearbycoder.legaltenderizer`, App ID 6843232023.
- **Things you had to do:**
  - Create the app record on the App Store Connect website, because the API can't.
  - Approve notarization.
  - Confirm the ElevenLabs distribution rights.
  - Codex used **OpenCode Browse** (`~/.local/bin/browse`) for App Store Connect pages and the X posts.

**Android signing key**
- `~/.legal-tenderizer/android/legal-tenderizer.keystore`, alias `legaltenderizer`, password in `keystore.pass` beside it, both mode 0600.
- Made with:
  ```sh
  …/PlaybackEngines/AndroidPlayer/OpenJDK/bin/keytool -genkeypair -storetype PKCS12 -keyalg RSA -keysize 4096 -validity 12000 …
  ```
- Raise `LT_BUILD` for every new release; Android only accepts an update signed with the same key.
- Emulator: AVD "LT_Phone" on port 5640, from Unity's bundled SDK.

---

## 8. GitHub

**Creating the repo and site**
```sh
gh repo create nearbycoder/legal-tenderizer --public --description "…" --homepage "https://nearbycoder.github.io/legal-tenderizer/"
git remote add origin git@github.com:nearbycoder/legal-tenderizer.git && git push -u origin main
gh repo edit … --add-topic unity --add-topic game --add-topic blender --add-topic incremental-game --add-topic webgl
gh api -X POST repos/nearbycoder/legal-tenderizer/pages -f build_type=workflow
gh release create trailer --title Trailer --latest=false trailer.mp4 trailer-1440p.mp4
gh release create v1.0 --title "Legal Tenderizer 1.0" --latest --notes-file notes.md --target main LegalTenderizer-{Windows.zip,Linux.tar.gz,Web.zip,Mac.dmg,Mac.zip}
```

**Asset names.** These are fixed because the site links to them:
- `LegalTenderizer-Windows.zip`, `-Linux.tar.gz`, `-x86_64.AppImage`, `-Web.zip`, `-Mac.dmg`, `-Mac.zip`, `-Android.apk`.

**Updating a release**
```sh
gh release upload v1.0 --clobber …
gh workflow run site.yml -R nearbycoder/legal-tenderizer --ref main
```
Then poll `gh run list`.

**SSH push gotcha.** The `gh` token has **no `workflow` scope**, so always push over SSH (`git@github.com:…`).

**No git LFS.** The large ElevenLabs music stays out through `.gitignore`:
- `game/Assets/Score/`
- `Builds/`, `build/`
- `site/play/`, `site/trailer.mp4`

Release files are **built on this Mac** so they include the music. CI builds play the synthesized fallback tracks instead.

**Workflows.** Both were copied from beets with `sed` renames.
- `build.yml`:
  - Runs on a `v*` tag.
  - Uses `game-ci/unity-builder@v5` with `buildMethod: LT.EditorTools.Builder.<Name>`.
  - Needs the `UNITY_LICENSE`, `UNITY_EMAIL` and `UNITY_PASSWORD` secrets, which were never added.
  - Writes a draft release and leaves a published one alone.
- `site.yml`:
  - Runs on pushes to main under `site/**`, after a build, on release publish, or by hand.
  - Downloads `LegalTenderizer-Web.zip` into `site/play` and `trailer.mp4` from the `trailer` release.
  - Deploys to Pages.

---

## 9. Marketing site (`site/`)

**Files:** `index.html`, `app.js`, `style.css`, `fonts/` (Londrina Solid, Cabin), `img/`, `media/`, `privacy/`, `support/`.

**Sections, top to bottom**
1. Hero video of Gus with the logo