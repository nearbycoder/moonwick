# Moonwick art brief (Blender → Unity)

Read `docs/DESIGN.md` first for the world. You are building **props for a punishing third-person climbing game**. The hero,
Wick, is a **1.0 m tall** tin automaton. The junk he climbs is **giant** (a teacup is 5 m across). The quality bar is
"two years from now, stylized AAA": confident silhouettes that read from 40 m away, generous bevels, real detail
(planks, rivets, seams, stitching, chips, rims, handles, trims), and varied but harmonious colour. Not plain primitives.

## Rules

- **Every model is a Python script** in `art/blender/`, built with
  `blender -b --factory-startup -P art/blender/<script>.py`. Support `ONLY=name1,name2` (env var) to rebuild only some.
  Import the shared library with `import sys, os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from common import *`
  and read `common.py` before you start. It has `box, cyl, sphere, torus, lathe, tube, prism, rrect, boolean, blob, join,
  dup, mirror_copy, bevel, subsurf, smooth, bake_ao, uv_box, export, preview, set_origin, contact_sheet`.
- **Don't edit `common.py`**. Put kit-specific helpers in your own script.
- **Units are metres, Z up, -Y is the front.** Use the sizes given below.
- **Origin = centre of the bottom of the model** (the base sits at z=0, centred in XY), unless the spec says otherwise.
- **Moving parts**: some props list parts like `windmill_Blades`. Export these as **separate top-level objects** (not
  parented) in the same FBX, named exactly as listed. Put each part's origin exactly on its pivot with `set_origin(o, pivot)`.
  The game spins or swings that child by name.
- **Colliders**: the render mesh is also the collision mesh, so keep it closed and tidy. Landing tops should be
  genuinely standable where it makes sense (flat-ish, with lips/rims). Avoid needle-thin geometry where the player walks.
  Keep it under about **20k triangles per prop** (hero pieces up to 40k). Never add floors or ground planes.
- **Materials**: only use palette names. Add your own materials in `art/blender/pal_<yourkit>.py` as
  `PAL = {'Name': ('#RRGGBB', metallic, smoothness, emission), ...}`. Prefix new names with your kit (e.g. `Tea_Porcelain`)
  so they never clash. Use several materials per prop (trim, accents, metal fittings). Emission > 0 only for things that glow.
- Call `bake_ao([...objects...])` before exporting. The Unity shader reads the vertex colour channels
  (R = AO, G = edge wear, B = per-part variation).
- **Export** with `export('<name>', [objs], sub='<zone folder>')`. Files go to
  `game/Assets/Resources/Models/<zone folder>/<name>.fbx`. Use the exact names below; the game code looks them up.
- **Previews**: render each prop with `preview(path, cam=..., look=...)` into `build/art_preview/<zone folder>/<name>.png`
  at size (900, 700), then make one `contact_sheet` per zone at `build/art_preview/<zone folder>.png`. **Look at your
  previews with the Read tool** and improve anything that looks plain, lumpy or broken. Iterate until it looks great.
- Don't touch the Unity project, git, or other kits' files.

## Kits

Sizes are rough targets (W × D × H). "step" means a normal landing platform, "big" a roomy landing, "deco" scenery only.

### z01_harbor — Saltlantern Harbor (cool morning, sea-worn paint, rope, tar, brass)
- `lighthouse_base` — the broken lower half of the lighthouse where Wick starts: 10 m wide, 9 m tall, stone tower with a
  jagged broken top, wooden walkway platform ring at the top, door, windows, a little dock at the base. **big**
- `rowboat_a`, `rowboat_b` — 5.5 × 1.8 m clinker-built rowboats with seats and oars, different paint. **step**
- `buoy_a` (2 m, red/white with a cage top), `buoy_b` (2.5 m bell buoy with bell inside a frame). **step** (they bob)
- `crate_a` (1.6 m slatted crate with stencils), `crate_b` (a 3 m stack of 3 crates, tied with rope). **step**
- `barrel` (1.4 m tall, hoops). **step**
- `lobster_pot` (1.8 × 1.2 × 1 m, wooden slats + net). **step**
- `anchor` (6 m tall iron anchor lying on its side so the stock and flukes make steps). **step**
- `pier_plank` (6 × 2 m pier section, planks on 4 posts hanging below, some loose planks). **big**
- `mooring_post` (1.2 m twin bollard with coiled rope). **step**
- `net_float` (1.2 m glass float in a rope net). **deco**

### z02_rooftops — Washday Rooftops (bright noon, terracotta, whitewash, zinc, cloth)
- `roof_a` (6 × 5 m gabled roof chunk, tiles, ridge cap you can walk along, a bit of wall underneath, broken edge). **big**
- `roof_b` (5 × 5 m flatter roof with a dormer window). **big**
- `chimney` (1.6 × 1.6 × 4 m brick chimney, 3 clay pots on top; soot). **step**, hot air rises from it
- `bedsheet` — two 4 m posts 4 m apart with a taut sheet stretched between them like a trampoline, pegs.
  Parts: `bedsheet_Sheet` (origin at sheet centre). **special: trampoline**
