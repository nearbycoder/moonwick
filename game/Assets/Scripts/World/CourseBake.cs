using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MW
{
    /// The baked course. The generator lays the spire out with physics probes, and on IL2CPP players a probe's last bit
    /// (native PhysX, bounds, libm) differs from the editor's, which picks other winners where spots tie and builds a
    /// different climb. So the editor generates it once and writes what came out to Resources/course.bytes: every piece
    /// that survived (its model, its pose and its model's tilt to the last bit, and how its mechanic was set up), every
    /// stop, beacon, ember, catch and stepping stone. Players rebuild exactly that and make no decisions at all; the
    /// editor still generates live, and says whether the bake matches what it generated. Builder re-bakes before every
    /// player build and refuses to build if the bake doesn't rebuild into the course it was made from.
    public partial class Course
    {
        public const string BakeResource = "course", BakeAsset = "Assets/Resources/course.bytes";
        const uint Magic = 0x4243574D;   // "MWCB"
        public const int BakeFormat = 1;

        /// Where this course came from ("generated" or "baked"), and its world print: every spawned piece's, beacon's and
        /// ember's name and pose, rounded to the millimetre (WorldPrint) and to the bit (WorldExact).
        public string Source = "", WorldPrint = "", WorldExact = "";
        /// The bake of the course just generated (null on a baked course).
        public byte[] Baked;

        // while generating: the order pieces were started in (Begin, repeats and all) and which had ConfigureMech
        static List<Piece> beginLog; static HashSet<Piece> configLog;
        public static void LogBegin(Piece p) => beginLog?.Add(p);

        /// Load the bake in the editor's play mode too (it generates by default, for working on the generator).
        public static bool UseBakeInEditor
        {
#if UNITY_EDITOR
            get => UnityEditor.SessionState.GetBool("MW.UseBake", false); set => UnityEditor.SessionState.SetBool("MW.UseBake", value);
#else
            get => true; set { }
#endif
        }
        /// Set by the editor's baker: there is no bake to load while it makes one.
        public static bool ForceLive;

        /// For the editor's baker, which steps these by hand outside play mode.
        public IEnumerator GenerateFromSeed() => Generate();
        public IEnumerator LoadBake(byte[] bake) => Load(bake);

        static bool Live(out string why)
        {
            why = "";
            if (ForceLive) { why = "baking"; return true; }
            if (Args.Has("-mw-live")) { why = "-mw-live"; return true; }
            if (NoAssists) { why = "no stepping stones"; return true; }
            if (Application.isEditor && !UseBakeInEditor) { why = "the editor generates; MW.Course.UseBakeInEditor loads the bake"; return true; }
            return false;
        }

        static byte[] BakeBytes()
        {
            var t = Resources.Load<TextAsset>(BakeResource);
            if (!t) { Debug.LogWarning("MW course: no baked course in Resources, generating"); return null; }
            var b = t.bytes; Resources.UnloadAsset(t);
            var h = Header(b);
            if (h.format != BakeFormat) { Debug.LogWarning($"MW course: the bake is format {h.format}, this build reads {BakeFormat}; generating"); return null; }
            return b;
        }

        public struct BakeHeader { public int format, hops, pieces; public string fingerprint, world, exact; }
        public static BakeHeader Header(byte[] b)
        {
            var h = new BakeHeader();
            if (b == null || b.Length < 8) return h;
            using var r = new BinaryReader(new MemoryStream(b));
            if (r.ReadUInt32() != Magic) return h;
            h.format = r.ReadInt32(); h.fingerprint = r.ReadString(); h.world = r.ReadString(); h.exact = r.ReadString();
            h.hops = r.ReadInt32(); h.pieces = r.ReadInt32();
            return h;
        }

        /// After a live build: does the bake in Resources match it?
        void CompareWithBake()
        {
            if (!Application.isEditor || ForceLive) return;
            var t = Resources.Load<TextAsset>(BakeResource);
            if (!t) { Debug.Log("MW BAKE none in Resources"); return; }
            var h = Header(t.bytes); Resources.UnloadAsset(t);
            if (h.fingerprint == Fingerprint && h.world == WorldPrint && h.exact == WorldExact) Debug.Log($"MW BAKE matches the live course ({Fingerprint}, world {WorldPrint})");
            else Debug.LogWarning($"MW BAKE STALE: baked {h.fingerprint} world {h.world} exact {h.exact}, live {Fingerprint} world {WorldPrint} exact {WorldExact}" +
                                  (NoAssists ? " (live has no stepping stones)" : " (Moonwick > Bake course, or any player build, re-bakes it)"));
        }

        /// Unity normalises a rotation each time it's set, and normalising twice isn't always the same to the bit (a scenery
        /// piece's model is tilted twice, say). So when the generator is done every piece's rotations are set again until
        /// they read back as they were set: the bake holds those, and setting them on a player gives back the same bits.
        void Settle()
        {
            static void Fix(Transform t) { for (int k = 0; k < 4; k++) { var q = t.localRotation; t.localRotation = q; if (t.localRotation.Equals(q)) return; } }
            foreach (var root in zoneRoots) foreach (Transform t in root) { Fix(t); if (t.TryGetComponent<Piece>(out var p) && p.model) Fix(p.model); }
            Physics.SyncTransforms();
        }

        /// What every build ends with, generated or baked: the world print and the log lines the tools read.
        void Finished()
        {
            (WorldPrint, WorldExact) = WorldHash();
            Debug.Log($"MW WORLD {WorldPrint} exact {WorldExact} source {Source} fingerprint {Fingerprint} hops {nodes.Count} pieces {pieces.Count}");
        }

        // ---------------------------------------------------------------- the world print

        /// FNV-1a over every zone root's children in order (pieces, beacons, embers): name, local position, rotation and
        /// scale (the roots sit at the origin, so local is world), a piece's model tilt, id, stop, mechanic and collider
        /// count. Rounded to the millimetre (rotations to 1e-4), and again over the raw float bits.
        public (string mm, string exact) WorldHash() => WorldHash(null);
        /// The same, also listing every object at full precision (for diffing two platforms' worlds).
        public (string mm, string exact) WorldHash(System.Text.StringBuilder list)
        {
            string G(float f) => f.ToString("G9", System.Globalization.CultureInfo.InvariantCulture);
            ulong mm = 14695981039346656037UL, ex = mm;
            void Mix(ref ulong h, int v) { unchecked { for (int i = 0; i < 4; i++) { h ^= (byte)(v >> (8 * i)); h *= 1099511628211UL; } } }
            void Both(int v) { Mix(ref mm, v); Mix(ref ex, v); }
            void Str(string s) { foreach (char c in s) Both(c); Both(0); }
            void F(float f, float unit) { Mix(ref mm, Mathf.RoundToInt(f * unit)); Mix(ref ex, System.BitConverter.SingleToInt32Bits(f)); }
            void V(Vector3 v) { F(v.x, 1000); F(v.y, 1000); F(v.z, 1000); }
            void Q(Quaternion q) { F(q.x, 10000); F(q.y, 10000); F(q.z, 10000); F(q.w, 10000); }
            if (zoneRoots == null) return ("", "");
            foreach (var root in zoneRoots)
            {
                Str(root.name); Both(root.childCount);
                foreach (Transform t in root)
                {
                    Str(t.name); V(t.localPosition); Q(t.localRotation); V(t.localScale);
                    var p = t.GetComponent<Piece>();
                    if (p) { Q(p.model.localRotation); Both(p.id); Both(p.node); Both((int)p.mech); Both(p.colliders.Count); }
                    if (list != null)
                    {
                        Vector3 a = t.localPosition, c = t.localScale; Quaternion q = t.localRotation;
                        list.Append(root.name).Append(' ').Append(t.name).Append(' ').Append(G(a.x)).Append(',').Append(G(a.y)).Append(',').Append(G(a.z))
                            .Append(' ').Append(G(q.x)).Append(',').Append(G(q.y)).Append(',').Append(G(q.z)).Append(',').Append(G(q.w))
                            .Append(' ').Append(G(c.x)).Append(',').Append(G(c.y)).Append(',').Append(G(c.z));
                        if (p) { var m = p.model.localRotation; list.Append(" model ").Append(G(m.x)).Append(',').Append(G(m.y)).Append(',').Append(G(m.z)).Append(',').Append(G(m.w)).Append($" id {p.id} node {p.node} mech {p.mech} colliders {p.colliders.Count}"); }
                        list.Append('\n');
                    }
                }
            }
            return (mm.ToString("x16"), ex.ToString("x16"));
        }

        // ---------------------------------------------------------------- writing

        enum Kind : byte { Piece, Beacon, Ember }

        /// The course as it stands at the end of generating (before anything has moved), as bytes.
        byte[] Snapshot()
        {
            var ms = new MemoryStream(); var w = new BinaryWriter(ms);
            w.Write(Magic); w.Write(BakeFormat); w.Write(Fingerprint); w.Write(WorldPrint); w.Write(WorldExact); w.Write(nodes.Count); w.Write(pieces.Count);
            w.Write(Seed); w.Write(LastLaid); w.Write(icicles);

            // every object under the zone roots, in order; pieces are numbered as they come
            var order = new List<(Kind kind, int zone, Component c)>(); var num = new Dictionary<Piece, int>(); var all = new List<Piece>();
            for (int zi = 0; zi < zoneRoots.Length; zi++)
                foreach (Transform t in zoneRoots[zi])
                {
                    if (t.TryGetComponent<Piece>(out var p)) { num[p] = all.Count; all.Add(p); order.Add((Kind.Piece, zi, p)); }
                    else if (t.TryGetComponent<Beacon>(out var b)) order.Add((Kind.Beacon, zi, b));
                    else if (t.TryGetComponent<Ember>(out var e)) order.Add((Kind.Ember, zi, e));
                    else throw new System.InvalidOperationException($"MW bake: don't know how to bake '{t.name}' under {zoneRoots[zi].name}");
                }
            if (transform.childCount != zoneRoots.Length) throw new System.InvalidOperationException("MW bake: the course has children besides its zone roots");

            void V(Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
            void Q(Quaternion q) { w.Write(q.x); w.Write(q.y); w.Write(q.z); w.Write(q.w); }
            void S(string s) { w.Write(s != null); if (s != null) w.Write(s); }
            int Ref(Piece p) => p ? num[p] : -1;
            void T(Transform t)
            {
                // a transform as (piece, child indexes down from its root)
                if (!t) { w.Write(-1); return; }
                var p = t.GetComponentInParent<Piece>(true);
                if (!p || !num.ContainsKey(p)) throw new System.InvalidOperationException($"MW bake: '{t.name}' isn't part of a baked piece");
                var path = new List<int>(); for (var c = t; c != p.transform; c = c.parent) path.Add(c.GetSiblingIndex());
                w.Write(num[p]); w.Write(path.Count); for (int i = path.Count - 1; i >= 0; i--) w.Write(path[i]);
            }

            w.Write(zoneRoots.Length);
            w.Write(order.Count);
            foreach (var (kind, zi, c) in order) { w.Write((byte)kind); w.Write(zi); }

            // pieces
            w.Write(all.Count);
            foreach (var p in all)
            {
                var d = p.def; int kz = -1, ki = -1;
                for (int z = 0; z < Zones.All.Count && ki < 0; z++) { int k = Zones.All[z].kit.IndexOf(d); if (k >= 0) { kz = z; ki = k; } }
                w.Write(kz); w.Write(ki);
                if (ki < 0)
                {
                    S(d.model); S(d.part); w.Write((int)d.role); w.Write((int)d.mech); w.Write((int)d.surf); w.Write(d.weight); w.Write(d.scale); w.Write(d.scaleVar); w.Write(d.tilt);
                    V(d.size); w.Write((int)d.prim); w.Write(d.tint.r); w.Write(d.tint.g); w.Write(d.tint.b); w.Write(d.tint.a);
                }
                var t = p.transform;
                w.Write(p.zone.index); V(t.localPosition); Q(t.localRotation); V(t.localScale); Q(p.model.localRotation); w.Write(p.colliders.Count > 0);
                w.Write(p.id); w.Write(p.node); w.Write((int)p.mech); w.Write(p.phase); w.Write(p.speed); w.Write(p.amp); V(p.axis);
                V(p.volBase); V(p.volDir); w.Write(p.volRadius); w.Write(p.volHeight); V(p.bounds.center); V(p.bounds.extents);
                w.Write(configLog != null && configLog.Contains(p));
            }
            var began = beginLog?.FindAll(p => p && num.ContainsKey(p)) ?? new List<Piece>();
            w.Write(began.Count); foreach (var p in began) w.Write(num[p]);

            // stops
            w.Write(nodes.Count);
            foreach (var n in nodes)
            {
                w.Write(Ref(n.piece)); w.Write(n.zone.index); w.Write((int)n.hop); T(n.landOn); T(n.departOn); V(n.landLocal); V(n.departLocal);
                w.Write(n.beacon); w.Write(n.gap); w.Write(n.dy); w.Write(n.crux); S(n.seq); V(n.landAt); V(n.departAt);
            }
            // beacons and embers, in the order of `order`
            foreach (var (kind, zi, c) in order)
            {
                if (c is Beacon b) { w.Write(b.index); w.Write(b.node != null ? b.node.index : -1); V(b.transform.localPosition); T(b.anchor); V(b.local); }
                else if (c is Ember e) { w.Write(e.id); V(e.transform.localPosition); T(e.anchor); V(e.local); }
            }
            w.Write(beacons.Count); foreach (var b in beacons) w.Write(b.index);
            w.Write(embers.Count); foreach (var e in embers) w.Write(e.id);

            // the ways back, the stepping stones, the moon
            w.Write(catchTo.Count); foreach (var kv in catchTo) { w.Write(Ref(kv.Key)); w.Write(kv.Value); }
            w.Write(assists.Count); foreach (var kv in assists) { w.Write(kv.Key); w.Write(Ref(kv.Value.piece)); V(kv.Value.at); }
            w.Write(Ref(moon)); w.Write(moonWick ? Ref(moonWick.GetComponent<Piece>()) : -1); V(moonCentre); w.Write(moonRadius);
            w.Write(Magic);
            w.Flush(); return ms.ToArray();
        }

        // ---------------------------------------------------------------- reading

        IEnumerator Load(byte[] data)
        {
            LoadProf.Begin();
            Kit.Building = true;
            int cooked = Kit.Prebake();
            var sinceYield = System.Diagnostics.Stopwatch.StartNew();
            var r = new BinaryReader(new MemoryStream(data));
            if (r.ReadUInt32() != Magic) throw new System.IO.InvalidDataException("course.bytes isn't a baked course");
            int format = r.ReadInt32(); string fingerprint = r.ReadString(), world = r.ReadString(), exact = r.ReadString(); r.ReadInt32(); r.ReadInt32();
            if (r.ReadUInt32() != Seed) Debug.LogWarning("MW course: the bake was made from another seed");
            int laid = r.ReadInt32(); icicles = r.ReadInt32();

            Vector3 V() => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            Quaternion Q() => new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            string S() => r.ReadBoolean() ? r.ReadString() : null;

            int roots = r.ReadInt32();
            if (roots != Zones.All.Count) throw new System.IO.InvalidDataException($"the bake has {roots} zones, the game {Zones.All.Count}");
            zoneRoots = new Transform[roots];
            for (int i = 0; i < roots; i++) { zoneRoots[i] = new GameObject(Zones.All[i].id).transform; zoneRoots[i].SetParent(transform, false); }
            var order = new (Kind kind, int zone)[r.ReadInt32()];
            for (int i = 0; i < order.Length; i++) order[i] = ((Kind)r.ReadByte(), r.ReadInt32());

            // pieces, in place
            LoadProf.Push("pieces");
            var all = new Piece[r.ReadInt32()]; var configured = new bool[all.Length];
            var after = new (Vector3 axis, Vector3 volBase, Vector3 volDir, float speed, float amp, float volRadius, float volHeight, Bounds bounds)[all.Length];
            var byId = new SortedDictionary<int, Piece>();
            for (int i = 0; i < all.Length; i++)
            {
                int kz = r.ReadInt32(), ki = r.ReadInt32(); PieceDef def;
                if (ki >= 0) def = Zones.All[kz].kit[ki];
                else
                {
                    string model = S(), part = S(); var role = (Role)r.ReadInt32(); var mech = (Mech)r.ReadInt32(); var surf = (Surf)r.ReadInt32();
                    float weight = r.ReadSingle(), scale = r.ReadSingle(), scaleVar = r.ReadSingle(), tilt = r.ReadSingle(); var size = V(); var prim = (Prim)r.ReadInt32();
                    def = new PieceDef(model, role, surf, size, prim, mech, weight) { part = part, scale = scale, scaleVar = scaleVar, tilt = tilt, tint = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()) };
                }
                var z = Zones.All[r.ReadInt32()];
                Vector3 pos = V(); Quaternion rot = Q(); Vector3 scl = V(); Quaternion tiltRot = Q(); bool collide = r.ReadBoolean();
                var p = all[i] = Kit.Respawn(def, z, zoneRoots[z.index], pos, rot, scl, tiltRot, collide);
                p.id = r.ReadInt32(); p.node = r.ReadInt32(); p.mech = (Mech)r.ReadInt32(); p.phase = r.ReadSingle();
                after[i] = (default, default, default, r.ReadSingle(), r.ReadSingle(), 0, 0, default);
                after[i].axis = V(); after[i].volBase = V(); after[i].volDir = V(); after[i].volRadius = r.ReadSingle(); after[i].volHeight = r.ReadSingle();
                Vector3 bc = V(), be = V(); after[i].bounds = new Bounds(bc, be * 2); after[i].bounds.extents = be;
                configured[i] = r.ReadBoolean();
                // what ConfigureMech reads (the bounds, the volume) as the generator left it
                p.bounds = after[i].bounds; p.volBase = after[i].volBase; p.volDir = after[i].volDir; p.volRadius = after[i].volRadius; p.volHeight = after[i].volHeight;
                p.speed = after[i].speed; p.amp = after[i].amp; p.axis = after[i].axis;
                if (p.id >= 0) byId[p.id] = p;
                if (sinceYield.ElapsedMilliseconds >= YieldMs)
                {
                    progress = .97f * i / all.Length; status = z.name;
                    LoadProf.Pause(); yield return null; LoadProf.Resume(); sinceYield.Restart();
                }
            }
            LoadProf.Pop();
            pieces.Clear();
            foreach (var kv in byId) { if (kv.Key != pieces.Count) throw new System.IO.InvalidDataException($"piece ids skip at {pieces.Count}"); pieces.Add(kv.Value); }
            var began = new int[r.ReadInt32()]; for (int i = 0; i < began.Length; i++) began[i] = r.ReadInt32();

            Piece P(int i) => i >= 0 ? all[i] : null;
            Transform T()
            {
                int pi = r.ReadInt32(); if (pi < 0) return null;
                var t = all[pi].transform; int depth = r.ReadInt32();
                for (int k = 0; k < depth; k++) t = t.GetChild(r.ReadInt32());
                return t;
            }

            // stops
            int nn = r.ReadInt32(); nodes.Clear();
            for (int i = 0; i < nn; i++)
            {
                var n = new Node { index = i, piece = P(r.ReadInt32()), zone = Zones.All[r.ReadInt32()], hop = (Hop)r.ReadInt32() };
                n.landOn = T(); n.departOn = T(); n.landLocal = V(); n.departLocal = V();
                n.beacon = r.ReadInt32(); n.gap = r.ReadSingle(); n.dy = r.ReadSingle(); n.crux = r.ReadBoolean(); n.seq = S(); n.landAt = V(); n.departAt = V();
                nodes.Add(n);
            }
            // beacons and embers, then everything back in the order it was laid out in
            LoadProf.Push("beacons");
            var made = new Transform[order.Length]; var bs = new Dictionary<int, Beacon>(); var es = new Dictionary<int, Ember>();
            for (int i = 0, pi = 0; i < order.Length; i++)
            {
                var root = zoneRoots[order[i].zone];
                switch (order[i].kind)
                {
                    case Kind.Piece: made[i] = all[pi++].transform; break;
                    case Kind.Beacon:
                    {
                        int index = r.ReadInt32(), node = r.ReadInt32(); Vector3 at = V(); var anchor = T(); Vector3 local = V();
                        var b = Beacon.Make(index, node >= 0 ? nodes[node] : null, root.TransformPoint(at), anchor, root);
                        b.transform.localPosition = at; b.local = local; bs[index] = b; made[i] = b.transform;
                        break;
                    }
                    case Kind.Ember:
                    {
                        int id = r.ReadInt32(); Vector3 at = V(); var anchor = T(); Vector3 local = V();
                        var e = Ember.Make(id, root.TransformPoint(at), anchor, root);
                        e.transform.localPosition = at; e.local = local; es[id] = e; made[i] = e.transform;
                        break;
                    }
                }
            }
            for (int i = 0; i < made.Length; i++) made[i].SetAsLastSibling();
            beacons.Clear(); for (int i = r.ReadInt32(); i > 0; i--) beacons.Add(bs[r.ReadInt32()]);
            embers.Clear(); for (int i = r.ReadInt32(); i > 0; i--) embers.Add(es[r.ReadInt32()]);
            LoadProf.Pop();

            // the mechanics, started in the order the generator started them
            LoadProf.Push("mechanics");
            var done = new bool[all.Length];
            foreach (int i in began)
            {
                var p = all[i];
                if (configured[i] && !done[i]) ConfigureMech(p);
                done[i] = true;
                p.Begin();
            }
            for (int i = 0; i < all.Length; i++)
            {
                if (configured[i] && !done[i]) ConfigureMech(all[i]);
                // and the values they ended with (the harbour's boats bob lower than Begin says; a spin's axis to the bit)
                var p = all[i]; var a = after[i];
                p.speed = a.speed; p.amp = a.amp; p.axis = a.axis; p.volBase = a.volBase; p.volDir = a.volDir; p.volRadius = a.volRadius; p.volHeight = a.volHeight; p.bounds = a.bounds;
            }
            LoadProf.Pop();

            catchTo.Clear(); for (int i = r.ReadInt32(); i > 0; i--) catchTo[P(r.ReadInt32())] = r.ReadInt32();
            assists.Clear(); for (int i = r.ReadInt32(); i > 0; i--) { int k = r.ReadInt32(); assists[k] = (P(r.ReadInt32()), V()); }
            moon = P(r.ReadInt32()); var mw = P(r.ReadInt32()); moonWick = mw ? mw.transform : null; moonCentre = V(); moonRadius = r.ReadSingle();
            if (r.ReadUInt32() != Magic) throw new System.IO.InvalidDataException("course.bytes ends early or has a different layout");
            if (moon) MoonGlow();
            Physics.SyncTransforms();

            Fingerprint = fingerprint; LastLaid = laid;
            string recomputed = Hash();
            Debug.Log($"MW FINGERPRINT {Fingerprint} hops {nodes.Count} (baked; recomputed here {recomputed})");
            progress = 1;
            Kit.Building = false;
            Debug.Log(LoadProf.End() + $", {all.Length} pieces from the bake, {cooked} meshes cooked ahead");
            restPrint = RestPrint(); Debug.Log($"MW course print {restPrint:X8}");
            Source = "baked"; Finished();
            if (WorldPrint != world || WorldExact != exact) Debug.LogWarning($"MW BAKE rebuilt differently: world {WorldPrint} exact {WorldExact}, baked {world} exact {exact}");
            Debug.Log($"MW course built: {nodes.Count} hops, {beacons.Count} beacons, {embers.Count} embers, {pieces.Count} pieces, {Kit.Missing} missing models, top {nodes[^1].Land.y:0}m (baked, format {format})");
        }
    }
}
