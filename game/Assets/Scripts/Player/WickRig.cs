using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    /// Puts Wick's parts on joints and animates them in code: running, idling, jumping, flailing, floating, clambering.
    /// Also his lantern light, his flame, his wind-up key, footsteps and puffs of hot air.
    [DefaultExecutionOrder(40)]
    public class WickRig : MonoBehaviour
    {
        Wick w; Transform visual;
        readonly Dictionary<string, Transform> P = new Dictionary<string, Transform>();
        Light lamp; Renderer halo; Transform flame; float phase, lastStepSign, squash, puffT = 9, landT = 9, yawVis, lean, fallFlail, blink;
        Sfx.Loop floatHiss, fallWind, slide;
        static readonly string[] Parts = { "Body", "Head", "Flame", "Key", "ArmL_U", "ArmL_L", "HandL", "ArmR_U", "ArmR_L", "HandR", "LegL_U", "LegL_L", "FootL", "LegR_U", "LegR_L", "FootR" };
        static readonly Dictionary<string, string> Parent = new Dictionary<string, string>
        {
            { "Body", null }, { "Head", "Body" }, { "Flame", "Head" }, { "Key", "Body" },
            { "ArmL_U", "Body" }, { "ArmL_L", "ArmL_U" }, { "HandL", "ArmL_L" }, { "ArmR_U", "Body" }, { "ArmR_L", "ArmR_U" }, { "HandR", "ArmR_L" },
            { "LegL_U", "Body" }, { "LegL_L", "LegL_U" }, { "FootL", "LegL_L" }, { "LegR_U", "Body" }, { "LegR_L", "LegR_U" }, { "FootR", "LegR_L" },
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
        }

        void Step()
        {
            var surf = w.groundPiece ? w.groundPiece.surface.kind : Surf.Stone;
            string n = surf switch { Surf.Wood => "step_wood", Surf.Metal => "step_metal", Surf.Soft => "step_soft", Surf.Porcelain => "step_porcelain", Surf.Ice or Surf.Glass => "step_ice", _ => "step_stone" };
            Sfx.Play(n, transform.position, .45f, .1f);
        }
    }
}