- `washtub` (2 m zinc tub with a washboard). **step**
- `basket` (1.5 m wicker laundry basket with folded clothes). **step**
- `drainpipe` (6 m horizontal pipe with gutter and brackets). **step**
- `weathercock` (3 m rooster weathervane on a post). **deco/step**
- `window_box` (3 × 1 × 2.5 m window frame chunk with shutters and a flower box). **step**
- `door_slab` (3 × 1.6 m painted door lying flat, with knocker). **step**

### z03_teatime — Teatime Tumble (warm afternoon, porcelain with painted patterns, gold rims, sugar, cake)
- `teacup` (5 m across, 3 m tall, handle, gold rim, painted floral band). **step** (stand in it or on the rim)
- `saucer` (7 m across, 0.6 m). **big**
- `teapot` (6 m tall, lid with knob, spout). **big**
- `sugar_cube` (1.5 m cube, crystalline sugar look). **special: crumbles**
- `sugar_bowl` (4 m with lid off). **step**
- `spoon` (8 m long silver spoon). **step**
- `kettle` (4 m enamel kettle with a whistle spout). **special: steam lift**
- `cake_slice` (4 m wedge with layers and cream, a cherry). **step**
- `biscuit` (3 m round shortbread, 0.5 m thick, pattern). **step**
- `cake_stand` (6 m tall 3-tier stand, plates you can land on). **big**

### z04_kites — Kite Orchard (windy golden light, painted silk, bamboo, string, apples)
- `kite_diamond` (4 m diamond silk kite lying nearly flat, with bamboo frame and ribbon tail). **step** (sways)
- `kite_box` (3 m box kite). **step**
- `windmill` (8 m wooden windmill tower with a cap). Parts: `windmill_Blades` (4 sails, 9 m span, origin on the hub axis,
  turning about the axis that points out of the front). **special: rotating**
- `weathervane` (post with a 5 m arrow). Parts: `weathervane_Arrow` (origin on the post axis, rotates about vertical). **special**
- `tree_crown` (floating island: 8 m apple tree crown with roots and a clump of earth below; a broad flattish top). **big**
- `spool` (2 m wooden string spool). **step**
- `ladder` (6 m wooden ladder). **step**
- `hay_bale` (2 m round bale). **step**
- `wheelbarrow` (2.5 m). **step**

### z05_belfry — Clockwork Belfry (amber light, brass, bronze, dark oak, enamel clock faces)
- `gear_large` (8 m diameter, 0.8 m thick, lying flat; teeth, spokes, hub). **special: rotating** (the whole model spins about its centre; origin at centre of the bottom face)
- `gear_small` (4 m version, different spoke style). **special: rotating**
- `pendulum` (8 m rod with a 2 m brass bob). **Origin at the top pivot.** **special: swinging**
- `clock_face` (10 m diameter clock face standing upright, Roman numerals, frame). Parts: `clock_face_Hour` (4 m),
  `clock_face_Minute` (5 m), both thick enough to stand on (0.5 m wide) with origins at the dial centre, rotating about the
  axis out of the dial. **special: sweeping hands**
- `bell` (3 m bronze bell hanging from a wooden yoke frame). **special: bounce + ring**
- `shaft` (10 m brass drive shaft with bearings and collars, horizontal). **step**
- `beam` (8 m oak beam with iron straps, horizontal). **step**
- `chime_tubes` (a rack of 5 tubular chimes, 4 m). **deco/step**
- `escapement` (3 m escapement wheel and anchor, decorative). **deco**

### z06_library — Drowned Library (teal dusk, leather bindings, gilt, ink, paper, brass)
- `book_a`, `book_b`, `book_c` (closed books 3–4.5 m tall, lying flat, different colours and spine detail). **step**
- `book_open` — a 4 m book lying open. Parts: `book_open_CoverL`, `book_open_CoverR` (each a cover plus half the pages,
  origin on the spine axis, hinging about the spine). **special: flapping**
- `bookshelf` (6 m tall shelf chunk with books, tilted). **big**
- `ladder_rolling` (5 m library ladder with brass rail). **step**
- `globe` (3 m on a stand). Parts: `globe_Sphere` (origin at sphere centre). **step**
- `inkwell` (2 m glass inkwell; the top is a flat ink pool). **special: slippery**
- `quill` (6 m feather quill). **deco/step**
- `scroll` (3 m rolled scroll with a ribbon). **step**
- `reading_lamp` (3 m green-shaded brass lamp, glowing bulb). **deco/step**

