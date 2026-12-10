using System;
using UnityEngine;

namespace MW
{
    /// Speedrun splits, kept in Save.Records (records.json, beside the save; a new climb never touches them).
    /// Splits are cumulative times: [0] is the start (always 0), [1..11] the first entry to zones 2-12, [12] the finish.
    /// A gold split is the fastest a single zone has ever been climbed (the segment that ends at that split).
    public static class Splits
    {
        public const int Count = 13;

        /// The time spent in the zone that ends at split i, or 0 if either end is missing.
        public static double Segment(double[] s, int i)
        {
            if (s == null || i < 1 || i >= s.Length || s[i] <= 0) return 0;
            double from = i == 1 ? 0 : s[i - 1];
            return i > 1 && from <= 0 ? 0 : s[i] - from;
        }

        /// How a split compares: delta against the best climb's split at the same place, and whether the zone was a gold.
        public static (bool has, double delta, bool gold) Compare(double[] now, int i)
        {
            var r = Save.Records;
            if (now == null || i < 1 || i >= Count || i >= now.Length || now[i] <= 0) return (false, 0, false);
            double pb = r.bestSplits[i], seg = Segment(now, i), g = r.goldSplits[i];
            return (pb > 0, pb > 0 ? now[i] - pb : 0, seg > 0 && (g <= 0 || seg < g - 1e-6));
        }

        /// A climb reached the moon. Unassisted climbs can set a best time and gold zones; assisted ones only their own
        /// best. The caller writes the save (Save.Write puts records.json down with it).
        public static void Finish(SaveData d)
        {
            var r = Save.Records;
            double t = d.splits[Count - 1] > 0 ? d.splits[Count - 1] : d.finishTime;
            if (t <= 0) return;
            if (d.assisted)
            {
                r.assistedCompletions++;
                if (r.bestAssisted <= 0 || t < r.bestAssisted) r.bestAssisted = t;
                Debug.Log($"MW records: assisted finish {t:0.00}s, best assisted {r.bestAssisted:0.00}s");
                return;
            }
            r.completions++;
            var golds = new System.Text.StringBuilder();
            for (int i = 1; i < Count; i++)
            {
                double seg = Segment(d.splits, i);
                if (seg > 0 && (r.goldSplits[i] <= 0 || seg < r.goldSplits[i] - 1e-6)) { r.goldSplits[i] = seg; golds.Append(i).Append(' '); }
            }
            bool pb = r.bestTime <= 0 || t < r.bestTime;
            if (pb) { r.bestTime = t; Array.Copy(d.splits, r.bestSplits, Count); r.bestSplits[Count - 1] = t; }
            Debug.Log($"MW records: finish {t:0.00}s{(pb ? " (best)" : "")}, gold zones: {golds}");
        }
    }
}
