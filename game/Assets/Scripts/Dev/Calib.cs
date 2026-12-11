using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    /// Calibration for the difficulty table (World/HopTable.cs): lays out synthetic hops between plain blocks far away from
    /// the spire, over a grid of gaps and rises for each kind of hop, in normal and in low gravity, and has the forgiving
    /// bot play each one N times. tools/calib.sh turns the CSV into HopTable.cs.
    public static class Calib
    {
        public struct Cell { public string kind; public bool low; public float gap, dy; }

        public static List<Cell> Grid()
        {
            var g = new List<Cell>();
            void Add(string k, bool low, float g0, float g1, float gs, float[] dys)
            {
                for (float gap = g0; gap <= g1 + .01f; gap += gs) foreach (var dy in dys) g.Add(new Cell { kind = k, low = low, gap = gap, dy = dy });
            }
            // the bot plays every hop with everything Wick has (jump, puff, float), so what matters is the reach envelope:
            // success over gap and rise, plus the clamber limit for tall steps
            Add("Any", false, 3f, 11.25f, .75f, new[] { -3f, -2f, -1f, 0f, .75f, 1.5f, 2.25f, 3f });
            Add("Climb", false, .6f, 1.8f, .6f, new[] { 1.6f, 1.8f, 2.0f, 2.1f, 2.2f, 2.3f });
            Add("Any", true, 4f, 19f, 1.25f, new[] { -3f, -1.5f, 0f, 1.5f, 3f, 4.5f });
            return g;
        }

        /// Builds the blocks and hands the pairs to a forgiving bot. Normal gravity is tested at the Library's height, low
        /// gravity at the Starwell's, 3 km out from the spire.
        public static string Run(string outPath, int tries)
        {
            var cells = Grid();
            var root = new GameObject("Calib").transform;
            var block = new PieceDef("calib_block", Role.Step, Surf.Stone, new Vector3(3, 3, 1.2f)) { tilt = 0, scaleVar = 0 };
            var pairs = new List<(Node, Node)>();
            var rng = new Rng(7);
            for (int i = 0; i < cells.Count; i++)
            {
                var c = cells[i];
                var zone = Zones.At(c.low ? 1320 : 600);
                Vector3 o = new Vector3(3000 + (i % 16) * 34, (c.low ? 1320 : 600) + (i / 16) % 3 * 2, (i / 16) * 34);
                var a = Kit.Spawn(block, zone, root, o, 0, 1, true, rng);
                // depart 0.3 m in from the near edge of block A; land 0.3 m in from the near edge of block B
                Vector3 top = new Vector3(o.x, a.bounds.max.y, o.z);
                Vector3 dep = top + Vector3.right * 1.2f, land = dep + Vector3.right * c.gap + Vector3.up * c.dy;
                var b = Kit.Spawn(block, zone, root, land + Vector3.right * 1.2f - Vector3.up * (a.bounds.max.y - o.y), 0, 1, true, rng);
                a.Begin(); b.Begin();
                var hop = c.kind == "Climb" ? Hop.Jump : c.dy < -.5f ? Hop.Float : Hop.Puff;
                var na = new Node { index = -1, piece = a, zone = zone, hop = Hop.Jump, landLocal = top, departLocal = dep, gap = 0, dy = 0 };
                var nb = new Node { index = i, piece = b, zone = zone, hop = hop, landLocal = land, departLocal = land, gap = c.gap, dy = c.dy };
                na.landAt = na.Land; na.departAt = na.Depart; nb.landAt = nb.Land; nb.departAt = nb.Depart;
                pairs.Add((na, nb));
            }
            Physics.SyncTransforms();
            Game.I.Begin(true); Game.I.testing = true;
            Bot.Pairs = pairs; Bot.Forgive = tries; Bot.Out = outPath;
            Game.I.gameObject.AddComponent<Bot>();
            return $"calibrating {pairs.Count} hops x {tries}";
        }
    }
}
