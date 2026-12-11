using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace MW
{
    /// Loads junk models from Resources/Models/<zone>/<name>, gives them colliders and mechanics, and finds where on top
    /// of them Wick can stand. Until a model exists, a plain stand-in shape of the right size takes its place.
    public static class Kit
    {
        public const int ProbeLayer = 30, SmallLayer = 8;   // Small: scenery that stops being drawn a little way off
        static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
        static readonly Dictionary<Color, Material> stand = new Dictionary<Color, Material>();
        public static int Missing;

        public static GameObject Load(string zoneId, string name)
        {
            string key = zoneId + "/" + name;
            if (!cache.TryGetValue(key, out var g)) { g = Resources.Load<GameObject>("Models/" + key); cache[key] = g; if (!g) Missing++; }
            return g;
        }
        public static bool Has(Zone z, PieceDef d) => Load(z.id, d.model);

        public static Material StandIn(Color c)
        {
            if (stand.TryGetValue(c, out var m)) return m;
            m = new Material(Shader.Find("MW/Prop")); m.SetColor("_Color", c); m.SetFloat("_Smooth", .35f); m.SetFloat("_Grunge", .2f); m.enableInstancing = true;
            stand[c] = m; return m;
        }

        public static Piece Spawn(PieceDef def, Zone z, Transform parent, Vector3 pos, float yaw, float scale, bool collide, Rng rng)
        {
            LoadProf.Push("instantiate");
            try { return SpawnInner(def, z, parent, pos, Quaternion.Euler(0, yaw, 0), Vector3.one * scale, collide, rng, null, false); }
            finally { LoadProf.Pop(); }
        }
        /// A piece from the baked course: its pose (local to the zone root) and its model's tilt exactly as they were
        /// laid out, so the colliders are made in place and no random numbers are drawn.
        public static Piece Respawn(PieceDef def, Zone z, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale, Quaternion modelRot, bool collide)
        {
            LoadProf.Push("instantiate");
            try { return SpawnInner(def, z, parent, localPos, localRot, localScale, collide, null, modelRot, true); }
            finally { LoadProf.Pop(); }
        }
        static Piece SpawnInner(PieceDef def, Zone z, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, bool collide, Rng rng, Quaternion? modelRot, bool local)
        {
            var root = new GameObject(def.model);
            root.transform.SetParent(parent, false);
            if (local) root.transform.SetLocalPositionAndRotation(pos, rot); else root.transform.SetPositionAndRotation(pos, rot);
            root.transform.localScale = scale;
            var piece = root.AddComponent<Piece>();
            piece.def = def; piece.zone = z; piece.mech = def.mech;
            var prefab = Load(z.id, def.model);
            Transform model;
            if (prefab)
            {
                model = Object.Instantiate(prefab, root.transform, false).transform;
                model.name = "model";
            }
            else model = StandInShape(def, z, root.transform);
            piece.model = model;
            if (def.part != null) piece.mover = Find(model, def.part);
            piece.mover ??= model;
            // a small random tilt makes the junk look tossed rather than placed
            if (modelRot.HasValue) model.localRotation = modelRot.Value;
            else if (def.tilt > 0 && def.mech is Mech.None or Mech.Crumble or Mech.Slippery)
                model.localRotation = Quaternion.Euler(rng.Range(-def.tilt, def.tilt), 0, rng.Range(-def.tilt, def.tilt)) * model.localRotation;

            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                piece.renderers.Add(r);
                r.shadowCastingMode = def.role == Role.Deco ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                if (def.role == Role.Deco) r.gameObject.layer = SmallLayer;
                if (def.mech == Mech.MothGlass && !prefab) r.sharedMaterial = Resources.Load<Material>("MothGlassStandIn") ?? r.sharedMaterial;
            }
            if (collide && def.mech != Mech.Icicle)
            {
                LoadProf.Push("cook");
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.sharedMesh) continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    piece.colliders.Add(mc);
                }
                LoadProf.Pop();
            }
            if (z.index >= 8) Landmarks(piece);
            ShadowProxies(piece);
            piece.bounds = WorldBounds(piece);
            return piece;
        }

        // ---------------------------------------------------------------- shadows in one draw per part
        /// A junk model is one mesh with a submesh per material (seven on average), and each submesh is its own draw in
        /// every shadow cascade. The shadow doesn't care about materials, so each such part casts through a shadows-only
        /// twin instead: the same vertices with every submesh joined into one (shared per mesh), drawn with one shared
        /// material. Same shadow, about a seventh of the shadow draws. Proxies off: every submesh casts, as before.
        public static bool Proxies = true;
        static readonly Dictionary<(Mesh, long), Mesh> joined = new Dictionary<(Mesh, long), Mesh>();
        static Material casterBack, casterBoth;
        static readonly int CullId = Shader.PropertyToID("_Cull");
        static void ShadowProxies(Piece piece)
        {
            piece.casters.Clear();
            foreach (var r in piece.renderers)
            {
                if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off) continue;
                var twin = Proxies ? ShadowTwin(r) : null;
                if (twin) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; piece.casters.Add(twin); piece.casterModes.Add(UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly); twins.Add((piece, r, twin)); }
                else { piece.casters.Add(r); piece.casterModes.Add(UnityEngine.Rendering.ShadowCastingMode.On); }
            }
        }
        static readonly List<(Piece p, Renderer own, Renderer twin)> twins = new List<(Piece, Renderer, Renderer)>();
        /// Switches the built course between the twins and every submesh casting (for A/B timing).
        public static string SetProxies(bool on)
        {
            int n = 0;
            foreach (var (p, own, twin) in twins)
            {
                if (!p || !own || !twin) continue;
                int i = p.casters.IndexOf(on ? own : twin); if (i < 0) continue;
                bool cast = p.casters[i].shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off;
                p.casters[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                p.casters[i] = on ? twin : own; p.casterModes[i] = on ? UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly : UnityEngine.Rendering.ShadowCastingMode.On;
                if (cast) p.casters[i].shadowCastingMode = p.casterModes[i];
                n++;
            }
            Proxies = on; return $"{n} parts now cast {(on ? "through their twins" : "every submesh")}";
        }
        /// For anything else made of junk models (beacons, embers): cast through a twin when that saves draws.
        public static void CastThroughTwin(Renderer r)
        {
            if (!Proxies || r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off) return;
            if (ShadowTwin(r)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        static Renderer ShadowTwin(Renderer r)
        {
            var mats = r.sharedMaterials; var mf = r.GetComponent<MeshFilter>();
            if (mats.Length < 2 || !(r is MeshRenderer) || !mf || !mf.sharedMesh || !mf.sharedMesh.isReadable || mf.sharedMesh.subMeshCount != mats.Length) return null;
            // the submeshes that cast (glass doesn't); a twin pays when two or more do
            bool both = false; long mask = 0; int casting = 0;
            for (int i = 0; i < mats.Length && i < 63; i++)
            {
                var m = mats[i]; if (!m) return null;
                if (m.FindPass("ShadowCaster") < 0) continue;
                if (m.shader.name != "MW/Prop") return null;
                if (m.GetFloat(CullId) < .5f) both = true;
                mask |= 1L << i; casting++;
            }
            if (casting < 2 || mats.Length > 63) return null;
            if (!joined.TryGetValue((mf.sharedMesh, mask), out var mesh))
            {
                var src = mf.sharedMesh; mesh = null;
                bool tris = true; for (int i = 0; i < src.subMeshCount; i++) if ((mask & 1L << i) != 0 && src.GetTopology(i) != MeshTopology.Triangles) tris = false;
                if (tris)
                {
                    var idx = new List<int>(); for (int i = 0; i < src.subMeshCount; i++) if ((mask & 1L << i) != 0) idx.AddRange(src.GetTriangles(i));
                    mesh = new Mesh { name = src.name + " (shadow)", indexFormat = src.vertexCount > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                    mesh.vertices = src.vertices; mesh.normals = src.normals; mesh.SetTriangles(idx, 0, false); mesh.bounds = src.bounds;
                    mesh.UploadMeshData(true);
                }
                joined[(src, mask)] = mesh;
            }
            if (!mesh) return null;
            if (!casterBack)
            {
                casterBack = new Material(Shader.Find("MW/Prop")) { name = "Shadow caster", enableInstancing = true };
                casterBoth = new Material(casterBack) { name = "Shadow caster (two-sided)" }; casterBoth.SetFloat(CullId, 0);
            }
            var g = new GameObject("shadow"); g.layer = r.gameObject.layer;
            g.transform.SetParent(r.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var t = g.AddComponent<MeshRenderer>(); t.sharedMaterial = both ? casterBoth : casterBack;
            t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly; t.receiveShadows = false;
            t.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; t.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return t;
        }

        // In the night zones the glowing bits (flames, lamps, sun and star shards, rivet lights) burn 2.5x brighter, so
        // they read as landmarks in the dark. One boosted copy per material, shared, so batching survives.
        static readonly Dictionary<Material, Material> bright = new Dictionary<Material, Material>();
        static readonly System.Text.RegularExpressions.Regex glowy = new System.Text.RegularExpressions.Regex("flame|rivet|shard|sun|glow|lamp|ember|lightning|candle|bulb", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        // a brightened renderer leaves the Small cull layer: a landmark is meant to be seen from afar
        static void Landmarks(Piece piece)
        {
            foreach (var r in piece.renderers)
            {
                var mats = r.sharedMaterials; bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i]; if (!m) continue;
                    if (!bright.TryGetValue(m, out var b))
                    {
                        b = null;
                        if (glowy.IsMatch(m.name) && m.HasProperty("_Emission"))
                        {
                            var e = m.GetColor("_Emission");
                            if (e.maxColorComponent > .01f) { b = new Material(m) { name = m.name + " (landmark)" }; b.SetColor("_Emission", e * 2.5f); }
                        }
                        bright[m] = b;
                    }
                    if (b) { mats[i] = b; changed = true; }
                }
                if (changed) { r.sharedMaterials = mats; if (r.gameObject.layer == SmallLayer) r.gameObject.layer = 0; }
            }
        }

        static Transform StandInShape(PieceDef def, Zone z, Transform parent)
        {
            var g = GameObject.CreatePrimitive(def.prim == Prim.Box ? PrimitiveType.Cube : def.prim == Prim.Cyl ? PrimitiveType.Cylinder : PrimitiveType.Sphere);
            Unsolid(g.GetComponent<Collider>());
            var holder = new GameObject("model").transform; holder.SetParent(parent, false);
            g.transform.SetParent(holder, false);
            Vector3 s = def.size; // W, D, H
            float hgt = def.prim == Prim.Cyl ? s.z * .5f : s.z;
            g.transform.localScale = new Vector3(s.x, hgt, s.y);
            g.transform.localPosition = Vector3.up * (def.prim == Prim.Cyl ? s.z * .5f : s.z * .5f);
            int hsh = def.model.GetHashCode();
            Color c = Color.HSVToRGB(Mathf.Repeat(z.index * .083f + (hsh & 255) / 1200f, 1), .35f + (hsh >> 8 & 63) / 300f, .75f);
            g.GetComponent<Renderer>().sharedMaterial = StandIn(c);
            return holder;
        }

        public static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var f = Find(c, name); if (f) return f; }
            return null;
        }

        public static Bounds WorldBounds(Piece p)
        {
            Bounds b = default; bool any = false;
            foreach (var r in p.renderers) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            if (!any) b = new Bounds(p.transform.position, Vector3.one);
            return b;
        }

        public struct Spot { public Vector3 p; public int around; public Collider on; }

        /// Removes the collider a primitive comes with, at once. (Destroy would wait for the end of the frame, and until
        /// then the course builder's probes could hit it; how many it hit depended on where the loader's frames fell and,
        /// on a player that had stripped SphereCollider, whether there was one at all.)
        public static bool Building;
        public static void Unsolid(Collider c) { if (c) Object.DestroyImmediate(c); }

        // ---------------------------------------------------------------- collision meshes, cooked ahead
        struct BakeJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<EntityId> ids; public MeshColliderCookingOptions opts;
            public void Execute(int i) => Physics.BakeMesh(ids[i], false, opts);
        }
        /// Cooks the collision data of every junk model at once on the job threads, before the course is laid out, so
        /// each MeshCollider added later finds it ready (same mesh, same cooking options) instead of cooking on its own.
        public static bool SkipPrebake;   // for timing the loader without it
        public static int Prebake()
        {
            LoadProf.Push("prebake");
            var meshes = new HashSet<Mesh>();
            if (SkipPrebake) { LoadProf.Pop(); return 0; }
            void Add(GameObject g) { if (!g) return; foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh && mf.sharedMesh.isReadable) meshes.Add(mf.sharedMesh); }
            foreach (var z in Zones.All) foreach (var d in z.kit) Add(Load(z.id, d.model));
            Add(Load(Zones.All[0].id, "lighthouse_base")); Add(Load(Zones.All[0].id, "crate_a"));
            Add(Load(Zones.All[^1].id, "moon")); Add(Load(Zones.All[^1].id, "moon_wick"));
            // the options a new MeshCollider cooks with, so the baked data matches
            var probe = new GameObject("cooking options").AddComponent<MeshCollider>(); var opts = probe.cookingOptions; Object.DestroyImmediate(probe.gameObject);
            var ids = new NativeArray<EntityId>(meshes.Count, Allocator.TempJob); int i = 0;
            foreach (var m in meshes) ids[i++] = m.GetEntityId();
            new BakeJob { ids = ids, opts = opts }.Schedule(ids.Length, 1).Complete();
            ids.Dispose();
            LoadProf.Pop();
            return meshes.Count;
        }

        /// Rains rays down on a piece and keeps the places with a flat, roomy top.
        public static List<Spot> Probe(Piece p, float spacing = .5f)
        {
            LoadProf.Push("probe");
            try { return Reference ? ProbeOneByOne(p, spacing) : ProbeInner(p, spacing); }
            finally { LoadProf.Pop(); }
        }
        /// The original probe, one ray at a time and every spot against every other. Kept to check the fast one against.
        public static bool Reference;
        static List<Spot> ProbeOneByOne(Piece p, float spacing)
        {
            var spots = new List<Spot>();
            if (p.colliders.Count == 0) return spots;
            var b = WorldBounds(p); p.bounds = b;
            int[] layers = new int[p.colliders.Count];
            for (int i = 0; i < p.colliders.Count; i++) { layers[i] = p.colliders[i].gameObject.layer; p.colliders[i].gameObject.layer = ProbeLayer; }
            Physics.SyncTransforms();
            int mask = 1 << ProbeLayer;
            int nx = Mathf.Clamp(Mathf.CeilToInt(b.size.x / spacing), 3, 40), nz = Mathf.Clamp(Mathf.CeilToInt(b.size.z / spacing), 3, 40);
            float top = b.max.y + 1;
            var raw = new List<(Vector3 p, Collider c)>();
            for (int ix = 0; ix <= nx; ix++)
            for (int iz = 0; iz <= nz; iz++)
            {
                var o = new Vector3(Mathf.Lerp(b.min.x + .15f, b.max.x - .15f, ix / (float)nx), top, Mathf.Lerp(b.min.z + .15f, b.max.z - .15f, iz / (float)nz));
                Vector3 from = o; int guard = 0;
                while (guard++ < 4 && Physics.Raycast(from, Vector3.down, out var hit, from.y - b.min.y + .5f, mask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.normal.y > .82f && !Physics.Raycast(hit.point + Vector3.up * .05f, Vector3.up, 1.7f, mask, QueryTriggerInteraction.Ignore))
                        raw.Add((hit.point, hit.collider));
                    from = hit.point + Vector3.down * .06f;
                }
            }
            for (int i = 0; i < p.colliders.Count; i++) p.colliders[i].gameObject.layer = layers[i];
            float r2 = (spacing * 2.1f) * (spacing * 2.1f);
            foreach (var a in raw)
            {
                int n = 0;
                foreach (var q in raw) if ((q.p - a.p).Flat().sqrMagnitude < r2 && Mathf.Abs(q.p.y - a.p.y) < .22f) n++;
                spots.Add(new Spot { p = a.p, around = n, on = a.c });
            }
            return spots;
        }

        // reused between probes, so a load doesn't churn the garbage collector
        static Vector3[] bFrom = new Vector3[0]; static RaycastHit[] bFound = new RaycastHit[0]; static int[] bCount = new int[0], bStart = new int[0], bAlive = new int[0], bFlat = new int[0];
        static bool[] bBlocked = new bool[0]; static Vector3[] rawP = new Vector3[0]; static Collider[] rawC = new Collider[0]; static int[] rawCol = new int[0];
        static NativeArray<RaycastCommand> nCmds; static NativeArray<RaycastHit> nRes;
        static void Grow<T>(ref T[] a, int n) { if (a.Length < n) a = new T[Mathf.NextPowerOfTwo(n)]; }
        static void GrowNative(int n)
        {
            if (nCmds.IsCreated && nCmds.Length >= n) return;
            if (nCmds.IsCreated) { nCmds.Dispose(); nRes.Dispose(); }
            n = Mathf.NextPowerOfTwo(Mathf.Max(n, 1024));
            nCmds = new NativeArray<RaycastCommand>(n, Allocator.Persistent); nRes = new NativeArray<RaycastHit>(n, Allocator.Persistent);
        }
        /// Frees the job buffers once the course is built.
        public static void ProbeDone() { if (nCmds.IsCreated) { nCmds.Dispose(); nRes.Dispose(); } }

        /// Casts rays[0..n) and writes the hits; many at once go to the job threads, a few are cast here.
        public static int BatchMin = 96;
        static void Cast(int n, QueryParameters q, int mask)
        {
            if (n >= BatchMin)
            {
                RaycastCommand.ScheduleBatch(nCmds.GetSubArray(0, n), nRes.GetSubArray(0, n), 32, 1).Complete();
                return;
            }
            for (int k = 0; k < n; k++)
            {
                var c = nCmds[k];
                nRes[k] = Physics.Raycast(c.from, c.direction, out var h, c.distance, mask, QueryTriggerInteraction.Ignore) ? h : default;
            }
        }

        static List<Spot> ProbeInner(Piece p, float spacing)
        {
            var spots = new List<Spot>();
            if (p.colliders.Count == 0) return spots;
            var b = WorldBounds(p); p.bounds = b;
            int[] layers = new int[p.colliders.Count];
            for (int i = 0; i < p.colliders.Count; i++) { layers[i] = p.colliders[i].gameObject.layer; p.colliders[i].gameObject.layer = ProbeLayer; }
            Physics.SyncTransforms();
            int nx = Mathf.Clamp(Mathf.CeilToInt(b.size.x / spacing), 3, 40), nz = Mathf.Clamp(Mathf.CeilToInt(b.size.z / spacing), 3, 40);
            float top = b.max.y + 1;
            // Look down through the piece for every surface, not only the first (e.g. inside a cup): up to four rays deep
            // per column, each depth cast for every column at once. The same rays in the same order as casting them one by
            // one (ProbeOneByOne), so the course comes out the same.
            int cols = (nx + 1) * (nz + 1), mask = 1 << ProbeLayer;
            var q = new QueryParameters(mask, false, QueryTriggerInteraction.Ignore, false);
            Grow(ref bFrom, cols); Grow(ref bFound, cols * 4); Grow(ref bCount, cols); Grow(ref bAlive, cols); Grow(ref bStart, cols + 1); Grow(ref bBlocked, cols * 4); Grow(ref bFlat, cols * 4);
            GrowNative(cols * 4);
            int alive = 0;
            for (int ix = 0, j = 0; ix <= nx; ix++)
                for (int iz = 0; iz <= nz; iz++, j++)
                {
                    bFrom[j] = new Vector3(Mathf.Lerp(b.min.x + .15f, b.max.x - .15f, ix / (float)nx), top, Mathf.Lerp(b.min.z + .15f, b.max.z - .15f, iz / (float)nz));
                    bCount[j] = 0; bAlive[alive++] = j;
                }
            for (int depth = 0; depth < 4 && alive > 0; depth++)
            {
                for (int k = 0; k < alive; k++) { int j = bAlive[k]; nCmds[k] = new RaycastCommand(bFrom[j], Vector3.down, q, bFrom[j].y - b.min.y + .5f); }
                Cast(alive, q, mask);
                int keep = 0;
                for (int k = 0; k < alive; k++)
                {
                    var h = nRes[k]; if (h.colliderEntityId == EntityId.None) continue;
                    int j = bAlive[k]; bFound[j * 4 + bCount[j]++] = h; bFrom[j] = h.point + Vector3.down * .06f; bAlive[keep++] = j;
                }
                alive = keep;
            }
            // headroom over each flat hit
            int flat = 0;
            for (int j = 0; j < cols; j++) for (int d = 0; d < bCount[j]; d++) { int f = j * 4 + d; bBlocked[f] = false; if (bFound[f].normal.y > .82f) bFlat[flat++] = f; }
            if (flat > 0)
            {
                for (int k = 0; k < flat; k++) nCmds[k] = new RaycastCommand(bFound[bFlat[k]].point + Vector3.up * .05f, Vector3.up, q, 1.7f);
                Cast(flat, q, mask);
                for (int k = 0; k < flat; k++) bBlocked[bFlat[k]] = nRes[k].colliderEntityId != EntityId.None;
            }
            // the standable spots, in column order (bStart[j] is where column j's spots begin)
            int nRaw = 0; Grow(ref rawP, flat); Grow(ref rawC, flat); Grow(ref rawCol, flat);
            for (int j = 0; j < cols; j++)
            {
                bStart[j] = nRaw;
                for (int d = 0; d < bCount[j]; d++)
                {
                    int f = j * 4 + d; if (bFound[f].normal.y <= .82f || bBlocked[f]) continue;
                    rawP[nRaw] = bFound[f].point; rawC[nRaw] = bFound[f].collider; rawCol[nRaw] = j; nRaw++;
                }
            }
            bStart[cols] = nRaw;
            for (int i = 0; i < p.colliders.Count; i++) p.colliders[i].gameObject.layer = layers[i];

            // how roomy each spot is: the spots within 2.1 steps on the same level, found through the columns around it
            LoadProf.Push("probe-count");
            float r = spacing * 2.1f, r2 = r * r;
            float dx = Mathf.Abs((b.size.x - .3f) / nx), dz = Mathf.Abs((b.size.z - .3f) / nz);
            int kx = dx > 1e-4f ? Mathf.Min(nx, Mathf.CeilToInt(r / dx) + 1) : nx, kz = dz > 1e-4f ? Mathf.Min(nz, Mathf.CeilToInt(r / dz) + 1) : nz;
            spots.Capacity = nRaw;
            for (int a = 0; a < nRaw; a++)
            {
                Vector3 ap = rawP[a]; int n = 0, ax = rawCol[a] / (nz + 1), az = rawCol[a] % (nz + 1);
                int x0 = Mathf.Max(0, ax - kx), x1 = Mathf.Min(nx, ax + kx), z0 = Mathf.Max(0, az - kz), z1 = Mathf.Min(nz, az + kz);
                for (int ix = x0; ix <= x1; ix++)
                {
                    int c0 = ix * (nz + 1);
                    for (int qi = bStart[c0 + z0], qe = bStart[c0 + z1 + 1]; qi < qe; qi++)
                    {
                        Vector3 qp = rawP[qi]; float ddx = qp.x - ap.x, ddz = qp.z - ap.z;
                        if (new Vector3(ddx, 0, ddz).sqrMagnitude < r2 && Mathf.Abs(qp.y - ap.y) < .22f) n++;
                    }
                }
                spots.Add(new Spot { p = ap, around = n, on = rawC[a] });
            }
            LoadProf.Pop();
            return spots;
        }
    }
}
