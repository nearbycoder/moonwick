using System.Diagnostics;
using UnityEngine;

namespace MW
{
    /// Rough render cost: renders the main camera at 1080p n times with a GPU readback each time, returns ms per frame.
    public static class Perf
    {
        public static string Measure(int n = 10)
        {
            var cam = Camera.main; var rt = new RenderTexture(1920, 1080, 24) { antiAliasing = Shot.Msaa }; var tex = new Texture2D(8, 8, TextureFormat.RGB24, false);
            var old = cam.targetTexture; cam.targetTexture = rt;
            cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 8, 8), 0, 0); tex.Apply();
            var sw = Stopwatch.StartNew();
            for (int i = 0; i < n; i++) { cam.Render(); tex.ReadPixels(new Rect(0, 0, 8, 8), 0, 0); tex.Apply(); }
            double ms = sw.Elapsed.TotalMilliseconds / n;
            cam.targetTexture = old; RenderTexture.active = null; rt.Release(); Object.Destroy(rt); Object.Destroy(tex);
            int rends = 0; foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.enabled && r.gameObject.activeInHierarchy) rends++;
            return $"{ms:0.0} ms/frame, {rends} active renderers, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}";
        }
    }
}
