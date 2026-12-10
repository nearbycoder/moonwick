using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace MW
{
    /// Iteration 12 checks, run by tools/vista.sh in the resident editor. In every zone it parks Wick where the shot tour
    /// does and watches for 2 s whether any of the Updraft (walls, far junk, gulls) passes between the camera and Wick or the
    /// next hop. At zones 1, 6 and 12 it times a 1080p frame with the Updraft on, off and with each part off. It logs the most air motes alive at
    /// once. Lines start 'MW VISTA'; the last is 'MW VISTA done'.
    public class VistaCheck : MonoBehaviour
    {
        public static string PerfZones = "1,6,12";
        public const float MaxCost = 1.2f;

        IEnumerator Start()
        {
            var g = Game.I; var c = g.course; var w = g.wick; var rig = g.rig;
            g.state = Game.State.Play; rig.cinematic = false; g.ui.Hud();
            Vista.On = true; Air.Peak = 0;
            int clear = 0, zones = 0, perfOk = 0, perfRuns = 0;
            foreach (var z in Zones.All)
            {
                Node pick = null;
                foreach (var n in c.nodes) if (n.zone == z && n.Land.y > Mathf.Lerp(z.y0, z.y1, .45f)) { pick = n; break; }
                if (pick == null) continue;
                var next = pick.index + 1 < c.nodes.Count ? c.nodes[pick.index + 1] : pick;
                Vector3 face = (next.Land - pick.Land).Flat();
                float yaw = face.sqrMagnitude > .01f ? Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg : w.yaw;
                w.frozen = false; w.Teleport(pick.Land + Vector3.up * .05f, yaw);
                rig.cinematic = false; rig.Snap(yaw); rig.pitch = 8;
                yield return new WaitForSeconds(1.6f);
                w.frozen = true;

                // cover: checked every frame for 2 s, since the junk and gulls move
                string what = null; int frames = 0, covered = 0;
                for (float t = 0; t < 2; t += Time.deltaTime)
                {
                    yield return null;
                    if (!Vista.I) break;
                    Vector3 eye = rig.cam.transform.position;
                    string a = Vista.I.Covers(eye, w.transform.position + Vector3.up * .5f), b = Vista.I.Covers(eye, next.Land + Vector3.up * .3f);
                    frames++; if (a != null || b != null) { covered++; what ??= a != null ? a + " over Wick" : b + " over the next hop"; }
                }
                zones++; if (covered == 0) clear++;
                Debug.Log($"MW VISTA cover z{z.index + 1:00} {(covered == 0 ? "ok" : "FAIL")} {covered}/{frames} frames{(what != null ? " (" + what + ")" : "")}; " +
                          $"air '{Air.StyleName(z.index)}' {Air.Alive} alive");

                if (("," + PerfZones + ",").Contains("," + (z.index + 1) + ","))
                {
                    // Many short timings, compared as differences within each round (all on against all off, measured back to
                    // back, the order flipped every round) and summed up by median, because other editors on the same machine
                    // make any one timing noisy and drift. Parts are switched off by renderer, not with Vista.On, so the air
                    // keeps its motes and needs no time to refill.
                    var ms = new float[Setups.Length, Rounds];
                    for (int round = 0; round < Rounds; round++)
                        for (int q = 0; q < Setups.Length; q++)
                        {
                            int k = round % 2 == 0 ? q : Setups.Length - 1 - q;
                            var (walls, junk, air) = Setups[k];
                            Vista.I.enabled = junk; yield return null;
                            Show(walls, junk, air);
                            ms[k, round] = Ms(Perf.Measure(5));
                        }
                    Vista.I.enabled = true; Show(true, true, true);
                    float Cost(int k) { var d = new List<float>(); for (int r = 0; r < Rounds; r++) d.Add(ms[0, r] - ms[k, r]); return Median(d); }
                    float Typical(int k) { var d = new List<float>(); for (int r = 0; r < Rounds; r++) d.Add(ms[k, r]); return Median(d); }
                    float Fastest(int k) { float m = float.MaxValue; for (int r = 0; r < Rounds; r++) m = Mathf.Min(m, ms[k, r]); return m; }
                    float added = Cost(1);
                    perfRuns++; if (added <= MaxCost) perfOk++;
                    Debug.Log($"MW VISTA perf z{z.index + 1:00} on {Typical(0):0.00} ms off {Typical(1):0.00} ms added {added:0.00} ms ({(added <= MaxCost ? "ok" : "OVER")}); " +
                              $"walls {Cost(2):0.00}, junk {Cost(3):0.00}, air {Cost(4):0.00} ms (medians of {Rounds} paired rounds); fastest on {Fastest(0):0.0} off {Fastest(1):0.0}, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
                    yield return new WaitForSeconds(1);
                }
            }
            int budget = Vista.Lite ? Air.Budget / 2 : Air.Budget;
            Debug.Log($"MW VISTA air peak {Air.Peak} of {budget} ({(Air.Peak <= budget ? "ok" : "OVER")})");
            Debug.Log($"MW VISTA summary cover {clear}/{zones} zones clear, perf {perfOk}/{perfRuns} within {MaxCost} ms");
            Debug.Log("MW VISTA done");
            w.frozen = false; Destroy(this);
        }

        const int Rounds = 20;
        /// all on, all off, then each part off in turn: (walls, far junk and gulls, air)
        static readonly (bool, bool, bool)[] Setups = { (true, true, true), (false, false, false), (false, true, true), (true, false, true), (true, true, false) };

        /// Switches the parts by renderer after Vista's Update has run this frame (it turns the walls back on itself).
        static void Show(bool walls, bool junk, bool air)
        {
            foreach (var r in Vista.I.GetComponentsInChildren<MeshRenderer>(true)) if (r.name.StartsWith("Vortex")) r.enabled = walls;
            foreach (Transform c in Vista.I.transform) if (c.name == "Gull" && !junk) c.gameObject.SetActive(false);
            foreach (var r in Air.I.GetComponentsInChildren<ParticleSystemRenderer>(true)) r.enabled = air;
        }
        static float Median(List<float> v) { v.Sort(); return v.Count == 0 ? 0 : v.Count % 2 == 1 ? v[v.Count / 2] : (v[v.Count / 2 - 1] + v[v.Count / 2]) * .5f; }

        /// The leading number of Perf.Measure's "12.3 ms/frame, ..." line.
        static float Ms(string s)
        {
            int sp = s.IndexOf(' ');
            return float.TryParse(sp > 0 ? s.Substring(0, sp) : s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0;
        }
    }
}
