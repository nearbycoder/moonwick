<p align="center"><img src="site/img/logo.webp" width="600" alt="Moonwick"></p>

<p align="center"><b>Climb the junk of the world. Light the moon.</b></p>

<p align="center">
  <a href="https://nearbycoder.github.io/moonwick/play/"><b>Play in your browser</b></a> ·
  <a href="https://github.com/nearbycoder/moonwick/releases/latest"><b>Download</b></a> ·
  <a href="https://nearbycoder.github.io/moonwick/"><b>Website</b></a> ·
  <a href="https://nearbycoder.github.io/moonwick/#trailer"><b>Trailer</b></a> ·
  <a href="https://nearbycoder.github.io/moonwick/press/"><b>Press kit</b></a>
</p>

<p align="center"><img src="site/img/keyart.webp" alt="Wick, a small tin automaton with a lantern for a head, standing on a giant teacup below a spire of floating junk that rises to a dark moon"></p>

The night the Updraft came, the seaside town of Saltlantern was lifted piece by piece into a spire of floating junk a mile high, and the moon went dark. You are **Wick**, the lighthouse's little tin automaton, with the last flame of the lighthouse burning in the lantern that is your head. Climb the spire, light the beacons on the way up, and relight the moon.

There is no fall damage. A fall just costs you the height you lost. The **Keeper**, the old lighthouse keeper, rides along as a voice in a brass speaking-tube on your back, and he has opinions about your landings.

