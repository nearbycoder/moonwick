using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MW
{
    /// Checks the save contract in the running game, on a sandbox save (test_save.json) so a real climb is never touched:
    /// a save on each kind of moving junk resumes on it, a save mid-fall resumes the fall and counts it, a resume finds its
    /// place on the path, one recall can't be spent twice, broken files fall back, a changed course moves the save, a new
    /// climb can finish again, wandering back to the moon doesn't light it twice, and a broken build shows the error page.
    /// Logs 'MW SAVETEST ok|FAIL|skip <case> ...', then 'MW SAVETEST done <passed>/<run>'. Run by tools/savetest.sh.
    [DefaultExecutionOrder(-200)]
    public class SaveTest : MonoBehaviour
    {
        public static string Out;
        readonly StringBuilder log = new StringBuilder();
        int passed, run; bool migrated;
        Game g; Course c; Wick w;

        static readonly Mech[] Kinds = { Mech.Bob, Mech.Sway, Mech.Spin, Mech.Swing, Mech.Drift, Mech.Sink, Mech.Flap, Mech.Bell, Mech.Crumble, Mech.MothGlass, Mech.Slippery };

        IEnumerator Start()
        {
            g = Game.I; c = g.course; w = g.wick;
            bool wasTesting = g.testing; g.testing = true;          // no autosaves while we drive
            Save.Sandbox = true; Clean();
            In.Bot = true; In.Move = Vector2.zero; In.Jump = In.JumpDown = false;
            Time.captureDeltaTime = 1 / 60f; Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0;
            // the mechanic clock from zero, so every run meets the moving junk (and the gusts) in the same phases: it carries
            // over from whatever ran before (play sessions keep it, with domain reload off), and with it which dandelion
            // or sugar cube can be stood on when
            float keepT = World.T; World.T = 0;
            Application.logMessageReceived += Heard;
            g.Begin(true);
            { var st = Save.Data.settings; st.speed = st.heat = st.freeRecall = st.nextStop = 0; g.ApplySettings(); }   // assists change what these cases expect
            yield return Frames(5);

            yield return Step("pieces", Pieces());
            yield return Step("airborne", Airborne());
            yield return Step("resume", Resume());
            yield return Step("recall", RecallTwice());
            yield return Step("corrupt", Corrupt());
            yield return Step("fingerprint", FingerprintChange());
            yield return Step("newclimb", NewClimbAndWander());
            yield return Step("breakbuild", BreakBuild());

            string sum = $"MW SAVETEST done {passed}/{run} passed, {run - passed} failed";
            Debug.Log(sum); log.Insert(0, sum + "\n");
            // put the real climb back, at the title
            Application.logMessageReceived -= Heard;
            Clean(); Save.Sandbox = false; Save.Load();
            In.Bot = false; Time.captureDeltaTime = 0; g.testing = wasTesting; World.T = keepT;
            g.ResetSession(); Ready();
            for (int i = 0; i < c.beacons.Count; i++) c.beacons[i].SetLit(i <= Save.Data.beacon, false);
            foreach (var e in c.embers) e.gameObject.SetActive(!Save.Data.emberTaken.Contains(e.id));
            g.Spawn(); g.ToTitle();
            string path = Out ?? Args.Get("-mw-out", Path.Combine(Application.persistentDataPath, "savetest.txt"));
            File.WriteAllText(path, log.ToString());
            Debug.Log("MW SAVETEST wrote " + path);
            Destroy(this);
        }

        // ---------------------------------------------------------------- cases

        IEnumerator Pieces()
        {
            foreach (var m in Kinds)
            {
                var found = new List<Node>();
                foreach (var n in c.nodes) if (n.index > 0 && n.piece && n.piece.mech == m && found.Count < 12) found.Add(n);
                if (found.Count == 0) { Skip("piece " + m, "none on the path"); continue; }
                // a stop that can't be stood on at all says nothing about saving: try up to twelve (drifting dandelions and
                // swaying kites can't be stood on in some phases, and where the clock is when the case starts varies)
                string why = "";
                bool done = false;
                foreach (var n in found)
                {
                    yield return OnePiece(m, n, r => { why = r; });
                    if (why != "setup") { done = true; break; }
                }
                if (!done) Report("piece " + m, false, "never stood on any of " + found.Count + " pieces");
            }
        }

        /// Stand on the stop, save, let 7.3 s of the world go by, resume, and stay on it.
        IEnumerator OnePiece(Mech m, Node n, System.Action<string> result)
        {
            Ready();
            var p = n.piece; bool bouncy = p.surface.bounce > 0, crumble = m == Mech.Crumble;
            // a book shuts every 6.8 s: start just after it opens, as a player would
            if (m == Mech.Flap) { int k = 0; while (Mathf.Repeat(World.T + p.phase, 6.8f) > .1f && k++ < 500) yield return null; }
            // in the kite orchard a gust shoving Wick off says nothing about saving: stand and resume between gusts (the
            // push blows 1.5-3.5 s into each 10 s cycle; standing from 5.5 s on, the resume 7.3 s later lands at 3.8 s)
            if (n.zone != null && n.zone.wind > 0) { int k = 0; while (Mathf.Repeat(World.T, Gust.Cycle) is < 5.3f or > 6.3f && k++ < 700) yield return null; }
            g.Goto(LandNow(n) + Vector3.up * .05f, 0);
            int touched = -1, wait = crumble ? 18 : 60;   // sugar cubes crumble after .75 s of standing
            for (int i = 0; i < wait; i++) { yield return null; if (Touching(p)) touched = i; }
            bool standing = bouncy ? touched >= 0 : w.grounded && w.groundPiece == p;   // a bell throws you: touching it is standing
            if (!standing) { result("setup"); yield break; }
            float offset = bouncy ? 0 : w.transform.position.y - LandNow(n).y;

            g.CaptureStand(); Save.Write(); Save.Load();
            var d = Save.Data; string saved = d.piece >= 0 ? $"piece {d.piece} part {d.part}" : d.airborne ? "airborne" : "position";
            World.T += 7.3f; float resumeT = World.T;
            g.Spawn(); Vector3 resumedAt = w.transform.position;
            int frames = crumble ? 20 : 90; float worst = float.MinValue; touched = -1;
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                if (Touching(p)) touched = i;
                if (bouncy) worst = Mathf.Max(worst, LandNow(n).y - w.transform.position.y);
            }
            float lost = bouncy ? worst : LandNow(n).y + offset - w.transform.position.y;
            bool ok = (bouncy ? touched >= frames - 60 : w.grounded) && lost < 1;
            string on = w.groundPiece ? (w.groundPiece == p ? "the same piece" : w.groundPiece.def.model) : "nothing";
            if (!ok && !bouncy && !crumble)
            {
                // the control, with no save: stand on the same spot at the resume's moment. A stop out on a kite's far end
                // can tip you off in its steepest lean whether you saved or not, and a windmill's sails can sweep the spot
                // you had shuffled to on its roof; that says nothing about saving, so it counts as a stop that can't be
                // stood on and the next one is tried. The same spot is where the resume put Wick if it kept his height
                // (only standing there failed); if he dropped, the save itself is suspect, so the control stands on the stop.
                Ready(); World.T = resumeT - Time.captureDeltaTime; yield return null;
                g.Goto(lost < 1 ? resumedAt : LandNow(n) + Vector3.up * (offset + .05f), 0);
                for (int i = 0; i < frames; i++) yield return null;
                bool stays = w.grounded && LandNow(n).y + offset - w.transform.position.y < 1;
                if (!stays) { Debug.Log($"MW SAVETEST stop {n.index} {p.def.model}: falls off without a save too ({on}, lost {lost:0.00} m), trying the next"); result("setup"); yield break; }
            }
            Report("piece " + m, ok, $"stop {n.index} {p.def.model}, saved {saved}, {(bouncy ? "bouncing" : w.grounded ? "grounded" : "in the air")} on {on}, lost {lost:0.00} m");
            result(ok ? "ok" : "fail");
        }

        /// Quit mid-fall: the fall resumes with its speed and is counted when it lands.
        IEnumerator Airborne()
        {
            Ready();
            g.Goto(c.nodes[0].Land + Vector3.up * .05f, 0); yield return Frames(5);
            // 40 m above a still piece, with a clear drop of at least 30 m onto something that won't throw us
            Vector3 at = Vector3.zero; bool found = false;
            foreach (var n in c.nodes)
            {
                if (found || n.Land.y > 90) break;
                if (!n.piece || n.piece.moving || n.piece.surface.bounce > 0) continue;
                Vector3 top = n.Land + Vector3.up * 40;
                if (!Physics.SphereCast(top, .3f, Vector3.down, out var hit, 48, Wick.Mask, QueryTriggerInteraction.Ignore) || hit.distance < 30) continue;
                var hp = Piece.Of(hit.collider);
                if (hp && !hp.moving && hp.surface.bounce <= 0) { at = top; found = true; }
            }
            if (!found) { Report("airborne", false, "no clear 30 m drop found near the harbour"); yield break; }
            g.Goto(at, 0); yield return Frames(20);
            int falls0 = Save.Data.falls;
            g.SaveAndQuit(false); Save.Load();
            bool saved = Save.Data.airborne;
            g.Begin(false);
            float vy = w.vel.y;
            int f = 0; while (!w.grounded && f++ < 400) yield return null;
            yield return Frames(3);
            bool ok = saved && vy < -5 && Save.Data.falls == falls0 + 1;
            Report("airborne", ok, $"saved airborne {saved}, vel.y {vy:0.0} on resume, falls {falls0} -> {Save.Data.falls}");
        }

        /// A save far up the path: the nearest stop is found again within a second.
        IEnumerator Resume()
        {
            Ready();
            int t = -1;
            for (int i = Mathf.Min(900, c.nodes.Count - 1); i < c.nodes.Count; i++)
            {
                var p = c.nodes[i].piece;
                if (p && !p.moving && p.mech == Mech.None && p.surface.bounce <= 0 && !p.surface.slippery) { t = i; break; }
            }
            if (t < 0) { Report("resume", false, "no still stop past 900"); yield break; }
            g.Goto(c.nodes[t].Land + Vector3.up * .05f, 0); yield return Frames(30);
            g.CaptureStand(); Save.Write(); Save.Load();
            g.node = 0; g.Spawn();
            yield return Frames(60);
            Report("resume", Mathf.Abs(g.node - t) <= 3, $"stop {t}, tracked {g.node}");
        }

        /// Two recalls in a row, and one more mid-warp: only one ember goes.
        IEnumerator RecallTwice()
        {
            Ready(); yield return Frames(5);
            var d = Save.Data; d.embers = 3; if (d.beacon < 0) d.beacon = 0;
            bool a = g.Recall(), b = g.Recall();
            yield return null;
            bool b2 = g.Recall();
            int left = d.embers;
            // let the warp finish (part of it waits in real time), fade back in and save
            int f = 0; while (w.frozen && f++ < 900) yield return null;
            yield return Frames(45);
            Report("recall", a && !b && !b2 && left == 2, $"first {a}, again {b}, next frame {b2}, embers 3 -> {left}");
        }

        IEnumerator Corrupt()
        {
            Ready();
            if (!Save.Sandbox) { Report("corrupt", false, "not in the sandbox, not touching files"); yield break; }
            // a save cut off halfway (the backup holds the same climb)
            Save.Data.recalls = 4242; g.CaptureStand(); Save.Write(); Save.Write();
            string path = Save.PathFor, text = File.ReadAllText(path);
            File.WriteAllText(path, text.Substring(0, text.Length / 2));
            Save.Load();
            bool bak = Save.From != null && Save.From.EndsWith(".bak") && Save.Data.recalls == 4242;
            Report("corrupt-truncated", bak, $"loaded {(Save.From == null ? "nothing" : Path.GetFileName(Save.From))}, recalls {Save.Data.recalls}");

            // a position that isn't a number, and no backup: keep the climb, wake at the last beacon
            int bi = Mathf.Min(3, c.beacons.Count - 1);
            var d = Save.Data; d.started = true; d.beacon = bi; d.piece = -1; d.airborne = false; d.pos = new Vector3(float.NaN, float.NaN, float.NaN);
            Save.Write();
            File.Delete(path + ".bak"); File.Delete(path + ".tmp");
            Save.Load();
            g.Spawn();
            float dist = (w.transform.position - c.beacons[bi].Spawn).magnitude;
            Report("corrupt-nan", Save.Data.beacon == bi && Save.Data.pos == Vector3.zero && dist < 1.5f, $"loaded {(Save.From == null ? "nothing" : Path.GetFileName(Save.From))}, beacon {Save.Data.beacon}, {dist:0.0} m from beacon {bi}");
            yield return Frames(30);
        }

        /// The course changes under a save (one landing moved): the save moves to a beacon no higher than it had lit.
        IEnumerator FingerprintChange()
        {
            Ready();
            string f0 = c.Fingerprint;
            var nn = c.nodes[Mathf.Min(10, c.nodes.Count - 1)]; Vector3 keep = nn.landLocal;
            string h0 = c.Hash(); nn.landLocal += Vector3.up * .5f; string h1 = c.Hash(); nn.landLocal = keep;
            int bi = Mathf.Max(1, c.beacons.Count / 3); var b = c.beacons[bi];
            g.Goto(b.Spawn, b.Face); yield return Frames(30);
            Save.Data.beacon = bi; g.CaptureStand(); Save.Write();
            float beaconY = Save.Data.beaconY;
            migrated = false;
            c.Fingerprint = h1;
            g.Spawn();
            c.Fingerprint = f0;
            var d = Save.Data; var nb = c.beacons[Mathf.Clamp(d.beacon, 0, c.beacons.Count - 1)];
            bool ok = h0 != h1 && migrated && d.course == h1 && nb.transform.position.y <= beaconY + .01f && (w.transform.position - nb.Spawn).magnitude < 1.5f;
            Report("fingerprint", ok, $"hash {h0} -> {h1}, migrated {migrated}, beacon {bi} -> {d.beacon}");
            d.course = f0;
            yield return Frames(30);
        }

        /// Finish, start a new climb, and the moon can be lit again; wander after it and it isn't lit a third time.
        IEnumerator NewClimbAndWander()
        {
            Ready();
            if (!c.moonWick) { Report("newclimb", false, "no moon wick"); yield break; }
            Vector3 by = c.moonWick.position + new Vector3(2.6f, .3f, 0);
            g.Goto(by, -90);
            int f = 0; while (g.state != Game.State.Ending && f++ < 30) yield return null;
            bool first = g.state == Game.State.Ending;
            yield return Frames(60);
            g.Begin(true);
            { var st = Save.Data.settings; st.speed = st.heat = st.freeRecall = st.nextStop = 0; g.ApplySettings(); }   // assists change what these cases expect
            g.Goto(by, -90);
            f = 0; while (g.state != Game.State.Ending && f < 2) { yield return null; f++; }
            Report("newclimb", first && g.state == Game.State.Ending, $"first ending {first}, second {(g.state == Game.State.Ending ? "began after " + f + " frames" : "never began")}");

            yield return Frames(60);   // the flame and the halo are up
            int before = Lights();
            g.ContinueAfterEnding(); yield return Frames(30);
            g.Goto(by, -90); yield return Frames(30);
            int after = Lights();
            Report("wander", g.state == Game.State.Play && after == before, $"lights {before} -> {after}, state {g.state}");
        }

        /// A build that throws shows the error page, not a loading bar forever.
        IEnumerator BreakBuild()
        {
            Ready();
            Course.Break = true;
            g.StartCoroutine(g.Guarded(c.Build()));    // throws on its first step, before it touches anything
            Course.Break = false;
            int f = 0; while (g.ui.PageName != "error" && f < 2) { yield return null; f++; }
            bool ok = g.ui.PageName == "error" && g.failed;
            Report("breakbuild", ok, $"page '{g.ui.PageName}' after {f} frames");
            yield return Frames(5);
            g.failed = false; g.ui.Hud();
        }

        // ---------------------------------------------------------------- helpers

        void Ready()
        {
            Time.timeScale = 1;
            if (g.state != Game.State.Play) { g.state = Game.State.Play; g.ui.Hud(); }
            w.frozen = false; g.rig.cinematic = false;
        }

        /// Where the stop's landing is now. Most moving junk doesn't carry its node.Land (landOn is null), so put the
        /// landing back on the mover at rest and carry it to where the mover is now.
        static Vector3 LandNow(Node n)
        {
            var p = n.piece; var m = p.mover;
            if (n.landOn || !p.moving || !m) return n.Land;
            Vector3 lp = m.localPosition; Quaternion lr = m.localRotation;
            m.localPosition = p.basePos; m.localRotation = p.baseRot;
            Vector3 local = m.InverseTransformPoint(n.Land);
            m.localPosition = lp; m.localRotation = lr;
            return m.TransformPoint(local);
        }

        bool Touching(Piece p) => (w.grounded || w.justLanded) && w.groundPiece == p;
        static int Lights() => Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        /// Runs a case, nested steps and all, so an exception fails that case instead of ending the test.
        IEnumerator Step(string name, IEnumerator body)
        {
            var stack = new Stack<IEnumerator>(); stack.Push(body);
            while (stack.Count > 0)
            {
                bool more; object cur = null;
                try { more = stack.Peek().MoveNext(); if (more) cur = stack.Peek().Current; }
                catch (System.Exception e) { Debug.LogException(e); Report(name, false, $"threw {e.GetType().Name}: {e.Message}"); more = false; stack.Clear(); }
                if (stack.Count == 0) break;
                if (!more) { stack.Pop(); continue; }
                if (cur is IEnumerator nested) { stack.Push(nested); continue; }
                yield return cur;
            }
        }

        void Report(string name, bool ok, string detail)
        {
            run++; if (ok) passed++;
            string line = $"MW SAVETEST {(ok ? "ok" : "FAIL")} {name}: {detail}";
            Debug.Log(line); log.AppendLine(line);
        }
        void Skip(string name, string why) { string line = $"MW SAVETEST skip {name}: {why}"; Debug.Log(line); log.AppendLine(line); }

        void Heard(string msg, string trace, LogType type) { if (msg.StartsWith("MW save migrated")) migrated = true; }

        /// Clears the sandbox files. Never runs outside the sandbox.
        static void Clean()
        {
            if (!Save.Sandbox) return;
            foreach (var p in new[] { Save.PathFor, Save.RecordsPath })
                foreach (var x in new[] { "", ".bak", ".tmp" }) if (File.Exists(p + x)) File.Delete(p + x);
        }
    }
}
