using System.Text;
using UnityEngine;

namespace MW
{
    /// Builds the whole course again, straight through with no frames in between, beside the live one (which is switched
    /// off meanwhile), and reports the per-phase times and the course print. For A/B timing of the loader in one editor.
    public static class LoadBench
    {
        /// The same, but across real frames like the game's own load, yielding every yieldMs of work (logs the result).
        public static string LiveResult = "";
        public static void RunLive(float yieldMs, bool old = false) { LiveResult = ""; Game.I.StartCoroutine(Live(yieldMs, old)); }
        static System.Collections.IEnumerator Live(float yieldMs, bool old)
        {
            var live = Course.I; float keep = Course.YieldMs; Course.YieldMs = yieldMs; var wick = Game.I.wick.gameObject; wick.SetActive(false);
            // old: the loader as it was (one ray at a time, a frame every 12 hops with the spire drawn behind the loading screen)
            Kit.Reference = Course.OldYields = Kit.SkipPrebake = old; Game.I.rig.cam.enabled = old;
            live.gameObject.SetActive(false); Physics.SyncTransforms();
            var g = new GameObject("Bench course"); var c = g.AddComponent<Course>();
            var sw = System.Diagnostics.Stopwatch.StartNew(); int frames = Time.frameCount;
            yield return c.Build();
            Kit.Reference = Course.OldYields = Kit.SkipPrebake = false; Game.I.rig.cam.enabled = true;
            LiveResult = $"live bench {(old ? "OLD" : "new")} yield {yieldMs} ms: {sw.ElapsedMilliseconds} ms over {Time.frameCount - frames} frames, print {c.restPrint:X8}";
            Debug.Log("MW " + LiveResult);
            Object.Destroy(g); yield return null;
            live.gameObject.SetActive(true); wick.SetActive(true); Course.I = live; Course.YieldMs = keep; Physics.SyncTransforms();
        }

        public static string Run(int times = 1)
        {
            var live = Course.I; var sb = new StringBuilder(); var wick = Game.I.wick ? Game.I.wick.gameObject : null;
            live.gameObject.SetActive(false); if (wick) wick.SetActive(false); Physics.SyncTransforms();   // nothing else in the way, as in the real load
            try
            {
                for (int i = 0; i < times; i++)
                {
                    var g = new GameObject("Bench course"); var c = g.AddComponent<Course>();
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var e = c.Build(); while (e.MoveNext()) { }
                    sb.AppendLine($"bench {i}: {sw.ElapsedMilliseconds} ms, print {c.restPrint:X8}, reference probe {Kit.Reference}");
                    Object.DestroyImmediate(g); Physics.SyncTransforms();
                }
            }
            finally { live.gameObject.SetActive(true); if (wick) wick.SetActive(true); Course.I = live; Physics.SyncTransforms(); }
            return sb.ToString();
        }
    }
}
