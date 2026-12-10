using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    /// The Keeper 2.0: what he says and when. He knows why you fell (the cause Wick noted, if it came within 3 s of leaving
    /// the ground), teaches each zone's new thing the first time it's the next stop, and saves his sharpest lines for the
    /// moments that hurt: falling past your own beacon, losing your best height, the same jump beating you six times,
    /// dropping back into a zone you'd climbed out of, and coming back after storming off.
    public partial class Game
    {
        float lastBigFall = -99, introAt = -1, regainAt = -1, prevY, nextHazardScan;
        bool pastBeacon;
        readonly Dictionary<int, int> departFails = new Dictionary<int, int>();
        readonly List<(string key, float until)> tutPending = new List<(string, float)>();
        readonly HashSet<string> tutDue = new HashSet<string>();

        static string CauseGroup(string c) => c switch
        {
            null => null, "crumble" => "fall_crumble", "flap" => "fall_flap", "glass" => "fall_glass", "ice" => "fall_slip",
            _ => "fall_knock",   // lightning, icicle, horn, gust
        };

        /// The tutorial for a stop's mechanic. Crumble, lightning, moth-glass, gusts and low gravity are taught by their zone's
        /// arrival line, so they have none of their own; icicles and horns are met rather than stood on (see ScanHazards).
        public static string TutFor(Node n)
        {
            if (n == null || !n.piece) return null;
            switch (n.piece.mech)
            {
                case Mech.Updraft: return "tut_updraft";
                case Mech.Bounce: case Mech.Bell: return "tut_bounce";
                case Mech.Sway: return "tut_sway";
                case Mech.Spin: return "tut_spin";
                case Mech.Flap: return "tut_flap";
                case Mech.Sink: return "tut_sink";
                case Mech.Slippery: return "tut_slippery";
                case Mech.Horn: return "tut_horn";
            }
            return n.piece.surface.slippery ? "tut_slippery" : null;
        }

        void KeeperBegin(bool resumed)
        {
            var d = Save.Data;
            departFails.Clear(); tutDue.Clear(); tutPending.Clear();   // a new climb, or the same one picked up again
            if (!resumed) { if (Keeper.I.Say("intro_1", 2, true)) introAt = Time.unscaledTime; }
            else if (d.quitAfterFall) { d.quitAfterFall = false; if (!Keeper.I.Say("ragequit", 4)) Keeper.I.Say("resume", 4); }
            else Keeper.I.Say("resume", 4);
            regainAt = -1; pastBeacon = false; prevY = wick.transform.position.y;
        }

        void KeeperTick()
        {
            var d = Save.Data; Vector3 p = wick.transform.position; float now = Time.unscaledTime;
            // the second half of his welcome, once you're under way
            if (introAt > 0 && now > introAt + 12 && wick.grounded && Keeper.I.Ready) { if (Keeper.I.Say("intro_2", 4, true) || d.said.Contains("intro_2")) introAt = -1; }
            // falling past a beacon you lit, in a fall of over 40 m: said on the way down
            if (wick.grounded) pastBeacon = false;
            else if (!pastBeacon && wick.fallTop - p.y > 40)
                for (int i = 0; i <= Mathf.Min(d.beacon, course.beacons.Count - 1); i++)
                {
                    var b = course.beacons[i].transform.position;
                    if (prevY >= b.y && p.y < b.y && (b - p).Flat().sqrMagnitude < 22 * 22) { pastBeacon = true; Keeper.I.Say("past_beacon", 20, false, .85f); break; }
                }
            // back up to your best after a big fall: the regain, in his climbing-well voice
            if (regainAt > 0 && wick.grounded && p.y >= regainAt - 1) { regainAt = -1; Keeper.I.Say("streak", 10, false); }
            // tutorials that had to wait for him to finish talking, oldest first, as soon as he's free
            if (tutPending.Count > 0)
            {
                var (k, until) = tutPending[0];
                if (d.said.Contains(k) || now > until || Keeper.I.Ready && Keeper.I.Say(k, 3, true)) tutPending.RemoveAt(0);
            }
            if (now >= nextHazardScan) { nextHazardScan = now + .5f; ScanHazards(p); }
            prevY = p.y;
        }

        /// Hazards you meet rather than stand on: the first horn or icicle nearby gets its tutorial.
        void ScanHazards(Vector3 p)
        {
            if (zoneIndex != 6 && zoneIndex != 9) return;
            foreach (var v in Piece.Volumes)
            {
                if (v.mech == Mech.Horn && (v.volBase - p).sqrMagnitude < 15 * 15) { Tut("tut_horn", "near a horn"); return; }
                if (v.mech == Mech.Icicle && (v.transform.position - p).sqrMagnitude < 14 * 14) { Tut("tut_icicle", "near an icicle"); return; }
            }
        }

        void Tut(string key, string where)
        {
            if (key == null || Save.Data.said.Contains(key) || tutDue.Contains(key)) return;
            tutDue.Add(key);
            if (Keeper.Log) Debug.Log($"MW KEEPER due {key} {where}");
            if (tutPending.Count > 0 || !Keeper.I.Say(key, 3, true)) tutPending.Add((key, Time.unscaledTime + 90));
        }

        /// A new stop: tutorials for how to get to the next one.
        void KeeperNode()
        {
            var next = node + 1 < course.nodes.Count ? course.nodes[node + 1] : null;
            if (next != null)
            {
                if (next.hop == Hop.Puff) Tut("tut_puff", $"node {node}");
                else if (next.hop == Hop.Float) Tut("tut_float", $"node {node}");
                Tut(TutFor(next), $"node {node}");
            }
            if (node > 12) Keeper.I.Say("tut_clamber", 20, true, .2f);
        }

        void KeeperLanded(float fall, Vector3 at)
        {
            var d = Save.Data; var k = Keeper.I; bool said = false;
            if (fall > 30) lastBigFall = Time.unscaledTime;
            // the same jump beating you: six falls leaving from the same stop (the crux), or three landing in the same spot
            int fails = departFails.TryGetValue(node, out var f) ? f + 1 : 1; departFails[node] = fails;
            if (fails >= 6 && (said = k.Say("repeat", 10, false))) departFails[node] = 0;
            recentFalls.Add(at); if (recentFalls.Count > 4) recentFalls.RemoveAt(0);
            int same = 0; foreach (var r in recentFalls) if ((r - at).sqrMagnitude < 36) same++;
            if (!said && same >= 3 && (said = k.Say("repeat", 10, false, .8f))) recentFalls.Clear();
            // from within 5 m of your best to more than 60 m below it
            if (!said && d.best - at.y > 60 && at.y + fall >= d.best - 5) said = k.Say("best_lost", 8, false, .9f);
            // knocked, shoved, crumbled, shut, unlit or slipped
            string cause = wick.FallCause;
            if (!said && cause != null) said = k.Say(CauseGroup(cause), 6, false, .85f);
            // back down into a zone you'd climbed out of: his welcome to it, again (once for each pair of zones)
            int zFrom = Zones.At(at.y + fall).index, zTo = Zones.At(at.y).index;
            string back = "zone_" + (zTo + 1).ToString("00");
            if (!said && zTo < zFrom && Lines.Text.ContainsKey(back))
            {
                string pair = $"zone_back:{zFrom}>{zTo}";
                if (!d.said.Contains(pair) && (said = k.Say(back, 6))) d.said.Add(pair);
            }
            if (!said)
            {
                if (fall > 130) said = k.Say("fall_h", 4);
                else if (fall > 50) said = k.Say("fall_l", 6, false, .9f);
                else if (fall > 20) said = k.Say("fall_m", 12, false, .6f);
                else said = k.Say("fall_s", 20, false, .25f);
            }
            if (fall > 30 && d.embers > 0 && d.recalls == 0) k.Say("tut_recall", 8, true);
            if (fall >= 40) regainAt = d.best;
            if (Keeper.Log) Debug.Log($"MW KEEPER landed fall {fall:0.0} node {node} cause {cause ?? "-"} fails {fails} zones {zFrom}>{zTo} said {said}");
            wick.lastCause = null;
        }

        /// A clamber on the way down: what it saved you from.
        void KeeperClamber()
        {
            Vector3 p = wick.transform.position;
            if (wick.fallTop - p.y < .8f) return;
            float drop = Physics.Raycast(p + Vector3.up * .1f, Vector3.down, out var hit, 400, Wick.Mask, QueryTriggerInteraction.Ignore) ? hit.distance - .1f : p.y - Zones.SeaY;
            if (Keeper.Log) Debug.Log($"MW KEEPER clamber saved a {drop:0.0} m drop");
            if (drop >= 6) Keeper.I.Say("caught", 25, false, .7f);
        }

        /// Leaving within 20 s of a fall over 30 m (or in the middle of one) is noted, for when you come back.
        void KeeperQuit()
        {
            bool falling = wick && !wick.grounded && wick.fallTop - wick.transform.position.y > 30;
            Save.Data.quitAfterFall = falling || Time.unscaledTime - lastBigFall < 20;
        }
        /// The sea ends a fall without a landing.
        void KeeperSea(float from) { if (from - Zones.SeaY > 30) lastBigFall = Time.unscaledTime; }
        /// A warp (a recall, the sea, a respawn) isn't climbing back, and a fall it ends isn't passing your beacon.
        void KeeperWarped() { regainAt = -1; pastBeacon = false; }

        // ---- for Dev/KeeperTest
        public void TestLanded(float fall, Vector3 at) => OnLanded(fall, at);
        public void TestBegin(bool resumed) => KeeperBegin(resumed);
        public void TestQuit(float sinceFall = -1) { if (sinceFall >= 0) lastBigFall = Time.unscaledTime - sinceFall; KeeperQuit(); }
        public void TestNode(int n) { node = n; KeeperNode(); }
        public void TestResetSession() { departFails.Clear(); recentFalls.Clear(); tutDue.Clear(); tutPending.Clear(); regainAt = -1; introAt = -1; pastBeacon = false; }
    }
}
