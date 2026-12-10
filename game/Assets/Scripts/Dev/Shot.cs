using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MW
{
    /// Renders the main camera (and the UI, if asked) to a PNG. Works in a batch-mode editor where screen capture doesn't.
    /// The UI is laid out for the picture's size, so any screen shape can be checked from one editor. It is drawn by a
    /// camera of its own after the scene, without post-processing or render scale, as the real overlay canvas is.
    public static class Shot
    {
        /// The samples per pixel the current render pipeline draws with. A target with a different count makes URP's
        /// render pass fail on tile-based GPUs (phones), so offscreen pictures use the same.
        public static int Msaa => UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset u
            ? Mathf.Max(1, u.msaaSampleCount) : 1;

        /// The layout check ('MW LAYOUT ...') from the last shot taken with the UI.
        public static string LastLayout = "";

        /// Called once the UI is laid out for the shot, before anything is drawn (tests measure the layout here).
        public static System.Action Laid;

        public static string Take(string path, bool ui = true, int w = 1920, int h = 1080, bool validate = false)
        {
            var cam = Camera.main; if (!cam) return "no camera";
            var canvas = Ui.I && ui ? Ui.I.GetComponent<Canvas>() : null;
            // the UI gets a camera of its own, so the canvas is the shot's size while it's laid out and checked
            Camera uc = null; RenderTexture size = null;
            if (canvas)
            {
                // near the origin: far out (it was -50000) a float only resolves a few pixels of canvas, and full stops vanished
                var ug = new GameObject("Shot UI camera"); ug.transform.position = new Vector3(0, -400, 0);
                uc = ug.AddComponent<Camera>(); uc.enabled = false; uc.clearFlags = CameraClearFlags.SolidColor; uc.allowHDR = false; uc.allowMSAA = false;
                uc.nearClipPlane = .1f; uc.farClipPlane = 5; uc.cullingMask = 1 << canvas.gameObject.layer;
                var ud = ug.AddComponent<UniversalAdditionalCameraData>(); ud.renderPostProcessing = false; ud.renderShadows = false; ud.antialiasing = AntialiasingMode.None;
                size = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 }; uc.targetTexture = size;
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = uc; canvas.planeDistance = 1;
                Ui.I.Fit(w, h); Canvas.ForceUpdateCanvases(); Ui.I.SnapBullet(); Canvas.ForceUpdateCanvases();
                if (validate) LastLayout = Ui.I.Validate($"{w}x{h}");
                Laid?.Invoke();
            }
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = Msaa };
            var old = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = prev; rt.Release(); Object.Destroy(rt);
            if (canvas)
            {
                Overlay(tex, uc, size, w, h);
                canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.worldCamera = null; Ui.I.Fit(0, 0);
                uc.targetTexture = null; size.Release(); Object.Destroy(size); Object.Destroy(uc.gameObject);
            }
            Laid = null;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllBytes(path, tex.EncodeToPNG()); Object.Destroy(tex);
            return path;
        }

        /// Draws the UI over the picture as the overlay canvas would: rendered once over black and once over white by its
        /// own camera (no post-processing, full resolution), which gives each pixel's colour and coverage exactly, then
        /// laid over the scene in linear light.
        static void Overlay(Texture2D scene, Camera uc, RenderTexture rt, int w, int h)
        {
            var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; float scale = rp ? rp.renderScale : 1; if (rp) rp.renderScale = 1;
            Color32[] Grab(Color bg)
            {
                uc.backgroundColor = bg; uc.Render();
                var prev = RenderTexture.active; RenderTexture.active = rt;
                var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
                RenderTexture.active = prev;
                var px = t.GetPixels32(); Object.Destroy(t); return px;
            }
            var onBlack = Grab(Color.black); var onWhite = Grab(Color.white);
            if (rp) rp.renderScale = scale;
            var lin = new float[256]; for (int i = 0; i < 256; i++) { float c = i / 255f; lin[i] = c <= .04045f ? c / 12.92f : Mathf.Pow((c + .055f) / 1.055f, 2.4f); }
            var enc = new byte[4097]; for (int i = 0; i <= 4096; i++) { float c = i / 4096f; enc[i] = (byte)Mathf.Clamp(Mathf.RoundToInt((c <= .0031308f ? c * 12.92f : 1.055f * Mathf.Pow(c, 1 / 2.4f) - .055f) * 255), 0, 255); }
            var px = scene.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                var b = onBlack[i]; var wt = onWhite[i];
                if (b.r == 0 && b.g == 0 && b.b == 0 && wt.r == 255 && wt.g == 255 && wt.b == 255) continue;   // no UI here
                byte Mix(byte s, byte k, byte wh) { float cb = lin[k], a = 1 - (lin[wh] - cb); return enc[Mathf.Clamp((int)((cb + lin[s] * (1 - a)) * 4096), 0, 4096)]; }
                px[i] = new Color32(Mix(px[i].r, b.r, wt.r), Mix(px[i].g, b.g, wt.g), Mix(px[i].b, b.b, wt.b), 255);
            }
            scene.SetPixels32(px); scene.Apply();
        }
    }
}
