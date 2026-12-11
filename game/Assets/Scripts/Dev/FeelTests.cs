using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace MW
{
    /// Checks that jumps do what the player meant, with real physics on test boxes built far from the spire at y=500 and
    /// driven through In.Bot: a press just before landing jumps instead of wasting the puff, a press during a clamber
    /// jumps off the top, a low lip gets hopped, and a held ground jump doesn't float until it has been falling a while.
    /// Each case logs "MW FEEL ok|FAIL <case>". Run it with tools/feel.sh, which also reports the landing marker's numbers.
    [DefaultExecutionOrder(-200)]
    public class FeelTests : MonoBehaviour
    {
        public static string Out; public static bool Running;
        readonly StringBuilder log = new StringBuilder();
        int passed, failed;
        Wick w; Transform root; Vector3 o;
        int jumpFrame, landFrame, puffs; float jumpVy;
        const float Dt = 1 / 60f;

        IEnumerator Start()
        {
            var g = Game.I; w = g ? g.wick : null;
            if (!w || Bot.Running || g.state == Game.State.Loading || g.state == Game.State.Ending) { Report("setup", false, "no Wick, still loading, in the ending, or the bot is running"); Finish(); yield break; }
            Running = true;
            float oldCapture = Time.captureDeltaTime; bool oldTesting = g.testing; var oldFeel = Feel.Now;
            g.testing = true;   // no autosave of where the tests put Wick
            if (g.state == Game.State.Paused) g.Pause(false);
            if (g.state != Game.State.Play) g.Begin(false);
            Vector3 home = w.transform.position; float homeYaw = w.yaw;   // after Begin, which may have moved him to the save
            string save = JsonUtility.ToJson(Save.Data);   // put back afterwards: the tests climb to y=500 and play for a while
            In.Bot = true; Time.captureDeltaTime = Dt; Feel.Now = Feel.Default;
            w.Jumped += OnJump; w.Puffed += OnPuff; w.Landed += OnLand;
            Build();
            yield return null;

            // (a) drop from 3 m and press jump shortly before touching down
            int fall = -1;
            yield return Drop(-1, v => fall = v);
            if (fall <= 0) Report("drop-calibrate", false, "never landed");
            else
            {
                foreach (int ms in new[] { 120, 80, 40 }) yield return Drop(ms, null, fall);
                yield return Drop(250, null, fall);   // far from the ground it's still a puff
            }
            // (b) press jump at 70% of a clamber up a 1.6 m ledge
            yield return ClamberJump();
            // (c) walk into low lips; and in the air, move into one (or only steer back towards one)
            yield return Lip(.35f, new Vector3(6, 0, 0));
            yield return Lip(.42f, new Vector3(-6, 0, 0));
            yield return AirLip(true);
            yield return AirLip(false);
            // (d) a ground jump held throughout doesn't float until 0.15 s into the descent; a fresh press floats at once
            yield return HeldJump();
            yield return FreshPress();

            w.Jumped -= OnJump; w.Puffed -= OnPuff; w.Landed -= OnLand;
            Destroy(root.gameObject); Physics.SyncTransforms();
            In.Move = Vector2.zero; In.Jump = In.JumpDown = false;
            w.Teleport(home + Vector3.up * .05f, homeYaw); g.rig.Snap(w.yaw);
            Feel.Now = oldFeel; Time.captureDeltaTime = oldCapture; g.testing = oldTesting; In.Bot = false;
            JsonUtility.FromJsonOverwrite(save, Save.Data);
            string sum = $"MW FEEL done: {passed}/{passed + failed} passed";
            Debug.Log(sum); log.Insert(0, sum + "\n");
            Finish();
        }

        void Finish()
        {
            Running = false;
            if (!string.IsNullOrEmpty(Out)) File.WriteAllText(Out, log.ToString());
            Destroy(this);
        }

        void OnJump() { jumpFrame = Time.frameCount; jumpVy = w.vel.y; }
        void OnPuff() => puffs++;
        void OnLand(float h, Vector3 at) => landFrame = Time.frameCount;
        void ClearMarks() { jumpFrame = landFrame = -1; puffs = 0; jumpVy = 0; }

        void Report(string name, bool ok, string detail)
        {
            if (ok) passed++; else failed++;
            string line = $"MW FEEL {(ok ? "ok" : "FAIL")} {name}  {detail}";
            Debug.Log(line); log.AppendLine(line);
        }

        /// A floor with a 1.6 m ledge and two low lips on it, somewhere empty at y=500.
        void Build()
        {
            o = new Vector3(700, 500, 700);
            for (int i = 0; i < 10 && Physics.CheckBox(o + Vector3.up * 4, new Vector3(15, 10, 15), Quaternion.identity, Wick.Mask, QueryTriggerInteraction.Ignore); i++) o += new Vector3(160, 0, 0);
            root = new GameObject("FeelTests").transform;
            Box("Floor", new Vector3(0, -.5f, 0), new Vector3(24, 1, 24), new Color(.5f, .5f, .55f));
            Box("Ledge", new Vector3(0, .8f, 6), new Vector3(4, 1.6f, 3), new Color(.6f, .45f, .3f));   // face at z=4.5
            Box("Lip35", new Vector3(6, .175f, 3), new Vector3(3, .35f, 2), new Color(.3f, .5f, .6f));  // face at z=2
            Box("Lip42", new Vector3(-6, .21f, 3), new Vector3(3, .42f, 2), new Color(.3f, .6f, .5f));
            Box("AirLip", new Vector3(0, 2.85f, -7), new Vector3(3, .9f, 2), new Color(.6f, .5f, .3f));   // top at 3.3, face at z=-8
            Physics.SyncTransforms();
        }

        void Box(string n, Vector3 c, Vector3 size, Color col)
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube); b.name = n;
            b.transform.SetParent(root, false); b.transform.position = o + c; b.transform.localScale = size;
            b.GetComponent<Renderer>().sharedMaterial = Kit.StandIn(col);
        }

        void Set(Vector2 move, bool jump, bool down) { In.Move = move; In.Jump = jump; In.JumpDown = down; }

        IEnumerator Settle(int frames) { Set(Vector2.zero, false, false); for (int i = 0; i < frames; i++) yield return null; }

        /// Drop from 3 m. With ms < 0, just measure how many frames the fall takes. Otherwise tap jump `ms` before the
        /// landing frame and expect a full jump right after landing, with the puff still in hand (or a puff, if it's far).
        IEnumerator Drop(int ms, System.Action<int> calibrated, int fall = 0)
        {
            w.heat = Wick.HeatMax;
            w.Teleport(o + new Vector3(-6, 3, -6), 0); ClearMarks(); Set(Vector2.zero, false, false);
            int f0 = Time.frameCount, n = Mathf.RoundToInt(ms / (Dt * 1000)), pressAt = f0 + fall - n, held = 0;
            for (int i = 0; i < 150; i++)
            {
                int next = Time.frameCount + 1;   // the frame Wick reads what we set now
                bool down = ms >= 0 && next == pressAt; if (down) held = 6;
                Set(Vector2.zero, held > 0, down); held--;
                yield return null;
                if (landFrame > 0 && ms < 0) { calibrated?.Invoke(landFrame - f0); yield return Settle(10); yield break; }
                if (landFrame > 0 && Time.frameCount >= landFrame + 4) break;
            }
            Set(Vector2.zero, false, false);
            if (ms < 0) yield break;   // calibration that never landed: the caller reports it
            string label = $"land-jump-{ms}ms";
            if (ms >= 200)
                Report($"puff-{ms}ms", puffs == 1, $"puffs {puffs}");
            else
            {
                bool ok = jumpFrame >= landFrame && landFrame > 0 && jumpFrame - landFrame <= 2 && jumpVy >= w.JumpV - .1f && puffs == 0 && w.puffReady;
                Report(label, ok, $"landed f{landFrame - f0} jumped f{jumpFrame - f0} vy {jumpVy:0.00} (JumpV {w.JumpV:0.0}) puffs {puffs} puffReady {w.puffReady}");
            }
            yield return WaitGrounded(2);
        }

        IEnumerator WaitGrounded(float secs)
        {
            Set(Vector2.zero, false, false);
            for (float t = 0; t < secs && !(w.grounded && w.groundTime > .1f); t += Dt) yield return null;
        }

        /// Fall against the 1.6 m ledge so Wick clambers it, tap jump at 70% of the way up, and expect a jump off the top.
        IEnumerator ClamberJump()
        {
            w.heat = Wick.HeatMax;
            w.Teleport(o + new Vector3(0, .4f, 4.05f), 0); ClearMarks();
            Vector2 fwd = new Vector2(0, 1);
            bool started = false, pressed = false; int endFrame = -1, startFrame = -1, held = 0; float rise = 0;
            for (int i = 0; i < 120 && endFrame < 0; i++)
            {
                bool down = false;
                if (started && !pressed && w.ClamberProgress >= .7f) { down = pressed = true; held = 6; }
                Set(fwd, held > 0, down); held--;
                yield return null;
                if (w.clambering && !started) { started = true; startFrame = Time.frameCount; rise = o.y + 1.6f - w.transform.position.y; }
                else if (started && !w.clambering) endFrame = Time.frameCount;
            }
            for (int i = 0; i < 3; i++) { Set(fwd, false, false); yield return null; }
            bool ok = started && endFrame > 0 && jumpFrame >= endFrame && jumpFrame - endFrame <= 2 && Mathf.Abs(jumpVy - w.JumpV) < .2f && !w.grounded;
            Report("clamber-jump", ok, started ? $"clamber {endFrame - startFrame} frames from {rise:0.00} m below the top, jumped {(jumpFrame > 0 ? (jumpFrame - endFrame) + " frames after" : "never")}, vy {jumpVy:0.00}, airborne {!w.grounded}" : "never clambered");
            yield return WaitGrounded(2);
        }

        /// Walk into a low lip from a standstill just in front of it and expect to be standing on top within half a second.
        IEnumerator Lip(float height, Vector3 at)
        {
            w.Teleport(o + at + new Vector3(0, .06f, 2 - .27f - .2f), 0); ClearMarks();
            yield return Settle(10);
            float t = 0, top = o.y + height; bool ok = false, mantled = false;
            for (; t < 1f; t += Dt)
            {
                Set(new Vector2(0, 1), false, false);
                yield return null;
                mantled |= w.clambering;
                if (w.grounded && w.transform.position.y >= top - .03f && w.transform.position.z > o.z + at.z + 2.05f) { ok = true; break; }
            }
            Set(Vector2.zero, false, false);
            Report($"lip-{height * 100:0}cm", ok && t <= .5f, ok ? $"on top after {t:0.00}s ({(mantled ? "hopped up" : "stepped")})" : "never got on top");
            yield return WaitGrounded(1);
        }

        /// Falling beside a lip 0.28 m above the feet, pushing towards it: moving into it hops up; only steering back
        /// towards it while still drifting away (braking after sailing past) doesn't. Both are judged in the first 0.08 s,
        /// before the fall makes it a ledge (rise over .45 m) and the ordinary clamber may take it.
        IEnumerator AirLip(bool into)
        {
            Vector3 face = o + new Vector3(0, 3.02f, -8);
            w.Teleport(face + new Vector3(0, 0, -.27f - (into ? .25f : .02f)), 0); ClearMarks();
            w.vel = new Vector3(0, 0, into ? 3 : -2);
            float t = 0, hopAt = -1; bool ok = false;
            for (; t < .5f; t += Dt)
            {
                Set(new Vector2(0, 1), false, false);
                yield return null;
                if (hopAt < 0 && w.clambering) hopAt = t;
                if (!into && t >= .08f) break;
                if (into && w.grounded && w.transform.position.y > face.y + .25f) { ok = true; break; }
            }
            Set(Vector2.zero, false, false);
            if (into) Report("lip-air", ok && hopAt >= 0 && hopAt <= .08f, ok ? $"on top after {t:0.00}s (hop-up began at {hopAt:0.00}s)" : "never got on top");
            else Report("lip-air-steer-back", hopAt < 0, hopAt < 0 ? "no hop-up" : $"hopped up at {hopAt:0.00}s while drifting away");
            yield return WaitGrounded(2);
        }

        /// Jump from the floor and keep holding: no float until 0.15 s into the descent, but it should float after that.
        IEnumerator HeldJump()
        {
            w.heat = Wick.HeatMax;
            w.Teleport(o + new Vector3(-6, .06f, -6), 0); ClearMarks();
            yield return Settle(12);
            int descent = -1, floatAt = -1;
            for (int i = 0; i < 150; i++)
            {
                Set(Vector2.zero, true, i == 0);
                yield return null;
                if (jumpFrame < 0) continue;
                if (descent < 0 && w.vel.y < 0 && !w.grounded) descent = Time.frameCount;
                if (floatAt < 0 && w.floating) floatAt = Time.frameCount;
                if (landFrame > jumpFrame) break;
            }
            Set(Vector2.zero, false, false);
            float after = floatAt > 0 && descent > 0 ? (floatAt - descent) * Dt : -1;
            bool ok = jumpFrame > 0 && floatAt > 0 && after >= Feel.Now.FloatHeldDelay - Dt * .5f;
            Report("held-jump-float", ok, jumpFrame < 0 ? "never jumped" : floatAt < 0 ? "never floated" : $"floated {after:0.000}s into the descent");
            yield return WaitGrounded(2);
        }

        /// Tap jump, then press again on the way down with the puff spent: the float starts as soon as it always has.
        IEnumerator FreshPress()
        {
            w.heat = Wick.HeatMax;
            w.Teleport(o + new Vector3(-6, .06f, -6), 0); ClearMarks();
            yield return Settle(12);
            int press = -1, floatAt = -1;
            for (int i = 0; i < 150; i++)
            {
                bool down = i == 0, hold = i < 4;
                if (press < 0 && jumpFrame > 0 && w.vel.y < 0 && !w.grounded) { w.puffReady = false; down = true; press = Time.frameCount + 1; }
                if (press > 0) hold = true;
                Set(Vector2.zero, hold, down);
                yield return null;
                if (press > 0 && floatAt < 0 && w.floating) floatAt = Time.frameCount;
                if (jumpFrame > 0 && landFrame > jumpFrame) break;
            }
            Set(Vector2.zero, false, false);
            float after = floatAt > 0 ? (floatAt - press) * Dt : -1;
            bool ok = floatAt > 0 && after <= Feel.Now.FloatPressGap + 2 * Dt;
            Report("fresh-press-float", ok, floatAt < 0 ? "never floated" : $"floated {after:0.000}s after the press");
            yield return WaitGrounded(2);
        }

        // ---- the landing marker's numbers, for after a bot run ----

        public static void ResetMarkerStats() { WickRig.AirFrames = WickRig.AirHits = WickRig.AllAirFrames = WickRig.AllAirHits = 0; }

        public static string MarkerStats()
        {
            float a = WickRig.AirFrames > 0 ? 100f * WickRig.AirHits / WickRig.AirFrames : 0, b = WickRig.AllAirFrames > 0 ? 100f * WickRig.AllAirHits / WickRig.AllAirFrames : 0;
            return $"MW FEEL marker: {a:0.0}% of airborne frames had a marker in airtimes that ended on something ({WickRig.AirHits}/{WickRig.AirFrames}); " +
                   $"{b:0.0}% over every airtime, sea falls included ({WickRig.AllAirHits}/{WickRig.AllAirFrames}); Wick unwedged {Wick.Unwedged} times";
        }

        /// What the marker costs: render time with it shown and hidden (best of a few), and its two casts a frame.
        public static string MarkerCost(int rounds = 6)
        {
            var rig = FindAnyObjectByType<WickRig>(); var wick = Wick.I;
            if (!rig || !wick || !Camera.main) return "MW FEEL marker cost: no Wick or camera";
            double on = double.MaxValue, off = double.MaxValue;
            for (int i = 0; i < rounds; i++)
            {
                rig.ShowMarker(false); off = System.Math.Min(off, RenderMs(8));
                rig.ShowMarker(true); on = System.Math.Min(on, RenderMs(8));
            }
            Vector3 p = wick.transform.position;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < 1000; i++)
            {
                Physics.SphereCast(p + Vector3.up * .5f, .2f, Vector3.down, out var m, 80, Wick.Mask, QueryTriggerInteraction.Ignore);
                Physics.Raycast(p + Vector3.up * .3f, Vector3.down, out var r, .6f, Wick.Mask, QueryTriggerInteraction.Ignore);
            }
            double casts = sw.Elapsed.TotalMilliseconds / 1000;
            return $"MW FEEL marker cost: render {on - off:+0.000;-0.000} ms ({on:0.000} with, {off:0.000} without), casts {casts:0.0000} ms/frame; Perf: {Perf.Measure()}";
        }

        /// The same measure as Perf.Measure, with more decimals.
        static double RenderMs(int n)
        {
            var cam = Camera.main; var rt = new RenderTexture(1920, 1080, 24); var tex = new Texture2D(8, 8, TextureFormat.RGB24, false);
            var old = cam.targetTexture; cam.targetTexture = rt;
            cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 8, 8), 0, 0); tex.Apply();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < n; i++) { cam.Render(); tex.ReadPixels(new Rect(0, 0, 8, 8), 0, 0); tex.Apply(); }
            double ms = sw.Elapsed.TotalMilliseconds / n;
            cam.targetTexture = old; RenderTexture.active = null; rt.Release(); Destroy(rt); Destroy(tex);
            return ms;
        }
    }
}
