using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MW
{
    /// The Updraft you can see: the slow whirlwind that lifted Saltlantern. Three walls of spiralling cloud far out round
    /// the spire, a few hundred pieces of far junk orbiting inside them, and gulls circling the low town. Sky makes it and
    /// tints the walls. None of it has colliders or shadows, and none of it touches the course.
    public class Vista : MonoBehaviour
    {
        public static Vista I;
        /// Off hides all of it (and the air motes), for before/after shots and cost checks.
        public static bool On = true;
        /// Web and phone quality draw one wall, a quarter of the far junk and half the motes.
        public static bool Lite => Gfx.Level >= 4;

        public static readonly float[] Radii = { 420, 600, 850 };
        static readonly float[] WallAlpha = { .85f, .65f, .5f }, WallSpeed = { 16, 20, 26 };
        public const float WallHeight = 1600, Band = 250;
        public const int Count = 600, LiteCount = 150;
        public readonly List<Material> walls = new List<Material>();
        readonly List<Renderer> wallRends = new List<Renderer>();
        bool lastLite;

        void Awake() { I = this; }

        void Start()
        {
            Walls();
            Bits();
            Gulls();
            lastLite = !Lite;
        }

        void Update()
        {
            var cam = Camera.main; bool show = On && cam;
            bool lite = Lite;
            if (lite != lastLite && walls.Count > 0) { lastLite = lite; walls[0].SetFloat("_Alpha", lite ? 1 : WallAlpha[0]); }
            for (int i = 0; i < wallRends.Count; i++) wallRends[i].enabled = show && (i == 0 || !lite);
            Vector3 cp = cam ? cam.transform.position : Vector3.zero;
            // gulls live round the lower town (harbour to teatime)
            bool low = show && cp.y < 330;
            foreach (var g in gulls) if (g.t.gameObject.activeSelf != low) g.t.gameObject.SetActive(low);
            farNow.Clear();
            if (!show) return;
            // drawn from Update, so the shot and perf tools that render the camera by hand later in the frame see it too
            float t = Time.time;
            Far(cam, cp, t);
            if (low) FlyGulls(t);
        }

        // ---------------------------------------------------------------- the walls

        void Walls()
        {
            var sh = Shader.Find("MW/Vortex"); if (!sh) { Debug.LogWarning("MW Vista: MW/Vortex shader missing"); return; }
            var mesh = Cylinder(96); var noise = Noise(256);
            for (int i = 0; i < Radii.Length; i++)
            {
                var g = new GameObject("Vortex " + Radii[i]); g.transform.SetParent(transform, false);
                g.transform.position = new Vector3(0, Zones.SeaY, 0); g.transform.rotation = Quaternion.identity;
                g.transform.localScale = new Vector3(Radii[i], WallHeight, Radii[i]);
                g.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = g.AddComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                var m = new Material(sh) { name = "Vortex " + Radii[i] };
                m.SetTexture("_Noise", noise); m.SetFloat("_Radius", Radii[i]); m.SetFloat("_Speed", WallSpeed[i]);
                m.SetFloat("_Seed", i * .37f); m.SetFloat("_Alpha", WallAlpha[i]);
                // the three overlap and are all centred on the spire, so sorting can't order them: the outer wall draws first
                m.renderQueue = 2962 - i;
                r.sharedMaterial = m;
                walls.Add(m); wallRends.Add(r);
            }
        }

        /// An open cylinder one unit across and tall, its faces and normals turned inward. u goes once round (the seam has
        /// its own vertices, so the shader's noise wraps without a mip line).
        static Mesh Cylinder(int seg)
        {
            var v = new Vector3[(seg + 1) * 2]; var n = new Vector3[v.Length]; var uv = new Vector2[v.Length]; var tri = new int[seg * 6];
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg, th = a * Mathf.PI * 2; var p = new Vector3(Mathf.Cos(th), 0, Mathf.Sin(th));
                v[i * 2] = p; v[i * 2 + 1] = p + Vector3.up; n[i * 2] = n[i * 2 + 1] = -p;
                uv[i * 2] = new Vector2(a, 0); uv[i * 2 + 1] = new Vector2(a, 1);
                if (i == seg) break;
                int k = i * 6, b = i * 2;
                tri[k] = b; tri[k + 1] = b + 2; tri[k + 2] = b + 1; tri[k + 3] = b + 1; tri[k + 4] = b + 2; tri[k + 5] = b + 3;
            }
            var m = new Mesh { name = "Vortex wall", vertices = v, normals = n, uv = uv, triangles = tri };
            m.RecalculateBounds(); return m;
        }

        /// Two layers of fbm (R and G) that tile both ways, so the streaks wrap round the wall with no seam.
        static Texture2D Noise(int size)
        {
            var r = new float[size * size]; var g = new float[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size, v = y / (float)size;
                r[y * size + x] = Fbm(u, v, 4, 11); g[y * size + x] = Fbm(u, v, 6, 37);
            }
            Stretch(r); Stretch(g);
            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32((byte)(r[i] * 255), (byte)(g[i] * 255), 0, 255);
            var t = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = "Vortex noise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            t.SetPixels32(px); t.Apply(true, true); return t;
        }
        static void Stretch(float[] a)
        {
            float lo = 1, hi = 0; foreach (var f in a) { lo = Mathf.Min(lo, f); hi = Mathf.Max(hi, f); }
            float k = 1 / Mathf.Max(hi - lo, 1e-4f); for (int i = 0; i < a.Length; i++) a[i] = (a[i] - lo) * k;
        }
        static float Fbm(float u, float v, int cells, uint seed)
        {
            float s = 0, amp = .5f, norm = 0;
            for (int o = 0; o < 4; o++, cells *= 2, amp *= .5f) { s += amp * Lattice(u * cells, v * cells, cells, seed + (uint)o * 101); norm += amp; }
            return s / norm;
        }
        static float Lattice(float x, float y, int period, uint seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y); float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int x0 = ix % period, y0 = iy % period, x1 = (ix + 1) % period, y1 = (iy + 1) % period;
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), fx), Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), fx), fy);
        }
        static float Hash(int x, int y, uint seed)
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + seed * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }

        // ---------------------------------------------------------------- far junk

        struct Bit { public float r, a0, w, y0, rise, s, spin; public Vector3 axis; public Quaternion rot0; public int kind; }
        Bit[] bits;
        /// One model from a zone's kit, ready to draw instanced: its first mesh, its materials, and a matrix that puts the
        /// mesh's centre on the instance's position (so it tumbles about its middle).
        class Junk { public Mesh mesh; public Material[] mats; public int[] subs; public Matrix4x4 local; public float size; public readonly List<Matrix4x4> draw = new List<Matrix4x4>(); }
        readonly Dictionary<int, List<Junk>> kits = new Dictionary<int, List<Junk>>();
        readonly Dictionary<Material, Material> instanced = new Dictionary<Material, Material>();
        /// Where each piece of far junk in view is this frame (xyz) and how big (w, a radius), for the cover check.
        public readonly List<Vector4> farNow = new List<Vector4>();

        /// Seeded, so every shot of the same moment shows the same junk in the same places.
        void Bits()
        {
            var rng = new Rng(Course.Seed ^ 0xA1F7u);
            bits = new Bit[Count];
            for (int i = 0; i < Count; i++)
            {
                var axis = new Vector3(rng.Range(-1f, 1f), rng.Range(-1f, 1f), rng.Range(-1f, 1f)); if (axis.sqrMagnitude < .01f) axis = Vector3.up;
                bits[i] = new Bit
                {
                    r = rng.Range(220f, 520f), a0 = rng.Range(0, Mathf.PI * 2), w = rng.Range(.6f, 1.4f) * Mathf.Deg2Rad,
                    y0 = rng.Range(0, Band * 2), rise = rng.Range(.3f, 1.6f), s = rng.Range(1.5f, 4f),
                    spin = rng.Range(4f, 18f) * rng.Sign, axis = axis.normalized,
                    rot0 = Quaternion.Euler(rng.Range(0, 360f), rng.Range(0, 360f), rng.Range(0, 360f)), kind = rng.Range(0, 2)
                };
            }
        }

        readonly Plane[] view = new Plane[6];

        void Far(Camera cam, Vector3 cp, float t)
        {
            int cur = Zones.At(cp.y).index, n = Lite ? LiteCount : Count;
            // only what is in view is drawn: each model is ~10k triangles, and two thirds of the ring is behind you. The
            // frustum is padded (20 degrees taller, at least 2.4:1 wide) so the shot tools' 16:9 renders and a fast turn later
            // this frame don't see junk pop in at the edges.
            GeometryUtility.CalculateFrustumPlanes(Matrix4x4.Perspective(cam.fieldOfView + 20, Mathf.Max(cam.aspect, 2.4f), cam.nearClipPlane, cam.farClipPlane) * cam.worldToCameraMatrix, view);
            foreach (var l in kits.Values) foreach (var j in l) j.draw.Clear();
            for (int i = 0; i < n; i++)
            {
                ref var b = ref bits[i];
                // a fixed height in the world (rising slowly in the updraft) that wraps into a band round the camera, so the
                // junk slides past as you climb; it shrinks away at the band's ends and near the sea
                float lo = cp.y - Band, y = lo + Mathf.Repeat(b.y0 + t * b.rise - lo, Band * 2);
                float edge = Mathf.Min(y - lo, cp.y + Band - y);
                float s = b.s * Mathf.SmoothStep(0, 1, edge / 40f) * Mathf.SmoothStep(0, 1, (y - Zones.SeaY - 8) / 30f);
                if (s <= .02f) continue;
                var kit = KitOf(Mathf.Clamp(Zones.At(y).index, cur - 1, cur + 1)); if (kit.Count == 0) continue;
                var j = kit[b.kind % kit.Count];
                float a = b.a0 + t * b.w;
                var pos = new Vector3(Mathf.Cos(a) * b.r, y, Mathf.Sin(a) * b.r);
                // 1.5-4x the kit size, but the clock faces and orrery rings don't get to fill the sky
                float k = s * Mathf.Min(1, 10 / Mathf.Max(j.size, .1f)), rad = j.size * k * .5f;
                bool seen = true;
                for (int p = 0; p < 6 && seen; p++) seen = view[p].GetDistanceToPoint(pos) > -rad;
                if (!seen) continue;
                j.draw.Add(Matrix4x4.TRS(pos, Quaternion.AngleAxis(t * b.spin, b.axis) * b.rot0, new Vector3(k, k, k)) * j.local);
                farNow.Add(new Vector4(pos.x, pos.y, pos.z, rad));
            }
            var rp = new RenderParams(null)
            {
                worldBounds = new Bounds(new Vector3(0, cp.y, 0), new Vector3(1200, Band * 2 + 120, 1200)),
                shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, lightProbeUsage = LightProbeUsage.Off,
                motionVectorMode = MotionVectorGenerationMode.ForceNoMotion
            };
            foreach (var l in kits.Values)
                foreach (var j in l)
                {
                    if (j.draw.Count == 0) continue;
                    foreach (int sm in j.subs) { rp.material = j.mats[sm]; Graphics.RenderMeshInstanced(rp, j.mesh, sm, j.draw); }
                }
        }

        /// The first two standable models of a zone's kit (skipping decorations and moth-glass, which only exists in
        /// lantern light). A zone with no art yet gets a tinted stand-in box.
        List<Junk> KitOf(int zi)
        {
            if (kits.TryGetValue(zi, out var list)) return list;
            list = new List<Junk>(); kits[zi] = list;
            var z = Zones.All[zi];
            foreach (var d in z.kit)
            {
                if (list.Count >= 2) break;
                if (d.role == Role.Deco || d.mech == Mech.MothGlass) continue;
                var prefab = Kit.Load(z.id, d.model); if (!prefab) continue;
                var mf = prefab.GetComponentInChildren<MeshFilter>(true); var mr = mf ? mf.GetComponent<MeshRenderer>() : null;
                if (!mf || !mf.sharedMesh || !mr) continue;
                var mats = mr.sharedMaterials; bool ok = mats.Length > 0;
                for (int i = 0; i < mats.Length && ok; i++) { ok = mats[i] && mats[i].shader.name == "MW/Prop"; if (ok) mats[i] = Instanced(mats[i]); }
                if (!ok) continue;
                list.Add(MakeJunk(Simplify(mf.sharedMesh, 16), mats, prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix));
            }
            if (list.Count == 0)
            {
                // gone at once, so its collider never sits at the origin for a frame
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube); var mesh = cube.GetComponent<MeshFilter>().sharedMesh; DestroyImmediate(cube);
                var c = Color.HSVToRGB(Mathf.Repeat(zi * .083f, 1), .35f, .7f);
                list.Add(MakeJunk(mesh, new[] { Kit.StandIn(c) }, Matrix4x4.Scale(new Vector3(3, 2, 4))));
            }
            return list;
        }
        static Junk MakeJunk(Mesh mesh, Material[] mats, Matrix4x4 local)
        {
            var b = mesh.bounds; Vector3 centre = local.MultiplyPoint3x4(b.center);
            var scale = new Vector3(((Vector3)local.GetColumn(0)).magnitude, ((Vector3)local.GetColumn(1)).magnitude, ((Vector3)local.GetColumn(2)).magnitude);
            // each part is its own draw call for every pass, so the parts simplified away to nothing aren't drawn at all
            var subs = new List<int>(); for (int sm = 0; sm < Mathf.Min(mats.Length, mesh.subMeshCount); sm++) if (mesh.GetIndexCount(sm) > 0) subs.Add(sm);
            return new Junk { mesh = mesh, mats = mats, subs = subs.ToArray(), local = Matrix4x4.Translate(-centre) * local, size = Mathf.Max(.5f, Vector3.Scale(b.size, scale).magnitude) };
        }
        /// Far junk is a few dozen pixels tall, so its 5-20k triangles mostly cost time without showing. Vertex clustering on
        /// a grid of `grid` cells across the model merges what can't be told apart that far away (averaging position and
        /// normal, keeping one colour) and drops the triangles that collapse. Each submesh clusters on its own, so every
        /// material keeps its own colours; parts left with only a handful of triangles are dropped. A mesh the import left
        /// unreadable is used as it is.
        static Mesh Simplify(Mesh src, int grid)
        {
            if (!src.isReadable) return src;
            var v = src.vertices; var nr = src.normals; var col = src.colors32; var b = src.bounds;
            bool hasN = nr.Length == v.Length, hasC = col.Length == v.Length;
            float cell = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) / grid; if (cell <= 0) return src;
            var key = new Dictionary<long, int>(); var map = new int[v.Length];
            var pv = new List<Vector3>(); var pn = new List<Vector3>(); var pc = new List<Color32>(); var cnt = new List<int>();
            var subs = new List<int>[src.subMeshCount]; int total = 0;
            for (int sm = 0; sm < subs.Length; sm++)
            {
                var tri = src.GetTriangles(sm); for (int i = 0; i < v.Length; i++) map[i] = -1;
                foreach (int i in tri)
                {
                    if (map[i] >= 0) continue;
                    Vector3 q = (v[i] - b.min) / cell;
                    long k = (((long)sm * 4096 + (int)q.x) * 4096 + (int)q.y) * 4096 + (int)q.z;
                    if (!key.TryGetValue(k, out int o))
                    {
                        o = pv.Count; key[k] = o; pv.Add(Vector3.zero); pn.Add(Vector3.zero); pc.Add(hasC ? col[i] : new Color32(255, 255, 255, 255)); cnt.Add(0);
                    }
                    map[i] = o; pv[o] += v[i]; if (hasN) pn[o] += nr[i]; cnt[o]++;
                }
                var keep = new List<int>(tri.Length / 4);
                for (int t = 0; t < tri.Length; t += 3)
                {
                    int a = map[tri[t]], c = map[tri[t + 1]], d = map[tri[t + 2]];
                    if (a != c && c != d && a != d) { keep.Add(a); keep.Add(c); keep.Add(d); }
                }
                subs[sm] = keep; total += keep.Count;
            }
            // parts left with a few triangles (bolts, trims, a handle) are a pixel or two out there but a draw call each
            foreach (var keep in subs) if (keep.Count < Mathf.Max(36, total * .03f)) keep.Clear();
            for (int o = 0; o < pv.Count; o++) { pv[o] /= cnt[o]; pn[o] = pn[o].sqrMagnitude > 1e-8f ? pn[o].normalized : Vector3.up; }
            var m = new Mesh { name = src.name + " far", indexFormat = pv.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(pv); m.SetNormals(pn); if (hasC) m.SetColors(pc);
            m.subMeshCount = subs.Length;
            for (int sm = 0; sm < subs.Length; sm++) m.SetTriangles(subs[sm], sm, false);
            m.RecalculateBounds(); m.UploadMeshData(true);
            return m;
        }

        Material Instanced(Material m)
        {
            if (m.enableInstancing) return m;
            if (!instanced.TryGetValue(m, out var c)) { c = new Material(m) { enableInstancing = true }; instanced[m] = c; }
            return c;
        }

        /// What stands between the camera and a point: "wall", "junk", "gull" or null. For the cover check in Dev/VistaCheck.
        public string Covers(Vector3 from, Vector3 to)
        {
            // the walls are round the spire's axis, so if both ends are inside the inner one, no wall is between them
            float r0 = wallRends.Count > 0 ? Radii[0] : float.MaxValue;
            if (On && (from.Flat().magnitude >= r0 || to.Flat().magnitude >= r0)) return "wall";
            foreach (var f in farNow) if (Hits(from, to, f, f.w)) return "junk";
            foreach (var g in gulls) if (g.t.gameObject.activeInHierarchy && Hits(from, to, g.t.position, 1.2f)) return "gull";
            return null;
        }
        static bool Hits(Vector3 a, Vector3 b, Vector3 c, float r)
        {
            Vector3 ab = b - a; float t = Mathf.Clamp01(Vector3.Dot(c - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
            return (a + ab * t - c).sqrMagnitude < r * r;
        }

        // ---------------------------------------------------------------- gulls

        class Gull { public Transform t; public MeshFilter mf; public Vector3 c; public float r, a0, w, y, phase, rate; }
        readonly List<Gull> gulls = new List<Gull>();
        Mesh[] flaps;

        /// Eight gulls on wide circles round the harbour, rooftops and tea, each at its own height.
        void Gulls()
        {
            var prefab = Kit.Load("shared", "gull"); if (!prefab) return;
            var rng = new Rng(Course.Seed ^ 0x6011u);
            for (int i = 0; i < 8; i++)
            {
                var holder = new GameObject("Gull").transform; holder.SetParent(transform, false);
                holder.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var model = Instantiate(prefab, holder, false).transform;
                var mf = model.GetComponentInChildren<MeshFilter>();
                if (!mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) { Destroy(holder.gameObject); return; }
                if (flaps == null) flaps = Flaps(mf.sharedMesh, mf.transform.InverseTransformDirection(holder.up), out headLocal, out spanLocal);
                // face +Z (the beak leads) and make the wings about 1.7 m across
                Vector3 head = holder.InverseTransformDirection(mf.transform.TransformDirection(headLocal)).Flat();
                if (head.sqrMagnitude > 1e-4f) model.localRotation = Quaternion.AngleAxis(Vector3.SignedAngle(head, Vector3.forward, Vector3.up), Vector3.up) * model.localRotation;
                float span = mf.transform.TransformVector(spanLocal).magnitude;
                model.localScale *= rng.Range(1.5f, 1.9f) / Mathf.Max(span, .01f);
                foreach (var r in model.GetComponentsInChildren<Renderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
                // wide enough to stay clear of the route (out to ~30 m) and the dressing round it (~20 m more)
                float rad = rng.Range(62f, 130f);
                gulls.Add(new Gull
                {
                    t = holder, mf = mf, r = rad, c = new Vector3(rng.Range(-10f, 10f), 0, rng.Range(-10f, 10f)), y = rng.Range(14f, 235f),
                    a0 = rng.Range(0, Mathf.PI * 2), w = rng.Range(8f, 12f) / rad * rng.Sign, phase = rng.Value, rate = rng.Range(2.2f, 3f)
                });
                holder.gameObject.SetActive(false);
            }
        }
        Vector3 headLocal = Vector3.forward, spanLocal = Vector3.right;

        void FlyGulls(float t)
        {
            foreach (var g in gulls)
            {
                float a = g.a0 + t * g.w, dir = Mathf.Sign(g.w), speed = Mathf.Abs(g.w) * g.r;
                var pos = g.c + new Vector3(Mathf.Cos(a) * g.r, g.y + Mathf.Sin(t * .37f + g.phase * 6) * 2.5f, Mathf.Sin(a) * g.r);
                var fwd = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * dir;
                // banked into the turn: a left turn (anticlockwise from above) lifts the right wing
                float bank = Mathf.Atan2(speed * speed, g.r * 9.81f) * Mathf.Rad2Deg * dir;
                g.t.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd) * Quaternion.Euler(0, 0, bank));
                if (flaps == null) continue;
                // flap for a while, then glide with the wings held up a touch
                bool glide = Mathf.Sin(t * .45f + g.phase * 9) > .35f;
                int f = glide ? 0 : (int)(Mathf.Repeat(t * g.rate + g.phase, 1) * flaps.Length) % flaps.Length;
                if (g.mf.sharedMesh != flaps[f]) g.mf.sharedMesh = flaps[f];
            }
        }

        /// The gull is one joined mesh, so its wingbeat is baked: eight copies with everything out along the span swung up or
        /// down about the shoulders, bending more toward the tips. Works in the mesh's own space whatever the import did:
        /// the span is its widest axis, up comes from the caller, and the head is the highest point near the middle.
        static Mesh[] Flaps(Mesh src, Vector3 up, out Vector3 head, out Vector3 span)
        {
            var v = src.vertices; var nr = src.normals; var b = src.bounds; Vector3 e = b.size;
            Vector3 S = e.x >= e.y && e.x >= e.z ? Vector3.right : e.y >= e.z ? Vector3.up : Vector3.forward;
            Vector3 U = (up - Vector3.Dot(up, S) * S).normalized; if (U.sqrMagnitude < .5f) U = S == Vector3.up ? Vector3.forward : Vector3.up;
            Vector3 F = Vector3.Cross(S, U), c = b.center;
            float half = Vector3.Dot(e, S) * .5f, shoulder = half * .16f;
            span = S * half * 2;
            int top = -1; float best = float.MinValue;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 r = v[i] - c;
                if (Mathf.Abs(Vector3.Dot(r, S)) < half * .1f && Vector3.Dot(r, U) > best) { best = Vector3.Dot(r, U); top = i; }
            }
            head = top >= 0 && Vector3.Dot(v[top] - c, F) < 0 ? -F : F;
            const int n = 8; var frames = new Mesh[n]; bool hasN = nr != null && nr.Length == v.Length;
            for (int f = 0; f < n; f++)
            {
                float ang = (Mathf.Sin(f / (float)n * Mathf.PI * 2) * 38 + 4) * Mathf.Deg2Rad;
                var pv = new Vector3[v.Length]; var pn = hasN ? new Vector3[v.Length] : null;
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 r = v[i] - c; float s = Vector3.Dot(r, S), u = Vector3.Dot(r, U), side = s < 0 ? -1 : 1, along = Mathf.Abs(s);
                    float w = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(shoulder, half * .32f, along));
                    if (w <= 0) { pv[i] = v[i]; if (hasN) pn[i] = nr[i]; continue; }
                    float th = ang * w, cs = Mathf.Cos(th), sn = Mathf.Sin(th), d = along - shoulder;
                    Vector3 rest = r - s * S - u * U;
                    pv[i] = c + rest + side * (shoulder + d * cs - u * sn) * S + (d * sn + u * cs) * U;
                    if (!hasN) continue;
                    Vector3 q = nr[i]; float qs = Vector3.Dot(q, S) * side, qu = Vector3.Dot(q, U);
                    pn[i] = q - Vector3.Dot(q, S) * S - qu * U + side * (qs * cs - qu * sn) * S + (qs * sn + qu * cs) * U;
                }
                var m = Instantiate(src); m.name = "gull flap " + f; m.vertices = pv; if (hasN) m.normals = pn; m.RecalculateBounds();
                frames[f] = m;
            }
            return frames;
        }
    }
}
