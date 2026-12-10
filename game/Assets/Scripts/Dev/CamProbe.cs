using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace MW
{
    /// Camera checks for the junk-spire camera (tools/cam.sh). Added next to a Bot, it logs the camera's distance every
    /// frame and counts, per zone and per hop, the frames closer than 1.5 m and the pops (over 1.2 m between frames). Run it
    /// once with CameraRig.Classic on and once off, then Compare. Tests checks recenter framing and the big-fall tilt, and
    /// Pairs takes old and new screenshots at the worst hops.
    [DefaultExecutionOrder(40)]   // after Wick and the bot move, before the rig places the camera
    public class CamProbe : MonoBehaviour
    {
        public static string Out;
        class Tally { public int frames, under, pops; }
        readonly Tally all = new Tally();
        readonly Dictionary<string, Tally> zones = new Dictionary<string, Tally>();
        readonly Dictionary<int, Tally> hops = new Dictionary<int, Tally>();
        readonly StringBuilder csv = new StringBuilder("frame,hop,zone,dist,faded\n");
        Vector3 lastPos; float lastDist = -1, skip; int hop = -1; bool running;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        IEnumerator Start()
        {
            string path = Out ?? Path.Combine(Application.persistentDataPath, "camprobe.txt");
            for (int i = 0; i < 600 && !Bot.Running; i++) yield return null;
            running = true;
            while (Bot.Running) yield return null;
            running = false;
            Write(path);
            Destroy(this);
        }

        void LateUpdate()
        {
            var rig = CameraRig.I; var w = Wick.I; var g = Game.I;
            if (!running || !rig || !w || !g || rig.cinematic) return;
            float dt = Time.deltaTime;
            // the distance the rig settled on last frame
            if (skip > 0) { skip -= dt; lastDist = -1; }
            else if (hop >= 0) Sample(rig.dist, rig.FadedCount, w);
            // the bot teleports Wick to the start of each hop: snap the camera as a respawn does, and don't count the jump
            Vector3 p = w.transform.position;
            if ((p - lastPos).sqrMagnitude > 4) { rig.Snap(w.yaw); skip = .3f; hop = Nearest(g.course, p, 0, g.course.nodes.Count); }
            // a hop that starts where the last one landed needs no teleport: follow along once he's standing
            else if (w.grounded && hop >= 0) hop = Nearest(g.course, p, hop - 2, hop + 3);
            lastPos = p;
            // swing round behind Wick the way a player keeps the camera behind him
            rig.yaw = Mathf.MoveTowardsAngle(rig.yaw, w.yaw, 240 * dt);
        }

        void Sample(float d, int faded, Wick w)
        {
            string z = Zones.At(w.transform.position.y).id;
            if (!zones.TryGetValue(z, out var zt)) zones[z] = zt = new Tally();
            if (!hops.TryGetValue(hop, out var ht)) hops[hop] = ht = new Tally();
            bool under = d < 1.5f, pop = lastDist >= 0 && Mathf.Abs(d - lastDist) > 1.2f;
            Count(all, under, pop); Count(zt, under, pop); Count(ht, under, pop);
            csv.Append(Time.frameCount).Append(',').Append(hop).Append(',').Append(z).Append(',').Append(d.ToString("0.00", Inv)).Append(',').Append(faded).Append('\n');
            lastDist = d;
        }

        static void Count(Tally t, bool under, bool pop) { t.frames++; if (under) t.under++; if (pop) t.pops++; }

        static int Nearest(Course c, Vector3 p, int from, int to)
        {
            int best = Mathf.Max(0, from); float bd = float.MaxValue;
            for (int i = Mathf.Max(0, from); i < Mathf.Min(c.nodes.Count, to); i++) { float d = (c.nodes[i].Depart - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            return best;
        }

        static string Pct(int a, int b) => b > 0 ? (100f * a / b).ToString("0.0", Inv) + "%" : "-";

        void Write(string path)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"MW CAM {(CameraRig.Classic ? "old" : "new")} rig: {all.frames} frames, {Pct(all.under, all.frames)} under 1.5 m, {all.pops} pops");
            sb.AppendLine($"total {all.frames} {all.under} {all.pops}");
            foreach (var z in Zones.All) if (zones.TryGetValue(z.id, out var t)) sb.AppendLine($"zone {z.id} {t.frames} {t.under} {t.pops}");
            // worst hops: a pop is one frame but much worse than a frame of being close
            var worst = hops.Where(kv => kv.Value.pops > 0 || kv.Value.under > 0).OrderByDescending(kv => kv.Value.pops * 30 + kv.Value.under).Take(10).ToList();
            sb.AppendLine("worst " + string.Join(",", worst.Select(kv => kv.Key)));
            foreach (var kv in worst) sb.AppendLine($"  hop {kv.Key,4}  pops {kv.Value.pops,3}  under {kv.Value.under,4}/{kv.Value.frames}");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllText(path + ".csv", csv.ToString());
            File.WriteAllText(path, sb.ToString());
            Debug.Log(sb.ToString());
        }

        // ---- before / after ----
        class Run { public int[] total = new int[3]; public Dictionary<string, int[]> zones = new Dictionary<string, int[]>(); }
        static Run Read(string path)
        {
            var r = new Run();
            foreach (var line in File.ReadAllLines(path))
            {
                var f = line.Split(' ');
                if (f[0] == "total" && f.Length >= 4) r.total = new[] { int.Parse(f[1]), int.Parse(f[2]), int.Parse(f[3]) };
                else if (f[0] == "zone" && f.Length >= 5) r.zones[f[1]] = new[] { int.Parse(f[2]), int.Parse(f[3]), int.Parse(f[4]) };
            }
            return r;
        }
        // drop in a per-frame rate from old to new (frame counts differ a little between runs)
        static float Drop(int[] o, int[] n, int k)
        {
            float a = o[0] > 0 ? (float)o[k] / o[0] : 0, b = n[0] > 0 ? (float)n[k] / n[0] : 0;
            return a > 0 ? 1 - b / a : b > 0 ? -1 : 1;
        }

        /// Per zone and in total: share of frames under 1.5 m and pops per 1000 frames, old rig against new, with the targets
        /// (pops down 70%, close frames down 50%).
        public static string Compare(string oldPath, string newPath)
        {
            var o = Read(oldPath); var n = Read(newPath); var sb = new StringBuilder();
            sb.AppendLine($"{"zone",-14} {"under1.5 old",12} {"new",7} {"pops/1k old",12} {"new",7}");
            void Row(string id, int[] x, int[] y) =>
                sb.AppendLine($"{id,-14} {Pct(x[1], x[0]),12} {Pct(y[1], y[0]),7} {(x[0] > 0 ? 1000f * x[2] / x[0] : 0),12:0.0} {(y[0] > 0 ? 1000f * y[2] / y[0] : 0),7:0.0}");
            foreach (var z in Zones.All) if (o.zones.TryGetValue(z.id, out var a) && n.zones.TryGetValue(z.id, out var b)) Row(z.id, a, b);
            Row("all", o.total, n.total);
            float pops = Drop(o.total, n.total, 2), under = Drop(o.total, n.total, 1);
            bool ok = pops >= .7f && under >= .5f;
            sb.AppendLine($"MW CAM compare {(ok ? "ok" : "FAIL")}: pops down {pops * 100:0}% (target 70%), frames under 1.5 m down {under * 100:0}% (target 50%)");
            Debug.Log(sb.ToString());
            return sb.ToString();
        }

        // ---- recenter and fall tests ----
        /// Writes outPath when done. Recenter: at random stops, after Recenter the next stop's landing is on screen.
        /// Fall: dropped 60 m onto junk, the pitch passes 30° before landing and returns to the old pitch after.
        public static void Tests(string outPath, int count = 20) => Game.I.StartCoroutine(RunTests(outPath, count));

        static IEnumerator RunTests(string outPath, int count)
        {
            var g = Game.I; var c = g.course; var w = g.wick; var rig = g.rig; var sb = new StringBuilder();
            if (g.state != Game.State.Play) g.Begin(true);
            In.Bot = true; In.Move = Vector2.zero; In.Jump = In.JumpDown = false;
            var rng = new Rng(11); int good = 0;
            string mode = CameraRig.Classic ? "old" : "new";
            for (int k = 0; k < count; k++)
            {
                int i = rng.Range(0, c.nodes.Count - 1); Node n = c.nodes[i], next = c.nodes[i + 1];
                yield return Stand(n.Land + Vector3.up * .05f, rng.Range(0, 360f), i);
                rig.Snap(rng.Range(0, 360f)); rig.Recenter();
                for (int f = 0; f < 30; f++) yield return null;
                Vector3 vp = rig.cam.WorldToViewportPoint(next.Land);
                bool ok = vp.z > 0 && vp.x >= 0 && vp.x <= 1 && vp.y >= 0 && vp.y <= 1; if (ok) good++;
                sb.AppendLine(string.Format(Inv, "MW CAM recenter {0} {1} stop {2,4} -> {3,4}  viewport ({4:0.00}, {5:0.00}, {6:0.0})  yaw {7:0} pitch {8:0.0}",
                    ok ? "ok  " : "FAIL", mode, i, i + 1, vp.x, vp.y, vp.z, rig.yaw, rig.pitch));
            }
            sb.Insert(0, $"MW CAM recenter {mode}: {good}/{count} next stops on screen\n");

            int falls = 0, fallsOk = 0;
            foreach (float at in new[] { .1f, .3f, .5f, .7f, .9f })
            {
                int i = Mathf.Clamp((int)(c.nodes.Count * at), 0, c.nodes.Count - 1); Node n = c.nodes[i];
                yield return Stand(n.Land + Vector3.up * .05f, 0, i);
                if (!Column(n.Land, out var start, out float drop)) { sb.AppendLine($"MW CAM fall skip {mode} stop {i}: no clear 60 m column"); continue; }
                falls++;
                w.frozen = false; w.Teleport(start, 0); g.zoneIndex = -1; rig.Snap(0);
                float pre = rig.pitch, peak = pre, t = 0;
                yield return null;
                while (!w.grounded && t < 10 && w.transform.position.y > Zones.SeaY + 2) { peak = Mathf.Max(peak, rig.pitch); t += Time.deltaTime; yield return null; }
                float atLand = rig.pitch;
                for (float s = 0; s < 1.6f; s += Time.deltaTime) yield return null;
                float after = rig.pitch;
                bool ok = w.grounded && peak > 30 && Mathf.Abs(after - pre) < 2; if (ok) fallsOk++;
                sb.AppendLine(string.Format(Inv, "MW CAM fall {0} {1} stop {2,4}: drop {3:0} m in {4:0.00}s, pitch {5:0} -> peak {6:0.0} -> landed {7:0.0} -> 1.6s later {8:0.0}",
                    ok ? "ok  " : "FAIL", mode, i, drop, t, pre, peak, atLand, after));
            }
            sb.Insert(0, $"MW CAM fall {mode}: {fallsOk}/{falls} reach 30 degrees before landing and settle back\n");
            In.Bot = false; w.frozen = false;
            File.WriteAllText(outPath, sb.ToString());
            Debug.Log(sb.ToString());
        }

        /// Puts Wick, frozen, at a stop, and gives the game a couple of frames to wake that zone's junk.
        static IEnumerator Stand(Vector3 at, float yaw, int node)
        {
            var g = Game.I; var w = g.wick;
            w.frozen = false; w.Teleport(at, yaw); w.frozen = true; g.zoneIndex = -1; g.node = node;
            yield return null; yield return null;
            Physics.SyncTransforms();
        }

        /// A spot 60 m above a stop with nothing in the way down to junk Wick can stand on (not a trampoline).
        static bool Column(Vector3 land, out Vector3 start, out float drop)
        {
            for (int r = 0; r <= 16; r += 4)
                for (int a = 0; a < (r == 0 ? 1 : 8); a++)
                {
                    Vector3 o = land + Quaternion.Euler(0, a * 45, 0) * Vector3.forward * r + Vector3.up * 60;
                    if (Physics.CheckSphere(o, .8f, Wick.Mask, QueryTriggerInteraction.Ignore)) continue;
                    if (!Physics.SphereCast(o, .35f, Vector3.down, out var hit, 80, Wick.Mask, QueryTriggerInteraction.Ignore) || hit.distance < 50 || hit.normal.y < .75f) continue;
                    var p = Piece.Of(hit.collider);
                    if (p && (p.surface.bounce > 0 || p.mech is Mech.Updraft or Mech.Crumble or Mech.Sink)) continue;
                    start = o; drop = hit.distance; return true;
                }
            start = default; drop = 0; return false;
        }

        // ---- screenshot pairs ----
        /// Old and new rig at the ten worst hops from a probe file: Wick at the hop's start, the camera behind him facing
        /// the next stop. Writes dir/pairs.txt when done.
        public static void Pairs(string probePath, string dir) => Game.I.StartCoroutine(RunPairs(probePath, dir));

        static IEnumerator RunPairs(string probePath, string dir)
        {
            var g = Game.I; var c = g.course; var w = g.wick; var rig = g.rig; var sb = new StringBuilder();
            if (g.state != Game.State.Play) g.Begin(true);
            In.Bot = true; In.Move = Vector2.zero; In.Jump = In.JumpDown = false;
            Directory.CreateDirectory(dir);
            var line = File.ReadAllLines(probePath).FirstOrDefault(l => l.StartsWith("worst "));
            var list = line == null ? new int[0] : line.Substring(6).Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries).Select(x => int.Parse(x)).ToArray();
            bool was = CameraRig.Classic;
            foreach (int i in list)
            {
                if (i < 0 || i + 1 >= c.nodes.Count) continue;
                Node n = c.nodes[i], next = c.nodes[i + 1];
                Vector3 face = (next.Land - n.Depart).Flat();
                float yaw = face.sqrMagnitude > .01f ? Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg : w.yaw;
                foreach (bool old in new[] { true, false })
                {
                    CameraRig.Classic = old;
                    yield return Stand(n.Depart + Vector3.up * .05f, yaw, i);
                    rig.Snap(yaw);
                    for (int f = 0; f < 40; f++) yield return null;
                    string path = Path.GetFullPath(Path.Combine(dir, $"hop{i:0000}_{(old ? "old" : "new")}.png"));
                    Shot.Take(path, false);
                    sb.AppendLine(string.Format(Inv, "{0}  dist {1:0.00}  faded {2}", path, rig.dist, rig.FadedCount));
                }
            }
            CameraRig.Classic = was; In.Bot = false; w.frozen = false;
            File.WriteAllText(Path.Combine(dir, "pairs.txt"), sb.ToString());
            Debug.Log("MW CAM pairs\n" + sb);
        }
    }
}
