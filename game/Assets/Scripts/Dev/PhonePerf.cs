using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace MW
{
    /// Draw cost at every zone's middle (tools/perf.sh): Wick is put on the hop halfway up each zone and the camera draws
    /// at a phone's size (2556 x 1179) on the Phone level, then at 1920 x 1080 on Ultra. Records ms per frame (with a GPU
    /// readback), batches, set-pass calls, triangles and lit point lights, checks the phone budgets (under 450 batches,
    /// under 12 point lights) and writes the table to OutFile. Logs 'MW PERF ...' and 'MW PERF done, N over budget'.
    public class PhonePerf : MonoBehaviour
    {
        public static string OutFile = "build/perf.txt", Only;   // Only: zone numbers, e.g. "2,4"; null for all
        public static float[] At = { .5f };   // where in each zone to stand (0 bottom, 1 top), e.g. { .1f, .3f, .5f, .7f, .9f } for a sweep
        public static bool PhoneOnly;
        public const int MaxBatches = 450, MaxLights = 12;

        IEnumerator Start()
        {
            var g = Game.I; var c = g.course; var w = g.wick; var rig = g.rig; var cam = rig.cam;
            var sb = new StringBuilder(); int over = 0; int keepQ = Save.Data.settings.quality;
            var batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            var setpass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            var tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            var casters = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
            g.state = Game.State.Play; rig.cinematic = false; g.ui.Hud();
            foreach (var (q, wd, ht) in new[] { (5, 2556, 1179), (0, 1920, 1080) })
            {
                if (PhoneOnly && q != 5) continue;
                Gfx.Apply(q); PhoneInEditor(q == 5); Gfx.Culling(cam);
                sb.AppendLine($"{LevelName} at {wd} x {ht}, render scale {((UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline).renderScale:0.00}, small scenery culled at {cam.layerCullDistances[Kit.SmallLayer]} m");
                sb.AppendLine("zone              node    ms   batches  setpass   draws  casters  tris(k)  lights");
                var rt = new RenderTexture(wd, ht, 24); var tex = new Texture2D(8, 8, TextureFormat.RGB24, false);
                double sumMs = 0; int maxB = 0, maxL = 0, zones = 0;
                foreach (var z in Zones.All)
                foreach (float at in At)
                {
                    Node pick = null;
                    foreach (var n in c.nodes) if (n.zone == z && n.Land.y >= Mathf.Lerp(z.y0, z.y1, at)) { pick = n; break; }
                    if (pick == null || Only != null && !("," + Only + ",").Contains("," + (z.index + 1) + ",")) continue;
                    var next = pick.index + 1 < c.nodes.Count ? c.nodes[pick.index + 1] : pick;
                    Vector3 face = (next.Land - pick.Land).Flat();
                    float yaw = face.sqrMagnitude > .01f ? Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg : w.yaw;
                    w.frozen = false; w.Teleport(pick.Land + Vector3.up * .05f, yaw); rig.Snap(yaw); rig.pitch = 8;
                    yield return new WaitForSeconds(1.2f);   // lights and scenery near Wick wake up
                    w.frozen = true;
                    cam.targetTexture = rt;
                    long b = 0, s = 0, t = 0, dc = 0, sc = 0; const int frames = 8;
                    for (int i = 0; i < frames; i++) { yield return null; b += batches.LastValue; s += setpass.LastValue; t += tris.LastValue; dc += draws.LastValue; sc += casters.LastValue; }
                    // timing: draw with a readback so the GPU work is counted
                    RenderTexture.active = rt; cam.Render(); tex.ReadPixels(new Rect(0, 0, 8, 8), 0, 0); tex.Apply();
                    var sw = Stopwatch.StartNew();
                    for (int i = 0; i < 6; i++) { cam.Render(); tex.ReadPixels(new Rect(0, 0, 8, 8), 0, 0); tex.Apply(); }
                    double ms = sw.Elapsed.TotalMilliseconds / 6; RenderTexture.active = null;
                    cam.targetTexture = null;
                    int lights = Lit(cam);
                    int bb = (int)(b / frames);
                    sb.AppendLine($"{z.index + 1,2} {z.id,-14} {pick.index,5} {ms,6:0.0} {bb,8} {s / frames,8} {dc / frames,7} {sc / frames,8} {t / frames / 1000,8} {lights,7}");
                    sumMs += ms; zones++; maxB = Mathf.Max(maxB, bb); maxL = Mathf.Max(maxL, lights);
                    if (q == 5 && (bb >= MaxBatches || lights >= MaxLights)) over++;
                }
                sb.AppendLine($"mean {sumMs / Mathf.Max(1, zones):0.0} ms, most batches {maxB}, most point lights {maxL}" + (q == 5 ? $" (budgets: under {MaxBatches} batches, under {MaxLights} lights)" : ""));
                sb.AppendLine();
                rt.Release(); Destroy(rt); Destroy(tex);
            }
            batches.Dispose(); setpass.Dispose(); tris.Dispose(); draws.Dispose(); casters.Dispose();
            PhoneInEditor(false); Gfx.Apply(keepQ); Gfx.Culling(cam); w.frozen = false;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(OutFile)));
            File.WriteAllText(OutFile, sb.ToString());
            foreach (var l in sb.ToString().Split('\n')) UnityEngine.Debug.Log("MW PERF " + l.TrimEnd());
            UnityEngine.Debug.Log($"MW PERF done, {over} over budget");
            g.ToTitle();
            Destroy(this);
        }

        /// A computer build leaves the Phone level out, so in the editor it's put together by hand: the phone's render
        /// pipeline asset over the current level, the Phone level's LOD bias and shadows, and Gfx.Level 5.
        static void PhoneInEditor(bool on)
        {
#if UNITY_EDITOR
            if (QualitySettings.names.Length > 5) return;
            if (on)
            {
                QualitySettings.renderPipeline = UnityEditor.AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>("Assets/Settings/Phone_URP.asset");
                QualitySettings.lodBias = 1.2f; QualitySettings.pixelLightCount = 0; QualitySettings.antiAliasing = 0;
                Gfx.Level = 5;
            }
            else QualitySettings.renderPipeline = null;
#endif
        }
        public static string LevelName => Gfx.Phone ? "Phone" : QualitySettings.names[QualitySettings.GetQualityLevel()];

        /// Point lights that are switched on and touch what the camera sees.
        static int Lit(Camera cam)
        {
            var planes = GeometryUtility.CalculateFrustumPlanes(cam); int n = 0;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Point && l.isActiveAndEnabled && l.intensity > 0 && GeometryUtility.TestPlanesAABB(planes, new Bounds(l.transform.position, Vector3.one * l.range * 2))) n++;
            return n;
        }
    }
}
