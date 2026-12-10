using System.IO;
using UnityEngine;

namespace MW
{
    /// Renders the main camera (and the UI, if asked) to a PNG. Works in a batch-mode editor where screen capture doesn't.
    /// The UI is laid out for the picture's size, so any screen shape can be checked from one editor.
    public static class Shot
    {
        /// The samples per pixel the current render pipeline draws with. A target with a different count makes URP's
        /// render pass fail on tile-based GPUs (phones), so offscreen pictures use the same.
        public static int Msaa => UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset u
            ? Mathf.Max(1, u.msaaSampleCount) : 1;

        /// The layout check ('MW LAYOUT ...') from the last shot taken with the UI.
        public static string LastLayout = "";

        public static string Take(string path, bool ui = true, int w = 1920, int h = 1080, bool validate = false)
        {
            var cam = Camera.main; if (!cam) return "no camera";
            var canvas = Ui.I ? Ui.I.GetComponent<Canvas>() : null;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = Msaa };
            var old = cam.targetTexture;
            cam.targetTexture = rt;
            if (canvas && ui)
            {
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = cam.nearClipPlane + .05f;
                Ui.I.Fit(w, h); Canvas.ForceUpdateCanvases();
                if (validate) LastLayout = Ui.I.Validate($"{w}x{h}");
            }
            cam.Render(); cam.targetTexture = old;
            if (canvas && ui) { canvas.renderMode = RenderMode.ScreenSpaceOverlay; Ui.I.Fit(0, 0); }
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev; rt.Release(); Object.Destroy(rt);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllBytes(path, tex.EncodeToPNG()); Object.Destroy(tex);
            return path;
        }
    }
}
