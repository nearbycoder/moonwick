using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    /// Puts Wick's parts on joints and animates them in code: running, idling, jumping, flailing, floating, clambering.
    /// Also his lantern light, his flame, his wind-up key, footsteps and puffs of hot air.
    [DefaultExecutionOrder(40)]
    public partial class WickRig : MonoBehaviour
    {
        Wick w; Transform visual;
        readonly Dictionary<string, Transform> P = new Dictionary<string, Transform>();
        Light lamp; Renderer halo; Transform flame; float phase, lastStepSign, squash, puffT = 9, landT = 9, yawVis, lean, fallFlail, blink;
        Sfx.Loop floatHiss, fallWind, slide;
        // landing marker: a soft spot of lantern light where Wick will come down. With the sun a few degrees above the
        // horizon his real shadow lands metres to the side, so without this you judge depth by perspective alone.
        public static bool Marker = true;   // Settings.marker (Controls > Landing marker), set in Game.ApplySettings
        public static int AirFrames, AirHits;          // airborne frames (in airtimes that ended on something) and how many had a marker
        public static int AllAirFrames, AllAirHits;    // the same over every airtime, falls into the sea included
        MeshRenderer markR, ringR; Mesh markMesh, ringMesh; readonly Color[] markCols = new Color[4], ringCols = new Color[4];
        float markA, ringA, markSize = .55f; int pendF, pendH; Vector3 lastPos, markAt, markN = Vector3.up;
        static Texture2D ringTex;
        static readonly string[] Parts = { "Body", "Head", "Flame", "Key", "ArmL_U", "ArmL_L", "HandL", "ArmR_U", "ArmR_L", "HandR", "LegL_U", "LegL_L", "FootL", "LegR_U", "LegR_L", "FootR", "EyeL", "EyeR" };
        static readonly Dictionary<string, string> Parent = new Dictionary<string, string>
        {
            { "Body", null }, { "Head", "Body" }, { "Flame", "Head" }, { "Key", "Body" },
            { "ArmL_U", "Body" }, { "ArmL_L", "ArmL_U" }, { "HandL", "ArmL_L" }, { "ArmR_U", "Body" }, { "ArmR_L", "ArmR_U" }, { "HandR", "ArmR_L" },
            { "LegL_U", "Body" }, { "LegL_L", "LegL_U" }, { "FootL", "LegL_L" }, { "LegR_U", "Body" }, { "LegR_L", "LegR_U" }, { "FootR", "LegR_L" }, { "EyeL", "Head" }, { "EyeR", "Head" },
        };

        void Start()
        {
            w = GetComponent<Wick>();
            visual = new GameObject("Visual").transform; visual.SetParent(transform, false);
            var prefab = Kit.Load("shared", "wick");
            Transform model = prefab ? Instantiate(prefab, visual, false).transform : StandIn();
            model.localPosition = Vector3.zero;
            // make him exactly a metre tall, standing on our origin, facing +Z
            var rs = model.GetComponentsInChildren<Renderer>();
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float s = 1f / Mathf.Max(.01f, b.size.y); model.localScale *= s;
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            model.position += Vector3.up * (transform.position.y - b.min.y);
            var key = Kit.Find(model, "Key"); var body = Kit.Find(model, "Body");
            if (key && body && visual.InverseTransformPoint(key.position).z > visual.InverseTransformPoint(body.position).z + .01f)
                model.RotateAround(transform.position, Vector3.up, 180);   // the key belongs on his back
            foreach (var r in rs) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
            // a pivot per joint, lined up with the character, then each mesh under its pivot
            foreach (var n in Parts)
            {
                var part = Kit.Find(model, n); if (!part) continue;
                var piv = new GameObject("P_" + n).transform;
                piv.position = part.position; piv.rotation = visual.rotation; P[n] = piv;
            }
            foreach (var n in Parts)
            {
                if (!P.TryGetValue(n, out var piv)) continue;
                string par = Parent[n];
                piv.SetParent(par != null && P.TryGetValue(par, out var pp) ? pp : visual, true);
            }
            foreach (var n in Parts) { var part = Kit.Find(model, n); if (part && P.TryGetValue(n, out var piv)) part.SetParent(piv, true); }
            flame = P.TryGetValue("Flame", out var fl) ? fl : null;

            Vector3 head = P.TryGetValue("Head", out var h) ? h.position + Vector3.up * .13f : transform.position + Vector3.up * .8f;
            lamp = new GameObject("Lantern").AddComponent<Light>(); lamp.transform.SetParent(P.TryGetValue("Head", out var hp) ? hp : visual, false);
            lamp.transform.position = head; lamp.type = LightType.Point; lamp.color = new Color(1, .62f, .3f); lamp.range = 6; lamp.intensity = 2.2f;
            lamp.shadows = LightShadows.Soft; lamp.shadowNearPlane = .25f;
            var hg = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(hg.GetComponent<Collider>()); hg.name = "Halo";
            hg.transform.SetParent(lamp.transform, false); hg.transform.localScale = Vector3.one * .42f;
            halo = hg.GetComponent<Renderer>(); halo.sharedMaterial = new Material(Shader.Find("MW/Glow")) { color = new Color(1.1f, .55f, .2f) }; halo.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            markR = Quad("LandingMarker", Fx.Add.GetTexture("_Tex"), out markMesh);
            ringR = Quad("LandingRing", RingTex(), out ringMesh);
            lastPos = transform.position;

            floatHiss = new Sfx.Loop("float_loop"); fallWind = new Sfx.Loop("fall_loop"); slide = new Sfx.Loop("slide_loop");
            w.Jumped += () => { Sfx.Play("jump", transform.position, .7f); squash = -.12f; };
            w.Puffed += () =>
            {
                puffT = 0; Sfx.Play("puff", transform.position, .9f);
                Fx.Dust(transform.position + Vector3.up * .1f, new Color(1, .75f, .45f, .8f), 14, 3.2f);
                Fx.Burst(transform.position + Vector3.up * .5f, new Color(1, .6f, .25f), 14);
                In.Rumble(.1f, .25f, .1f);
            };
            w.Landed += (fall, at) =>
            {
                landT = 0; float sp = w.landSpeed; squash = Mathf.Clamp(sp / 30f, .05f, .35f);
                var surf = w.groundPiece ? w.groundPiece.surface.kind : Surf.Stone;
                if (sp > 20) { Sfx.Play("land_huge", at, 1); CameraRig.I?.Shake(1); In.Rumble(.7f, .5f, .3f); }
                else if (sp > 11) { Sfx.Play("land_hard", at, .9f); CameraRig.I?.Shake(.35f); In.Rumble(.3f, .2f, .15f); }
                else if (sp > 3) Sfx.Play("land_soft", at, .7f);
                if (sp > 6) Fx.Dust(at + Vector3.up * .05f, DustColour(surf), (int)Mathf.Clamp(sp, 6, 30));
            };
            LifeStart();
        }

        static Color DustColour(Surf s) => s switch
        {
            Surf.Wood => new Color(.75f, .65f, .5f, .7f), Surf.Soft => new Color(.95f, .9f, .85f, .6f), Surf.Ice or Surf.Glass => new Color(.85f, .95f, 1, .6f),
            Surf.Porcelain => new Color(1, .97f, .92f, .6f), _ => new Color(.7f, .7f, .7f, .6f)
        };

        Transform StandIn()
        {
            // until the model exists: a barrel, a lantern, and limbs, with the same part names
            var root = new GameObject("WickStandIn").transform; root.SetParent(visual, false);
            void Part(string n, PrimitiveType t, Vector3 pos, Vector3 scale, Color c)
            {
                var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>());
                var holder = new GameObject(n).transform; holder.SetParent(root, false); holder.localPosition = pos;
                g.transform.SetParent(holder, false); g.transform.localScale = scale; g.transform.localPosition = new Vector3(0, -scale.y * (t == PrimitiveType.Cylinder ? 1 : .5f), 0) * (n.StartsWith("Body") || n == "Head" ? -1 : 1);
                g.GetComponent<Renderer>().sharedMaterial = Kit.StandIn(c);
            }
            Color teal = new Color(.1f, .45f, .5f), brass = new Color(.8f, .6f, .25f);
            Part("Body", PrimitiveType.Cylinder, new Vector3(0, .36f, 0), new Vector3(.36f, .14f, .32f), teal);
            Part("Head", PrimitiveType.Cube, new Vector3(0, .64f, 0), new Vector3(.24f, .26f, .24f), brass);
            Part("Flame", PrimitiveType.Sphere, new Vector3(0, .72f, 0), new Vector3(.07f, .12f, .07f), new Color(1, .6f, .2f));
            Part("Key", PrimitiveType.Cube, new Vector3(0, .5f, -.19f), new Vector3(.18f, .08f, .02f), brass);
            foreach (int sx in new[] { -1, 1 })
            {
                string side = sx < 0 ? "L" : "R";
                Part("Arm" + side + "_U", PrimitiveType.Cube, new Vector3(sx * .2f, .58f, 0), new Vector3(.06f, .12f, .06f), Color.gray);
                Part("Arm" + side + "_L", PrimitiveType.Cube, new Vector3(sx * .22f, .47f, 0), new Vector3(.06f, .1f, .06f), Color.gray);
                Part("Hand" + side, PrimitiveType.Sphere, new Vector3(sx * .24f, .37f, 0), new Vector3(.08f, .08f, .08f), new Color(.9f, .85f, .75f));
                Part("Leg" + side + "_U", PrimitiveType.Cube, new Vector3(sx * .09f, .355f, 0), new Vector3(.07f, .14f, .07f), Color.gray);
                Part("Leg" + side + "_L", PrimitiveType.Cube, new Vector3(sx * .09f, .215f, 0), new Vector3(.07f, .13f, .07f), Color.gray);
                Part("Foot" + side, PrimitiveType.Cube, new Vector3(sx * .09f, .088f, .03f), new Vector3(.12f, .08f, .18f), teal);
            }
            return root;
        }

        void Rot(string n, float x, float y = 0, float z = 0) { if (P.TryGetValue(n, out var t)) t.localRotation = Quaternion.Euler(x, y, z); }
        float Side(string n) => P.TryGetValue(n, out var t) ? Mathf.Sign(t.localPosition.x == 0 ? (n.Contains("L") ? -1 : 1) : t.localPosition.x) : 1;

        void LateUpdate()
        {
            if (!w) return;
            float dt = Time.deltaTime; if (dt <= 0) return;
            float t = Time.time;
            yawVis = Mathf.LerpAngle(yawVis, w.yaw, 1 - Mathf.Exp(-18 * dt));
            Vector3 hv = w.vel.Flat(); float sp = w.grounded ? Mathf.Clamp01(hv.magnitude / Wick.Run) : 0;
            float accelLean = Mathf.Clamp(Vector3.Dot(hv, Quaternion.Euler(0, yawVis, 0) * Vector3.forward) / Wick.Run, -1, 1);
            lean = Ext.Damp(lean, w.grounded ? sp * 10 : (w.floating ? -4 : 4), 8, dt);
            visual.localRotation = Quaternion.Euler(0, yawVis, 0);

            puffT += dt; landT += dt; squash = Ext.Damp(squash, 0, 10, dt);
            float s = squash + (puffT < .25f ? Mathf.Sin(puffT / .25f * Mathf.PI) * .18f : 0);
            if (P.TryGetValue("Body", out var body)) body.localScale = new Vector3(1 + s * .5f, 1 - s, 1 + s * .5f);

            bool fallingHard = !w.grounded && w.vel.y < -9 && w.airTime > .55f && !w.floating;
            fallFlail = Ext.Damp(fallFlail, fallingHard ? 1 : 0, 4, dt);

            if (w.clambering)
            {
                float k = Mathf.Sin(t * 14) * 15;
                Rot("ArmL_U", -150 + k, 0, Side("ArmL_U") * 20); Rot("ArmR_U", -150 - k, 0, Side("ArmR_U") * 20);
                Rot("ArmL_L", -20); Rot("ArmR_L", -20);
                Rot("LegL_U", -50 + k * 2); Rot("LegR_U", -20 - k * 2); Rot("LegL_L", 60); Rot("LegR_L", 40);
                Rot("Body", 18); Rot("Head", -10);
            }
            else if (w.grounded && !w.sliding)
            {
                phase += dt * (5.5f + sp * 7.5f) * (sp > .05f ? 1 : 0);
                float sw = Mathf.Sin(phase), cw = Mathf.Cos(phase);
                float a = 38 * sp, idle = 1 - sp;
                float breathe = Mathf.Sin(t * 2.1f);
                Rot("LegL_U", -sw * a); Rot("LegR_U", sw * a);
                Rot("LegL_L", Mathf.Max(0, -cw) * 55 * sp + 4); Rot("LegR_L", Mathf.Max(0, cw) * 55 * sp + 4);
                Rot("FootL", sw * a * .3f); Rot("FootR", -sw * a * .3f);
                Rot("ArmL_U", sw * a * .8f + breathe * 2 * idle, 0, Side("ArmL_U") * (8 + idle * 4)); Rot("ArmR_U", -sw * a * .8f - breathe * 2 * idle, 0, Side("ArmR_U") * (8 + idle * 4));
                Rot("ArmL_L", -15 - sp * 25); Rot("ArmR_L", -15 - sp * 25);
                Rot("Body", lean + accelLean * 3, Mathf.Sin(phase) * 4 * sp, 0);
                // the lantern wobbles a beat behind the body, and looks around when idle
                float look = idle > .9f && w.idle > 3 ? Mathf.Sin(t * .5f) * 35 : 0;
                Rot("Head", -lean * .6f + Mathf.Sin(phase * 2) * 3 * sp + breathe * 1.5f * idle, look, Mathf.Sin(phase) * 3 * sp);
                if (body) body.localPosition = new Vector3(body.localPosition.x, body.localPosition.y, body.localPosition.z);
                // footsteps on each footfall
                float sign = Mathf.Sign(sw);
                if (sp > .2f && sign != lastStepSign) Step();
                lastStepSign = sign;
            }
            else if (w.sliding)
            {
                Rot("Body", -12); Rot("ArmL_U", -30, 0, Side("ArmL_U") * 60); Rot("ArmR_U", -30, 0, Side("ArmR_U") * 60);
                Rot("LegL_U", -30); Rot("LegR_U", 10); Rot("LegL_L", 20); Rot("LegR_L", 30); Rot("Head", 8);
            }
            else if (w.floating)
            {
                float k = Mathf.Sin(t * 5);
                Rot("ArmL_U", -10 + k * 6, 0, Side("ArmL_U") * 82); Rot("ArmR_U", -10 - k * 6, 0, Side("ArmR_U") * 82);
                Rot("ArmL_L", 0, 0, Side("ArmL_U") * 10); Rot("ArmR_L", 0, 0, Side("ArmR_U") * 10);
                Rot("LegL_U", 8 + k * 14); Rot("LegR_U", 8 - k * 14); Rot("LegL_L", 18 + k * 8); Rot("LegR_L", 18 - k * 8);
                Rot("Body", -4, 0, k * 3); Rot("Head", -12);
            }
            else
            {
                float up = Mathf.Clamp01(w.vel.y / 8f), fl = fallFlail, f9 = t * 11;
                Rot("LegL_U", Mathf.Lerp(-40, Mathf.Sin(f9) * 50, fl) * (up + .4f + fl)); Rot("LegR_U", Mathf.Lerp(-10, -Mathf.Sin(f9) * 50, fl));
                Rot("LegL_L", Mathf.Lerp(75 * up + 20, 30 + Mathf.Sin(f9 * 1.3f) * 30, fl)); Rot("LegR_L", Mathf.Lerp(40, 30 - Mathf.Sin(f9 * 1.3f) * 30, fl));
                Rot("ArmL_U", Mathf.Lerp(-60 * up - 20, -140 + Mathf.Sin(f9 * 1.1f) * 50, fl), 0, Side("ArmL_U") * Mathf.Lerp(35, 50, fl));
                Rot("ArmR_U", Mathf.Lerp(-60 * up - 20, -140 - Mathf.Sin(f9 * 1.1f) * 50, fl), 0, Side("ArmR_U") * Mathf.Lerp(35, 50, fl));
                Rot("ArmL_L", -30); Rot("ArmR_L", -30);
                Rot("Body", lean - up * 6 + fl * Mathf.Sin(f9 * .5f) * 8); Rot("Head", up * -8 + fl * 10);
            }
            Rot("HandL", 0); Rot("HandR", 0);   // only the key fidget turns a hand: back to rest under it
            Life(dt, t, sp);   // landing and take-off bends, teetering, fidgets, blinks, flame colour, particles (WickLife.cs)
            // the wind-up key turns faster the harder he works
            if (P.TryGetValue("Key", out var key))
            {
                float rate = 70 + sp * 260 + (w.floating ? 600 : 0) + fallFlail * 900;
                key.localRotation *= Quaternion.Euler(0, 0, rate * dt);
            }
            // flame: shrinks as heat runs out, leans away from motion, flares on a puff
            float heat = w.heat / Wick.HeatMax;
            if (flame)
            {
                float flick = 1 + Mathf.Sin(t * 23) * .06f + Mathf.Sin(t * 37) * .04f;
                float k = (.55f + .45f * heat) * flick * (puffT < .35f ? 1 + (1 - puffT / .35f) * 1.2f : 1);
                flame.localScale = new Vector3(k * .9f, k * (1 + Mathf.Clamp01(-w.vel.y / 30) * .4f), k * .9f);
                Vector3 lv = visual.InverseTransformDirection(w.vel);
                flame.localRotation = Quaternion.Euler(Mathf.Clamp(-lv.z * 2.5f, -30, 30), 0, Mathf.Clamp(lv.x * 2.5f, -30, 30));
            }
            float boost = puffT < .4f ? (1 - puffT / .4f) * 2.5f : 0;
            lamp.range = w.lanternRadius + 1.5f;
            lamp.intensity = (1.4f + heat * 1.2f + boost) * (Sky.I ? Sky.I.now.lantern : 1) * (1 + Mathf.Sin(t * 19) * .05f);
            halo.transform.localScale = Vector3.one * (.2f + .08f * heat + boost * .08f);

            floatHiss.Set(w.floating ? .55f : 0, .9f + heat * .2f, 14);
            fallWind.Set(Mathf.Clamp01((-w.vel.y - 12) / 30f) * .8f, .8f + Mathf.Clamp01(-w.vel.y / 50f) * .4f, 4);
            slide.Set(w.sliding || (w.grounded && w.groundPiece && w.groundPiece.surface.slippery && w.vel.Flat().magnitude > 2 && In.Move.sqrMagnitude < .1f) ? .4f : 0, 1, 10);
            UpdateMarker(dt);
        }

        /// A flat additive quad lying in its own XZ plane; its colour lives in the vertex colours (the MW/Particle shader
        /// has no colour property), so fading it is four colours a frame.
        MeshRenderer Quad(string n, Texture tex, out Mesh mesh)
        {
            var g = new GameObject(n); g.layer = 2; g.transform.SetParent(transform, false);
            mesh = new Mesh { name = n };
            mesh.vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.colors = new Color[4];
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            var m = new Material(Shader.Find("MW/Particle")) { name = n };
            m.SetTexture("_Tex", tex); m.SetFloat("_Add", 1); m.SetFloat("_Boost", 1.6f); m.SetFloat("_Cull", 0);
            r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            r.enabled = false;
            return r;
        }

        /// A thin soft ring, for the float marker.
        static Texture2D RingTex()
        {
            if (ringTex) return ringTex;
            const int n = 64; ringTex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                float a = Mathf.Clamp01(1 - Mathf.Abs(d - .86f) / .08f); a = a * a * (3 - 2 * a);
                px[y * n + x] = new Color(1, 1, 1, a);
            }
            ringTex.SetPixels(px); ringTex.Apply(); return ringTex;
        }

        /// Where Wick will land: a spot of lantern light that widens and fades the higher he is, a faint contact glow
        /// when he's standing, and a ring round it while he floats. Hidden over the sea and when nothing is below.
        void UpdateMarker(float dt)
        {
            Vector3 p = transform.position;
            if ((p - lastPos).sqrMagnitude > 25) pendF = pendH = 0;   // warped: that airtime didn't end anywhere
            lastPos = p;
            bool air = !w.grounded && !w.clambering;
            bool hit = false; Vector3 at = p, n = Vector3.up;
            // in the air, follow his arc (as he's moving now, with no more input) to where it meets junk: over a gap
            // there's nothing straight below, which was most airborne frames
            int arc = Marker && air ? Arc(p, out at, out n) : 0;
            if (arc > 0) hit = at.y > Zones.SeaY + 1;
            // otherwise (standing, or an arc that meets nothing, say before a puff or a float) straight down like a shadow,
            // from half a metre up so the sphere doesn't start inside a steep slope he's standing on
            else if (Marker && Physics.SphereCast(p + Vector3.up * .5f, .2f, Vector3.down, out var m, 80, Wick.Mask, QueryTriggerInteraction.Ignore))
            {
                at = m.point; n = m.normal;
                // a sphere meets edges at a slant: use the real surface under his feet when there is one
                if (Physics.Raycast(new Vector3(p.x, m.point.y + .3f, p.z), Vector3.down, out var r, .6f, Wick.Mask, QueryTriggerInteraction.Ignore) && r.normal.y > .3f) { at = r.point; n = r.normal; }
                if (n.y < .5f) n = Vector3.up;
                hit = at.y > Zones.SeaY + 1;
            }
            // how often the marker had something to show, for the bot report
            if (Marker && !w.frozen)
            {
                if (air) { pendF++; AllAirFrames++; if (hit) { pendH++; AllAirHits++; } }
                else { AirFrames += pendF; AirHits += pendH; pendF = pendH = 0; }
            }
            float k = Mathf.Clamp01((p.y - at.y) / 20f);
            if (hit) { markAt = at; markN = n; markSize = air ? Mathf.Lerp(.55f, .9f, k) : .55f; }   // with nothing below, fade out where it was
            markA = Ext.Damp(markA, !hit ? 0 : air ? Mathf.Lerp(.55f, .2f, k) : .35f, 25, dt);
            ringA = Ext.Damp(ringA, hit && w.floating ? .45f : 0, 12, dt);
            Color lc = lamp ? lamp.color : new Color(1, .62f, .3f);
            Place(markR, markMesh, markCols, markA, lc, markAt + markN * .02f, markN, markSize);
            Place(ringR, ringMesh, ringCols, ringA, lc, markAt + markN * .025f, markN, markSize * 1.5f);
        }

        /// Where the arc Wick is on now first meets something: steps his fall (gravity, the float's slow fall, terminal
        /// speed) for up to 3 s and sphere-casts each step. A wall in the way drops straight down from where he'd hit it.
        /// 1: lands at 'at'; -1: falls into the sea; 0: still falling after 3 s.
        int Arc(Vector3 p, out Vector3 at, out Vector3 n)
        {
            at = p; n = Vector3.up;
            var f = Feel.Now; float g = w.Gravity;
            Vector3 pos = p + Vector3.up * .25f, v = w.vel;
            for (float t = 0; t < 3; )
            {
                float st = t < 1 ? .05f : .1f; t += st;
                if (w.floating) v.y = Mathf.Max(v.y - g * .25f * st, -f.FloatFall); else v.y = Mathf.Max(v.y - g * st, -f.Terminal);
                Vector3 step = v * st; float len = step.magnitude;
                if (len > 1e-4f && Physics.SphereCast(pos, .2f, step / len, out var h, len, Wick.Mask, QueryTriggerInteraction.Ignore) && h.collider != w.cc)
                {
                    if (h.normal.y > .5f) { at = h.point; n = h.normal; return 1; }
                    Vector3 o = h.point + h.normal * .3f + Vector3.up * .2f;
                    if (Physics.SphereCast(o, .2f, Vector3.down, out var d, 80, Wick.Mask, QueryTriggerInteraction.Ignore)) { at = d.point; n = d.normal.y > .5f ? d.normal : Vector3.up; return 1; }
                    return -1;
                }
                pos += step;
                if (pos.y < Zones.SeaY) return -1;
            }
            return 0;
        }

        static void Place(MeshRenderer r, Mesh mesh, Color[] cols, float a, Color c, Vector3 at, Vector3 n, float size)
        {
            r.enabled = a > .005f;
            if (!r.enabled) return;
            var t = r.transform;
            t.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, n)); t.localScale = new Vector3(size, 1, size);
            c.a = a; for (int i = 0; i < 4; i++) cols[i] = c;
            mesh.colors = cols;
        }

        /// For render-cost tests: show or hide the marker this frame without waiting for LateUpdate.
        public void ShowMarker(bool on) { if (markR) { markR.enabled = on; ringR.enabled = on; } }

        void Step()
        {
            var surf = w.groundPiece ? w.groundPiece.surface.kind : Surf.Stone;
            string n = surf switch { Surf.Wood => "step_wood", Surf.Metal => "step_metal", Surf.Soft => "step_soft", Surf.Porcelain => "step_porcelain", Surf.Ice or Surf.Glass => "step_ice", _ => "step_stone" };
            // feet alternate a little left and right (a 3D source ignores panStereo, so the sound moves instead), and land
            // harder the faster he runs
            Vector3 side = CameraRig.I ? CameraRig.I.transform.right.Flat().normalized : transform.right;
            Sfx.Play(n, transform.position + side * (leftFoot ? .25f : -.25f), .45f * Mathf.Lerp(.55f, 1.1f, Mathf.Clamp01(w.vel.Flat().magnitude / Wick.Run)), .1f);
            StepFx(surf);
        }
    }
}