### z07_carnival — Carnival Adrift (sunset magenta, red/gold/cream stripes, lights, brass)
- `drum` (3 m bass drum on its side, top membrane facing up, rope tensioning). **special: bounce**
- `drum_small` (1.6 m snare). **special: bounce**
- `carousel` (8 m diameter base platform, static). Parts: `carousel_Spin` (the canopy, poles and 6 horses; origin at
  centre, rotates about vertical). **special: rotating**
- `piano` (5 m grand piano, lid propped open). **big**
- `piano_key_w` (0.5 × 2.4 × 0.4 m white key), `piano_key_b` (0.3 × 1.5 × 0.5 m black key). **special: sinks**
- `balloon_bunch` (3 m cluster of balloons tied together; the top of the cluster is standable). **step**
- `ticket_booth` (3 m striped booth). **step**
- `horn` (4 m brass gramophone horn). **special: blows wind**
- `pin` (2 m juggling pin). **deco**
- `bulb_string` (6 m string of carnival bulbs, glowing). **deco**

### z08_cloudwood — Cloudwood (violet twilight, bioluminescent, soft and organic)
- `mushroom_a` (5 m cap on a 4 m stem; gills under). **special: bounce**
- `mushroom_b` (cluster of three, tallest 5 m). **step**
- `toadstool` (3 m red-spotted). **special: bounce**
- `lily_pad` (3.5 m flat pad with a flower). **special: sinks**
- `dandelion` (2.5 m seed puff on a short stalk; looks fluffy but has a solid core you can stand on). **special: drifts**
- `snail_shell` (4 m spiral shell). **step**
- `glowcap` (1 m glowing mushroom group, emissive). **deco**
- `fern` (3 m curled fern). **deco**
- `cloud_puff` (6 m soft cloud lump, solid, flattish top). **big**

### z09_foundry — Thunderhead Foundry (storm grey-blue, black iron, copper, hot orange glow)
- `anvil` (3 m). **step**
- `chain_hang` (8 m hanging chain of big links with a hook. **Origin at the top attachment**). **special: swinging**
- `lightning_rod` (5 m rod on a base with copper coil and glass insulators). **special: lightning**
- `girder` (10 m riveted I-beam, horizontal). **step**
- `crucible` (3 m with glowing molten top, emissive). **deco/step**
- `bellows` (4 m forge bellows). **step**
- `horseshoe` (2.5 m lying flat). **step**
- `iron_plate` (4 × 4 m riveted plate). **big**
- `storm_cloud` (10 m dark cloud mass). **deco**

### z10_aurora — Aurora Glasswind (night, aurora green/teal/violet, ice, crystal, frost)
- `ice_a`, `ice_b` (angular ice slabs 3–6 m; flattish top). **special: slippery**
- `prism` (4 m clear crystal prism cluster). **step**
- `icicle` (2.5 m long hanging icicle cluster; origin at its top). **special: falls**
- `frozen_bell` (3 m bell encased in ice). **step**
- `bottle` (4 m glass bottle lying on its side with a cork). **step**
- `snow_lantern` (1.2 m stone lantern with snow cap, small glow). **deco**
- `ice_arch` (8 m arch of ice). **big**

### z11_mothglass — Moth-Glass Dark (near black, warm candlelight, frosted moth-wing glass)
- `mothglass_pane` (3 × 2 × 0.2 m pane, thin iron frame, the glass is its own material `Moth_Glass`). **special: only
  solid in lantern light**
- `mothglass_disc` (2.5 m round version). **special**
- `lamp_post` (5 m iron gas lamp with a small walkable top platform and a warm glow). **step**
- `cage` (3 m birdcage, flat top). **step**
- `candle_stub` (1.5 m candle with drips, small flame). **step**
- `moth` (3 m wingspan moth with dusty patterned wings). **deco**
- `lantern_hanging` (2 m hanging lantern on a chain, glowing). **deco**

### z12_starwell — Starwell and the Moon (space, indigo to black, gold, silver, starlight)
- `star_shard` (3 m five-pointed crystalline star, emissive edges). **step**
- `comet_rock` (4 m rock with ice veins). **step**
- `telescope` (6 m brass telescope on a tripod). **step**
- `orrery_ring` (12 m diameter flat brass ring, 1.2 m wide walkable band, with 3 small planets on arms; origin at centre).
  **special: rotating**
- `planet_small` (3 m banded planet with a ring). **step**
- `moon` (60 m sphere, cratered pale stone, with a spiral ridge path you could walk up; origin at its centre-bottom).
  **big, the finale**
- `moon_wick` (6 m candle wick standing on top of the moon, charred tip). **finale**

### shared — hero and common pieces
- `wick` (the hero; see the separate character spec in your task).
- `beacon` (1.4 m mini lighthouse lantern on a stone base: the save point). Parts: `beacon_Flame` (emissive flame,
  origin at its base). **special**
- `ember` (0.35 m glowing ember in a little brass cage). **pickup**
- `gull` (0.8 m wingspan seagull, wings up). **deco**
