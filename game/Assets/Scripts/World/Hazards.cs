using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    /// Kite Orchard's wind: every 10 s a gust. First a 1.5 s tell (leaves and streaks blow past, the kites lean, you
    /// hear it coming), then 2 s of real push along the route. Runs on the mechanic clock, so pausing stops it.
    public static class Gust
    {
        public const float Cycle = 10, TellTime = 1.5f, BlowTime = 2f;
        public enum State { Calm, Tell, Blow }
        public static State Phase = State.Calm;
        public static float Strength;            // 0..1: how hard it's blowing right now (the tell is a breath of it)
        public static Vector3 Dir = Vector3.right;
        public static int Cycles;                // gusts that have blown on Wick (for the bot's log)
        static int cycle = -1; static float emit;

        /// Seconds of calm left before the next tell (0 while a gust is on).
        public static float CalmLeft => Phase == State.Calm ? Cycle - Mathf.Repeat(World.T, Cycle) : 0;
        /// Seconds until the push itself starts.
        public static float UntilBlow => Phase == State.Tell ? TellTime - Mathf.Repeat(World.T, Cycle) : Phase == State.Blow ? 0 : CalmLeft + TellTime;

        public static void Tick(float t, float dt)
        {
            var w = Wick.I; var z = w ? w.zone : null;
            float wind = z != null ? z.wind : 0;
            if (!w || wind <= 0 || w.frozen) { Phase = State.Calm; Strength = Mathf.MoveTowards(Strength, 0, dt); return; }
            float c = Mathf.Repeat(t, Cycle); int n = Mathf.FloorToInt(t / Cycle);
            if (n != cycle)
            {
                cycle = n;
                // across the route, but never more than 50 degrees off it, so it shoves you along or aside, not off
                Vector3 tan = PathTangent(w.transform.position);
                Dir = Quaternion.Euler(0, Mathf.Sin(n * 2.39f) * 50, 0) * tan;
                // the sound is the warning, so only when a tell is really starting (not on arriving mid-cycle)
                if (c < TellTime) Sfx.At("wind_gust", w.transform.position - Dir * 7 + Vector3.up * 2, .9f);
            }
            var was = Phase;
            Phase = c < TellTime ? State.Tell : c < TellTime + BlowTime ? State.Blow : State.Calm;
            if (Phase == State.Blow && was != State.Blow) Cycles++;
            float target = Phase == State.Tell ? Mathf.SmoothStep(0, .3f, c / TellTime)
                         : Phase == State.Blow ? Mathf.Lerp(.3f, 1, Mathf.Clamp01((c - TellTime) / .25f)) * Mathf.Clamp01((TellTime + BlowTime - c) / .3f) : 0;
            Strength = target;
            // a force for this frame only: nothing while paused (dt 0) or clambering, when Wick doesn't consume it
            if (Phase == State.Blow && dt > 0 && !w.clambering) w.extForce += Dir * wind * Strength;
            if (Phase != State.Calm) Blowing(w.transform.position, c, dt);
        }

        /// The way the route runs where Wick is: from the nearest stop to the next. Found by its own search (once a
        /// cycle), since Game.node can be stale after a resume, a warp or a bot run started mid-course.
        static Vector3 PathTangent(Vector3 at)
        {
            var c = Course.I; int best = -1; float bd = float.MaxValue;
            if (c) for (int i = 0; i + 1 < c.nodes.Count; i++) { float d2 = (c.nodes[i].Land - at).sqrMagnitude; if (d2 < bd) { bd = d2; best = i; } }
            if (best >= 0)
            {
                Vector3 d = (c.nodes[best + 1].Land - c.nodes[best].Land).Flat();
                if (d.sqrMagnitude > .25f) return d.normalized;
            }
            Vector3 r = at.Flat(); return r.sqrMagnitude > .01f ? Vector3.Cross(Vector3.up, r.normalized) : Vector3.forward;
        }

        static readonly Color[] leafCols = { new Color(1f, .78f, .36f), new Color(.93f, .55f, .22f), new Color(.75f, .78f, .3f), new Color(1f, .9f, .6f) };
        static void Blowing(Vector3 at, float c, float dt)
        {
            // leaves and streaks come from upwind and race past
            float rate = (Phase == State.Tell ? 50 : 95) * Fx.Budget;
            emit += rate * dt;
            Vector3 side = Vector3.Cross(Vector3.up, Dir);
            while (emit >= 1)
            {
                emit -= 1;
                Vector3 p = at - Dir * Random.Range(8f, 16f) + side * Random.Range(-9f, 9f) + Vector3.up * Random.Range(-3f, 6f);
                float speed = Random.Range(11f, 17f);
                Vector3 v = Dir * speed + Vector3.up * Random.Range(-.6f, 1.4f) + side * Random.Range(-1f, 1f);
                if (Random.value < .5f) Fx.Mote(Fx.Leaf, false, p, v, leafCols[Random.Range(0, leafCols.Length)], Random.Range(.3f, .55f), Random.Range(1.6f, 2.4f));
                else Fx.Mote(Fx.Streak, false, p, v * 1.3f, new Color(1, .97f, .9f, .75f), Random.Range(.12f, .22f), Random.Range(.9f, 1.4f));
            }
        }
    }

    /// Shapes and helpers for hazards: the rod's knock tube, the horn's mouth.
    public static class Hazard
    {
        static Mesh tube; static Material shellMat;

        /// An open cylinder, radius 1 and height 1 from y=0, uv.y up its side; scaled to fit a hazard's reach.
        public static Mesh Tube()
        {
            if (tube) return tube;
            const int n = 40;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int i = 0; i <= n; i++)
            {
                float a = i / (float)n * Mathf.PI * 2; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d); uv.Add(new Vector2(i / (float)n, 0)); v.Add(d + Vector3.up); uv.Add(new Vector2(i / (float)n, 1));
            }
            for (int i = 0; i < n; i++) { int a = i * 2; tri.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 }); }
            tube = new Mesh { name = "Hazard tube" }; tube.SetVertices(v); tube.SetUVs(0, uv); tube.SetTriangles(tri, 0); tube.RecalculateNormals(); tube.RecalculateBounds();
            return tube;
        }

        public static Renderer Shell(Transform parent, Vector3 baseAt, float radius, float height, Color c)
        {
            if (!shellMat) { var sh = Shader.Find("MW/Telegraph"); if (!sh) return null; shellMat = new Material(sh) { name = "Telegraph shell" }; }
            var g = new GameObject("Reach"); g.transform.SetParent(parent, true);
            g.transform.SetPositionAndRotation(baseAt, Quaternion.identity);
            var ls = parent.lossyScale; g.transform.localScale = new Vector3(radius / ls.x, height / ls.y, radius / ls.z);
            g.AddComponent<MeshFilter>().sharedMesh = Tube();
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = shellMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            var mpb = new MaterialPropertyBlock(); mpb.SetColor("_Color", c); r.SetPropertyBlock(mpb);
            return r;
        }

        static readonly Dictionary<Mesh, Vector3> mouths = new Dictionary<Mesh, Vector3>();
        /// Where a gramophone horn's bell opens (world) and which way it blows (flat). The bell is the only part of the
        /// model wider than 80% of its widest point, so the mean of those vertices is the middle of the mouth.
        public static bool HornMouth(Piece p, out Vector3 mouth, out Vector3 dir)
        {
            mouth = p.bounds.center; dir = p.transform.forward;
            MeshFilter best = null; float size = 0;
            foreach (var mf in p.model.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh && mf.sharedMesh.bounds.size.sqrMagnitude > size) { size = mf.sharedMesh.bounds.size.sqrMagnitude; best = mf; }
            if (!best) return false;
            var mesh = best.sharedMesh;
            if (!mouths.TryGetValue(mesh, out var local))
            {
                if (!mesh.isReadable) { mouths[mesh] = local = new Vector3(float.NaN, 0, 0); }
                else
                {
                    var vs = mesh.vertices; float maxX = 0;
                    foreach (var v in vs) maxX = Mathf.Max(maxX, Mathf.Abs(v.x));
                    Vector3 sum = Vector3.zero; int k = 0;
                    foreach (var v in vs) if (Mathf.Abs(v.x) > maxX * .8f) { sum += v; k++; }
                    local = k > 0 ? sum / k : new Vector3(float.NaN, 0, 0); mouths[mesh] = local;
                }
            }
            if (float.IsNaN(local.x)) return false;
            mouth = best.transform.TransformPoint(local);
            Vector3 d = (mouth - p.transform.position).Flat();
            if (d.sqrMagnitude < .01f) return false;
            dir = d.normalized; return true;
        }

        /// Turn a horn about its own position so it blows within `limit` degrees of the route, forwards or back.
        public static void AimHorn(Piece p, Vector3 route, float limit)
        {
            if (!HornMouth(p, out _, out var d)) return;
            route = route.Flat().normalized; if (route.sqrMagnitude < .01f) return;
            float a = Vector3.SignedAngle(route, d, Vector3.up);
            if (Mathf.Abs(a) > 90) a = Vector3.SignedAngle(-route, d, Vector3.up);
            float fix = Mathf.Clamp(a, -limit, limit) - a;
            if (Mathf.Abs(fix) > .01f) { p.transform.rotation = Quaternion.Euler(0, fix, 0) * p.transform.rotation; Physics.SyncTransforms(); }
        }
    }

    public partial class Course
    {
        /// Aurora Glasswind's icicles: about one stop in five gets a 2-4 icicle cluster hung 6-9 m over it from a slab of
        /// ice. They shake and crack when you stand under them, then drop. Placed after everything else, on their own
        /// random numbers, so the rest of the course doesn't change; a slab that would sit in anyone's jump is skipped.
        void Icicles()
        {
            try { IciclesIn(); } finally { sideHops.Clear(); }
        }
        void IciclesIn()
        {
            var z = Zones.All.Find(q => q.kit.Exists(d => d.mech == Mech.Icicle && d.role == Role.Hazard));
            if (z == null) return;
            var slabs = z.kit.FindAll(d => d.model is "ice_a" or "ice_b" && Kit.Has(z, d));
            var ice = z.kit.Find(d => d.mech == Mech.Icicle);
            if (slabs.Count == 0 || ice == null) return;
            var keep = rng; rng = new Rng(Seed ^ 0x1C1C1Eu); var pick = new Rng(Seed ^ 0xA11CEu);   // pick: which stops, apart from how
            int clusters = 0, inZone = 0, tried = 0;
            for (int i = 1; i < nodes.Count - 1; i++)
            {
                var n = nodes[i]; if (n.zone != z) continue;
                inZone++;
                if (inZone < 5 || n.beacon >= 0 || nodes[i - 1].beacon >= 0 || n.piece.mech is Mech.Bounce or Mech.Updraft) continue;
                if (!pick.Chance(.25f)) continue;
                tried++;
                Vector3 land = n.Land;
                for (int k = 0; k < 6; k++)
                {
                    var def = rng.Pick(slabs);
                    float h = rng.Range(6.5f, 9f); Vector2 off = rng.InCircle() * .8f;
                    var slab = Kit.Spawn(def, z, zoneRoots[z.index], land + Vector3.up * 20, rng.Range(0, 360f), def.scale * rng.Range(.8f, 1f), true, rng);
                    var b = Kit.WorldBounds(slab);
                    // its underside at h above the stop, centred over it
                    slab.transform.position += new Vector3(land.x + off.x - b.center.x, land.y + h - b.min.y, land.z + off.y - b.center.z);
                    Physics.SyncTransforms(); slab.bounds = b = Kit.WorldBounds(slab);
                    if (!SlabFree(slab, i)) { Kill(slab); Fail("icicle-slab"); continue; }
                    slab.phase = rng.Range(0, 10f); ConfigureMech(slab); slab.Begin(); Register(slab);
                    int count = rng.Range(2, 5);
                    for (int j = 0; j < count; j++)
                    {
                        float ang = (j / (float)count + rng.Range(-.1f, .1f)) * Mathf.PI * 2, r = j == 0 && count > 2 ? 0 : rng.Range(.6f, 1.1f);
                        Vector3 at = new Vector3(land.x + off.x + Mathf.Cos(ang) * r, 0, land.z + off.y + Mathf.Sin(ang) * r);
                        // hang it from the slab's underside right there (cast up from just below it)
                        if (!Physics.Raycast(at.WithY(b.min.y - .5f), Vector3.up, out var under, b.size.y + 1, Wick.Mask, QueryTriggerInteraction.Ignore) || !slab.colliders.Contains(under.collider)) continue;
                        float top = under.point.y + .15f;
                        var ic = Kit.Spawn(ice, z, zoneRoots[z.index], at.WithY(top), rng.Range(0, 360f), rng.Range(.75f, 1.05f), false, rng);
                        ic.phase = rng.Range(0, 10f); ic.Begin();
                        icicles++;
                    }
                    clusters++; break;
                }
            }
            rng = keep;
            Debug.Log($"MW course: {clusters} icicle clusters ({tried} tried), {icicles} icicles");
        }
        public int icicles;
        /// The side-ember hops (departure, landing, kind), kept only until the icicles are hung so slabs stay out of them.
        readonly List<(Vector3 from, Vector3 to, Hop hop)> sideHops = new List<(Vector3, Vector3, Hop)>();

        /// A slab overhead mustn't sit inside other junk, or in the flight or headroom of any hop near it.
        bool SlabFree(Piece p, int at)
        {
            var b = Core(p.bounds);
            foreach (var t in taken) if (Core(t).Intersects(b)) return false;
            for (int j = Mathf.Max(1, at - 30); j < Mathf.Min(nodes.Count, at + 30); j++)
            {
                if (Mathf.Abs(nodes[j].Land.y - p.bounds.center.y) > 16) continue;
                if (ArcHits(p, nodes[j - 1].Depart, nodes[j].Land, nodes[j].hop)) return false;
                if (assists.TryGetValue(j, out var s) && (ArcHits(p, nodes[j - 1].Depart, s.at, Hop.Jump) || ArcHits(p, s.at, nodes[j].Land, Hop.Jump))) return false;
            }
            foreach (var h in sideHops)
                if (Mathf.Abs(h.to.y - p.bounds.center.y) < 16 && ArcHits(p, h.from, h.to, h.hop)) return false;
            return true;
        }
    }
}
