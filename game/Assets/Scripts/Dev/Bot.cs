using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MW
{
    /// Tests every hop on the main path with real physics. For each stop it puts Wick where you'd leave from, then plays
    /// the hop like a decent player would (run, jump, puff at the top if it's needed, float down if it's short), and checks
    /// he ends up standing on the next piece. Each hop gets a few tries with different timing.
    /// Flags: -mw-bot [-mw-from N] [-mw-to N] [-mw-tries N] [-mw-out path] [-mw-quit]
    [DefaultExecutionOrder(-200)]
    public class Bot : MonoBehaviour
    {
        enum Phase { Settle, Run, Air, Done }
        Phase phase; float t; int tries; Node from, to; Vector3 target; float lowY; int attempt;
        bool pressed, ok; string why;
        readonly StringBuilder log = new StringBuilder();
        readonly List<int> failed = new List<int>();
        readonly Dictionary<string, int[]> byZone = new Dictionary<string, int[]>();

        public static bool Verbose; public static int From = -1, To = -1; public static string Out; public static bool Running;
        public static List<int> Hops;   // only these hops (by the index of the stop you land on), instead of From..To
        IEnumerator Start()
        {
            Running = true;
            In.Bot = true;
            Time.captureDeltaTime = 1 / 60f; Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0;
            var g = Game.I; var c = g.course; var w = g.wick;
            int a = From >= 0 ? From : (int)Args.F("-mw-from", 0), b = To >= 0 ? To : (int)Args.F("-mw-to", c.nodes.Count - 1); tries = (int)Args.F("-mw-tries", 4);
            b = Mathf.Min(b, c.nodes.Count - 1);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Sfx.Count.Clear(); Piece.IcicleKnocks = Piece.IcicleDrops = Piece.HornBlasts = 0; Gust.Cycles = 0; int gustWaits = 0;
            var list = new List<int>(); if (Hops != null) foreach (var h in Hops) { if (h >= 1 && h < c.nodes.Count) list.Add(h - 1); } else for (int i = a; i < b; i++) list.Add(i);
            if (Hops != null) { a = 0; b = list.Count; }
            foreach (int i in list)
            {
                from = c.nodes[i]; to = c.nodes[i + 1];
                bool pass = false; int used = 0; string last = "";
                bool assisted = c.assists.TryGetValue(i + 1, out var stone);
                var stoneNode = assisted ? new Node { index = -1, piece = stone.piece, zone = to.zone, hop = Hop.Jump, landLocal = stone.at, departLocal = stone.at } : null;
                for (attempt = 0; attempt < tries && !pass; attempt++)
                {
                    used++;
                    // a retry in the wind waits for a calm spell long enough to make the hop in
                    if (attempt > 0 && (to.zone.wind > 0 || from.zone.wind > 0))
                    {
                        w.Teleport(from.Depart + Vector3.up * .06f, w.yaw); gustWaits++;
                        for (int k = 0; k < 900 && (Gust.Phase != Gust.State.Calm || Gust.CalmLeft < 4f); k++) yield return null;
                    }
                    if (assisted)
                    {
                        // two hops: onto the stepping stone, then on to the real stop
                        var real = to; to = stoneNode;
                        yield return Try(w);
                        to = real;
                        if (!ok) { pass = false; last = "stone: " + why; continue; }
                        var realFrom = from; from = stoneNode;
                        yield return Try(w);
                        from = realFrom;
                    }
                    else yield return Try(w);
                    pass = ok; last = why;
                }
                string zid = to.zone.id; if (!byZone.ContainsKey(zid)) byZone[zid] = new int[2];
                byZone[zid][1]++; if (pass) byZone[zid][0]++; else failed.Add(i + 1);
                string line = $"{(pass ? "ok  " : "FAIL")} {i + 1,4} {zid,-14} {to.hop,-6} gap {to.gap,4:0.0} dy {to.dy,5:0.0} {(to.piece ? to.piece.def.model : "?"),-16} tries {used} {(pass ? "" : last)}";
                log.AppendLine(line); if (!pass) Debug.Log("MW BOT " + line);
                if (i % 50 == 0) Debug.Log($"MW BOT at {i}/{b} ({sw.Elapsed.TotalSeconds:0}s)");
            }
            var sum = new StringBuilder();
            sum.AppendLine($"MW BOT done: {b - a - failed.Count}/{b - a} hops passed in {sw.Elapsed.TotalSeconds:0}s");
            foreach (var kv in byZone) sum.AppendLine($"  {kv.Key,-14} {kv.Value[0]}/{kv.Value[1]}");
            sum.AppendLine($"  hazards: icicle drops {Piece.IcicleDrops}, icicle knocks {Piece.IcicleKnocks}, horn blasts {Piece.HornBlasts}, gust cycles {Gust.Cycles}, gust waits {gustWaits}");
            var sl = new List<string>(); foreach (var kv in Sfx.Count) sl.Add(kv.Key + "=" + kv.Value); sl.Sort();
            sum.AppendLine("  sfx: " + string.Join(" ", sl));
            sum.AppendLine("  failed: " + string.Join(", ", failed));
            Debug.Log(sum.ToString());
            string path = Out ?? Args.Get("-mw-out", Path.Combine(Application.persistentDataPath, "bot.txt"));
            File.WriteAllText(path, sum + "\n" + log);
            Debug.Log("MW BOT wrote " + path);
            In.Bot = false; Running = false;
            if (Args.Has("-mw-quit")) Application.Quit();
        }

        IEnumerator Try(Wick w)
        {
            ok = false; why = "";
            // back up a little from the departure point for a run-up, more on later tries
            Vector3 dep = from.Depart, land = to.Land;
            Vector3 dir = (land - dep).Flat(); float dist = dir.magnitude; dir = dist > .01f ? dir / dist : Vector3.forward;
            float back = attempt switch { 0 => .5f, 1 => 1.2f, 2 => 0f, _ => .8f };
            Vector3 start = dep - dir * back;
            if (!Physics.Raycast(start + Vector3.up * 1.5f, Vector3.down, out var hit, 3, Wick.Mask, QueryTriggerInteraction.Ignore) || hit.point.y < dep.y - .4f) start = dep;
            else start = hit.point;
            w.Teleport(start + Vector3.up * .06f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg);
            if (Game.I.zoneIndex != to.zone.index) { Game.I.zoneIndex = -1; }
            lowY = Mathf.Max(Mathf.Min(dep.y, land.y) - 7, Zones.SeaY - 1);
            phase = Phase.Settle; t = 0; pressed = false;
            bool rideOnly = from.piece && from.piece.def.mech is Mech.Bounce or Mech.Bell or Mech.Updraft;
            float jumpAt = attempt switch { 0 => .1f, 1 => .2f, 2 => .05f, _ => .28f } + back / Wick.Run;
            while (phase != Phase.Done)
            {
                t += Time.deltaTime;
                target = to.Land;
                In.Move = Vector2.zero; In.Jump = false; In.JumpDown = false;
                var p = w.transform.position;
                Vector3 to3 = (target - p).Flat(); float d = to3.magnitude; Vector3 wdir = d > .01f ? to3 / d : dir;
                switch (phase)
                {
                    case Phase.Settle:
                        if (t > .12f) { phase = Phase.Run; t = 0; }
                        break;
                    case Phase.Run:
                        In.Move = new Vector2(wdir.x, wdir.z);
                        if (rideOnly)
                        {
                            // walk into the bounce or the updraft and let it throw us
                            if (!w.grounded && p.y > dep.y + .3f) { phase = Phase.Air; t = 0; }
                            if (from.piece.def.mech == Mech.Updraft)
                            {
                                // walk into the column and hold the lantern up
                                Vector3 c = (from.piece.volBase - p).Flat(); In.Move = c.magnitude > .3f ? new Vector2(c.x, c.z).normalized : Vector2.zero;
                                if (t > .1f) { In.Jump = true; In.JumpDown = !pressed; pressed = true; }
                            }
                        }
                        else if (t >= jumpAt || !w.grounded)
                        {
                            In.Jump = In.JumpDown = true; pressed = true; phase = Phase.Air; t = 0;
                        }
                        if (t > 4) { why = "never left"; phase = Phase.Done; }
                        break;
                    case Phase.Air:
                        if (from.piece && from.piece.def.mech == Mech.Updraft && p.y < target.y + 1.2f && w.vel.y > -2 && t < 4)
                        {
                            // ride the column up until we're above the next piece
                            Vector3 c = (from.piece.volBase - p).Flat(); In.Move = c.magnitude > .3f ? new Vector2(c.x, c.z) * .6f : Vector2.zero; In.Jump = true;
                        }
                        else Air(w, p, d, wdir);
                        // trampolines and bells throw you straight back up: touching one is arriving
                        if (to.piece && to.piece.def.mech is Mech.Bounce or Mech.Bell && w.groundPiece == to.piece && t > .15f) { ok = true; phase = Phase.Done; }
                        else if (w.grounded && t > .15f)
                        {
                            if (w.groundPiece && w.groundPiece == to.piece) { ok = true; phase = Phase.Done; }
                            else if (p.y >= target.y - .4f && (p - target).Flat().magnitude < 2.5f) { ok = true; phase = Phase.Done; }
                            else if (w.groundTime > .35f)
                            {
                                // landed somewhere else: on the start again (bounce pieces), or short
                                if (rideOnly && w.groundPiece == from.piece && t < 5) { }
                                else { why = $"landed on {(w.groundPiece ? w.groundPiece.def.model : "?")} {(p - target).Flat().magnitude:0.0}m short, dy {p.y - target.y:0.0}"; phase = Phase.Done; }
                            }
                        }
                        if (p.y < lowY) { why = $"fell (closest {closest:0.0}m)"; phase = Phase.Done; }
                        if (t > 9) { why = "timeout"; phase = Phase.Done; }
                        break;
                }
                closest = phase == Phase.Air ? Mathf.Min(closest, d) : closest;
                if (Verbose && Time.frameCount % 15 == 0) Debug.Log($"MW BOTV {phase} t{t:0.00} p{p} tgt{target} g{w.grounded} on {(w.groundPiece ? w.groundPiece.def.model : "-")} v{w.vel} slide{w.sliding} clamb{w.clambering} heat{w.heat:0.0}");
                yield return null;
            }
            closest = 99;
        }
        float closest = 99;

        /// Steer to the landing spot; puff at the top if it's still far or above us; float if we'd drop short.
        void Air(Wick w, Vector3 p, float d, Vector3 wdir)
        {
            float k = Mathf.Clamp01(d / .6f);
            // brake when over the spot
            Vector3 h = w.vel.Flat();
            Vector3 want = wdir * k;
            if (d < 1.2f && Vector3.Dot(h, wdir) > d * 4) want = -h.normalized * .5f;
            In.Move = new Vector2(want.x, want.z);
            float above = target.y - p.y;
            // time left in the air before we drop past the target height
            float vy = w.vel.y, g = w.Gravity;
            float disc = vy * vy - 2 * g * (above);
            float tLand = disc < 0 ? 0 : (vy + Mathf.Sqrt(disc)) / g;
            float reach = tLand * Wick.Run;
            if (w.puffReady && vy < 1.2f && w.airTime > .15f && (d > reach + .3f || disc < 0)) { In.JumpDown = true; In.Jump = true; }
            else if (!w.puffReady && vy < 0 && (d > reach * .8f + .2f) && w.heat > 0) In.Jump = true;
            else In.Jump = false;
            if (In.JumpDown && w.puffReady) t = Mathf.Max(t, .16f);
        }
    }
}
