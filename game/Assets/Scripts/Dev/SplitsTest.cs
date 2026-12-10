using System.Collections;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace MW
{
    /// Three scripted climbs against scratch save and records files (Save.Sandbox; tools/splits.sh). Wick is put down in
    /// each zone with the clock set by hand, then on the moon's wick so the real Ending runs. Climb B is faster in zones 3
    /// and 7 and slower in 5; climb C is assisted. Golds must change only in 3 and 7, and the assisted climb must leave the
    /// unassisted records alone. Logs 'MW SPLITS ok|FAIL <what>' and 'MW SPLITS done'. The real save, records and settings
    /// are put back afterwards.
    public class SplitsTest : MonoBehaviour
    {
        readonly StringBuilder log = new StringBuilder(); int fails;
        public static string Result = "";

        void Check(bool ok, string what) { if (!ok) fails++; string l = $"MW SPLITS {(ok ? "ok" : "FAIL")} {what}"; log.AppendLine(l); Debug.Log(l); }

        IEnumerator Start()
        {
            var g = Game.I; var c = g.course;
            string keep = JsonUtility.ToJson(Save.Data);
            string keepRecords = JsonUtility.ToJson(Save.Records);
            Save.Sandbox = true; Save.Records = new Records(); Save.Write();   // test_save.json / test_records.json

            double[] A = Segs(600, 600, 600, 600, 600, 600, 600, 600, 600, 600, 600, 600);
            double[] B = Segs(600, 600, 500, 600, 650, 600, 550, 600, 600, 600, 600, 600);
            double[] C = Segs(400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400, 400);

            yield return Climb(A, false);
            Check(Save.Records.bestTime == 7200, $"first climb sets the best ({Save.Records.bestTime})");
            bool allGold = true; for (int i = 1; i < Splits.Count; i++) allGold &= Save.Records.goldSplits[i] == 600;
            Check(allGold, "first climb: every zone is a gold at 600");

            var goldBefore = (double[])Save.Records.goldSplits.Clone();
            yield return Climb(B, false);
            var changed = new StringBuilder();
            for (int i = 1; i < Splits.Count; i++) if (Save.Records.goldSplits[i] != goldBefore[i]) changed.Append(i).Append(' ');
            Check(changed.ToString().Trim() == "3 7", $"second climb: golds changed only in zones 3 and 7 (changed: {changed})");
            Check(Save.Records.goldSplits[3] == 500 && Save.Records.goldSplits[7] == 550 && Save.Records.goldSplits[5] == 600, "gold values 500 / 550, zone 5 kept at 600");
            Check(System.Math.Abs(Save.Records.bestTime - 7100) < .01, $"second climb is the new best ({Save.Records.bestTime})");
            Check(Save.Records.bestSplits[3] == 1700 && Save.Records.bestSplits[12] == 7100, "best splits come from the best climb");
            var cmp = Splits.Compare(Save.Data.splits, 7);
            Check(cmp.has && System.Math.Abs(cmp.delta) < .01 && !cmp.gold, "a split equal to the best reads as level and not gold");

            string before = JsonUtility.ToJson(Save.Records);
            yield return Climb(C, true);
            var after = JsonUtility.ToJson(new Records { bestTime = Save.Records.bestTime, bestAssisted = 0, bestSplits = Save.Records.bestSplits, goldSplits = Save.Records.goldSplits, completions = Save.Records.completions, assistedCompletions = 0, falls = Save.Records.falls, fallen = Save.Records.fallen, biggest = Save.Records.biggest });
            var beforeData = JsonUtility.FromJson<Records>(before); beforeData.bestAssisted = 0; beforeData.assistedCompletions = 0;
            beforeData.falls = Save.Records.falls; beforeData.fallen = Save.Records.fallen; beforeData.biggest = Save.Records.biggest;   // lifetime totals, not records
            Check(after == JsonUtility.ToJson(beforeData), "assisted climb leaves the unassisted records untouched");
            Check(Save.Records.bestAssisted == 4800 && Save.Records.assistedCompletions == 1, $"assisted climb kept apart ({Save.Records.bestAssisted})");
            Check(Save.Data.assisted, "assisted climb is marked assisted");

            // put everything back
            Save.Sandbox = false;
            Save.Records = JsonUtility.FromJson<Records>(keepRecords); Save.Data = JsonUtility.FromJson<SaveData>(keep); Save.Write();
            g.ApplySettings();
            g.ToTitle();
            Result = $"MW SPLITS done, {fails} failed\n" + log;
            Debug.Log(Result);
            Destroy(this);
        }

        static double[] Segs(params double[] seg) { var s = new double[Splits.Count]; double t = 0; for (int i = 1; i < Splits.Count; i++) { t += seg[i - 1]; s[i] = t; } return s; }

        IEnumerator Climb(double[] at, bool assisted)
        {
            var g = Game.I; var c = g.course; var w = g.wick;
            g.Begin(true);
            { var st = Save.Data.settings; st.speed = st.heat = st.freeRecall = st.nextStop = 0; g.ApplySettings(); }   // assists change what these cases expect
            Save.Data.settings.speed = assisted ? 2 : 0; g.ApplySettings();
            Time.timeScale = 0;   // the clock stands still, so each split is exactly the time we set
            yield return null;
            for (int zi = 1; zi < Zones.All.Count; zi++)
            {
                var z = Zones.All[zi]; Node n = null;
                foreach (var x in c.nodes) if (x.zone == z && x.Land.y > z.y0 + 4) { n = x; break; }
                Save.Data.time = at[zi];
                w.Teleport(n.Land + Vector3.up * .05f, w.yaw);
                yield return null; yield return null;
                Check(System.Math.Abs(Save.Data.splits[zi] - at[zi]) < .001, $"zone {zi + 1} split {Save.Data.splits[zi]:0.0} ≈ {at[zi]}");
            }
            Save.Data.time = at[Splits.Count - 1];
            var top = c.moonWick.position; w.Teleport(top + Vector3.right * 2f + Vector3.up * .3f, 0);
            for (int i = 0; i < 4 && g.state != Game.State.Ending; i++) yield return null;
            Check(g.state == Game.State.Ending, "the ending starts");
            // cut the cinematic short and let the next climb finish too
            g.StopAllCoroutines();
            typeof(Game).GetField("ended", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(g, false);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.name == "Moon flame") Destroy(l.gameObject);
            Save.Data.settings.speed = 0; g.ApplySettings();
            g.ToTitle();
            yield return null;
        }
    }
}
