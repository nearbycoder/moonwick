using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    /// A save point: a little lighthouse lantern. Touch it to light it; the sea sends you back to the highest one lit.
    /// A lit beacon sweeps a beam (the nearest few to the camera; far ones show a pin of light), the next one up
    /// glimmers as a goal, lighting one is an event, and in the ending every lit beam turns to the moon.
    public class Beacon : MonoBehaviour
    {
        public int index; public Node node; public bool lit;
        public Transform flame; Light glow; Renderer halo; internal Transform anchor; internal Vector3 local;
        static Material haloMat;

        public Vector3 Spawn => transform.position + Vector3.up * .05f + (node != null ? (node.Depart - transform.position).Flat().normalized * .9f : Vector3.forward);
        public float Face => node != null ? Mathf.Atan2((node.Depart - transform.position).x, (node.Depart - transform.position).z) * Mathf.Rad2Deg : 0;

        public static Beacon Make(int index, Node node, Vector3 at, Transform anchor, Transform parent)
        {
            var g = new GameObject("Beacon " + index);
            g.transform.SetParent(parent, false); g.transform.position = at;
            var b = g.AddComponent<Beacon>(); b.index = index; b.node = node; b.anchor = anchor;
            if (anchor) b.local = anchor.InverseTransformPoint(at);
            var prefab = Kit.Load("shared", "beacon");
            if (prefab)
            {
                var m = Instantiate(prefab, g.transform, false).transform;
                b.flame = Kit.Find(m, "beacon_Flame");
                // a flame casts no shadow; the lantern casts its own in one draw
                foreach (var r in m.GetComponentsInChildren<Renderer>(true))
                    if (b.flame && r.transform.IsChildOf(b.flame)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; else Kit.CastThroughTwin(r);
            }
            else
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Kit.Unsolid(s.GetComponent<Collider>());
                s.transform.SetParent(g.transform, false); s.transform.localScale = new Vector3(.6f, .5f, .6f); s.transform.localPosition = Vector3.up * .5f;
                s.GetComponent<Renderer>().sharedMaterial = Kit.StandIn(new Color(.7f, .7f, .72f));
            }
            if (b.flame) { b.flameScale = b.flame.localScale; b.flame.gameObject.SetActive(false); }
            if (!haloMat) { haloMat = new Material(Shader.Find("MW/Glow")) { color = new Color(3f, 1.5f, .5f) }; haloMat.SetFloat("_Near", 10); }
            var h = GameObject.CreatePrimitive(PrimitiveType.Sphere); Kit.Unsolid(h.GetComponent<Collider>());
            h.transform.SetParent(g.transform, false); h.transform.localPosition = Vector3.up * .85f; h.transform.localScale = Vector3.one * 1.6f;
            b.halo = h.GetComponent<Renderer>(); b.halo.sharedMaterial = haloMat; b.halo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; b.halo.enabled = false;
            b.glow = new GameObject("Light").AddComponent<Light>(); b.glow.transform.SetParent(g.transform, false); b.glow.transform.localPosition = Vector3.up * .9f;
            b.glow.type = LightType.Point; b.glow.color = new Color(1, .7f, .4f); b.glow.range = 7; b.glow.intensity = 0; b.glow.enabled = false;
            All.Add(b);
            return b;
        }
        void OnDestroy() { All.Remove(this); }

        public void SetLit(bool on, bool fanfare)
        {
            lit = on;
            if (flame) { flame.gameObject.SetActive(on); flame.localScale = flameScale; }
            halo.enabled = on; glow.enabled = on; glow.intensity = on ? 3.5f : 0; glow.range = 7;
            ignite = -99;
            if (on && fanfare)
            {
                // the moment: the flame catches, a flash lights everything near, a ring rolls out, the beam whirls round once
                ignite = Time.time;
                Sfx.Play("beacon_light", transform.position, 1, 0, 1 + .03f * (node != null ? node.zone.index : 0));
                Fx.Burst(transform.position + Vector3.up, new Color(1, .7f, .3f), 40);
                Fx.Shock(transform.position + Vector3.up * .3f, 14, new Color(1.7f, .85f, .35f, .9f), .9f);
                Fx.Shock(transform.position + Vector3.up * .3f, 7, new Color(1.8f, 1f, .45f, 1), .5f);
                In.Rumble(.15f, .35f, .3f);
                if (flame) flame.localScale = Vector3.zero;
                if (column) collapse = Time.time;
            }
        }

        void Update()
        {
            if (Kit.Building) return;   // still at rest while the course is laid out
            if (anchor) transform.position = anchor.TransformPoint(local);
            if (Time.frameCount != frame) { frame = Time.frameCount; Manage(); }
            if (lit)
            {
                float e = Time.time - ignite;
                if (e < 1.3f)
                {
                    if (flame) flame.localScale = flameScale * Back(Mathf.Clamp01(e / .6f));
                    float f = e < 1 ? Mathf.Sin(Mathf.PI * e) : 0;
                    glow.range = Mathf.Lerp(7, 25, f); glow.intensity = 3.2f + 6 * f;
                }
                else glow.intensity = 3.2f + Mathf.Sin(Time.time * 7 + index) * .3f + Mathf.Sin(Time.time * 17) * .15f;
                Column();
                return;
            }
            var w = Wick.I;
            if (w && (w.transform.position - transform.position).sqrMagnitude < 1.8f * 1.8f) Game.I.LightBeacon(this);
            Column();
        }

        // ------------------------------------------------------------------------------------------------ beams
        public static readonly List<Beacon> All = new List<Beacon>();
        /// Beams drawn this frame (for the log and the shots).
        public static int ActiveBeams;
        public static bool Off;   // dev A/B: no beams, flares or glimmer
        public const float Sweep = 9, Tilt = 12, Length = 90, FlareFrom = 250;
        static int frame = -1;
        static Mesh cone; static Material beamMat, flareMat, columnMat; static MaterialPropertyBlock mpb;
        static readonly List<Beacon> near = new List<Beacon>();
        Vector3 flameScale = Vector3.one; float ignite = -99, collapse = -99;
        Transform beam, flare; Renderer column; Transform columnT;

        /// The ending: from `at` (Time.time) on, beams turn to `target`, the lowest first.
        public static float EndStart = -1; public static Vector3 EndTarget;
        public static void Ending(Vector3 target) { EndStart = Time.time; EndTarget = target; }

        static int MaxBeams => EndStart >= 0 ? (Gfx.Level <= 1 ? 60 : Gfx.Level <= 3 ? 24 : 10) : Gfx.Level <= 1 ? 6 : Gfx.Level <= 3 ? 4 : Gfx.Level == 4 ? 3 : 2;
        static float Back(float x) { x -= 1; return 1 + x * x * (2.7f * x + 1.7f); }   // ease out with a little overshoot

        /// Once a frame: the lit beacons nearest the camera get beams, the far ones a pin of light.
        static void Manage()
        {
            var cam = Camera.main; if (!cam) return;
            if (EndStart >= 0 && Game.I && Game.I.state != Game.State.Ending) EndStart = -1;
            Vector3 cp = cam.transform.position;
            near.Clear();
            foreach (var b in All) if (b && b.lit && b.isActiveAndEnabled) near.Add(b);
            near.Sort((a, b) => (a.transform.position - cp).sqrMagnitude.CompareTo((b.transform.position - cp).sqrMagnitude));
            int max = Off ? 0 : MaxBeams, n = 0; bool ending = EndStart >= 0;
            float lowest = float.MaxValue, highest = float.MinValue;
            if (ending) foreach (var b in near) { float y = b.transform.position.y; lowest = Mathf.Min(lowest, y); highest = Mathf.Max(highest, y); }
            foreach (var b in near)
            {
                float d = (b.transform.position - cp).magnitude;
                bool beamOn = n < max && (ending || d < FlareFrom || Time.time - b.ignite < 1.3f);
                if (beamOn) n++;
                b.Beam(beamOn, cp, ending ? Mathf.InverseLerp(lowest, highest + .01f, b.transform.position.y) : 0);
                b.Flare(!Off && !beamOn && d >= FlareFrom * .8f, cp, d);
            }
            foreach (var b in All) if (b && !b.lit) { if (b.beam && b.beam.gameObject.activeSelf) b.beam.gameObject.SetActive(false); if (b.flare && b.flare.gameObject.activeSelf) b.flare.gameObject.SetActive(false); }
            ActiveBeams = n;
            next = Next;
        }
        static Beacon next;

        static Mesh Cone()
        {
            if (cone) return cone;
            const int seg = 24; const float r0 = .3f, r1 = 6;
            var v = new List<Vector3>(); var nr = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            float slope = (r1 - r0) / Length;
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2; Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                Vector3 n = (dir - Vector3.forward * slope).normalized;
                v.Add(dir * r0); nr.Add(n); uv.Add(new Vector2(i / (float)seg, 0));
                v.Add(dir * r1 + Vector3.forward * Length); nr.Add(n); uv.Add(new Vector2(i / (float)seg, 1));
                if (i < seg) { int k = i * 2; tri.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); }
            }
            cone = new Mesh { name = "Beam cone" }; cone.SetVertices(v); cone.SetNormals(nr); cone.SetUVs(0, uv); cone.SetTriangles(tri, 0); cone.RecalculateBounds();
            return cone;
        }

        static Renderer Part(string name, Transform parent, Mesh mesh, Material mat)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return r;
        }

        static Material BeamMat(ref Material m, Color c, float intensity, float dust, float falloff, float flareMode)
        {
            if (m) return m;
            var sh = Shader.Find("MW/Beam"); if (!sh) return null;
            m = new Material(sh) { name = "Beam" };
            m.SetColor("_Color", c); m.SetFloat("_Intensity", intensity); m.SetFloat("_Dust", dust); m.SetFloat("_Falloff", falloff); m.SetFloat("_Flare", flareMode);
            return m;
        }

        void Beam(bool on, Vector3 cp, float rank)
        {
            if (!on) { if (beam && beam.gameObject.activeSelf) beam.gameObject.SetActive(false); return; }
            if (!beam)
            {
                var mat = BeamMat(ref beamMat, new Color(1, .7f, .4f), .8f, .7f, 1.3f, 0); if (!mat) return;
                mat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);   // the cone's far wall only: one layer of light
                beam = Part("Beam", transform, Cone(), mat).transform; beam.localPosition = Vector3.up * 1.05f;
            }
            if (!beam.gameObject.activeSelf) beam.gameObject.SetActive(true);
            // round every 9 s, tilted down 12 degrees, each beacon a little ahead of the one below
            float spin = Time.time - ignite < 1.2f ? Mathf.SmoothStep(0, 360, (Time.time - ignite) / 1.2f) : 0;
            float yaw = Mathf.Repeat(Time.time / Sweep, 1) * 360 + index * 137.5f + spin;
            var rot = Quaternion.Euler(Tilt, yaw, 0); float len = 1;
            if (EndStart >= 0)
            {
                // the ending: lowest first, each turns to the moon over 2 s and reaches out toward it
                float k = Mathf.SmoothStep(0, 1, (Time.time - EndStart - 3 - rank * 2.5f) / 2);
                Vector3 to = EndTarget - beam.position;
                rot = Quaternion.Slerp(rot, Quaternion.LookRotation(to), k);
                len = Mathf.Lerp(1, Mathf.Clamp(to.magnitude / Length, 1, 16), k);
            }
            beam.rotation = rot; beam.localScale = new Vector3(1, 1, len);
        }

        void Flare(bool on, Vector3 cp, float d)
        {
            if (!on) { if (flare && flare.gameObject.activeSelf) flare.gameObject.SetActive(false); return; }
            if (!flare)
            {
                var mat = BeamMat(ref flareMat, new Color(1, .74f, .45f), 2.2f, 0, 1, 1); if (!mat) return;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(q.GetComponent<Collider>());
                flare = q.transform; flare.SetParent(transform, false); flare.localPosition = Vector3.up * 1.05f;
                var r = q.GetComponent<Renderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
            if (!flare.gameObject.activeSelf) flare.gameObject.SetActive(true);
            // the same size on screen at any distance (about a dozen pixels), facing the camera
            flare.rotation = Quaternion.LookRotation(flare.position - cp);
            flare.localScale = Vector3.one * d * .014f * Mathf.SmoothStep(0, 1, (d - FlareFrom * .8f) / (FlareFrom * .2f));
        }

        // --------------------------------------------------------------------------------------- the next one
        /// The next beacon to light: the lowest unlit one above your last.
        public static Beacon Next
        {
            get
            {
                Beacon best = null;
                foreach (var b in All) if (b && !b.lit && b.index > Save.Data.beacon && (!best || b.index < best.index)) best = b;
                return best;
            }
        }

        void Column()
        {
            bool isNext = !lit && next == this, collapsing = lit && Time.time - collapse < .45f;
            if (!isNext && !collapsing) { if (column && column.enabled) column.enabled = false; return; }
            var cam = Camera.main; float d = cam ? (cam.transform.position - transform.position).magnitude : 0;
            if (!column)
            {
                var mat = BeamMat(ref columnMat, new Color(1, .66f, .32f), 1, .9f, 1.1f, 0); if (!mat) return;
                column = Part("Glimmer", transform, Hazard.Tube(), mat); columnT = column.transform; columnT.localPosition = Vector3.up * .3f;
                mpb ??= new MaterialPropertyBlock();
            }
            column.enabled = true;
            // a warm column 25 m tall that breathes, fading in from 150 m away; it falls into the flame when lit
            float s = collapsing ? 1 - Mathf.SmoothStep(0, 1, (Time.time - collapse) / .45f) : 1;
            columnT.localScale = new Vector3(.9f * s, 25 * s * s, .9f * s);
            float a = .2f * (.75f + .25f * Mathf.Sin(Time.time * 2.4f)) * Mathf.SmoothStep(0, 1, (150 - d) / 40) * (collapsing ? 2.5f : 1);
            column.GetPropertyBlock(mpb); mpb.SetFloat("_Intensity", a * 2.2f); column.SetPropertyBlock(mpb);
            if (isNext && d < 150 && Mathf.Repeat(Time.time + index * .37f, 2) < Time.deltaTime)
                for (int i = 0; i < 3; i++)
                    Fx.Mote(Fx.Star, true, transform.position + Vector3.up * Random.Range(1f, 22f) + Random.insideUnitSphere * .8f, Vector3.up * Random.Range(.6f, 1.4f), new Color(1.6f, 1.1f, .6f), Random.Range(.35f, .6f), Random.Range(.8f, 1.3f));
        }
    }

    /// A glowing ember in a cage, usually somewhere risky. Each one buys a trip back to your last beacon.
    public class Ember : MonoBehaviour
    {
        public int id; internal Transform anchor; internal Vector3 local; Transform spin; Light lamp;
        static Material glowMat;   // one for every ember, so they batch
        public static Ember Make(int id, Vector3 at, Transform anchor, Transform parent)
        {
            var g = new GameObject("Ember " + id); g.transform.SetParent(parent, false); g.transform.position = at;
            var e = g.AddComponent<Ember>(); e.id = id; e.anchor = anchor; if (anchor) e.local = anchor.InverseTransformPoint(at);
            var prefab = Kit.Load("shared", "ember");
            e.spin = new GameObject("spin").transform; e.spin.SetParent(g.transform, false);
            if (prefab)
            {
                var m = Instantiate(prefab, e.spin, false).transform; m.localScale = Vector3.one * 1.4f;
                foreach (var r in m.GetComponentsInChildren<Renderer>(true)) Kit.CastThroughTwin(r);
            }
            var h = GameObject.CreatePrimitive(PrimitiveType.Sphere); Kit.Unsolid(h.GetComponent<Collider>());
            h.transform.SetParent(e.spin, false); h.transform.localPosition = Vector3.up * .25f; h.transform.localScale = Vector3.one * .9f;
            glowMat ??= new Material(Shader.Find("MW/Glow")) { name = "Ember glow", color = new Color(3f, 1.1f, .3f) };
            h.GetComponent<Renderer>().sharedMaterial = glowMat;
            var l = e.lamp = new GameObject("Light").AddComponent<Light>(); l.transform.SetParent(g.transform, false); l.transform.localPosition = Vector3.up * .3f;
            l.type = LightType.Point; l.color = new Color(1, .55f, .2f); l.range = 4; l.intensity = 2; l.enabled = false;
            if (Save.Data.emberTaken.Contains(id)) g.SetActive(false);
            return e;
        }
        void Update()
        {
            if (Kit.Building) return;
            if (anchor) transform.position = anchor.TransformPoint(local);
            // its little light only matters close up: checked every 10th frame, staggered so they don't all check at once
            if ((Time.frameCount + id) % 10 == 0) { var cam = Camera.main; bool on = cam && (cam.transform.position - transform.position).sqrMagnitude < 30 * 30; if (lamp.enabled != on) lamp.enabled = on; }
            spin.localRotation = Quaternion.Euler(0, Time.time * 70, 0); spin.localPosition = Vector3.up * Mathf.Sin(Time.time * 2 + id) * .12f;
            var w = Wick.I;
            if (w && (w.transform.position + Vector3.up * .5f - transform.position).sqrMagnitude < 1.1f * 1.1f) Game.I.TakeEmber(this);
        }
    }
}
