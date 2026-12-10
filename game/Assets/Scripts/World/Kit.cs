using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    /// Loads junk models from Resources/Models/<zone>/<name>, gives them colliders and mechanics, and finds where on top
    /// of them Wick can stand. Until a model exists, a plain stand-in shape of the right size takes its place.
    public static class Kit
    {
        public const int ProbeLayer = 30;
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
            var root = new GameObject(def.model);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            root.transform.localScale = Vector3.one * scale;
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
            if (def.tilt > 0 && def.mech is Mech.None or Mech.Crumble or Mech.Slippery)
                model.localRotation = Quaternion.Euler(rng.Range(-def.tilt, def.tilt), 0, rng.Range(-def.tilt, def.tilt)) * model.localRotation;

            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                piece.renderers.Add(r);
                r.shadowCastingMode = def.role == Role.Deco ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                if (def.mech == Mech.MothGlass && !prefab) r.sharedMaterial = Resources.Load<Material>("MothGlassStandIn") ?? r.sharedMaterial;
            }
            if (collide && def.mech != Mech.Icicle)
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mf.sharedMesh) continue;
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    piece.colliders.Add(mc);
                }
            if (z.index >= 8) Landmarks(piece);
            piece.bounds = WorldBounds(piece);
            return piece;
        }

        // In the night zones the glowing bits (flames, lamps, sun and star shards, rivet lights) burn 2.5x brighter, so
        // they read as landmarks in the dark. One boosted copy per material, shared, so batching survives.
        static readonly Dictionary<Material, Material> bright = new Dictionary<Material, Material>();
        static readonly System.Text.RegularExpressions.Regex glowy = new System.Text.RegularExpressions.Regex("flame|rivet|shard|sun|glow|lamp|ember|lightning|candle|bulb", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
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
                if (changed) r.sharedMaterials = mats;
            }
        }

        static Transform StandInShape(PieceDef def, Zone z, Transform parent)
        {
            var g = GameObject.CreatePrimitive(def.prim == Prim.Box ? PrimitiveType.Cube : def.prim == Prim.Cyl ? PrimitiveType.Cylinder : PrimitiveType.Sphere);
            Object.Destroy(g.GetComponent<Collider>());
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

        /// Rains rays down on a piece and keeps the places with a flat, roomy top.
        public static List<Spot> Probe(Piece p, float spacing = .5f)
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
                // look down through the piece for every surface, not only the first (e.g. inside a cup)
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
    }
}
