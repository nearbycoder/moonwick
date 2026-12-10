"""The twelve zones on the website. Writes the <ol id="zone-list"> block in site/index.html from this table, so the
copy lives in one place:  python3 art/site/zones.py"""
import html, os, re

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
# id, name, Keeper's subtitle (from Zones.cs), metres, what's new, what you climb, blurb, sky top, sky bottom
ZONES = [
    ("z01_harbor", "Saltlantern Harbor", "where the light went out", (0, 100), "Bobbing boats and buoys",
     "rowboats, buoys, crates, lobster pots, anchors, pier planks, barrels",
     "What’s left of the harbour hangs over the cloud sea in the cool morning light. The boats and buoys still bob as if the water were there, so time your jumps to the swell.",
     "#1b3a59", "#285b85"),
    ("z02_rooftops", "Washday Rooftops", "somebody’s laundry got further than their house", (100, 200), "Bedsheet trampolines, chimney updrafts",
     "roof chunks, chimneys, bedsheets, washtubs, baskets, drainpipes",
     "Bright noon over a scatter of slate roofs. Bedsheets on the line make fine trampolines, and the chimneys breathe warm air you can ride.",
     "#285b85", "#3b6b93"),
    ("z03_teatime", "Teatime Tumble", "three hundred metres up, and nobody’s poured", (200, 305), "Crumbling sugar, kettle steam",
     "teacups, saucers, teapots, sugar cubes, spoons, kettles, cake",
     "A warm afternoon among five-metre teacups. Sugar cubes crumble under your boots, and the kettles let off steam that will lift a small lamp.",
     "#3b6b93", "#6f5a45"),
    ("z04_kites", "Kite Orchard", "the wind decides", (305, 415), "Gusting wind, swaying kites",
     "tethered kites, windmills, weathervanes, floating tree crowns, spools",
     "Kites on their strings, windmills and whole tree crowns, all swaying in a golden wind that gusts without warning. Hold your line.",
     "#6f5a45", "#835a22"),
    ("z05_belfry", "Clockwork Belfry", "it still keeps time", (415, 530), "Turning gears, sweeping hands",
     "gears, pendulums, clock faces, bells, shafts",
     "The town clock came up in pieces and kept ticking. Gears turn under you and the great hands sweep past, on time, every time.",
     "#835a22", "#5b3020"),
    ("z06_library", "Drowned Library", "quiet, please. fall quietly", (530, 650), "Flapping books, slippery ink",
     "books, shelves, rolling ladders, globes, inkwells, quills",
     "Teal dusk among books the size of houses. They flap open and shut as you cross, and spilled ink is exactly as slippery as it looks.",
     "#3a3a34", "#13434a"),
    ("z07_carnival", "Carnival Adrift", "everything here was built to make you dizzy", (650, 770), "Bouncy drums, carousels, sinking keys",
     "drums, carousels, pianos, balloons, ticket booths, horns",
     "Sunset magenta and a fairground with no ground. Drums bounce you, carousels spin you, and the piano keys sink under your feet.",
     "#13434a", "#5a1c47"),
    ("z08_cloudwood", "Cloudwood", "soft-looking. it’s lying", (770, 890), "Sinking lily pads, drifting seeds",
     "mushrooms, toadstools, lily pads, dandelion seeds, snail shells",
     "Giant mushrooms glow in the violet twilight. Lily pads sink if you dawdle, and the dandelion seeds drift wherever they like.",
     "#5a1c47", "#33215e"),
    ("z09_foundry", "Thunderhead Foundry", "if a rod starts humming, move", (890, 1010), "Lightning rods, with a warning",
     "anvils, chains, girders, crucibles, bellows, lightning rods",
     "A storm with an anvil in it. Lightning strikes the marked rods, and it always warns you first. Listen for the hum.",
     "#33215e", "#161b2c"),
    ("z10_aurora", "Aurora Glasswind", "your feet are tin. this will go badly", (1010, 1130), "Slippery ice, falling icicles",
     "ice shards, prisms, frozen bells, bottles",
     "Ice shards and frozen bells under the aurora. Your feet are tin, and the icicles let go when you least want them to.",
     "#161b2c", "#0b2532"),
    ("z11_mothglass", "The Moth-Glass Dark", "it only believes in what it can see", (1130, 1250), "Glass that’s only there in your light",
     "moth-glass panes, lamp posts, cages, candle stubs",
     "Near-total dark. Moth-glass only exists inside your lantern’s light, so the path appears where you shine and nowhere else.",
     "#0b2532", "#08070f"),
    ("z12_starwell", "Starwell", "everything’s lighter up here. mistakes too", (1250, 1400), "Low gravity, turning orrery rings",
     "star shards, comet rocks, telescopes, orrery rings, the Moon",
     "Black space, star shards and the turning rings of an orrery. Gravity eases off, the stars are underfoot, and the moon is right there.",
     "#08070f", "#05040f"),
]
ROMAN = "I II III IV V VI VII VIII IX X XI XII".split()
PICS = '<svg viewBox="0 0 24 24" aria-hidden="true"><rect x="3" y="5" width="18" height="14" rx="2" fill="none" stroke="currentColor" stroke-width="2"/><path d="M3 16l5-5 4 4 3-3 6 6" fill="none" stroke="currentColor" stroke-width="2" stroke-linejoin="round"/></svg>'


def block():
    out = ['<ol class="zone-list" id="zone-list">']
    for i, (zid, name, sub, (a, b), new, junk, blurb, top, bot) in enumerate(ZONES):
        n = f"{i + 1:02}"
        e = html.escape
        out.append(f'''  <li class="zone" id="{zid}" data-n="{n}" data-from="{a}" data-to="{b}" data-name="{e(name)}" style="--a:{top};--b:{bot}">
    <div class="z-media">
      <img src="img/zones/{n}-hero.webp" alt="Wick climbing in {e(name)}" loading="lazy" width="1600" height="900">
      <video muted loop playsinline preload="none" data-src="media/zones/{n}.mp4" aria-hidden="true"></video>
      <button class="z-more" type="button" data-zone="{n}">{PICS}More pictures</button>
    </div>
    <div class="z-copy">
      <p class="z-alt"><span>{ROMAN[i]}</span>{a:,}–{b:,} m</p>
      <h3>{e(name)}</h3>
      <p class="z-sub">“{e(sub[0].upper() + sub[1:])}”</p>
      <p>{e(blurb)}</p>
      <p class="z-new"><b>New</b>{e(new)}</p>
      <p class="z-junk">You climb: {e(junk)}</p>
    </div>
  </li>''')
    out.append('</ol>')
    return '\n'.join(out)


if __name__ == '__main__':
    p = f'{ROOT}/site/index.html'
    s = open(p, encoding='utf-8').read()
    s = re.sub(r'<ol class="zone-list" id="zone-list">.*?</ol>', lambda m: block(), s, count=1, flags=re.S)
    open(p, 'w', encoding='utf-8').write(s)
    print('wrote', len(ZONES), 'zones into site/index.html')
