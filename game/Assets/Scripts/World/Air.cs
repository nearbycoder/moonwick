using UnityEngine;
using PS = UnityEngine.ParticleSystem;

namespace MW
{
    /// Air you can see: a box of motes 40 x 30 x 40 m that follows the camera, styled per zone (harbour spray, rooftop lint,
    /// tea steam, orchard leaves, belfry dust, library ink, carnival confetti, cloudwood spores, foundry rain, aurora snow,
    /// moths round the lantern in the Dark, starwell stardust). Two particle systems take turns so a zone change crossfades
    /// over 3 s, and the first time you reach a zone a stream of its motes rushes past the camera. Made by Sky.
    public class Air : MonoBehaviour
    {
        public static Air I;
        /// Most motes alive at once (both systems together); half on web and phone quality.
        public const int Budget = 120;
        public static int Alive => I ? I.layers[0].ps.particleCount + I.layers[1].ps.particleCount : 0;
        /// The most seen alive since this was last reset, for the budget check.
        public static int Peak;
        public const float Fade = 3;

        // cells of the mote atlas, in the 4x4 layout iteration 10 gives Fx
        const int Dot = 0, Smoke = 1, Streak = 2, Star = 3, Ring = 4, Leaf = 5, Confetti = 6, Moth = 7, Snow = 8, Rain = 9;

        /// How one zone's air looks. rate x life stays under the budget, so the box is full without being capped.
        class Style
        {
            public string name; public int cell; public Color a, b; public Color[] palette; public float s0, s1, life, rate, noise, spin;
            public Vector3 drift; public bool add, stretch, lantern;
        }
        static Style S(string name, int cell, string a, string b, float s0, float s1, float life, float rate, Vector3 drift, float noise, float spin = 0, bool add = false) =>
            new Style { name = name, cell = cell, a = Ext.Hex(a), b = Ext.Hex(b), s0 = s0, s1 = s1, life = life, rate = rate, drift = drift, noise = noise, spin = spin, add = add };
        static readonly Style[] Styles =
        {
            S("harbour spray", Dot, "#EAF6FFB0", "#BFDCEF80", .04f, .11f, 1.6f, 70, new Vector3(1.2f, .5f, .3f), .8f),
            S("rooftop lint", Smoke, "#F6F2EAD0", "#D9D2C6A0", .05f, .12f, 1.6f, 66, new Vector3(.8f, .15f, .5f), 1.1f, 1.5f),
            S("tea steam", Smoke, "#FFFFFF40", "#FFF1E030", .5f, 1.1f, 1.7f, 60, new Vector3(.2f, .9f, 0), .6f, .6f),
            S("orchard leaves", Leaf, "#E0A63A", "#8FA83C", .12f, .24f, 1.6f, 68, new Vector3(3.2f, -.5f, 1.2f), 1.4f, 4),
            S("belfry dust", Dot, "#FFC98AA0", "#FFE2B070", .025f, .06f, 1.8f, 62, new Vector3(.15f, .1f, .1f), .35f, 0, true),
            S("library ink", Smoke, "#0E2A30D0", "#22464CA0", .06f, .14f, 1.7f, 62, new Vector3(.1f, -.45f, .1f), .5f, .8f),
            new Style { name = "carnival confetti", cell = Confetti, palette = new[] { Ext.Hex("#FF5A6E"), Ext.Hex("#FFD25A"), Ext.Hex("#5AD2FF"), Ext.Hex("#8CFF7A"), Ext.Hex("#C77DFF"), Ext.Hex("#FFF6E8") },
                        s0 = .07f, s1 = .13f, life = 1.6f, rate = 70, drift = new Vector3(.4f, -1.1f, .2f), noise = 1.2f, spin = 6 },
            S("cloudwood spores", Dot, "#C9A6FF", "#7FF0E0", .03f, .08f, 1.8f, 62, new Vector3(0, .3f, 0), .6f, 0, true),
            new Style { name = "foundry rain", cell = Rain, a = Ext.Hex("#AFC3DD90"), b = Ext.Hex("#D0DCEB70"), s0 = .025f, s1 = .04f, life = 1, rate = 110,
                        drift = new Vector3(-2.5f, -22, -1), stretch = true },
            S("aurora snow", Snow, "#FFFFFF", "#D8F0FF", .05f, .11f, 1.8f, 62, new Vector3(.4f, -1.1f, .2f), .7f, 1.2f),
            // a few dozen that live long enough to circle, not a cloud that hides Wick in the darkest zone
            new Style { name = "moths", cell = Moth, a = Ext.Hex("#EADCC4"), b = Ext.Hex("#C8B8A0"), s0 = .1f, s1 = .17f, life = 3.2f, rate = 9, lantern = true },
            S("starwell stardust", Star, "#FFFFFF", "#AFC4FF", .03f, .1f, 1.8f, 62, new Vector3(.1f, .05f, .1f), .25f, 0, true),
        };
        public static string StyleName(int zone) => Styles[Mathf.Clamp(zone, 0, Styles.Length - 1)].name;

