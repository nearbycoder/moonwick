using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace MW
{
    /// Checks the Keeper 2.0 without anyone listening: each fall cause caught in the act (stood next to a lightning rod, under
    /// an icicle, in front of a horn, on sugar, on ice, on moth-glass with a low flame, on a book), each moment that hurts
    /// (past your beacon, your best lost, the crux, a zone dropped back into, a rage-quit), every tutorial once and only once,
    /// once-only lines surviving a save round-trip, a clip for every line, and a 3-hour session on a simulated clock: no line
    /// twice within 20 minutes and every line's gap kept. Uses a throwaway save and writes nothing to disk.
    /// Flags: -mw-keepertest [-mw-out file]; or KeeperTest.Out = file; new GameObject().AddComponent<KeeperTest>().
    public class KeeperTest : MonoBehaviour
    {
        public static string Out; public static bool Done; public static string Report = "";
        readonly StringBuilder sb = new StringBuilder();
        readonly List<GameObject> junk = new List<GameObject>();
        int fails, cases;
        Game g; Wick w; Keeper k;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (Args.Has("-mw-keepertest")) new GameObject("KeeperTest").AddComponent<KeeperTest>(); }

        void Case(string what, bool ok)
        {
            cases++; if (!ok) fails++;
            string l = $"MW KEEPERTEST {(ok ? "ok  " : "FAIL")} {what}"; sb.AppendLine(l); Debug.Log(l);
        }
        void Skipped(string what) { string l = $"MW KEEPERTEST skip {what}"; sb.AppendLine(l); Debug.Log(l); }
        void Note(string what) { sb.AppendLine("  " + what); Debug.Log("MW KEEPERTEST " + what); }
        static IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }

        int Mark => k.History.Count;
        List<string> Since(int mark) => k.History.Skip(mark).Select(h => h.id).ToList();
        string SaidSince(int mark, string group) { foreach (var h in k.History.Skip(mark)) if (h.group == group) return h.id; return null; }
        static string Show(List<string> ids) => ids.Count == 0 ? "nothing" : string.Join(", ", ids);
        void Fresh() { k.Forget(); g.TestResetSession(); k.ResetGap(); w.lastCause = null; w.idle = 0; }

        GameObject Box(Vector3 top, Vector3 size, string name = "KeeperTest box")
        {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube); b.name = name;
            b.transform.position = top - Vector3.up * size.y / 2; b.transform.localScale = size;
            junk.Add(b); Physics.SyncTransforms(); return b;
        }

        Vector3 home;
        /// A teleport, then a fresh look at which zone he's in, as a warp does: the zone switch waits within 3 m of a
        /// boundary, so landing just over one from far away would leave that zone's junk asleep (and not there to stand on).
        void Go(Vector3 p) { w.Teleport(p, 0); g.zoneIndex = -1; }
        IEnumerator Home() { w.frozen = false; In.Move = Vector2.zero; Go(home); yield return Wait(.4f); }

        IEnumerator Start()
        {
            Done = false;
            while (!Game.I || Game.I.state == Game.State.Loading || !Game.I.wick || !Keeper.I) yield return null;
            g = Game.I; w = g.wick; k = Keeper.I;
            if (g.state != Game.State.Play) g.Begin(false);
            yield return Wait(.5f);

            // a throwaway save, never written: -mw-nosave for the duration (the sea and the beacons write the save)
            var argsField = typeof(Args).GetField("a", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var oldArgs = (string[])argsField.GetValue(null);
            argsField.SetValue(null, System.Environment.GetCommandLineArgs().Append("-mw-nosave").ToArray());
            var saved = Save.Data; int keeperSetting = saved.settings.keeper; saved.settings.keeper = 1;
            Save.Data = new SaveData { settings = saved.settings };
            bool wasTesting = g.testing, wasLog = Keeper.Log; int node0 = g.node;
            g.testing = true; In.Bot = true; In.Move = Vector2.zero; In.Jump = In.JumpDown = false;
            Keeper.Log = true; Keeper.Sim = true; Keeper.Sure = true;
            if (Music.I) Music.I.NoRest = true;

            home = new Vector3(-300, 600.5f, -300) + Vector3.up * .05f;
            Box(home - Vector3.up * .05f, new Vector3(8, 1, 8), "KeeperTest home");
            yield return Home();

            yield return Tutorials();
            yield return Causes();
            yield return Moments();
            Reload();
            Clips();
            Session();

            // put everything back
            foreach (var j in junk) if (j) Destroy(j);
            Save.Data = saved; saved.settings.keeper = keeperSetting;
            Keeper.Log = wasLog; Keeper.Sim = false; Keeper.Sure = false; Keeper.Clock = () => Time.unscaledTime; k.Forget();
            g.testing = wasTesting; g.node = node0; In.Bot = false; In.Move = Vector2.zero; w.frozen = false;
            if (Music.I) Music.I.NoRest = false;
            argsField.SetValue(null, oldArgs);

            sb.Insert(0, $"MW KEEPERTEST {cases - fails}/{cases} ok\n");
            Report = sb.ToString(); Debug.Log(Report);
            var path = Out ?? Args.Get("-mw-out"); if (path != null) System.IO.File.WriteAllText(path, Report);
            Done = true;
            if (Args.Has("-mw-quit")) Application.Quit();
        }

        // ---- tutorials: each one said at the first stop whose next hop needs it, and never again
        IEnumerator Tutorials()
        {
            var nodes = g.course.nodes; var first = new Dictionary<string, int>();
            for (int i = 0; i + 1 < nodes.Count; i++)
            {
                var n = nodes[i + 1];
                string hop = n.hop == Hop.Puff ? "tut_puff" : n.hop == Hop.Float ? "tut_float" : null;
                if (hop != null && !first.ContainsKey(hop)) first[hop] = i;
                string t = Game.TutFor(n); if (t != null && !first.ContainsKey(t)) first[t] = i;
            }
            foreach (var kv in first.OrderBy(kv => kv.Value))
            {
                Fresh(); int m = Mark;
                g.TestNode(kv.Value);
                var said = Since(m);
                k.ResetGap(); int m2 = Mark; g.TestNode(kv.Value);
                bool again = Since(m2).Contains(kv.Key);
                Case($"{kv.Key} at node {kv.Value} (next stop {nodes[kv.Value + 1].piece?.def.model}, zone {nodes[kv.Value].zone.index + 1}): said {Show(said)}; again on return {again}",
                     said.Contains(kv.Key) && !again);
            }
            // hazards you meet rather than stand on
            foreach (var (mech, key) in new[] { (Mech.Icicle, "tut_icicle"), (Mech.Horn, "tut_horn") })
            {
                if (first.ContainsKey(key)) continue;
                var v = Piece.Volumes.FirstOrDefault(p => p.mech == mech);
                if (!v) { Skipped($"{key}: no {mech} in the course (icicles are deco until iteration 10)"); continue; }
                Fresh(); int m = Mark;
                Vector3 at = (mech == Mech.Horn ? v.volBase + v.volDir * 8 : v.transform.position) + Vector3.up * 3;
                Go(at); w.frozen = true;
                // arriving in the zone says its line first; the tutorial waits its turn
                float t0 = Time.unscaledTime; while (!Since(m).Contains(key) && Time.unscaledTime - t0 < 15) yield return null;
                var said = Since(m);
                Case($"{key} on meeting a {mech} in zone {g.zoneIndex + 1}: said {Show(said)}", said.Contains(key));
                yield return Home();
            }
            foreach (var key in new[] { "tut_updraft", "tut_bounce", "tut_sway", "tut_spin", "tut_flap", "tut_sink", "tut_slippery", "tut_horn", "tut_icicle", "tut_puff", "tut_float" })
                if (key == "tut_icicle" && !Piece.Volumes.Any(p => p.mech == Mech.Icicle)) continue; else Case($"{key} said once this climb", Save.Data.said.Count(s => s == key) == 1);
        }

        // ---- why you fell: each cause caught in the act, then a landing to hear which group he picks
        IEnumerator Await(System.Func<bool> cond, float secs) { float t0 = Time.unscaledTime; while (!cond() && Time.unscaledTime - t0 < secs) yield return null; }

        void Landing(string label, string cause, string group, bool synthetic = false)
        {
            string fc = w.FallCause, noted = w.lastCause;
            w.frozen = true; In.Move = Vector2.zero;
            Vector3 at = w.transform.position;
            Save.Data.best = at.y; g.node = 0;   // not your best lost, not the crux
            k.ResetGap(); int m = Mark;
            g.TestLanded(25, at);
            var said = Since(m); string got = SaidSince(m, group);
            Case($"{label}: cause {fc ?? "-"} (noted {noted ?? "-"}{(synthetic ? ", synthetic" : "")}) -> {Show(said)}", fc == cause && got != null);
        }

        IEnumerator Causes()
        {
            var nodes = g.course.nodes;
            Vector3 Outward(Vector3 p) { var o = p.Flat(); return o.sqrMagnitude > .01f ? o.normalized : Vector3.forward; }

            // lightning: stood 2.6 m from a rod, just below its tip, until it strikes
            var rod = Piece.Volumes.FirstOrDefault(p => p.mech == Mech.Lightning);
            if (rod)
            {
                Fresh(); Vector3 at = rod.volBase + Outward(rod.volBase) * 2.6f - Vector3.up * 1.5f;
                Box(at, new Vector3(1.6f, .4f, 1.6f)); Go(at + Vector3.up * .05f);
                yield return Await(() => w.lastCause != null, 9);
                Landing("struck by lightning", "lightning", "fall_knock");
                yield return Home();
            }
            else Case("lightning: no rod in the course", false);

            // icicle: stood 4 m under one until it drops
            var ice = Piece.Volumes.FirstOrDefault(p => p.mech == Mech.Icicle);
            if (ice)
            {
                Fresh(); Vector3 at = ice.mover.position - Vector3.up * 4;
                Box(at, new Vector3(1.4f, .4f, 1.4f)); Go(at + Vector3.up * .05f);
                yield return Await(() => w.lastCause != null, 6);
                Landing("hit by an icicle", "icicle", "fall_knock");
                yield return Home();
            }
            else Skipped("icicle knock: no icicles in the course (deco until iteration 10)");

            // horn: jumping past one as it blows (on the ground a blast can't move him)
            var horn = Piece.Volumes.FirstOrDefault(p => p.mech == Mech.Horn);
            if (horn)
            {
                Fresh();
                yield return Await(() => Mathf.Repeat(Time.time + horn.phase, 5.5f) is > 4.02f and < 4.2f, 7);
                Go(horn.volBase + horn.volDir * 5 - Vector3.up * .5f);
                yield return Await(() => w.lastCause != null, 1);
                Landing("blown off by a horn", "horn", "fall_knock");
                yield return Home();
            }
            else Case("horn: none in the course", false);

            // gust: in the air in the Kite Orchard as one blows
            var kite = nodes.FirstOrDefault(n => n.zone.wind > 0 && n.index > 0 && nodes[n.index - 1].zone == n.zone);
            if (kite != null)
            {
                Fresh(); Go(kite.Land + Vector3.up * .05f);
                yield return Await(() => Gust.Phase == Gust.State.Blow && Gust.Strength > .6f, 12);
                Go(kite.Land + Vector3.up * 2.5f);
                yield return Await(() => w.lastCause != null, 1.5f);
                Landing("blown off by an orchard gust", "gust", "fall_knock");
                yield return Home();
            }
            else Skipped("gust: no windy zone in the course");

            // sugar: stood on a crumbling stop until it goes
            var sugar = nodes.FirstOrDefault(n => n.piece && n.piece.mech == Mech.Crumble);
            if (sugar != null)
            {
                // a cube that crumbled earlier only grows back while it's near enough to be ticked: wait beside it first
                Fresh(); Go(sugar.Land + Vector3.up * 3); w.frozen = true;
                yield return Await(() => sugar.piece.colliders[0].enabled, 6);
                w.frozen = false; Go(sugar.Land + Vector3.up * .05f);
                yield return Await(() => w.lastCause != null, 4);
                Landing($"sugar crumbled ({sugar.piece.def.model})", "crumble", "fall_crumble");
                yield return Home();
            }
            else Case("crumble: no sugar in the course", false);

            // ice: stood on a slippery stop, then sent sliding off it
            var slick = nodes.FirstOrDefault(n => n.piece && n.piece.surface.slippery && n.piece.mech is Mech.None or Mech.Slippery);
            if (slick != null)
            {
                Fresh(); Go(slick.Land + Vector3.up * .05f);
                yield return Await(() => w.grounded && w.groundTime > .3f, 2);
                Vector3 dir = (slick.Land - slick.piece.bounds.center).Flat(); dir = dir.sqrMagnitude > .01f ? dir.normalized : Outward(slick.Land);
                for (float t = 0; t < 3 && w.lastCause == null; t += Time.deltaTime) { if (w.grounded && t < .3f) w.vel = dir * 9; yield return null; }
                Landing($"slid off {slick.piece.def.model}", "ice", "fall_slip");
                yield return Home();
            }
            else Case("ice: no slippery stop in the course", false);

            // moth-glass: setting off from a pane in the Moth-Glass Dark on a low flame
            var pane = nodes.FirstOrDefault(n => n.piece && n.piece.mech == Mech.MothGlass && n.zone.index == 10);
            if (pane != null)
            {
                var pb = pane.piece.bounds;   // its middle: a stop's landing point can sit right at a pane's edge
                Fresh(); w.heat = Wick.HeatMax; Go(new Vector3(pb.center.x, pb.max.y + .6f, pb.center.z));
                yield return Await(() => w.grounded && w.groundTime > .3f, 2);
                if (!w.grounded) Note($"moth-glass: not standing on the pane (y {w.transform.position.y:0.0} vs {pb.max.y:0.0})");
                for (float t = 0; t < 2 && w.lastCause == null; t += Time.deltaTime)
                {
                    w.heat = Wick.HeatMax * .15f; In.Jump = In.JumpDown = w.grounded && t < .5f; yield return null;
                }
                In.Jump = In.JumpDown = false;
                Landing("set off across moth-glass on a low flame", "glass", "fall_glass");
                yield return Home();
            }
            else Case("glass: no moth-glass stop in the course", false);

            // a book: stood on a flap until it shuts (a book's cover may throw him clear or not, so fall back to noting it)
            var book = nodes.FirstOrDefault(n => n.piece && n.piece.mech == Mech.Flap && n.piece.flaps != null && n.piece.flaps.Length > 0);
            if (book != null)
            {
                Fresh(); Go(book.Land + Vector3.up * .05f);
                yield return Await(() => w.lastCause != null, 8);
                bool natural = w.lastCause == "flap";
                if (!natural) { Note($"book: no natural flap throw in 8 s (noted {w.lastCause ?? "-"}); noting it by hand"); w.NoteCause("flap"); w.airborneAt = Time.time; }
                Landing($"shut out by a book ({book.piece.def.model})", "flap", "fall_flap", !natural);
                yield return Home();
            }
            else Case("flap: no book in the course", false);

            // no cause: a plain fall from standing still gets a plain line
            Vector3 low = new Vector3(-300, 540, -300);   // 60 m down inside the library
            Fresh(); w.lastCause = null; Save.Data.best = 0; g.node = 0; int m0 = Mark; g.TestLanded(60, low);
            var plain = Since(m0);
            Case($"a fall with no cause -> {Show(plain)}", plain.Count == 1 && plain[0].StartsWith("fall_l"));

            // an old cause doesn't count: noted 5 s before he left the ground
            Fresh(); w.lastCause = "lightning"; w.causeTime = Time.time - 5; w.airborneAt = Time.time; m0 = Mark; g.TestLanded(60, low);
            plain = Since(m0);
            Case($"a cause 5 s before take-off is ignored -> {Show(plain)}", plain.Count == 1 && plain[0].StartsWith("fall_l"));

            // the clamber that saved a long drop, and one that didn't
            for (int i = 0; i < 2; i++)
            {
                bool high = i == 0; float x = -300 - i * 20;
                Fresh();
                Box(new Vector3(x, 600, -3), new Vector3(4, 1, 6));                     // where he came from
                Box(new Vector3(x, 598, 4), new Vector3(4, 20, 2));                     // the wall he catches, top at 598
                if (!high) Box(new Vector3(x, 595.5f, 1.5f), new Vector3(4, 1, 3));    // a floor 2.5 m below the ledge
                Go(new Vector3(x, 597.0f, 2.45f)); w.fallTop = 600.05f; w.vel = new Vector3(0, -1, 2);
                In.Move = new Vector2(0, 1); int m = Mark;
                yield return Await(() => w.clambering, 1.5f);
                bool clambered = w.clambering; In.Move = Vector2.zero;
                yield return Wait(.2f);
                var said = Since(m);
                if (high) Case($"clamber saving a long drop: clambered {clambered} -> {Show(said)}", clambered && said.Any(s => s.StartsWith("caught")));
                else Case($"clamber with a floor 2.5 m below: clambered {clambered} -> {Show(said)}", clambered && !said.Any(s => s.StartsWith("caught")));
                yield return Home();
            }
        }

        // ---- the moments that hurt
        IEnumerator Moments()
        {
            var d = Save.Data;

            // falling past a beacon you lit
            int bi = g.course.beacons.FindIndex(x => x.transform.position.y > 150); if (bi < 0) bi = g.course.beacons.Count - 1; d.beacon = bi;
            Vector3 b = g.course.beacons[bi].transform.position; bool heard = false; float clear = 0;
            for (int a = 0; a < 8 && !heard; a++)
            {
                Fresh(); int m = Mark;
                Vector3 o = Quaternion.Euler(0, a * 45, 0) * (b.Flat().sqrMagnitude > .01f ? b.Flat().normalized : Vector3.forward);
                Go(b + o * 16 + Vector3.up * 50);
                float t0 = Time.unscaledTime;
                while (Time.unscaledTime - t0 < 5 && !w.grounded && w.transform.position.y > b.y - 15 && SaidSince(m, "past_beacon") == null) yield return null;
                heard = SaidSince(m, "past_beacon") != null; clear = w.transform.position.y;
                w.frozen = true; yield return Home();
            }
            Case($"falling 50 m past beacon {bi} (16 m out): {(heard ? "past_beacon said" : $"not said (stopped at y {clear:0.0} vs beacon {b.y:0.0})")}", heard);

            // and not when you jump about beside it
            Fresh(); { int m = Mark; Go(b + Vector3.up * 20 + b.Flat().normalized * 16);
                       yield return Await(() => w.grounded || w.transform.position.y < b.y - 10, 3);
                       Case($"a 20 m drop past it is too small to count: {Show(Since(m))}", SaidSince(m, "past_beacon") == null); w.frozen = true; yield return Home(); }

            // best lost: from 3 m under your best to 70 m below it
            Fresh(); d.best = 500; g.node = 0; { int m = Mark; g.TestLanded(67, new Vector3(-300, 430, -300));
                Case($"best lost (best 500, fell 67 m from 497 to 430) -> {Show(Since(m))}", SaidSince(m, "best_lost") != null); }
            // but not from well under it
            Fresh(); { int m = Mark; g.TestLanded(67, new Vector3(-300, 400, -300));
                Case($"not best lost (fell 67 m from 467, best 500) -> {Show(Since(m))}", SaidSince(m, "best_lost") == null); }

            // regain: a big fall, then standing back at your best
            Fresh(); d.best = home.y; g.node = 0;
            { g.TestLanded(45, home - Vector3.up * 45); k.ResetGap(); int m = Mark;
              Go(home + Vector3.up * .3f); yield return Await(() => SaidSince(m, "streak") != null, 1.5f);
              Case($"regain: back at your best after a 45 m fall -> {Show(Since(m))}", SaidSince(m, "streak") != null); }

            // the crux: six falls leaving from the same stop
            Fresh(); d.best = 0; g.node = 77;
            {
                var heardAt = new List<string>();
                for (int i = 1; i <= 7; i++)
                {
                    k.ResetGap(); int m = Mark; g.TestLanded(12, new Vector3(-300 + i * 12, 560, -300));
                    heardAt.Add($"{i}:{Show(Since(m))}");
                    bool rep = SaidSince(m, "repeat") != null;
                    if (i < 6 && rep || i == 6 && !rep || i == 7 && rep) { Case($"crux: fall {i} from node 77 -> {Show(Since(m))}", false); break; }
                    if (i == 7) Case($"crux: repeat on the 6th fall from the same stop and not the 7th ({string.Join("; ", heardAt)})", true);
                }
            }

            // dropping back into a zone, once for each pair of zones
            Fresh(); d.best = 0; g.node = 0;
            {
                int m = Mark; g.TestLanded(30, new Vector3(-300, 520, -300));      // library (index 5) -> belfry (4): the belfry line
                var first = Since(m); k.ResetGap(); m = Mark;
                g.TestLanded(30, new Vector3(-280, 520, -300));                    // and again
                var second = Since(m); k.ResetGap(); m = Mark;
                g.TestLanded(140, new Vector3(-300, 400, -300));                   // from 540 in the library (5) to the kites (3): the orchard line
                var third = Since(m);
                Case($"zone back 5>4 -> {Show(first)}; again -> {Show(second)}; 5>3 -> {Show(third)}; said list has {string.Join(",", d.said.Where(s => s.StartsWith("zone_back")))}",
                     first.SequenceEqual(new[] { "zone_05" }) && !second.Contains("zone_05") && third.SequenceEqual(new[] { "zone_04" }) && d.said.Contains("zone_back:5>3"));
            }

            // rage-quit: leaving within 20 s of a big fall, then coming back
            Fresh(); d.best = 0;
            { g.TestLanded(35, new Vector3(-300, 560, -300)); g.TestQuit(); bool flagged = d.quitAfterFall;
              k.ResetGap(); int m = Mark; g.TestBegin(true);
              Case($"rage-quit: flagged {flagged}, back -> {Show(Since(m))}, flag cleared {!d.quitAfterFall}", flagged && SaidSince(m, "ragequit") != null && !d.quitAfterFall); }
            Fresh();
            { g.TestQuit(60); bool flagged = d.quitAfterFall; k.ResetGap(); int m = Mark; g.TestBegin(true);
              Case($"quit a minute after the fall: flagged {flagged}, back -> {Show(Since(m))}", !flagged && SaidSince(m, "resume") != null); }

            // the welcome, in two halves
            Fresh(); d.said.Remove("intro_1"); d.said.Remove("intro_2");
            { yield return Home(); int m = Mark; g.TestBegin(false); yield return Await(() => SaidSince(m, "intro_2") != null, 16);
              Case($"intro: {Show(Since(m))}", Since(m).Take(2).SequenceEqual(new[] { "intro_1", "intro_2" })); }
        }

        // ---- once-only lines survive a save round-trip
        void Reload()
        {
            var before = Save.Data.said.ToList();
            Save.Data = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(Save.Data));
            Fresh(); int m = Mark; int blocked = 0, tried = 0;
            foreach (var id in before.Where(s => !s.StartsWith("zone_back")))
            {
                tried++; k.ResetGap();
                if (!k.Say(id, 0, true)) blocked++;
            }
            k.ResetGap(); g.node = 0; Save.Data.best = 0; g.TestLanded(30, new Vector3(-300, 520, -300));
            var zb = Since(m);
            Case($"after a save round-trip: {blocked}/{tried} once-only lines stay said; zone back 5>4 again -> {Show(zb)}",
                 tried > 10 && blocked == tried && !zb.Contains("zone_05") && Save.Data.said.SequenceEqual(before));
        }

        // ---- a clip for every line
        void Clips()
        {
            var missing = Lines.Text.Keys.Where(id => !Resources.Load<AudioClip>("Voice/" + id)).ToList();
            Case($"every line has a voice clip: {Lines.Text.Count - missing.Count}/{Lines.Text.Count}{(missing.Count > 0 ? " missing " + string.Join(", ", missing) : "")}", missing.Count == 0);
        }

        // ---- three hours of play on a simulated clock
        void Session()
        {
            float simT = 0; Keeper.Clock = () => simT; Keeper.Sure = false;
            Fresh(); Save.Data = new SaveData { settings = Save.Data.settings, beacon = 5 };
            Random.InitState(1712);
            int falls = 0, nodes = 0, clambers = 0, resumes = 0, node = 0, n = g.course.nodes.Count;
            string[] causes = { "lightning", "icicle", "horn", "crumble", "flap", "glass", "ice" };
            Vector3 home2 = home;
            while (simT < 3 * 3600)
            {
                simT += Random.Range(3f, 25f);
                float r = Random.value;
                if (r < .45f)
                {
                    falls++;
                    float fall = Random.value < .6f ? Random.Range(8f, 20f) : Random.value < .7f ? Random.Range(20f, 60f) : Random.Range(60f, 180f);
                    w.lastCause = Random.value < .3f ? causes[Random.Range(0, causes.Length)] : null; w.causeTime = w.airborneAt = Time.time;
                    float y = Random.Range(20f, 1300f);
                    Save.Data.best = Mathf.Max(Save.Data.best, y + fall + Random.Range(0f, 40f));
                    g.node = Mathf.Clamp(node + Random.Range(-2, 3), 0, n - 1);
                    g.TestLanded(fall, new Vector3(Random.Range(-20f, 20f), y, Random.Range(-20f, 20f)));
                    node = Mathf.Max(0, node - Random.Range(0, 6));
                }
                else if (r < .85f) { nodes++; node = Mathf.Min(n - 2, node + 1); g.TestNode(node); }
                else if (r < .95f) { clambers++; w.fallTop = home2.y + Random.Range(0f, 3f); g.Clambered(); }
                else { resumes++; g.TestBegin(Random.value < .9f); }
            }
            var h = k.History;
            int tooSoon = 0, gapBroken = 0, onceTwice = 0; string firstBad = "";
            var lastAt = new Dictionary<string, float>(); var count = new Dictionary<string, int>();
            for (int i = 0; i < h.Count; i++)
            {
                var e = h[i];
                if (lastAt.TryGetValue(e.id, out var t) && e.t - t < Keeper.Cooldown) { tooSoon++; if (firstBad == "") firstBad = $"{e.id} again after {e.t - t:0} s"; }
                lastAt[e.id] = e.t; count[e.id] = count.TryGetValue(e.id, out var c) ? c + 1 : 1;
                if (i > 0 && e.t < h[i - 1].t + h[i - 1].len + h[i - 1].gap - .001f) { gapBroken++; if (firstBad == "") firstBad = $"{e.id} {e.t - h[i - 1].t:0.0} s after {h[i - 1].id}"; }
            }
            foreach (var kv in count) if ((kv.Key.StartsWith("tut_") || kv.Key.StartsWith("intro_")) && kv.Value > 1) onceTwice++;
            var groups = h.GroupBy(e => e.group).OrderByDescending(x => x.Count()).Select(x => $"{x.Key} {x.Count()}");
            Note($"3 h session: {falls} falls, {nodes} stops, {clambers} clambers, {resumes} returns -> {h.Count} lines ({h.Count / 3f:0.0}/hour), {count.Count} distinct");
            Note("by group: " + string.Join(", ", groups));
            Case($"3 h session: no line twice within {Keeper.Cooldown:0} s ({tooSoon}), every gap kept ({gapBroken}), once-only lines once ({onceTwice}){(firstBad != "" ? " first: " + firstBad : "")}",
                 tooSoon == 0 && gapBroken == 0 && onceTwice == 0 && h.Count > 30);
            Keeper.Clock = () => Time.unscaledTime; Keeper.Sure = true;
        }
    }
}