Moonwick is free and open source, for **Mac, Windows, Linux, Android, iPhone and iPad**. No ads, no account, nothing to buy. If you enjoy it, you can [buy me a coffee](https://buymeacoffee.com/nearbycoder).

<table>
  <tr>
    <td><img src="site/img/zones/01-hero.webp" alt="Saltlantern Harbor"></td>
    <td><img src="site/img/zones/03-hero.webp" alt="Teatime Tumble"></td>
    <td><img src="site/img/zones/05-hero.webp" alt="Clockwork Belfry"></td>
  </tr>
  <tr>
    <td><img src="site/img/zones/07-hero.webp" alt="Carnival Adrift"></td>
    <td><img src="site/img/zones/08-hero.webp" alt="Cloudwood"></td>
    <td><img src="site/img/zones/10-hero.webp" alt="Aurora Glasswind"></td>
  </tr>
</table>

## Download

| Platform | File | |
| --- | --- | --- |
| **Mac** | [Moonwick-Mac.dmg](https://github.com/nearbycoder/moonwick/releases/latest/download/Moonwick-Mac.dmg) · [zip](https://github.com/nearbycoder/moonwick/releases/latest/download/Moonwick-Mac.zip) | Apple silicon and Intel, macOS 12 or later |
| **Windows** | [Moonwick-Windows.zip](https://github.com/nearbycoder/moonwick/releases/latest/download/Moonwick-Windows.zip) | Windows 10 or 11, 64-bit. Unzip and open `Moonwick.exe` |
| **Linux** | [Moonwick-Linux.tar.gz](https://github.com/nearbycoder/moonwick/releases/latest/download/Moonwick-Linux.tar.gz) · [AppImage](https://github.com/nearbycoder/moonwick/releases/latest/download/Moonwick-x86_64.AppImage) | x86_64. Also runs on Android handhelds through [DroidDeck](https://github.com/Droid-Deck/DroidDeck) |
| **Android** | [Moonwick-Android.apk](https://github.com/nearbycoder/moonwick/releases/latest/download/Moonwick-Android.apk) | Android 7.1 or later, 64-bit |
| **iPhone & iPad** | [Moonwick-iOS.zip](https://github.com/nearbycoder/moonwick/releases/latest/download/Moonwick-iOS.zip) | An Xcode project to build onto your own device, iOS 15 or later |
| **Browser** | [Play now](https://nearbycoder.github.io/moonwick/play/) | Chrome, Edge, Firefox or Safari with WebGL 2. About 75 MB, saves in the browser. Build it with `tools/release_build.sh web` |

## The climb

Wick can't double-jump or glide. He has a lantern full of fire, and he uses all of it.

| Move | Keyboard and mouse | Controller | Touch | |
| --- | --- | --- | --- | --- |
| **Run** | W A S D | Left stick | Left thumb | Slides off slopes steeper than 50° |
| **Jump** | Space | A | Jump button | Short coyote time and a jump buffer |
| **Ember Puff** | Space in the air | A in the air | Jump in the air | One more lift per airtime; recharges on landing |
| **Lantern Float** | Hold Space while falling | Hold A | Hold jump | Gravity drops to a quarter while the heat lasts |
| **Clamber** | automatic | | | Grabs ledges up to 1.2 m above your hands |
| **Look** | Mouse | Right stick | Drag on the right | |
| **Pause, Recall** | Esc | Menu | Pause button | Spend an ember to return to the last beacon |

**Beacons** are save points: touch one to light it, and if you fall into the cloud sea you wake at the last one you lit. **Embers** hide in risky places; one ember buys a recall. Chimneys, kettles and bellows breathe **hot-air updrafts** you can ride. Your exact spot, beacons, embers, time and falls are saved as you play.

## Twelve zones

The day ends as you climb. Every zone has its own junk, sky, music and one new way to fall.

| | Zone | Metres | Light | New |
| --- | --- | --- | --- | --- |
| I | Saltlantern Harbor | 0–100 | cool morning | bobbing boats and buoys |
| II | Washday Rooftops | 100–200 | bright noon | bedsheet trampolines, chimney updrafts |
| III | Teatime Tumble | 200–305 | warm afternoon | crumbling sugar cubes, kettle steam |
| IV | Kite Orchard | 305–415 | windy gold | gusts, swaying kites |
| V | Clockwork Belfry | 415–530 | amber | turning gears, sweeping clock hands |
| VI | Drowned Library | 530–650 | teal dusk | flapping books, slippery ink |
| VII | Carnival Adrift | 650–770 | sunset magenta | bouncy drums, carousels, sinking piano keys |
| VIII | Cloudwood | 770–890 | violet twilight | sinking lily pads, drifting seeds |
| IX | Thunderhead Foundry | 890–1,010 | storm | lightning rods, with a warning |
| X | Aurora Glasswind | 1,010–1,130 | aurora night | slippery ice, falling icicles |
| XI | The Moth-Glass Dark | 1,130–1,250 | near black | glass that only exists in your light |
| XII | Starwell | 1,250–1,400 | space | low gravity, turning orrery rings |

## Change the game

You need [Unity 6000.3.29f1](https://unity.com/releases/editor/archive). Open the `game` folder in Unity Hub, open `Assets/Scenes/Main.unity` and press Play. The **Moonwick > Build** menu builds each version. The world is built at runtime from code: the course is generated from a fixed seed by `World/Course.cs`, which knows exactly how far Wick can jump. The editor generates it live; players load the bake of it in `Resources/course.bytes`, which every player build refreshes (**Moonwick > Bake course** does it by hand).

To change a model you also need [Blender 5](https://www.blender.org/download/). Every model is a Python script:

```sh
blender -b --factory-startup -P art/blender/z03_teatime.py
```

To drive the editor from a terminal, start a resident batch-mode editor with `./editor.sh` and talk to it with `./u.sh` (`eval`, `recompile`, `play`, `stop`, `errors`). `tools/fresh.sh` recompiles and enters play mode, `tools/bot.sh` sends a robot up every hop with real physics, and `tools/tour.sh` takes a screenshot tour.

| Where | What |
| --- | --- |
| `game/Assets/Scripts/World` | The course generator, the zones, the moving junk and the sky |
| `game/Assets/Scripts/Player` | Wick, his rig and the camera |
| `game/Assets/Scripts/Dev` | The robot climber, the screenshot tour and the marketing camera |
| `art/blender` | A Python script for every model |
| `art/audio` | Scripts for the Keeper's voice, the sound and the music |
| `art/brand` | The logo, icon, key art and Wick cut-out |
| `art/site`, `art/trailer` | The website's pictures and clips, and the trailer |
| `site/` | The website |

[docs/DESIGN.md](docs/DESIGN.md) explains how it fits together.

### Pictures, clips and the trailer

`tools/marketing.sh` films everything the website and this page use, straight from the game, then rebuilds them:

```sh
tools/marketing.sh            # stills, gameplay clips and the hero reel, then the site media and trailer
uv run art/site/media.py      # only rebuild site/img and site/media from build/marketing
uv run art/trailer/trailer.py # only re-cut build/trailer/trailer.mp4
```

The camera work is in `game/Assets/Scripts/Dev/Promo.cs`. The zone copy on the website lives in `art/site/zones.py`.

## Release a version

The website links to fixed file names in the latest release: `Moonwick-Mac.dmg`, `Moonwick-Mac.zip`, `Moonwick-Windows.zip`, `Moonwick-Linux.tar.gz`, `Moonwick-x86_64.AppImage`, `Moonwick-Android.apk` and `Moonwick-iOS.zip`. Keep those names.

Push a tag such as `v1.1` and GitHub builds the desktop versions into a draft release. Those builds don't have the recorded soundtrack, which isn't in the repository, so build on a computer that has it to include it. Unity needs a license to build, so add these secrets under **Settings > Secrets and variables > Actions**:

- `UNITY_LICENSE`: the text inside your `Unity_lic.ulf` file. The [GameCI guide](https://game.ci/docs/github/activation) shows how to get one for free.
- `UNITY_EMAIL` and `UNITY_PASSWORD`: your Unity account.

The trailer goes in its own release, which the website fetches when it publishes:

```sh
gh release create trailer --title Trailer --latest=false build/trailer/trailer.mp4
```

### iPhone and iPad

**Moonwick > Build > iPhone and iPad** makes an Xcode project in `Builds/iOS`. From the command line, set `MW_TEAM` to your Apple team ID and `MW_BUILD` to a new build number (`MW_SIM=1` builds for the simulator):

```sh
MW_TEAM=ABCDE12345 MW_BUILD=2 Unity -batchmode -quit -buildTarget iOS -projectPath game -executeMethod MW.EditorTools.Builder.Ios
```

Zip the project as `Moonwick-iOS.zip` for the release, or archive it in Xcode and upload it to TestFlight. If you publish a TestFlight link, put it in `TESTFLIGHT` at the top of `site/app.js`.

### Android

**Moonwick > Build > Android** makes `Builds/Android/Moonwick.apk`. Raise `MW_BUILD` for each release so phones accept it as an update. Set `MW_KEYSTORE`, `MW_KEY_ALIAS` and `MW_KEYSTORE_PASS` to sign it with your own key, and keep that key safe: Android only installs an update signed with the same key. Upload it as `Moonwick-Android.apk`.

### Sign the Mac version

You need a **Developer ID Application** certificate, the Xcode command-line tools and [uv](https://docs.astral.sh/uv/). Then run:

```sh
export MAC_SIGN_IDENTITY='Developer ID Application: Your Name (TEAMID)'
bash macos/release.sh Builds/Moonwick.app build/release --keychain-profile YOUR_PROFILE
```

`--keychain-profile` is the Apple sign-in you saved with `xcrun notarytool store-credentials`. Without it the game is signed but not notarized, and Macs warn people the first time they open it.

## License

The code is under the [MIT license](LICENSE). The models, textures and pictures are under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/), so you can use them anywhere if you credit Moonwick. Some things have their own terms:

- **The recorded soundtrack** was made with [ElevenLabs](https://elevenlabs.io/terms-of-use), which allows it in the game but not as separate files, so it isn't in this repository. Without it the game plays simpler tracks.
- **The Keeper's voice and the sound effects** were made with [ElevenLabs](https://elevenlabs.io/terms-of-use). Use them in this game and versions of it, not as a separate sound library.
- **The logo, icon, key art and Wick cut-out** in `art/brand` were drawn by an image generator from pictures of the game.
- **Fonts**: Young Serif and Nunito are under the [Open Font License](https://openfontlicense.org).

Created in [T3 Code](https://t3.codes).