        class Layer { public PS ps; public ParticleSystemRenderer r; public int style = -1; public float w, target; }
        readonly Layer[] layers = new Layer[2];
        int active;
        Material soft, add;
        readonly PS.Particle[] buf = new PS.Particle[Budget];
        float scatter, burstT; int lastSeen = -1, burstLeft, burstStyle = -1; bool cleared, hooked;

        void Awake()
        {
            I = this;
            soft = new Material(Shader.Find("MW/Particle")) { name = "Air soft" };
            soft.SetTexture("_Tex", Atlas()); soft.SetFloat("_Add", 0); soft.SetFloat("_Soft", 1); soft.SetFloat("_Near", 1.2f);
            add = new Material(Shader.Find("MW/Particle")) { name = "Air add" };
            add.SetTexture("_Tex", Atlas()); add.SetFloat("_Add", 1); add.SetFloat("_Boost", 2); add.SetFloat("_Near", 1.2f);
            layers[0] = Make("Air A"); layers[1] = Make("Air B");
        }

        Layer Make(string name)
        {
            var g = new GameObject(name); g.transform.SetParent(transform, false);
            var ps = g.AddComponent<PS>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.playOnAwake = false; m.loop = true; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = Budget;
            m.startSpeed = 0; m.startRotation = new PS.MinMaxCurve(0, Mathf.PI * 2);
            var em = ps.emission; em.rateOverTime = 0;
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                                                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .18f), new GradientAlphaKey(1, .72f), new GradientAlphaKey(0, 1) });
            col.color = gr;
            var ts = ps.textureSheetAnimation; ts.enabled = true; ts.mode = ParticleSystemAnimationMode.Grid; ts.numTilesX = 4; ts.numTilesY = 4;
            ts.animation = ParticleSystemAnimationType.WholeSheet; ts.cycleCount = 1;
            var nz = ps.noise; nz.quality = ParticleSystemNoiseQuality.Low; nz.frequency = .25f; nz.scrollSpeed = .2f; nz.damping = true;
            var r = g.GetComponent<ParticleSystemRenderer>(); r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.maxParticleSize = .08f; r.sharedMaterial = soft;
            ps.Play();
            return new Layer { ps = ps, r = r };
        }

        /// Restyles a layer for a zone. Whatever it still had alive goes, so old motes never turn into new ones.
        void Apply(Layer L, int zone)
        {
            var s = Styles[zone]; L.style = zone; L.w = 0; var ps = L.ps;
            ps.Clear();
            var m = ps.main;
            m.startLifetime = new PS.MinMaxCurve(s.life * .8f, s.life * 1.2f);
            m.startSize = new PS.MinMaxCurve(s.s0, s.s1);
            if (s.palette != null)
            {
                var keys = new GradientColorKey[s.palette.Length];
                for (int i = 0; i < keys.Length; i++) keys[i] = new GradientColorKey(s.palette[i], (i + 1f) / keys.Length);
                var g = new Gradient { mode = GradientMode.Fixed }; g.SetKeys(keys, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 1) });
                m.startColor = new PS.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
            }
            else m.startColor = new PS.MinMaxGradient(s.a, s.b);
            var v = ps.velocityOverLifetime; v.enabled = !s.lantern; v.space = ParticleSystemSimulationSpace.World;
            v.x = new PS.MinMaxCurve(s.drift.x * .6f, s.drift.x * 1.4f); v.y = new PS.MinMaxCurve(s.drift.y * .6f, s.drift.y * 1.4f); v.z = new PS.MinMaxCurve(s.drift.z * .6f, s.drift.z * 1.4f);
            var nz = ps.noise; nz.enabled = s.noise > 0; nz.strength = s.noise;
            var rot = ps.rotationOverLifetime; rot.enabled = s.spin > 0; rot.z = new PS.MinMaxCurve(-s.spin, s.spin);
            var ts = ps.textureSheetAnimation; ts.frameOverTime = new PS.MinMaxCurve((s.cell + .5f) / 16f);
            var sh = ps.shape; sh.enabled = true;
            // the shape's scale also stretches a sphere, so the box's 40 x 30 x 40 must not carry over to the moths
            if (s.lantern) { sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 2.6f; sh.scale = Vector3.one; }
            else { sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(40, 30, 40); }
            L.r.sharedMaterial = s.add ? add : soft;
            L.r.renderMode = s.stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            if (s.stretch) { L.r.lengthScale = 12; L.r.velocityScale = .02f; }
        }

        void Update()
        {
            var cam = Camera.main;
            if (!Vista.On || !cam)
            {
                if (!cleared) foreach (var L in layers) { var e = L.ps.emission; e.rateOverTime = 0; L.ps.Clear(); }
                cleared = true; return;
            }
            cleared = false;
            float dt = Time.deltaTime; bool lite = Vista.Lite; int budget = lite ? Budget / 2 : Budget;
            if (!hooked && Wick.I) { hooked = true; Wick.I.Puffed += Scatter; }

            // which zone: the game's (it has hysteresis at the boundaries), or the camera's before there is one
            int zone = Game.I && Game.I.zoneIndex >= 0 ? Game.I.zoneIndex : Zones.At(cam.transform.position.y).index;
            zone = Mathf.Clamp(zone, 0, Styles.Length - 1);
            var cur = layers[active];
            if (cur.style != zone)
            {
                var other = layers[1 - active];
                if (cur.style < 0) Apply(cur, zone);                  // the very first style: no fade in from nothing
                else
                {
                    if (other.style != zone) Apply(other, zone);
                    active = 1 - active; cur = other;
                }
                if (cur.w <= 0 && layers[1 - active].style < 0) cur.w = 1;
            }
            cur.target = 1; layers[1 - active].target = 0;

            Vector3 cp = cam.transform.position, fwd = cam.transform.forward.Flat();
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
            for (int i = 0; i < 2; i++)
            {
                var L = layers[i]; if (L.style < 0) continue;
                var s = Styles[L.style];
                L.w = Mathf.MoveTowards(L.w, L.target, dt / Fade);
                // the box sits a little ahead of the camera, so few motes are wasted behind it
                L.ps.transform.position = s.lantern && Wick.I ? Lantern() : cp + fwd * 8;
                var em = L.ps.emission; em.rateOverTime = s.rate * L.w * (lite ? .5f : 1);
                if (s.lantern && L.ps.particleCount > 0) Moths(L, dt);
            }
            // together the two layers never go over the budget: each may only grow into the free room, split by how far it
            // has faded in (both caps against last frame's counts could otherwise add up to more). A first-entry stream
            // takes all of it, or the old zone's full box would leave it no room at all.
            int c0 = layers[0].ps.particleCount, c1 = layers[1].ps.particleCount, free = Mathf.Max(0, budget - c0 - c1);
            float w0 = layers[0].style < 0 ? 0 : layers[0].w, w1 = layers[1].style < 0 ? 0 : layers[1].w;
            for (int i = 0; i < 2; i++)
            {
                float share = burstLeft > 0 ? (i == active ? 1 : 0) : (i == 0 ? w0 : w1) / Mathf.Max(w0 + w1, 1e-3f);
                var m = layers[i].ps.main; int cap = (i == 0 ? c0 : c1) + Mathf.FloorToInt(free * share);
                if (m.maxParticles != cap) m.maxParticles = cap;
            }
            scatter -= dt;
            Burst(cp, cam.transform.forward, dt, lite);
            Peak = Mathf.Max(Peak, Alive);
        }

        static Vector3 Lantern() => Wick.I.transform.position + Vector3.up * .78f;

        /// The first time a zone is reached (its bit appears in the save's zonesSeen), a stream of its motes comes at the
        /// camera from ahead and rushes past for about a second.
        void Burst(Vector3 cp, Vector3 look, float dt, bool lite)
        {
            int seen = Save.Data.zonesSeen;
            if (seen != lastSeen)
            {
                int fresh = lastSeen < 0 ? 0 : seen & ~lastSeen;
                lastSeen = seen;
                if (fresh != 0 && Game.I && Game.I.state == Game.State.Play)
                {
                    int z = 0; for (int i = 0; i < Styles.Length; i++) if ((fresh & (1 << i)) != 0) z = i;
                    burstStyle = z; burstLeft = lite ? 25 : 50; burstT = 2.5f;
                }
            }
            if (burstLeft <= 0) return;
            burstT -= dt;
            var L = layers[active]; if (L.style != burstStyle || burstT <= 0) { burstLeft = 0; return; }
            var s = Styles[L.style];
            Vector3 right = Vector3.Cross(Vector3.up, look).normalized; if (right.sqrMagnitude < .5f) right = Vector3.right;
            // only as many as there is room for this frame (the old zone's motes free it as they die), so none are lost
            int room = L.ps.main.maxParticles - L.ps.particleCount;
            int n = Mathf.Min(Mathf.Min(burstLeft, Mathf.CeilToInt(60 * dt)), room); if (n <= 0) return; burstLeft -= n;
            for (int i = 0; i < n; i++)
            {
                var ep = new PS.EmitParams
                {
                    position = cp + look * Random.Range(10f, 22f) + right * Random.Range(-6f, 6f) + Vector3.up * Random.Range(-3f, 6f),
                    velocity = -look * Random.Range(11f, 17f) + Vector3.down * Random.Range(.5f, 2.5f) + right * Random.Range(-1.5f, 1.5f),
                    startLifetime = Random.Range(1.4f, 2f), startSize = Random.Range(s.s0, s.s1) * 1.3f, applyShapeToPosition = false
                };
                L.ps.Emit(ep, 1);
            }
        }

        /// Moths circle the lantern with a flutter. For a second after a puff they're left alone to scatter.
        void Moths(Layer L, float dt)
        {
            if (scatter > 0 || !Wick.I) return;
            int n = L.ps.GetParticles(buf); Vector3 lp = Lantern(); float t = Time.time, k = 1 - Mathf.Exp(-4 * dt);
            for (int i = 0; i < n; i++)
            {
                var p = buf[i]; Vector3 to = lp - p.position; float d = to.magnitude; if (d < 1e-3f) continue;
                float sd = (p.randomSeed & 1023) * .01f, dir = (p.randomSeed & 1) == 0 ? 1 : -1;
                Vector3 round = Vector3.Cross(Vector3.up, to / d) * (1.6f * dir);
                Vector3 flutter = new Vector3(Mathf.Sin(t * 11 + sd), Mathf.Sin(t * 13.7f + sd * 2) * 1.4f, Mathf.Cos(t * 9.3f + sd * 3)) * .9f;
                p.velocity = Vector3.Lerp(p.velocity, round + to / d * ((d - 1.4f) * 1.3f) + flutter, k);
                buf[i] = p;
            }
            L.ps.SetParticles(buf, n);
        }

        /// A puff blows the moths away from the lantern.
        void Scatter()
        {
            if (!Vista.On || !Wick.I) return;
            Vector3 lp = Lantern(); bool any = false;
            foreach (var L in layers)
            {
                if (L.style < 0 || !Styles[L.style].lantern || L.ps.particleCount == 0) continue;
                int n = L.ps.GetParticles(buf);
                for (int i = 0; i < n; i++)
                {
                    var p = buf[i]; Vector3 away = p.position - lp; away = away.sqrMagnitude > 1e-4f ? away.normalized : Random.onUnitSphere;
                    p.velocity = away * Random.Range(6f, 9f) + Vector3.up * 2; buf[i] = p;
                }
                L.ps.SetParticles(buf, n); any = true;
            }
            if (any) scatter = 1.1f;
        }

        // ---------------------------------------------------------------- the mote atlas

        static Texture2D atlas;
        /// White shapes with alpha in a 4x4 grid of 64 px cells (dot, smoke, streak, star, ring, leaf, confetti, moth,
        /// snowflake, rain), the same layout iteration 10 gives Fx, drawn here so the air stands on its own. The sheet counts
        /// frames from the top row down.
        public static Texture2D Atlas()
        {
            if (atlas) return atlas;
            const int C = 64, N = C * 4;
            var px = new Color32[N * N];
            for (int cell = 0; cell < 10; cell++)
            {
                int cx = cell % 4, cy = 3 - cell / 4;
                for (int y = 0; y < C; y++)
                for (int x = 0; x < C; x++)
                {
                    float u = (x + .5f) / C * 2 - 1, v = (y + .5f) / C * 2 - 1;
                    px[(cy * C + y) * N + cx * C + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(Shape(cell, u, v)) * 255));
                }
            }
            atlas = new Texture2D(N, N, TextureFormat.RGBA32, true) { name = "Air atlas", wrapMode = TextureWrapMode.Clamp };
            atlas.SetPixels32(px); atlas.Apply(true, true); return atlas;
        }

        static float Shape(int cell, float u, float v)
        {
            float d = Mathf.Sqrt(u * u + v * v);
            float Soft(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }
            float G(float x, float w) => Mathf.Exp(-(x * x) / (w * w));
            switch (cell)
            {
                case Dot: return Soft(1 - d);
                case Smoke:
                {
                    float n = .5f + .5f * Mathf.Sin(u * 5.1f + Mathf.Sin(v * 4.3f) * 1.7f) * Mathf.Sin(v * 4.7f + Mathf.Sin(u * 3.9f) * 1.3f);
                    return Mathf.Pow(Mathf.Clamp01(1 - d), 1.5f) * (.45f + .55f * n);
                }
                case Streak: return G(u, .12f) * Soft(1 - Mathf.Abs(v));
                case Star: return G(d, .16f) + G(u, .05f) * Soft(1 - Mathf.Abs(v)) * .9f + G(v, .05f) * Soft(1 - Mathf.Abs(u)) * .9f;
                case Ring: return G(d - .68f, .1f);
                case Leaf:
                {
                    // a pointed leaf on the diagonal, with a faint midrib
                    float a = (u + v) * .7071f, b = (v - u) * .7071f, width = .42f * (1 - a * a / .81f);
                    return Mathf.Clamp01((width - Mathf.Abs(b)) / .06f) * (1 - .4f * G(b, .03f)) * (Mathf.Abs(a) < .9f ? 1 : 0);
                }
                case Confetti: return Mathf.Clamp01((.7f - Mathf.Abs(u)) / .06f) * Mathf.Clamp01((.34f - Mathf.Abs(v)) / .06f);
                case Moth:
                {
                    float au = Mathf.Abs(u);
                    float fore = 1 - (Sq((au - .42f) / .42f) + Sq((v - .12f) / .34f));
                    float hind = 1 - (Sq((au - .3f) / .3f) + Sq((v + .32f) / .26f));
                    float body = 1 - (Sq(u / .08f) + Sq(v / .45f));
                    return Mathf.Clamp01(Mathf.Max(fore, Mathf.Max(hind * .85f, body)) / .12f);
                }
                case Snow:
                {
                    // six arms: distance to the nearest arm's line, plus a small core
                    float ang = Mathf.Atan2(v, u), arm = Mathf.Repeat(ang + Mathf.PI / 6, Mathf.PI / 3) - Mathf.PI / 6;
                    return G(d * Mathf.Sin(arm), .06f) * Soft((1 - d) * 1.4f) + G(d, .18f);
                }
                case Rain: return G(d, .35f);
            }
            return 0;
        }
        static float Sq(float x) => x * x;
    }
}
