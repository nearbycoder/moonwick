using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    /// The life in Wick, layered over the base poses in WickRig: he bends his knees when he lands and crouches as he jumps,
    /// blinks, windmills his arms at a ledge, fidgets when left alone, his flame reddens (with a blue heart) as heat runs
    /// out, and his feet and lantern throw off dust, sparks, glints, hot-air rings and embers.
    public partial class WickRig
    {
        public static bool Hold;              // Dev/Poses: stop the overlay's clocks so a pose holds still to be measured
        public string pose = "idle";          // what he is doing now, for Poses and tests
        public static double LifeTicks; public static int LifeFrames;   // the overlay's own cost, for the perf check

        float landK, landAge = 9, takeAge = 9, blinkIn = 3, blinkAge = 9, teeter, fidgetIn, fidgetAge, emberIn, streakAcc, heldPuff = 9;
        bool blinkTwice, edgeAhead, leftFoot; int fidget = -1, fidgets;
        Transform eyeL, eyeR, core; Vector3 bodyRest; Renderer flameR; MaterialPropertyBlock mpb; Material haloMat;
        Color flameCol, flameEmis; float thigh = .13f, shin = .13f;
        static readonly Color LampWarm = new Color(1, .62f, .3f), LampLow = new Color(1, .3f, .12f);
        static readonly string[] FidgetNames = { "fidget_key", "fidget_tap", "fidget_moon" };
        const float FidgetLen = 2.6f;

        void LifeStart()
        {
            P.TryGetValue("EyeL", out eyeL); P.TryGetValue("EyeR", out eyeR);
            if (P.TryGetValue("Body", out var b)) bodyRest = b.localPosition;
            if (P.TryGetValue("LegL_U", out var lu) && P.TryGetValue("LegL_L", out var ll))
            {
                thigh = Vector3.Distance(lu.position, ll.position);
                if (P.TryGetValue("FootL", out var fl)) shin = Vector3.Distance(ll.position, fl.position);
            }
            if (flame)
            {
                flameR = flame.GetComponentInChildren<Renderer>();
                if (flameR) { flameCol = flameR.sharedMaterial.GetColor("_Color"); flameEmis = flameR.sharedMaterial.GetColor("_Emission"); mpb = new MaterialPropertyBlock(); }
                // the blue heart of a flame that is running out of air
                var c = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(c.GetComponent<Collider>()); c.name = "Core";
                core = c.transform; core.SetParent(flame, false); core.localPosition = Vector3.up * .03f; core.localScale = Vector3.zero;
                var r = c.GetComponent<Renderer>(); r.sharedMaterial = new Material(Shader.Find("MW/Glow")) { color = new Color(.25f, .55f, 2.6f) };
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; c.SetActive(false);
            }
            haloMat = halo ? halo.sharedMaterial : null;
            w.Jumped += () => takeAge = 0;
            w.Landed += (fall, at) =>
            {
                if (!w.grounded) return;   // a bounce, not a landing
                landAge = 0; landK = Mathf.Clamp01(Mathf.Clamp(w.landSpeed / 30f, .05f, .35f) / .3f);
            };
            w.Puffed += () => { WickFx.Tally("puff"); WickFx.Ring(transform.position + Vector3.up * .12f); };
        }

        static float Smooth01(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }
        void Add(string n, float x, float y = 0, float z = 0) { if (P.TryGetValue(n, out var t)) t.localRotation *= Quaternion.Euler(x, y, z); }
        void Blend(string n, float k, float x, float y = 0, float z = 0) { if (k > 0 && P.TryGetValue(n, out var t)) t.localRotation = Quaternion.Slerp(t.localRotation, Quaternion.Euler(x, y, z), k); }

        void Life(float dt, float t, float sp)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            float ld = Hold ? 0 : dt;
            landAge += ld; takeAge += ld;
            if (Hold) puffT = heldPuff;
            float sL = Side("ArmL_U"), sR = Side("ArmR_U");

            // landing: knees bend, hips drop and the body tips forward, then he stands back up over a quarter second
            float kl = w.grounded && !w.sliding && landAge < .25f ? landK * (1 - Smooth01((landAge - .06f) / .19f)) : 0;
            float drop = 0;
            if (kl > 0)
            {
                Add("LegL_U", -30 * kl); Add("LegR_U", -30 * kl); Add("LegL_L", 55 * kl); Add("LegR_L", 55 * kl); Add("Body", 8 * kl);
                // keep the boots on the ground: the hips come down by as much as the bent legs come up
                float au = 22 * kl * Mathf.Deg2Rad, al = 33 * kl * Mathf.Deg2Rad;
                drop = thigh * (1 - Mathf.Cos(au)) + shin * (1 - Mathf.Cos(al));
            }
            if (P.TryGetValue("Body", out var body)) body.localPosition = bodyRest + Vector3.down * drop;

            // take-off: a crouch for 0.06 s as he leaves, blended out over 0.15 s
            float kc = takeAge < .21f ? (takeAge < .06f ? 1 : 1 - Smooth01((takeAge - .06f) / .15f)) : 0;
            if (kc > 0 && !w.grounded && !w.clambering)
            {
                Blend("LegL_U", kc, -40); Blend("LegR_U", kc, -40); Blend("LegL_L", kc, 70); Blend("LegR_L", kc, 70);
                Blend("Body", kc, 12); Blend("Head", kc, -6);
                Blend("ArmL_U", kc, 35, 0, sL * 14); Blend("ArmR_U", kc, 35, 0, sR * 14);
            }
            else kc = 0;

            // teetering: standing still with nothing under the toes, he windmills his arms
            bool still = w.grounded && !w.sliding && !w.clambering && sp < .05f && w.idle > .5f;
            if (!still) edgeAhead = false;
            else if (Hold || (Time.frameCount & 3) == 0)
            {
                Vector3 fwd = Quaternion.Euler(0, w.yaw, 0) * Vector3.forward;
                edgeAhead = !Physics.Raycast(transform.position + fwd * .35f + Vector3.up * .3f, Vector3.down, 1.5f, Wick.Mask, QueryTriggerInteraction.Ignore);
            }
            teeter = Ext.Damp(teeter, still && edgeAhead ? 1 : 0, 6, dt);
            if (teeter > .01f)
            {
                float wm = t * 700;
                Blend("ArmL_U", teeter, -wm, 0, sL * 28); Blend("ArmR_U", teeter, -wm - 180, 0, sR * 28);
                Blend("ArmL_L", teeter, -12); Blend("ArmR_L", teeter, -12);
                Blend("Body", teeter, -6 + Mathf.Sin(t * 7) * 6, 0, Mathf.Sin(t * 3.5f) * 5);
                Blend("Head", teeter, 15);
            }

            // fidgets, once he has been left alone for six seconds: wind his key, tap his lantern, look up at the moon
            bool calm = still && teeter < .1f && w.idle > 6;
            if (!calm) { fidget = -1; fidgetIn = 0; }
            else if (fidget < 0) { fidgetIn -= ld; if (fidgetIn <= 0) { fidget = fidgets++ % 3; fidgetAge = 0; } }
            float kf = 0;
            if (fidget >= 0)
            {
                fidgetAge += ld;
                if (fidgetAge > FidgetLen && !Hold) { fidget = -1; fidgetIn = Random.Range(3f, 6f); }
                else kf = Smooth01(fidgetAge / .35f) * Smooth01((FidgetLen - fidgetAge) / .35f);
                if (Hold) kf = 1;
            }
            if (kf > 0)
            {
                if (fidget == 0)
                {
                    // reach round behind and turn the key
                    float crank = Mathf.Sin(t * 10);
                    Blend("ArmR_U", kf, 70, 0, -sR * 12); Blend("ArmR_L", kf, -70 + crank * 12); Blend("HandR", kf, 0, crank * 50, 0);
                    Blend("Head", kf, 6, sR * 38, 0);
                    if (P.TryGetValue("Key", out var key)) key.localRotation *= Quaternion.Euler(0, 0, 700 * kf * dt);
                }
                else if (fidget == 1)
                {
                    // tap tap on the lantern glass
                    float tap = Mathf.Pow(Mathf.Abs(Mathf.Sin(t * 7)), 4);
                    Blend("ArmL_U", kf, -150, 0, -sL * 12); Blend("ArmL_L", kf, -55 - tap * 30);
                    Blend("Head", kf, 3, 0, -sL * 9);
                }
                else
                {
                    // up at the moon, the reason for all this
                    var moon = Course.I ? Course.I.moonCentre : transform.position + new Vector3(0, 1400, 0);
                    Vector3 d = visual.InverseTransformDirection(moon - (transform.position + Vector3.up * .8f));
                    float yaw = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -70, 70);
                    float pitch = -Mathf.Clamp(Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, 0, 40);
                    Blend("Head", kf, pitch, yaw, 0); Blend("Body", kf, -4, yaw * .15f, 0);
                }
            }

            // blinks every 2.5-6 s, sometimes twice; a squint while falling hard
            blinkIn -= ld;
            if (blinkIn <= 0) { blinkAge = 0; blinkTwice = Random.value < .2f; blinkIn = Random.Range(2.5f, 6f); }
            blinkAge += ld;
            float eye = blinkAge < .12f || blinkTwice && blinkAge > .2f && blinkAge < .32f ? .1f : 1;
            if (fallFlail > .5f) eye = Mathf.Min(eye, .45f);
            if (eyeL) eyeL.localScale = new Vector3(1, eye, 1);
            if (eyeR) eyeR.localScale = new Vector3(1, eye, 1);

            // the flame reddens below 30% heat, with a blue heart
            float low = Smooth01((.3f - w.heat / Wick.HeatMax) / .2f);   // starts at 30% heat, fully red by 10%
            lamp.color = Color.Lerp(LampWarm, LampLow, low);
            if (haloMat) haloMat.color = Color.Lerp(new Color(1.1f, .55f, .2f), new Color(1.1f, .2f, .07f), low);
            if (flameR && mpb != null)
            {
                mpb.SetColor("_Color", Color.Lerp(flameCol, new Color(1, .22f, .08f), low));
                mpb.SetColor("_Emission", Color.Lerp(flameEmis, new Color(1, .1f, .02f) * 2.6f, low));
                flameR.SetPropertyBlock(mpb);
            }
            if (core)
            {
                bool on = low > .01f; if (core.gameObject.activeSelf != on) core.gameObject.SetActive(on);
                core.localScale = Vector3.one * (.065f * low);
            }

            // embers trail from the lantern while he floats; air rushes past the camera in a long fall
            emberIn -= dt;
            if (!w.frozen && w.floating && emberIn <= 0) { WickFx.Ember(lamp.transform.position, w.vel); emberIn = Random.Range(.04f, .08f); }
            if (!w.frozen && fallFlail > .5f && CameraRig.I)   // not frozen: at the title he can be held mid-fall
            {
                streakAcc += dt * 80 * fallFlail;
                for (; streakAcc >= 1; streakAcc--) WickFx.Streak(CameraRig.I.transform);
            }
            else streakAcc = 0;

            pose = w.clambering ? "clamber" : w.sliding ? "slide" :
                   w.grounded ? (kl > .5f ? "land" : teeter > .5f ? "teeter" : fidget >= 0 ? FidgetNames[fidget] : sp > .2f ? "run" : eye < .2f ? "blink" : "idle") :
                   kc > .5f ? "crouch" : w.floating ? "float" : fallFlail > .5f ? "flail" : puffT < .25f ? "puff" : "jump";
            LifeTicks += System.Diagnostics.Stopwatch.GetTimestamp() - t0; LifeFrames++;
        }

        /// A footfall: a little dust the colour of what he's on, sparks off metal, glints off ice and glass.
        void StepFx(Surf surf)
        {
            leftFoot = !leftFoot;
            Vector3 at = P.TryGetValue(leftFoot ? "FootL" : "FootR", out var f) ? f.position : transform.position;
            at.y = transform.position.y + .03f;
            var c = DustColour(surf); c.a *= .5f;
            WickFx.Dust(at, c);
            if (surf == Surf.Metal) WickFx.Sparks(at);
            else if (surf is Surf.Ice or Surf.Glass) WickFx.Glints(at);
        }

        /// Dev/Poses: put Wick in one state and hold it there.
        public void Force(string s)
        {
            Hold = true;
            w.frozen = true; w.vel = Vector3.zero; w.grounded = true; w.floating = w.sliding = w.clambering = false;
            w.idle = 0; w.airTime = 0; w.heat = Wick.HeatMax;
            fallFlail = 0; heldPuff = 9; landT = 9; landAge = 9; takeAge = 9; blinkAge = 9; blinkIn = 99; teeter = 0; fidget = -1; fidgetIn = 99;
            Vector3 fwd = Quaternion.Euler(0, w.yaw, 0) * Vector3.forward;
            switch (s)
            {
                case "run": w.vel = fwd * Wick.Run; break;
                case "crouch": w.grounded = false; w.vel = Vector3.up * 10; takeAge = 0; break;
                case "jump": w.grounded = false; w.vel = Vector3.up * 6; w.airTime = .2f; break;
                case "puff": w.grounded = false; w.vel = Vector3.up * 7; w.airTime = .4f; heldPuff = .12f; break;
                case "float": w.grounded = false; w.floating = true; w.vel = Vector3.down * 3; w.airTime = 1; w.heat = .06f; break;
                case "flail": w.grounded = false; w.vel = Vector3.down * 25; w.airTime = 1; fallFlail = 1; break;
                case "land": landAge = 0; landK = 1; break;
                case "clamber": w.clambering = true; break;
                case "teeter": w.idle = 2; break;
                case "slide": w.sliding = true; break;
                case "blink": blinkAge = 0; blinkTwice = false; break;
                case "fidget_key": case "fidget_tap": case "fidget_moon": w.idle = 7; fidget = System.Array.IndexOf(FidgetNames, s); fidgetAge = 1; break;
            }
        }
        public void Release() { Hold = false; w.frozen = false; blinkIn = 3; fidgetIn = 0; }
    }

    /// Wick's own particles (counted, so tests can check they fire).
    public static class WickFx
    {
        public static readonly Dictionary<string, int> Count = new Dictionary<string, int>();
        static ParticleSystem ring, spark, glint, ember, streak;
        public static void Tally(string k) => Count[k] = Count.GetValueOrDefault(k) + 1;

        static ParticleSystem Make(string name, Material mat, float life0, float life1, float size0, float size1, float gravity, AnimationCurve size = null, float alpha0 = 1)
        {
            var g = new GameObject(name); Object.DontDestroyOnLoad(g);
            var ps = g.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main; m.playOnAwake = false; m.loop = false; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = 1500;
            m.startLifetime = new ParticleSystem.MinMaxCurve(life0, life1); m.startSize = new ParticleSystem.MinMaxCurve(size0, size1); m.gravityModifier = gravity; m.startSpeed = 0;
            var em = ps.emission; em.rateOverTime = 0;
            var sh = ps.shape; sh.enabled = false;
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(alpha0, 0), new GradientAlphaKey(0, 1) }); col.color = gr;
            if (size != null) { var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, size); }
            var r = g.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }
        static void Emit(ParticleSystem ps, Vector3 at, Vector3 v, Color c, float size = -1)
        {
            // startColor is a Color32: an HDR tint would clamp to white, so keep its hue (the additive material gives the glow)
            float m = Mathf.Max(c.r, Mathf.Max(c.g, c.b)); if (m > 1) c = new Color(c.r / m, c.g / m, c.b / m, c.a);
            var e = new ParticleSystem.EmitParams { position = at, velocity = v, startColor = c, applyShapeToPosition = false };
            if (size > 0) e.startSize = size;
            ps.Emit(e, 1);
        }

        public static void Dust(Vector3 at, Color c) { Fx.Dust(at, c, 3, .7f); Tally("dust"); }

        public static void Sparks(Vector3 at)
        {
            spark ??= Make("Fx StepSpark", Fx.Add, .12f, .3f, .02f, .05f, 1.4f);
            for (int i = 0; i < 4; i++) { var r = Random.insideUnitCircle; Emit(spark, at, new Vector3(r.x * 2.2f, Random.Range(1.2f, 3f), r.y * 2.2f), new Color(1.7f, .9f, .35f)); }
            Tally("spark");
        }

        public static void Glints(Vector3 at)
        {
            glint ??= Make("Fx Glint", Fx.Add, .25f, .5f, .05f, .13f, 0, new AnimationCurve(new Keyframe(0, 0), new Keyframe(.3f, 1), new Keyframe(1, 0)));
            for (int i = 0; i < 3; i++) { var r = Random.insideUnitCircle * .3f; Emit(glint, at + new Vector3(r.x, .03f, r.y), Vector3.up * .2f, new Color(1.2f, 1.45f, 1.9f)); }
            Tally("glint");
        }

        /// A ring of hot air pushed out under him by an Ember Puff.
        public static void Ring(Vector3 at)
        {
            ring ??= Make("Fx PuffRing", Fx.Soft, .3f, .42f, .22f, .34f, -.1f, AnimationCurve.Linear(0, 1, 1, 1.8f), .75f);
            spark ??= Make("Fx StepSpark", Fx.Add, .12f, .3f, .02f, .05f, 1.4f);
            const int n = 28;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Emit(ring, at + d * .18f, d * 2.7f + Vector3.up * .25f, new Color(1, .82f, .6f, .75f));
                if ((i & 1) == 0) Emit(spark, at + d * .2f, d * 4.2f + Vector3.up * .6f, new Color(1.6f, .75f, .3f));   // hot glints in the ring
            }
            Tally("ring");
        }

        public static void Ember(Vector3 at, Vector3 vel)
        {
            ember ??= Make("Fx WickEmber", Fx.Add, .6f, 1.2f, .025f, .055f, .35f);
            Emit(ember, at + Random.insideUnitSphere * .05f, vel * .3f + Vector3.down * 1.1f + Random.insideUnitSphere * .4f, new Color(1.8f, .7f, .25f));
            Tally("ember");
        }

        /// One streak of air rushing up past the camera.
        public static void Streak(Transform cam)
        {
            if (!streak)
            {
                streak = Make("Fx Streak", Fx.Add, .25f, .4f, .02f, .04f, 0, null, .35f);
                var r = streak.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .06f; r.lengthScale = 2; r.cameraVelocityScale = .04f;
            }
            Vector3 p = cam.position + cam.rotation * new Vector3(Random.Range(-5f, 5f), Random.Range(-4f, 3f), Random.Range(2.5f, 10f));
            Emit(streak, p, Vector3.up * 18, new Color(.75f, .85f, 1, .35f));
            Tally("streak");
        }
    }
}
