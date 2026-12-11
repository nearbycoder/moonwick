# MOONWICK — design

> A punishing vertical climb through the sky-junk of a whirlwind, carrying the last flame up to relight the moon.

Genre: third-person precision climber (the "one long climb, falls cost you progress" genre). Everything here is our own:
the world, the hero, the moveset, the junk you climb, and the narrator.

## Premise

The seaside town of **Saltlantern** kept a lighthouse whose beam reached the moon and kept it lit. One night the
**Updraft**, a slow whirlwind that never leaves, tore the town apart and lifted it piece by piece into a spire of
floating junk miles high. The moon went dark.

You are **Wick**, the lighthouse's little tin keeper-automaton, about one metre tall, with the last flame of the lighthouse
burning inside the lantern that is your head. Climb the spire, light the **beacons** left on the way up, and relight the moon.

The **Keeper** is the old lighthouse keeper's voice, crackling out of a brass speaking-tube on Wick's back. He is dry, fond
and merciless. He comments on big falls, slow progress and quitting. Lines are short and sparse.

## Feel and scale

- Wick is small (1.0 m). The junk is giant: a teacup is 5 m across and a book is 4 m tall. Small hero, huge world.
- Look: high-end stylized realism. URP, HDR, ACES, bloom, SSAO, soft shadows and a big altitude-driven sky. The day ends as
  you climb: morning harbor → noon rooftops → golden hour → sunset carnival → storm → aurora night → black space and the moon.
- The lantern is a real light. It flares when you puff and dims while you float.

## Wick's moveset (different from a run-and-jump hero)

| Move | Input | Rule |
|---|---|---|
| Run | stick / WASD | 6 m/s, quick turn, slides off slopes steeper than 50° |
| Jump | A / Space | 1.65 m apex; 0.1 s coyote time, 0.12 s jump buffer |
| **Ember Puff** | jump again in air | The lantern belches hot air: one extra small boost per airtime (+0.95 m). Recharges on landing. |
| **Lantern Float** | hold jump while falling | Hot-air lift: gravity ×0.25, fall speed capped at 3.2 m/s. Uses **Heat** (1.1 s), which refills on the ground. |
| **Clamber** | automatic | Grabs ledges up to 1.2 m above your hands when you hit them moving forward. Costs a beat (0.35 s). |
| **Recall** | menu | Spend an **Ember** to return to your last lit beacon. |

There is no fall damage. A fall just costs you the height you lost, which is the punishment.

## Saves and punishment

- **Beacons** are save points: little lighthouse lanterns, about 1 per 90 s of good climbing and 3–5 per zone. You light one
  by touching it. If you fall into the cloud sea at the bottom of the world, you wake at your last beacon.
- If you land on junk lower down, you stay there and climb again. That's the punishment.
- **Embers** are collectibles, often placed somewhere risky. One ember pays for one Recall. You start with 3.
- Your exact position, beacons, embers, time and falls are saved automatically. Quit any time and resume where you stood.
- Stats: time climbed, total metres fallen, biggest fall, number of falls.

## The climb: 12 zones

Each zone has its own prop kit, sky and light, music loop and one new mechanic.

| # | Zone | Altitude | Light | New mechanic | Junk you climb |
|---|---|---|---|---|---|
| 1 | Saltlantern Harbor | 0–100 | cool morning | bobbing buoys and boats | rowboats, buoys, crates, lobster pots, anchors, pier planks, barrels |
| 2 | Washday Rooftops | 100–200 | bright noon | bedsheet trampolines, chimney updrafts | roof chunks, chimneys, bedsheets, washtubs, baskets, drainpipes |
| 3 | Teatime Tumble | 200–300 | warm afternoon | sugar cubes crumble, kettle steam lifts | teacups, saucers, teapots, sugar cubes, spoons, kettles, cake |
| 4 | Kite Orchard | 300–410 | windy gold | wind gusts push you, kites sway | tethered kites, windmills, weathervanes, floating tree crowns, spools |
| 5 | Clockwork Belfry | 410–530 | amber | rotating gears, sweeping clock hands | gears, pendulums, clock faces, bells, shafts |
| 6 | Drowned Library | 530–650 | teal dusk | books flap open and shut, ink is slippery | books, shelves, rolling ladders, globes, inkwells, quills |
| 7 | Carnival Adrift | 650–770 | sunset magenta | drums bounce, carousels spin, piano keys sink | drums, carousels, pianos, balloons, ticket booths, horns |
| 8 | Cloudwood | 770–890 | violet twilight | lily pads sink, seed puffs drift | mushrooms, toadstools, lily pads, dandelion seeds, snail shells |
| 9 | Thunderhead Foundry | 890–1010 | storm | lightning strikes marked rods (telegraphed) | anvils, chains, girders, crucibles, bellows, lightning rods |
| 10 | Aurora Glasswind | 1010–1130 | aurora night | slippery ice, icicles fall | ice shards, prisms, frozen bells, bottles |
| 11 | Moth-Glass Dark | 1130–1250 | near black | moth-glass only exists inside your lantern light | moth-glass panes, lamp posts, cages, candle stubs |
| 12 | Starwell and the Moon | 1250–1400 | space | low gravity, rotating orrery rings | star shards, comet rocks, telescopes, orrery rings, the Moon |

The course is ~660 jumps. It is generated **deterministically** from a fixed seed by a level generator that knows Wick's
jump physics, so every player gets the same hand-tuned climb. The generator places a main path, side paths with embers,
"catch" junk below hard jumps (so falls land somewhere) and far scenery for scale. A built-in bot climbs the whole course
with real physics to prove every jump can be made. The editor bakes what the generator laid out into
`Resources/course.bytes`, and every player rebuilds exactly that, because the generator's physics probes come out a hair
different on other platforms (docs/RELEASE.md, "The baked course").

## Audio (ElevenLabs)

- **Music**: one short seamless loop per zone (~60–90 s), a title theme and an ending sting.
- **SFX**: tin footsteps per surface, jump, puff, float hiss, clamber, soft and hard landings, big-fall whoosh, beacon
  ignite, ember pickup, plus mechanic sounds (drum bounce, bell ring, gear clank, steam, crumble, thunder, ice crack,
  moth-glass shimmer, book flap, piano notes, wind gusts) and ambience beds (gulls, wind, storm, space hum).
- **The Keeper**: about 80 short lines, played sparingly with subtitles. They fire on zone arrivals, big falls (graded by
  height), repeat falls in the same spot, beacons, recalls, long idles, quitting and the ending.

## Platforms

Mac, Windows, Linux, Android (APK), iOS (Xcode project / TestFlight). Keyboard and mouse, gamepad, and touch (virtual stick,
jump button, camera drag).

## Tech

- Unity 6000.3 URP, in `game/`. Namespace `MW`. The world is built at runtime from code (`World/Course.cs`), with models
  loaded from `Resources/Models/<zone>/`.
- Blender: every model is a Python script in `art/blender/`, built with `blender -b --factory-startup -P`.
- Audio scripts live in `art/audio/` and read `ELEVENLABS_API_KEY` from the environment. Never commit the key.
