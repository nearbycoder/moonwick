using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    /// Runs every piece's mechanic before Wick moves, then syncs physics so he stands on where things are now.
    [DefaultExecutionOrder(-100)]
    public class World : MonoBehaviour
    {
        public static float T;    // mechanic clock; frozen while paused
        void Update()
        {
            if (Game.I && Game.I.state == Game.State.Loading || Kit.Building) return;   // the course is laid out with everything at rest
            float dt = Mathf.Min(Time.deltaTime, 1 / 30f);
            T += dt;
            var list = Piece.Active;
            Vector3 cam = Camera.main ? Camera.main.transform.position : Vector3.zero;
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                if (!p.isActiveAndEnabled) continue;
                // far away mechanics that nobody can see or touch can wait
                if (p.mech is Mech.Bob or Mech.Sway or Mech.Drift && (p.transform.position - cam).sqrMagnitude > 160 * 160) continue;
                p.Tick(T, dt);
            }
            Gust.Tick(T, dt);
            Physics.SyncTransforms();
            NearShadows();
        }

        /// Phones draw shadows only within 24 m, but every piece of the spire between the sun and that patch still gets
        /// drawn into the shadow map. So on phones only junk within ShadowReach of Wick casts; 400 pieces are looked at
        /// each frame, which goes round the whole course every few frames. Computers put everything back.
        public static float ShadowReach = 36;
        static int shadowAt; static bool anyOff;
        static void NearShadows()
        {
            var g = Game.I; if (!g || !g.course || !g.wick) return;
            var ps = g.course.pieces; bool phone = Gfx.Phone;
            if (ps.Count == 0 || !phone && !anyOff) return;
            Vector3 w = g.wick.transform.position; float reach2 = ShadowReach * ShadowReach;
            for (int k = Mathf.Min(ps.Count, 400); k > 0; k--)
            {
                if (shadowAt >= ps.Count) { shadowAt = 0; if (!phone) { anyOff = false; return; } }
                var p = ps[shadowAt++]; if (!p || p.def.role == Role.Deco) continue;
                bool cast = !phone || p.bounds.SqrDistance(w) < reach2;
                if (cast == p.casting) continue;
                p.casting = cast; if (!cast) anyOff = true;
                var mode = cast ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
                foreach (var r in p.renderers) if (r) r.shadowCastingMode = mode;
            }
        }
    }

    /// Particles made in code: bursts, sparks, steam columns, puffs and dust, plus lightning bolts. Everything draws from
    /// one 4x4 atlas generated here: dot, smoke, streak, star, ring, leaf, confetti, moth, snowflake and rain.
    public static class Fx
    {
        public const int Dot = 0, Smoke = 1, Streak = 2, Star = 3, Ring = 4, Leaf = 5, Confetti = 6, Moth = 7, Snow = 8, Rain = 9;
        static Material soft, add; static Texture2D dot, atlas;
        static readonly Material[] cells = new Material[32];
        static ParticleSystem burst, spark, dust, rings;
        static readonly Dictionary<int, ParticleSystem> motes = new Dictionary<int, ParticleSystem>();

        /// How many particles this graphics level can afford (Ultra 1 … Phone .4).
        public static float Budget => Gfx.Level >= 5 ? .4f : Gfx.Level >= 3 ? .65f : Gfx.Level == 2 ? .8f : 1f;

        static Texture2D DotTex()
        {
            if (dot) return dot;
            const int n = 64; dot = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                float a = Mathf.Clamp01(1 - d); a = a * a * (3 - 2 * a);
                px[y * n + x] = new Color(1, 1, 1, a);
            }
            dot.SetPixels(px); dot.Apply(); return dot;
        }

        // ---------------------------------------------------------------- the atlas

        static float Hash(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 2147483647); h = (h ^ (h >> 13)) * 1274126177u; return ((h ^ (h >> 16)) & 0xFFFF) / 65535f; } }
        static float Noise(float x, float y, int s)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y); float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy, s), Hash(ix + 1, iy, s), fx), Mathf.Lerp(Hash(ix, iy + 1, s), Hash(ix + 1, iy + 1, s), fx), fy);
        }
        static float Fbm(float x, float y, int s) { float a = .5f, v = 0; for (int o = 0; o < 4; o++) { v += a * Noise(x, y, s + o * 17); x = x * 2.03f + 1.7f; y = y * 2.03f - .9f; a *= .5f; } return v; }
        static float SegDist(Vector2 p, Vector2 a, Vector2 b) { var ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude); return (p - (a + ab * t)).magnitude; }
        static float Ell(Vector2 p, Vector2 c, Vector2 r, float rot)
        {
            float cs = Mathf.Cos(rot), sn = Mathf.Sin(rot); var q = p - c; q = new Vector2(q.x * cs + q.y * sn, -q.x * sn + q.y * cs);
            return new Vector2(q.x / r.x, q.y / r.y).magnitude;   // < 1 inside
        }
        static float Edge(float d, float w = .08f) => Mathf.Clamp01((1 - d) / w);

        /// One 64 px cell: u, v in -1..1. Returns grey (rgb) and coverage (a).
        static Color Cell(int cell, float u, float v)
        {
            var p = new Vector2(u, v); float r = p.magnitude, a = 0, g = 1;
            switch (cell)
            {
                case Dot: a = Mathf.Clamp01(1 - r); a = a * a * (3 - 2 * a); break;
                case Smoke:
                {
                    float n = Fbm(u * 2.2f + 5, v * 2.2f + 9, 3);
                    a = Mathf.SmoothStep(0, 1, Mathf.Clamp01(1 - r * (1.05f - n * .45f))) * Mathf.Clamp01(.35f + n * 1.1f);
                    g = .82f + .18f * n; break;
                }
                case Streak: a = Mathf.Exp(-v * v * 30) * Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(u)); a *= .6f + .4f * (1 - Mathf.Abs(u)); break;
                case Star:
                {
                    float core = Mathf.Exp(-r * r * 22), rays = Mathf.Max(Mathf.Exp(-Mathf.Abs(u) * 26 - Mathf.Abs(v) * 2.6f), Mathf.Exp(-Mathf.Abs(v) * 26 - Mathf.Abs(u) * 2.6f));
                    float diag = Mathf.Max(Mathf.Exp(-Mathf.Abs(u - v) * 30 - r * 6), Mathf.Exp(-Mathf.Abs(u + v) * 30 - r * 6)) * .35f;
                    a = Mathf.Clamp01(core + rays + diag) * Mathf.Clamp01((1 - r) * 4); break;
                }
                case Ring: { float d = (r - .8f) / .08f; a = Mathf.Exp(-d * d) + Mathf.Exp(-(r - .8f) * (r - .8f) * 60) * .25f * (r < .8f ? 1 : 0); break; }
                case Leaf:
                {
                    // a pointed leaf along u with a stem and a midrib
                    float x = u * 1.05f; float half = .42f * Mathf.Pow(Mathf.Max(0, Mathf.Sin(Mathf.PI * (x + .9f) / 1.8f)), .85f);
                    a = Mathf.Clamp01((half - Mathf.Abs(v + .06f * Mathf.Sin(x * 2.5f))) / .05f) * (x > -.9f && x < .9f ? 1 : 0);
                    float stem = Mathf.Clamp01((.035f - SegDist(p, new Vector2(-1, -.05f), new Vector2(-.85f, 0))) / .02f);
                    a = Mathf.Max(a, stem);
                    float rib = Mathf.Exp(-v * v * 900);
                    g = .7f + .22f * (1 - rib) + .08f * Fbm(u * 6, v * 6, 11); break;
                }
                case Confetti: a = Edge(Mathf.Max(Mathf.Abs(u) / .62f, Mathf.Abs(v) / .32f), .12f); g = .9f + .1f * Mathf.Sign(u * v); break;
                case Moth:
                {
                    float up = Mathf.Min(Ell(p, new Vector2(-.38f, .12f), new Vector2(.42f, .5f), -.5f), Ell(p, new Vector2(.38f, .12f), new Vector2(.42f, .5f), .5f));
                    float lo = Mathf.Min(Ell(p, new Vector2(-.26f, -.38f), new Vector2(.26f, .3f), .35f), Ell(p, new Vector2(.26f, -.38f), new Vector2(.26f, .3f), -.35f));
                    float body = Ell(p, new Vector2(0, -.05f), new Vector2(.08f, .5f), 0);
                    a = Mathf.Max(Edge(up, .1f), Edge(lo, .12f), Edge(body, .2f));
                    float eye = Mathf.Min(Ell(p, new Vector2(-.42f, .2f), new Vector2(.12f, .12f), 0), Ell(p, new Vector2(.42f, .2f), new Vector2(.12f, .12f), 0));
                    g = Mathf.Lerp(.95f, .55f, Edge(eye, .3f)) * (body < 1 ? .7f : 1); break;
                }
                case Snow:
                {
                    float d = 9;
                    for (int k = 0; k < 6; k++)
                    {
                        float ang = k * Mathf.PI / 3; var dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                        d = Mathf.Min(d, SegDist(p, Vector2.zero, dir * .85f));
                        foreach (float f in new[] { .45f, .65f })
                        {
                            var b = dir * f; var side = new Vector2(-dir.y, dir.x);
                            d = Mathf.Min(d, SegDist(p, b, b + (dir * .5f + side * .7f) * .28f), SegDist(p, b, b + (dir * .5f - side * .7f) * .28f));
                        }
                    }
                    a = Mathf.Clamp01((.075f - d) / .045f) + Mathf.Exp(-r * r * 40) * .5f; a = Mathf.Clamp01(a); break;
                }
                case Rain: a = Mathf.Exp(-u * u * 260) * Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(v)) * (.5f + .5f * (v + 1) * .5f); break;
                default: a = 0; break;
            }
            return new Color(g, g, g, Mathf.Clamp01(a));
        }

        public static Texture2D Atlas()
        {
            if (atlas) return atlas;
            const int N = 256, C = 64;
            atlas = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "Fx atlas", anisoLevel = 2 };
            var px = new Color32[N * N];
            for (int cell = 0; cell < 16; cell++)
            {
                int cx = cell % 4, cy = cell / 4;
                for (int y = 0; y < C; y++) for (int x = 0; x < C; x++)
                {
                    // 2x2 supersampling, and the outer 2 px left empty so mips don't bleed between cells
                    Color s = default;
                    for (int k = 0; k < 4; k++)
                    {
                        float u = ((x + .25f + (k & 1) * .5f) / C) * 2 - 1, v = ((y + .25f + (k >> 1) * .5f) / C) * 2 - 1;
                        s += Cell(cell, u * 1.03f, v * 1.03f);
                    }
                    s *= .25f; if (x < 2 || y < 2 || x > C - 3 || y > C - 3) s.a = 0;
                    px[(cy * C + y) * N + cx * C + x] = s;
                }
            }
            atlas.SetPixels32(px); atlas.Apply(true); return atlas;
        }

        /// The particle material for one atlas cell, additive (glows) or soft (alpha-blended, fades into geometry).
        public static Material Mat(int cell, bool additive)
        {
            int k = cell * 2 + (additive ? 1 : 0);
            if (cells[k]) return cells[k];
            var m = new Material(Shader.Find("MW/Particle")) { name = $"Fx {cell} {(additive ? "add" : "soft")}" };
            m.SetTexture("_Tex", Atlas()); m.SetFloat("_Cell", cell);
            if (additive) { m.SetFloat("_Add", 1); m.SetFloat("_Boost", 3); } else { m.SetFloat("_Add", 0); m.SetFloat("_Soft", 1.5f); }
            return cells[k] = m;
        }

        public static Material Soft => soft ??= new Material(Shader.Find("MW/Particle")).With(m => { m.SetTexture("_Tex", DotTex()); m.SetFloat("_Add", 0); m.SetFloat("_Soft", 1.5f); });
        public static Material Add => add ??= new Material(Shader.Find("MW/Particle")).With(m => { m.SetTexture("_Tex", DotTex()); m.SetFloat("_Add", 1); m.SetFloat("_Boost", 3); });
        static T With<T>(this T t, System.Action<T> a) { a(t); return t; }

        static ParticleSystem Make(string name, Material mat, bool world = true)
        {
            var g = new GameObject(name); Object.DontDestroyOnLoad(g);
            var ps = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.playOnAwake = false; m.loop = false; m.simulationSpace = world ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local; m.maxParticles = 2000;
            var em = ps.emission; em.rateOverTime = 0;
            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = .3f;
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            return ps;
        }

        public static void Burst(Vector3 at, Color c, int count)
        {
            if (!burst)
            {
                burst = Make("Fx Burst", Add);
                var m = burst.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.4f, 1.1f); m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5f);
                m.startSize = new ParticleSystem.MinMaxCurve(.08f, .3f); m.gravityModifier = .4f;
                var col = burst.colorOverLifetime; col.enabled = true;
                var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) }); col.color = gr;
            }
            var ep = new ParticleSystem.EmitParams { position = at, startColor = c, applyShapeToPosition = true };
            burst.Emit(ep, count);
        }

        public static void Dust(Vector3 at, Color c, int count, float speed = 1.6f)
        {
            if (!dust)
            {
                dust = Make("Fx Dust", Mat(Smoke, false));
                var m = dust.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.5f, 1.2f); m.startSpeed = new ParticleSystem.MinMaxCurve(.5f, 2f);
                m.startSize = new ParticleSystem.MinMaxCurve(.25f, .7f); m.gravityModifier = -.05f; m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
                var sh = dust.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = .25f; sh.rotation = new Vector3(90, 0, 0);
                var col = dust.colorOverLifetime; col.enabled = true;
                var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(.6f, 0), new GradientAlphaKey(0, 1) }); col.color = gr;
                var sz = dust.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .6f, 1, 1.6f));
                var rot = dust.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-.8f, .8f);
            }
            var m2 = dust.main; m2.startSpeed = new ParticleSystem.MinMaxCurve(speed * .3f, speed);
            dust.Emit(new ParticleSystem.EmitParams { position = at, startColor = c, applyShapeToPosition = true }, count);
        }

        public static void Spark(Vector3 at, float k)
        {
            if (!spark)
            {
                spark = Make("Fx Spark", Mat(Star, true));
                var m = spark.main; m.startLifetime = new ParticleSystem.MinMaxCurve(.1f, .3f); m.startSpeed = new ParticleSystem.MinMaxCurve(2, 8); m.startSize = new ParticleSystem.MinMaxCurve(.06f, .2f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            }
            if (Random.value < .2f + k * .6f) spark.Emit(new ParticleSystem.EmitParams { position = at, startColor = new Color(.6f, .8f, 1.5f) }, 1 + (int)(k * 3));
        }

        /// A flat ring that spreads out over the ground from `at` (bounces, landings, a beacon catching).
        public static void Shock(Vector3 at, float radius, Color c, float life = .45f)
        {
            if (!rings)
            {
                rings = Make("Fx Ring", Mat(Ring, true));
                var r = rings.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
                var m = rings.main; m.startSpeed = 0; m.maxParticles = 200;
                var sh = rings.shape; sh.enabled = false;
                var sz = rings.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .12f, 3, 3), new Keyframe(1, 1, 0, 0)));
                var col = rings.colorOverLifetime; col.enabled = true;
                var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.7f, .4f), new GradientAlphaKey(0, 1) }); col.color = gr;
            }
            rings.Emit(new ParticleSystem.EmitParams { position = at + Vector3.up * .06f, startColor = c, startSize = radius * 2, startLifetime = life }, 1);
        }

        /// One particle from the atlas: `cell` picks the picture. Streaks and rain stretch along their motion; leaves,
        /// confetti and moths tumble. Used for the horn's breath, gusts of wind, falling snow and the like.
        public static void Mote(int cell, bool additive, Vector3 at, Vector3 vel, Color c, float size, float life)
        {
            int key = cell * 2 + (additive ? 1 : 0);
            if (!motes.TryGetValue(key, out var ps) || !ps)
            {
                ps = Make("Fx Mote " + cell + (additive ? "+" : ""), Mat(cell, additive));
                var m = ps.main; m.startSpeed = 0; m.maxParticles = 1500;
                var sh = ps.shape; sh.enabled = false;
                var r = ps.GetComponent<ParticleSystemRenderer>();
                if (cell is Streak or Rain) { r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .05f; r.lengthScale = 2.5f; }
                var col = ps.colorOverLifetime; col.enabled = true;
                var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .15f), new GradientAlphaKey(1, .7f), new GradientAlphaKey(0, 1) }); col.color = gr;
                if (cell is Leaf or Confetti or Moth or Snow or Smoke)
                {
                    m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
                    var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(cell == Smoke ? -.6f : -4f, cell == Smoke ? .6f : 4f);
                }
                motes[key] = ps;
            }
            ps.Emit(new ParticleSystem.EmitParams { position = at, velocity = vel, startColor = c, startSize = size, startLifetime = life }, 1);
        }

        // ---------------------------------------------------------------- lightning bolts (pooled)

        class Bolted : MonoBehaviour
        {
            public float until; public LineRenderer lr; public Light l;
            void Update()
            {
                if (Time.time > until) { gameObject.SetActive(false); return; }
                lr.widthMultiplier = Random.Range(.22f, .42f); l.intensity = Random.Range(8f, 14f);
            }
        }
        static readonly List<Bolted> bolts = new List<Bolted>();
        static readonly Vector3[] boltPts = new Vector3[15];

        public static void Bolt(Vector3 from, Vector3 to)
        {
            Bolted b = null;
            foreach (var x in bolts) if (x && !x.gameObject.activeSelf) { b = x; break; }
            if (!b)
            {
                var g = new GameObject("Bolt"); Object.DontDestroyOnLoad(g); b = g.AddComponent<Bolted>();
                b.lr = g.AddComponent<LineRenderer>(); b.lr.sharedMaterial = Add; b.lr.startColor = b.lr.endColor = new Color(.7f, .85f, 1.6f); b.lr.positionCount = boltPts.Length;
                b.lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                b.l = g.AddComponent<Light>(); b.l.type = LightType.Point; b.l.range = 30; b.l.color = new Color(.7f, .8f, 1);
                bolts.Add(b);
            }
            for (int i = 0; i < boltPts.Length; i++) boltPts[i] = Vector3.Lerp(from, to, i / 14f) + (i > 0 && i < 14 ? Random.insideUnitSphere * 1.4f : Vector3.zero);
            b.lr.SetPositions(boltPts); b.transform.position = to + Vector3.up * 3;
            b.until = Time.time + .18f; b.gameObject.SetActive(true);
            Shock(to + Vector3.down * .2f, 4.2f, new Color(.6f, .8f, 1.6f), .5f);
        }

        /// A rising column of steam or smoke over a chimney or kettle; it shows where the updraft is.
        public static void Column(Vector3 at, float height, Color c, Transform parent)
        {
            var ps = Make("Column", Mat(Smoke, false), true); ps.transform.SetParent(parent, true); ps.transform.position = at;
            var m = ps.main; m.loop = true; m.startLifetime = height / 4.5f; m.startSpeed = 4.5f; m.startSize = new ParticleSystem.MinMaxCurve(.8f, 1.8f); m.startColor = c; m.playOnAwake = true;
            m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var em = ps.emission; em.rateOverTime = 14 * Budget;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 6; sh.radius = .6f; sh.rotation = new Vector3(-90, 0, 0);
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(.8f, .15f), new GradientAlphaKey(0, 1) }); col.color = gr;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .5f, 1, 2.4f));
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-.5f, .5f);
            ps.Play();
        }
    }
}
