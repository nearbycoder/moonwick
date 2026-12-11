using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    public enum Role { Step, Big, Deco, Special, Hazard }   // Hazard: placed by its own pass (icicles), never as a stop
    public enum Mech { None, Bob, Sway, Spin, Swing, Bounce, Crumble, Updraft, Horn, Sink, Flap, Slippery, Lightning, Icicle, MothGlass, Drift, Bell, Key }
    public enum Surf { Wood, Metal, Stone, Soft, Porcelain, Ice, Glass }
    public enum Prim { Box, Cyl, Sphere }

    /// One kind of junk: which model, how it behaves, and a stand-in shape until the model exists.
    public class PieceDef
    {
        public string model, part;   // part: name of a child that moves (e.g. windmill_Blades)
        public Role role; public Mech mech; public Surf surf;
        public float weight = 1, scale = 1, scaleVar = .12f, tilt = 4;
        public Vector3 size = new Vector3(2, 2, 1.5f);  // stand-in: width, depth, height (metres)
        public Prim prim = Prim.Box;
        public Color tint = Color.gray;
        public PieceDef(string model, Role role, Surf surf, Vector3 size, Prim prim = Prim.Box, Mech mech = Mech.None, float weight = 1)
        { this.model = model; this.role = role; this.surf = surf; this.size = size; this.prim = prim; this.mech = mech; this.weight = weight; }
        public PieceDef W(float w) { weight = w; return this; }
        public PieceDef S(float s, float var = .12f) { scale = s; scaleVar = var; return this; }
        public PieceDef T(float t) { tilt = t; return this; }
        public PieceDef P(string p) { part = p; return this; }
    }

    /// How the sky, sun, fog and grade look at a zone's altitude. Sky.cs blends between neighbours as you climb.
    public class Look
    {
        public Color zenith, horizon, below, sun, ambSky, ambEq, ambGround, fog, cloudTop, cloudShade;
        public float sunIntensity = 1.6f, sunPitch = 40, sunYaw = 30, fogStart = 60, fogDensity = .004f, stars, aurora, cirrus = .5f;
        public float exposure = 0, saturation = 8, contrast = 8, bloom = .6f, temperature = 0, lantern = 1;
        // atmosphere: haze below you, a soft shadowless fill from opposite the sun (night zones), sky rim on silhouettes
        public float heightFog = .02f, fillIntensity = 0, rim = .35f; public Color fillColor = new Color(.6f, .7f, .9f);
    }

    public class Zone
    {
        public int index; public string id, name, subtitle; public float y0, y1;
        public Look look; public List<PieceDef> kit = new List<PieceDef>();
        public string music, ambience; public float gravity = 30;
        public float wind;             // gust push in m/s² (Kite Orchard); 0 = still air
        public Mech feature;           // the zone's new mechanic
        public float difficulty;       // 0..1 base difficulty
        public float RadiusMin = 9, RadiusMax = 26;
        public HopBias bias = new HopBias();                    // how much each kind of hop is favoured here
        public List<Sequence> sequences = new List<Sequence>(); // the zone's signature runs of hops
    }

    /// Multipliers on the chance of each kind of hop in a zone (lift and bounce weight the junk that makes them).
    public class HopBias { public float jump = 1, puff = 1, flt = 1, climb = 1, lift = 1, bounce = 1; }

    /// A run of hops that only this zone asks for, e.g. three crumbling sugar cubes in a row. Course.cs knows how to lay
    /// out each one by name; models lists the junk it uses.
    public class Sequence
    {
        public string name; public int length; public float chance; public string[] models;
        public Sequence(string name, int length, float chance, params string[] models) { this.name = name; this.length = length; this.chance = chance; this.models = models; }
    }

    public static class Zones
    {
        public static readonly List<Zone> All = Make();
        public static Zone At(float y)
        {
            for (int i = All.Count - 1; i >= 0; i--) if (y >= All[i].y0 - .5f) return All[i];
            return All[0];
        }
        public const float SeaY = 0, CloudY = 232;

        static Color H(string h) => Ext.Hex(h);
        static PieceDef P(string m, Role r, Surf s, float w, float d, float h, Prim p = Prim.Box, Mech mech = Mech.None) =>
            new PieceDef(m, r, s, new Vector3(w, d, h), p, mech);

        static List<Zone> Make()
        {
            var z = new List<Zone>();
            Zone Add(string id, string name, string sub, float y0, float y1, Mech feature, Look look, float diff)
            {
                var zone = new Zone { index = z.Count, id = id, name = name, subtitle = sub, y0 = y0, y1 = y1, look = look, feature = feature,
                                      music = "z" + (z.Count + 1).ToString("00"), difficulty = diff };
                z.Add(zone); return zone;
            }

            // 1 — morning harbour
            var h = Add("z01_harbor", "Saltlantern Harbor", "where the light went out", 0, 100, Mech.Bob, new Look
            {
                zenith = H("#3E7FCB"), horizon = H("#CFE3F2"), below = H("#7FA6C0"), sun = H("#FFE7C4"), sunIntensity = 2.1f, sunPitch = 24, sunYaw = 60,
                ambSky = H("#8DB4DA"), ambEq = H("#A9B9C4"), ambGround = H("#4E5F6B"), fog = H("#BFD4E4"), fogStart = 70, fogDensity = .0035f,
                cloudTop = H("#F4F7FA"), cloudShade = H("#8FA3B8"), cirrus = .55f, saturation = 6, temperature = -4
            }, .1f);
            h.ambience = "amb_harbor"; h.RadiusMin = 10;
            h.kit.AddRange(new[]
            {
                P("rowboat_a", Role.Step, Surf.Wood, 1.8f, 5.5f, .8f, Prim.Box, Mech.Bob), P("rowboat_b", Role.Step, Surf.Wood, 1.8f, 5.5f, .8f, Prim.Box, Mech.Bob),
                P("buoy_a", Role.Special, Surf.Metal, 2, 2, 2.2f, Prim.Cyl, Mech.Bob).W(1.2f), P("buoy_b", Role.Special, Surf.Metal, 2.5f, 2.5f, 3, Prim.Cyl, Mech.Bob),
                P("crate_a", Role.Step, Surf.Wood, 1.6f, 1.6f, 1.6f).W(1.4f), P("crate_b", Role.Step, Surf.Wood, 1.8f, 1.8f, 3),
                P("barrel", Role.Step, Surf.Wood, 1.1f, 1.1f, 1.4f, Prim.Cyl), P("lobster_pot", Role.Step, Surf.Wood, 1.8f, 1.2f, 1),
                P("anchor", Role.Step, Surf.Metal, 2.5f, 6, 2), P("pier_plank", Role.Big, Surf.Wood, 2, 6, 1.5f).W(.8f),
                P("mooring_post", Role.Step, Surf.Metal, 1.4f, .8f, 1.2f, Prim.Cyl), P("net_float", Role.Deco, Surf.Glass, 1.2f, 1.2f, 1.2f, Prim.Sphere),
            });

            // 2 — noon rooftops
            var r = Add("z02_rooftops", "Washday Rooftops", "somebody's laundry got further than their house", 100, 200, Mech.Bounce, new Look
            {
                zenith = H("#2F74D0"), horizon = H("#D6E7F5"), below = H("#9CB6CC"), sun = H("#FFF3DC"), sunIntensity = 2.4f, sunPitch = 58, sunYaw = 20,
                ambSky = H("#93BCE6"), ambEq = H("#B9C3C9"), ambGround = H("#6A5E55"), fog = H("#C9DCEB"), fogStart = 80, fogDensity = .003f,
                cloudTop = H("#FFFFFF"), cloudShade = H("#98AABF"), cirrus = .35f, saturation = 10, contrast = 10
            }, .2f);
            r.ambience = "amb_roofs";
            r.kit.AddRange(new[]
            {
                P("roof_a", Role.Big, Surf.Stone, 6, 5, 3), P("roof_b", Role.Big, Surf.Stone, 5, 5, 2.5f),
                P("chimney", Role.Special, Surf.Stone, 1.6f, 1.6f, 4, Prim.Box, Mech.Updraft).W(.8f),
                P("bedsheet", Role.Special, Surf.Soft, 4.4f, 1.2f, 4, Prim.Box, Mech.Bounce).P("bedsheet_Sheet").W(.9f),
                P("washtub", Role.Step, Surf.Metal, 2, 2, 1, Prim.Cyl), P("basket", Role.Step, Surf.Soft, 1.5f, 1.2f, 1, Prim.Cyl),
                P("drainpipe", Role.Step, Surf.Metal, 6, .6f, .6f, Prim.Cyl).W(.8f), P("weathercock", Role.Deco, Surf.Metal, 1, 2, 3),
                P("window_box", Role.Step, Surf.Wood, 3, 1, 2.5f), P("door_slab", Role.Step, Surf.Wood, 1.6f, 3, .3f),
            });

            // 3 — warm afternoon tea
            var t = Add("z03_teatime", "Teatime Tumble", "three hundred metres up, and nobody's poured", 200, 305, Mech.Crumble, new Look
            {
                zenith = H("#3A6FC0"), horizon = H("#F2DCC0"), below = H("#C7B6A6"), sun = H("#FFDDA8"), sunIntensity = 2.2f, sunPitch = 34, sunYaw = -20,
                ambSky = H("#9DB5D8"), ambEq = H("#D8C2A8"), ambGround = H("#7A5C4C"), fog = H("#E8D6C2"), fogStart = 80, fogDensity = .0028f,
                cloudTop = H("#FFF5E8"), cloudShade = H("#B49C92"), cirrus = .6f, saturation = 12, temperature = 8
            }, .3f);
            t.ambience = "amb_tea";
            t.kit.AddRange(new[]
            {
                P("teacup", Role.Step, Surf.Porcelain, 5, 5, 3, Prim.Cyl).W(1.1f), P("saucer", Role.Big, Surf.Porcelain, 7, 7, .6f, Prim.Cyl),
                P("teapot", Role.Big, Surf.Porcelain, 5, 4, 6, Prim.Cyl).W(.6f), P("sugar_cube", Role.Special, Surf.Stone, 1.5f, 1.5f, 1.5f, Prim.Box, Mech.Crumble).W(1.6f),
                P("sugar_bowl", Role.Step, Surf.Porcelain, 4, 4, 2.5f, Prim.Cyl), P("spoon", Role.Step, Surf.Metal, 1.6f, 8, .5f),
                P("kettle", Role.Special, Surf.Metal, 4, 3, 4, Prim.Cyl, Mech.Updraft).W(.8f), P("cake_slice", Role.Step, Surf.Soft, 3, 4, 2.5f),
                P("biscuit", Role.Step, Surf.Stone, 3, 3, .5f, Prim.Cyl), P("cake_stand", Role.Big, Surf.Porcelain, 4, 4, 6, Prim.Cyl).W(.5f),
            });

            // 4 — windy golden orchard
            var k = Add("z04_kites", "Kite Orchard", "the wind decides", 305, 415, Mech.Sway, new Look
            {
                zenith = H("#3B66B0"), horizon = H("#F5D79A"), below = H("#C9A979"), sun = H("#FFD08A"), sunIntensity = 2.1f, sunPitch = 22, sunYaw = 70,
                ambSky = H("#90A8D0"), ambEq = H("#D6B98A"), ambGround = H("#6B5236"), fog = H("#F0D7A8"), fogStart = 70, fogDensity = .003f,
                cloudTop = H("#FFEBC9"), cloudShade = H("#B08A6A"), cirrus = .8f, saturation = 14, temperature = 12, bloom = .7f
            }, .4f);
            k.ambience = "amb_orchard"; k.wind = 9;
            k.kit.AddRange(new[]
            {
                P("kite_diamond", Role.Special, Surf.Soft, 3, 4, .4f, Prim.Box, Mech.Sway).W(1.4f), P("kite_box", Role.Special, Surf.Soft, 2, 2, 3, Prim.Box, Mech.Sway),
                P("windmill", Role.Special, Surf.Wood, 4, 4, 8, Prim.Cyl, Mech.Spin).P("windmill_Blades").W(.35f),
                P("weathervane", Role.Special, Surf.Metal, 1, 5, 3, Prim.Box, Mech.Spin).P("weathervane_Arrow").W(.5f),
                P("tree_crown", Role.Big, Surf.Soft, 8, 8, 6, Prim.Sphere).W(.7f), P("spool", Role.Step, Surf.Wood, 2, 2, 2, Prim.Cyl),
                P("ladder", Role.Step, Surf.Wood, 1, 6, .3f), P("hay_bale", Role.Step, Surf.Soft, 2, 2, 2, Prim.Cyl), P("wheelbarrow", Role.Step, Surf.Wood, 1.4f, 2.5f, 1),
            });

            // 5 — amber clockwork
            var b = Add("z05_belfry", "Clockwork Belfry", "it still keeps time", 415, 530, Mech.Spin, new Look
            {
                zenith = H("#35508F"), horizon = H("#F0B474"), below = H("#9C7356"), sun = H("#FFBE73"), sunIntensity = 2.0f, sunPitch = 15, sunYaw = 110,
                ambSky = H("#7E8DB8"), ambEq = H("#C9966A"), ambGround = H("#4E3628"), fog = H("#E5AE7C"), fogStart = 60, fogDensity = .0034f,
                cloudTop = H("#FFD4A2"), cloudShade = H("#8E6250"), cirrus = .7f, saturation = 14, temperature = 18, contrast = 12, bloom = .8f
            }, .5f);
            b.ambience = "amb_belfry";
            b.kit.AddRange(new[]
            {
                P("gear_large", Role.Special, Surf.Metal, 8, 8, .8f, Prim.Cyl, Mech.Spin).W(1.2f), P("gear_small", Role.Special, Surf.Metal, 4, 4, .7f, Prim.Cyl, Mech.Spin).W(1.2f),
                P("pendulum", Role.Special, Surf.Metal, 2, 2, 8, Prim.Cyl, Mech.Swing).W(.6f),
                P("clock_face", Role.Big, Surf.Stone, 10, 10, 1, Prim.Cyl).W(.4f), P("bell", Role.Special, Surf.Metal, 3, 3, 3, Prim.Cyl, Mech.Bell).W(.6f),
                P("shaft", Role.Step, Surf.Metal, 10, .8f, .8f, Prim.Cyl), P("beam", Role.Step, Surf.Wood, 8, .8f, .8f),
                P("chime_tubes", Role.Deco, Surf.Metal, 2, 1, 4), P("escapement", Role.Deco, Surf.Metal, 3, .5f, 3),
            });

            // 6 — teal dusk library
            var l = Add("z06_library", "Drowned Library", "quiet, please. fall quietly", 530, 650, Mech.Flap, new Look
            {
                zenith = H("#1E3A6A"), horizon = H("#6FB3B0"), below = H("#2E5A62"), sun = H("#F5C79A"), sunIntensity = 1.5f, sunPitch = 9, sunYaw = 150,
                ambSky = H("#4F78A0"), ambEq = H("#5E8D8A"), ambGround = H("#223A40"), fog = H("#5C9C9E"), fogStart = 45, fogDensity = .0045f,
                cloudTop = H("#C6E2DC"), cloudShade = H("#3E6A72"), cirrus = .5f, saturation = 6, temperature = -6, contrast = 14, bloom = .9f, lantern = 1.3f
            }, .55f);
            l.ambience = "amb_library";
            l.kit.AddRange(new[]
            {
                P("book_a", Role.Step, Surf.Wood, 3, 4, .8f).W(1.2f), P("book_b", Role.Step, Surf.Wood, 3, 4.5f, 1), P("book_c", Role.Step, Surf.Wood, 2.6f, 3.4f, .7f),
                P("book_open", Role.Special, Surf.Wood, 6, 4, .6f, Prim.Box, Mech.Flap).W(1.1f),
                P("bookshelf", Role.Big, Surf.Wood, 4, 1.4f, 6).W(.6f), P("ladder_rolling", Role.Deco, Surf.Wood, 1.2f, 5, .3f),
                P("globe", Role.Step, Surf.Wood, 3, 3, 4, Prim.Sphere), P("inkwell", Role.Special, Surf.Glass, 2, 2, 1.6f, Prim.Cyl, Mech.Slippery),
                P("quill", Role.Deco, Surf.Soft, 1, 6, .5f), P("scroll", Role.Step, Surf.Soft, 3, 1, 1, Prim.Cyl), P("reading_lamp", Role.Deco, Surf.Metal, 1.5f, 1.5f, 3, Prim.Cyl),
            });

            // 7 — sunset carnival
            var c = Add("z07_carnival", "Carnival Adrift", "everything here was built to make you dizzy", 650, 770, Mech.Bounce, new Look
            {
                zenith = H("#3A2A78"), horizon = H("#FF8A6A"), below = H("#7A3E62"), sun = H("#FF9A5C"), sunIntensity = 1.9f, sunPitch = 6, sunYaw = -150,
                ambSky = H("#7468B0"), ambEq = H("#D07878"), ambGround = H("#3E2238"), fog = H("#E98A84"), fogStart = 60, fogDensity = .0034f,
                cloudTop = H("#FFB79A"), cloudShade = H("#80466A"), cirrus = .85f, saturation = 18, temperature = 14, contrast = 14, bloom = 1f, lantern = 1.2f
            }, .6f);
            c.ambience = "amb_carnival";
            c.kit.AddRange(new[]
            {
                P("drum", Role.Special, Surf.Soft, 3, 3, 2, Prim.Cyl, Mech.Bounce).W(1.1f), P("drum_small", Role.Special, Surf.Soft, 1.6f, 1.6f, 1.2f, Prim.Cyl, Mech.Bounce),
                P("carousel", Role.Special, Surf.Wood, 8, 8, 4, Prim.Cyl, Mech.Spin).W(.5f), P("piano", Role.Big, Surf.Wood, 3, 5, 2.5f).W(.6f),
                P("piano_key_w", Role.Special, Surf.Wood, .5f, 2.4f, .4f, Prim.Box, Mech.Sink).W(1.1f), P("piano_key_b", Role.Special, Surf.Wood, .3f, 1.5f, .5f, Prim.Box, Mech.Sink).W(.6f),
                P("balloon_bunch", Role.Step, Surf.Soft, 3, 3, 3, Prim.Sphere), P("ticket_booth", Role.Step, Surf.Wood, 3, 3, 3),
                P("horn", Role.Special, Surf.Metal, 3, 4, 3, Prim.Cyl, Mech.Horn).W(.5f), P("pin", Role.Deco, Surf.Wood, .6f, .6f, 2, Prim.Cyl), P("bulb_string", Role.Deco, Surf.Glass, 6, .3f, .3f),
            });

            // 8 — violet twilight cloudwood
            var w = Add("z08_cloudwood", "Cloudwood", "soft-looking. it's lying", 770, 890, Mech.Sink, new Look
            {
                zenith = H("#1F1850"), horizon = H("#8F74C8"), below = H("#3A2C66"), sun = H("#C9A6FF"), sunIntensity = 1.0f, sunPitch = 4, sunYaw = -120,
                ambSky = H("#5A4E9A"), ambEq = H("#6E5A9A"), ambGround = H("#221A3A"), fog = H("#6E5CA0"), fogStart = 50, fogDensity = .0042f,
                cloudTop = H("#C8B6F0"), cloudShade = H("#4A3A78"), stars = .35f, cirrus = .4f, saturation = 16, contrast = 12, bloom = 1.2f, lantern = 1.5f, exposure = .1f,
                fillIntensity = .15f, fillColor = H("#9C8CE0"), rim = .5f
            }, .65f);
            w.ambience = "amb_cloudwood";
            w.kit.AddRange(new[]
            {
                P("mushroom_a", Role.Special, Surf.Soft, 5, 5, 5, Prim.Cyl, Mech.Bounce).W(.9f), P("mushroom_b", Role.Step, Surf.Soft, 4, 4, 5, Prim.Cyl),
                P("toadstool", Role.Special, Surf.Soft, 3, 3, 3, Prim.Cyl, Mech.Bounce), P("lily_pad", Role.Special, Surf.Soft, 3.5f, 3.5f, .3f, Prim.Cyl, Mech.Sink).W(1.5f),
                P("dandelion", Role.Special, Surf.Soft, 2.5f, 2.5f, 3, Prim.Sphere, Mech.Drift).W(1.1f), P("snail_shell", Role.Step, Surf.Stone, 4, 3, 3, Prim.Sphere),
                P("glowcap", Role.Deco, Surf.Soft, 1, 1, 1, Prim.Cyl), P("fern", Role.Deco, Surf.Soft, 2, 2, 3), P("cloud_puff", Role.Big, Surf.Soft, 6, 6, 2.5f, Prim.Sphere).W(.7f),
            });

            // 9 — storm foundry
            var f = Add("z09_foundry", "Thunderhead Foundry", "if a rod starts humming, move", 890, 1010, Mech.Lightning, new Look
            {
                zenith = H("#151A26"), horizon = H("#4A5466"), below = H("#1C2230"), sun = H("#9FB2D8"), sunIntensity = 1.25f, sunPitch = 50, sunYaw = 40,
                ambSky = H("#5E6C8E"), ambEq = H("#565C70"), ambGround = H("#1A1A20"), fog = H("#3A4252"), fogStart = 30, fogDensity = .0065f,
                cloudTop = H("#6A7690"), cloudShade = H("#262E40"), cirrus = 0, saturation = -10, contrast = 14, bloom = 1.1f, lantern = 1.6f, exposure = .35f,
                heightFog = .035f, fillIntensity = .4f, fillColor = H("#A8B8E8"), rim = .8f
            }, .75f);
            f.ambience = "amb_storm";
            f.kit.AddRange(new[]
            {
                P("anvil", Role.Step, Surf.Metal, 1.5f, 3, 1.6f), P("chain_hang", Role.Special, Surf.Metal, 1.2f, 1.2f, 8, Prim.Cyl, Mech.Swing).W(.8f),
                P("lightning_rod", Role.Special, Surf.Metal, 2, 2, 5, Prim.Cyl, Mech.Lightning).W(.8f), P("girder", Role.Step, Surf.Metal, 10, .8f, 1).W(1.2f),
                P("crucible", Role.Step, Surf.Metal, 3, 3, 2.5f, Prim.Cyl), P("bellows", Role.Step, Surf.Wood, 2, 4, 1.2f), P("horseshoe", Role.Step, Surf.Metal, 2.5f, 2.5f, .4f),
                P("iron_plate", Role.Big, Surf.Metal, 4, 4, .4f), P("storm_cloud", Role.Deco, Surf.Soft, 10, 10, 5, Prim.Sphere),
            });

            // 10 — aurora night
            var a = Add("z10_aurora", "Aurora Glasswind", "your feet are tin. this will go badly", 1010, 1130, Mech.Slippery, new Look
            {
                zenith = H("#060B22"), horizon = H("#1E4A62"), below = H("#0C1A2C"), sun = H("#9FE8E0"), sunIntensity = .7f, sunPitch = 35, sunYaw = -60,
                ambSky = H("#2A5A78"), ambEq = H("#1E3E52"), ambGround = H("#0A1420"), fog = H("#173448"), fogStart = 50, fogDensity = .0045f,
                cloudTop = H("#4A7890"), cloudShade = H("#10283A"), stars = .9f, aurora = 1, cirrus = 0, saturation = 10, contrast = 12, bloom = 1.2f, lantern = 1.8f, temperature = -12,
                fillIntensity = .18f, fillColor = H("#8FE6D8"), rim = .6f
            }, .8f);
            a.ambience = "amb_aurora";
            a.kit.AddRange(new[]
            {
                P("ice_a", Role.Special, Surf.Ice, 4, 3, 1.5f, Prim.Box, Mech.Slippery).W(1.3f), P("ice_b", Role.Special, Surf.Ice, 5, 4, 2, Prim.Box, Mech.Slippery),
                P("prism", Role.Step, Surf.Glass, 2.5f, 2.5f, 4, Prim.Cyl), P("icicle", Role.Hazard, Surf.Ice, 1, 1, 2.5f, Prim.Cyl, Mech.Icicle).W(.5f),
                P("frozen_bell", Role.Step, Surf.Ice, 3, 3, 3, Prim.Cyl), P("bottle", Role.Step, Surf.Glass, 1.4f, 4, 1.4f, Prim.Cyl),
                P("snow_lantern", Role.Deco, Surf.Stone, 1, 1, 1.2f, Prim.Cyl), P("ice_arch", Role.Big, Surf.Ice, 8, 2, 5).W(.4f),
            });

            // 11 — the dark
            var m = Add("z11_mothglass", "The Moth-Glass Dark", "it only believes in what it can see", 1130, 1250, Mech.MothGlass, new Look
            {
                // a dim violet backdrop (sky, haze and the whirlwind's wall) so the spire and the next landing read as
                // silhouettes; the junk itself stays dark until Wick's lantern reaches it
                zenith = H("#110D2E"), horizon = H("#30265A"), below = H("#161126"), sun = H("#6C5A8A"), sunIntensity = .25f, sunPitch = 60, sunYaw = 0,
                ambSky = H("#2C2244"), ambEq = H("#201A32"), ambGround = H("#06050A"), fog = H("#1E1834"), fogStart = 18, fogDensity = .012f,
                cloudTop = H("#1E1A34"), cloudShade = H("#08070E"), stars = .5f, cirrus = 0, saturation = 4, contrast = 16, bloom = 1.4f, lantern = 2.4f, exposure = .35f,
                fillIntensity = .7f, fillColor = H("#8E7CC8"), rim = 1.1f
            }, .85f);
            m.ambience = "amb_dark";
            m.kit.AddRange(new[]
            {
                P("mothglass_pane", Role.Special, Surf.Glass, 3, 2, .2f, Prim.Box, Mech.MothGlass).W(1.6f), P("mothglass_disc", Role.Special, Surf.Glass, 2.5f, 2.5f, .2f, Prim.Cyl, Mech.MothGlass).W(1.2f),
                P("lamp_post", Role.Step, Surf.Metal, 1.2f, 1.2f, 5, Prim.Cyl), P("cage", Role.Step, Surf.Metal, 3, 3, 3, Prim.Cyl), P("candle_stub", Role.Step, Surf.Soft, 1.5f, 1.5f, 1.5f, Prim.Cyl),
                P("moth", Role.Deco, Surf.Soft, 3, 1.5f, .5f), P("lantern_hanging", Role.Deco, Surf.Metal, 1, 1, 2, Prim.Cyl),
            });

            // 12 — space and the moon
            var s = Add("z12_starwell", "Starwell", "everything's lighter up here. mistakes too", 1250, 1400, Mech.Spin, new Look
            {
                zenith = H("#000003"), horizon = H("#0A0C24"), below = H("#020208"), sun = H("#E8E2FF"), sunIntensity = 1.9f, sunPitch = 25, sunYaw = 140,
                ambSky = H("#4A5292"), ambEq = H("#2E3262"), ambGround = H("#06060E"), fog = H("#080A1C"), fogStart = 120, fogDensity = .0018f,
                cloudTop = H("#2A2E5A"), cloudShade = H("#05050C"), stars = 1, cirrus = 0, saturation = 12, contrast = 10, bloom = 1.1f, lantern = 1.6f, exposure = .3f,
                heightFog = .01f, fillIntensity = .6f, fillColor = H("#B4BCFF"), rim = .8f
            }, .9f);
            s.ambience = "amb_space"; s.gravity = 15; s.RadiusMax = 30;
            s.kit.AddRange(new[]
            {
                P("star_shard", Role.Step, Surf.Glass, 3, 3, .8f).W(1.3f), P("comet_rock", Role.Step, Surf.Stone, 4, 4, 3, Prim.Sphere),
                P("telescope", Role.Deco, Surf.Metal, 3, 6, 4), P("orrery_ring", Role.Special, Surf.Metal, 12, 12, .5f, Prim.Cyl, Mech.Spin).W(.5f),
                P("planet_small", Role.Step, Surf.Stone, 3, 3, 3, Prim.Sphere).W(.9f),
            });
            Routes(z);
            return z;
        }

        /// What each zone asks of you. Difficulty rises evenly from the harbour (.08) to the Starwell (.905); Course.cs
        /// shapes it inside each beacon segment. Each zone also favours its own kinds of hop and has signature runs.
        static void Routes(List<Zone> z)
        {
            foreach (var zone in z) zone.difficulty = .08f + .075f * zone.index;
            void B(int i, float jump, float puff, float flt, float climb, float lift = 1, float bounce = 1) =>
                z[i].bias = new HopBias { jump = jump, puff = puff, flt = flt, climb = climb, lift = lift, bounce = bounce };
            B(0, 1.4f, .6f, 0, 1.1f);                    // harbour: plain hops across the boats
            B(1, 1f, .5f, .3f, 1.6f, 3f, 1.3f);          // rooftops: clambers, chimney lifts and sheets
            B(2, 1.3f, .9f, .3f, .5f, 2.6f, 1);          // teatime: sugar sprints and kettle lifts
            B(3, .7f, 1.5f, 2.2f, .5f);                  // kite orchard: the lantern carries you
            B(4, 1f, .8f, .5f, 1.8f);                    // belfry: climbing the works
            B(5, .9f, .8f, .5f, 2.4f);                   // library: up the shelves
            B(6, .9f, .7f, .4f, .4f, 1, 2.2f);           // carnival: everything bounces
            B(7, 1.5f, .6f, .9f, .4f, 1, 1.2f);          // cloudwood: soft hops that sink
            B(8, .7f, 1.7f, .6f, 1.4f);                  // foundry: girders and puffs
            B(9, .7f, 1.8f, 1f, .6f);                    // aurora: slides into puffs
            B(10, .6f, 1.6f, 1.4f, .6f);                 // the dark: long lantern hops onto panes you only see late
            B(11, .8f, 1.8f, .5f, 1.3f);                 // starwell: long rising low-gravity leaps and tall bounds
            z[1].sequences.Add(new Sequence("chimney lift", 2, 1, "chimney"));
            z[2].sequences.Add(new Sequence("sugar sprint", 3, 1, "sugar_cube"));
            z[2].sequences.Add(new Sequence("chimney lift", 2, 1, "kettle"));
            z[3].sequences.Add(new Sequence("kite chain", 3, 1, "kite_diamond", "kite_box"));
            z[4].sequences.Add(new Sequence("gear ride", 1, 1, "gear_large"));
            z[5].sequences.Add(new Sequence("shelf climb", 3, 1, "book_b", "book_a", "book_c"));
            z[6].sequences.Add(new Sequence("drum line", 3, 1, "drum", "drum_small"));
            z[7].sequences.Add(new Sequence("lily run", 3, 1, "lily_pad"));
            z[8].sequences.Add(new Sequence("girder walk", 2, 1, "girder"));
            z[9].sequences.Add(new Sequence("ice slide", 2, 1, "ice_b", "ice_a"));
            z[10].sequences.Add(new Sequence("blind float", 2, 1, "mothglass_pane"));
            z[11].sequences.Add(new Sequence("long leap", 2, 1, "star_shard", "comet_rock"));
        }
    }
}
