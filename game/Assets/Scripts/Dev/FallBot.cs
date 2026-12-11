using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace MW
{
    /// The fall audit. For every Nth stop it fails the next hop on purpose, six ways (walk off toward the next stop, at
    /// ±60°, outward, and two mistimed jumps), lets Wick fall with real physics and records where he ends up:
    ///   Path    on the route again (a stop within 3 m, or the piece of a stop)
    ///   Piece   on other junk with a way back: a stop one plain hop or a clamber away, or a catch route that leads to one
    ///   DeadEnd on junk with no way back
    ///   Sea     in the sea, sent back where Course.SeaBeacon says (every beacon up to the stop counts as lit)
    /// hopsLost = the stop you fell from minus the stop you climb again from. Writes a CSV and per-zone medians and p90.
    /// tools/falls.sh [every] [from] [to]
    [DefaultExecutionOrder(-200)]
    public class FallBot : MonoBehaviour
    {
        public static int Every = 3, From = 1, To = -1; public static string Out; public static bool Running;
        public static readonly string[] Cases = { "walk", "walk+60", "walk-60", "walk-out", "jump-wide", "jump-out" };

        public struct Result { public int node, kase, lost, landNode; public string zone, kind, piece; public float drop; }
        public readonly List<Result> results = new List<Result>();

        IEnumerator Start()
        {
            Running = true; In.Bot = true; Game.I.testing = true;
            Time.captureDeltaTime = 1 / 60f; Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0;
            var c = Course.I; var w = Wick.I;
            int to = To < 0 ? c.nodes.Count - 2 : Mathf.Min(To, c.nodes.Count - 2);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            for (int i = Mathf.Max(1, From); i <= to; i += Every)
            {
                for (int k = 0; k < Cases.Length; k++) yield return Fall(c, w, i, k);
                if ((i / Every) % 25 == 0) Debug.Log($"MW FALLS at {i}/{to} ({sw.Elapsed.TotalSeconds:0}s)");
            }
            Write(c, sw.Elapsed.TotalSeconds);
            In.Bot = false; Running = false;
        }

        IEnumerator Fall(Course c, Wick w, int i, int kase)
        {
            var from = c.nodes[i]; var next = c.nodes[i + 1];
            Vector3 dep = from.Depart, land = next.Land;
            Vector3 toward = (land - dep).Flat(); toward = toward.sqrMagnitude > .01f ? toward.normalized : Vector3.forward;
            Vector3 outward = dep.Flat().sqrMagnitude > .01f ? dep.Flat().normalized : toward;
            Vector3 dir = kase switch
            {
                1 => Quaternion.Euler(0, 60, 0) * toward,
                2 => Quaternion.Euler(0, -60, 0) * toward,
                3 => outward,
                4 => Vector3.Slerp(toward, outward, .35f).normalized,
                5 => Vector3.Slerp(toward, outward, .7f).normalized,
                _ => toward,
            };
            bool jump = kase >= 4;
            w.Teleport(dep + Vector3.up * .06f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
            Game.I.zoneIndex = -1;
            float startY = dep.y, t = 0, airT = 0; bool left = false, pressed = false, sea = false;
            In.Move = Vector2.zero; In.Jump = In.JumpDown = false;
            for (int f = 0; f < 6; f++) { yield return null; }
            while (true)
            {
                t += Time.deltaTime;
                In.Move = Vector2.zero; In.Jump = In.JumpDown = false;
                var p = w.transform.position;
                if (!w.grounded) { left = true; airT += Time.deltaTime; }
                if (!left)
                {
                    In.Move = new Vector2(dir.x, dir.z);
                    // the jumps go a step early and short: a nervous player
                    if (jump && t > .12f && !pressed) { In.Jump = In.JumpDown = true; pressed = true; }
                    if (t > 4) break;   // never found an edge
                }
                else
                {
                    // keep steering a moment, as you would, then give up; a late, wasted puff on the outward jump
                    if (airT < (jump ? .22f : .3f)) In.Move = new Vector2(dir.x, dir.z);
                    if (kase == 5 && airT > .55f && airT < .6f) { In.Jump = In.JumpDown = true; }
                    if (w.grounded && w.groundTime > .5f) break;
                }
                if (p.y < Zones.SeaY - 1) { sea = true; break; }
                if (left && airT > .8f && SkipAhead(c, w)) { sea = true; break; }
                if (t > 25) break;
                yield return null;
            }
            In.Move = Vector2.zero; In.Jump = In.JumpDown = false;
            var r = Classify(c, w, i, kase, startY, sea, left);
            results.Add(r);
            if (sea) w.Teleport(dep + Vector3.up * .06f, 0);   // out of the water before the game sends us home
        }

        /// A long fall at terminal speed is a straight line, so look along it: nothing there means the sea, and empty air
        /// ahead is skipped (keeping the speed and the fall's top) to save simulating it frame by frame.
        static bool SkipAhead(Course c, Wick w)
        {
            if (w.grounded || w.vel.y > -Feel.Now.Terminal + .5f) return false;
            foreach (var r in c.zoneRoots) if (!r.gameObject.activeSelf) r.gameObject.SetActive(true);
            Vector3 p = w.transform.position, v = w.vel, dir = v.normalized;
            float far = (p.y - (Zones.SeaY - 2)) / Mathf.Max(.1f, -dir.y);
            if (!Physics.SphereCast(p + Vector3.up * .5f, .35f, dir, out var hit, far, Wick.Mask, QueryTriggerInteraction.Ignore)) return true;
            if (hit.distance > 18)
            {
                float top = w.fallTop;
                w.Teleport(p + dir * (hit.distance - 12), w.yaw);
                w.vel = v; w.fallTop = top;
            }
            return false;
        }

        Result Classify(Course c, Wick w, int i, int kase, float startY, bool sea, bool left)
        {
            Vector3 p = w.transform.position;
            var r = new Result { node = i, kase = kase, zone = c.nodes[i].zone.id, drop = Mathf.Max(0, startY - p.y), landNode = -1, lost = -1,
                                 piece = w.groundPiece ? w.groundPiece.def.model : "-" };
            if (!left) { r.kind = "Stay"; return r; }
            if (sea)
            {
                // the highest beacon lit so far (every one up to this stop) at or below where the fall began
                int lit = 0; foreach (var b in c.beacons) if (b.node != null && b.node.index <= i) lit = b.index;
                var at = c.beacons[c.SeaBeacon(lit, Mathf.Max(w.fallTop, startY))];
                r.kind = "Sea"; r.landNode = at.node.index; r.lost = i - at.node.index; r.drop = startY - Zones.SeaY; return r;
            }
            // on the route: a stop within 3 m, or standing on a stop's piece
            int j = NearestNode(c, p, i + 6, 3f);
            if (j < 0 && w.groundPiece && w.groundPiece.node >= 0 && w.groundPiece.node <= i + 6) j = w.groundPiece.node;
            if (j >= 0)
            {
                if (j > i) { r.kind = "Made"; r.landNode = j; return r; }
                if (r.drop < 2.5f && j >= i - 1) { r.kind = "Stay"; r.landNode = j; return r; }
                r.kind = "Path"; r.landNode = j; r.lost = i - j; return r;
            }
            if (r.drop < 2.5f) { r.kind = "Stay"; return r; }
            // off the route: is there a way back?
            int back = WayBack(c, p, i);
            if (back < 0 && w.groundPiece && c.catchTo.TryGetValue(w.groundPiece, out var ct) && ct <= i) back = ct;
            if (back >= 0) { r.kind = "Piece"; r.landNode = back; r.lost = i - back; return r; }
            r.kind = "DeadEnd"; return r;
        }

        static int NearestNode(Course c, Vector3 p, int maxIndex, float within)
        {
            int best = -1; float bd = within * within;
            for (int j = 0; j <= Mathf.Min(maxIndex, c.nodes.Count - 1); j++)
            {
                float d = (c.nodes[j].Land - p).sqrMagnitude; if (d < bd) { bd = d; best = j; }
            }
            return best;
        }

        /// The highest stop at or below i you can reach with one plain hop (within 3.2 m flat, -3..+1.4 m up) or a clamber.
        public static int WayBack(Course c, Vector3 p, int i)
        {
            for (int j = Mathf.Min(i, c.nodes.Count - 1); j >= 0; j--)
            {
                Vector3 d = c.nodes[j].Land - p; float flat = d.Flat().magnitude;
                if (flat < 3.2f && d.y > -3f && d.y < 1.4f) return j;
                if (flat < 1.6f && d.y >= 1.4f && d.y < 1.9f) return j;
            }
            return -1;
        }

        void Write(Course c, double secs)
        {
            var csv = new StringBuilder("node,zone,case,kind,lost,landNode,drop,piece\n");
            foreach (var r in results) csv.AppendLine($"{r.node},{r.zone},{Cases[r.kase]},{r.kind},{r.lost},{r.landNode},{r.drop:0.0},{r.piece}");
            var sum = new StringBuilder();
            sum.AppendLine($"MW FALLS done: {results.Count} falls from {results.Select(r => r.node).Distinct().Count()} stops in {secs:0}s");
            sum.AppendLine($"  {"zone",-14} {"falls",5} {"path%",6} {"piece%",6} {"dead%",6} {"sea%",6} {"stay",5} {"made",5}  {"med",4} {"p90",4}  {"meanSea",7} {"meanPath",8} {"meanPiece",9}");
            foreach (var z in Zones.All) Row(sum, z.id, results.Where(r => r.zone == z.id).ToList());
            Row(sum, "all", results);
            Debug.Log(sum.ToString());
            string path = Out ?? Path.Combine(Application.persistentDataPath, "falls.csv");
            File.WriteAllText(path, csv.ToString());
            File.WriteAllText(Path.ChangeExtension(path, ".txt"), sum.ToString());
            Debug.Log("MW FALLS wrote " + path);
        }

        static void Row(StringBuilder sb, string id, List<Result> rs)
        {
            var falls = rs.Where(r => r.kind is "Path" or "Piece" or "DeadEnd" or "Sea").ToList();
            int n = falls.Count; if (n == 0) { sb.AppendLine($"  {id,-14} none"); return; }
            float Pct(string k) => 100f * falls.Count(r => r.kind == k) / n;
            var lost = falls.Where(r => r.lost >= 0).Select(r => r.lost).OrderBy(x => x).ToList();
            float Q(float q) => lost.Count == 0 ? -1 : lost[Mathf.Clamp(Mathf.FloorToInt(q * (lost.Count - 1) + .5f), 0, lost.Count - 1)];
            string Mean(string k) { var l = falls.Where(r => r.kind == k).ToList(); return l.Count == 0 ? "-" : l.Average(r => r.lost).ToString("0.0"); }
            sb.AppendLine($"  {id,-14} {n,5} {Pct("Path"),6:0.0} {Pct("Piece"),6:0.0} {Pct("DeadEnd"),6:0.0} {Pct("Sea"),6:0.0} {rs.Count(r => r.kind == "Stay"),5} {rs.Count(r => r.kind == "Made"),5}  {Q(.5f),4:0} {Q(.9f),4:0}  {Mean("Sea"),7} {Mean("Path"),8} {Mean("Piece"),9}");
        }
    }
}
