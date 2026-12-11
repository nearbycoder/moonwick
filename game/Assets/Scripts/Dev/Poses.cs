using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MW
{
    /// Puts Wick in each of his states on a bare stage at y=500, renders a 4x3 contact sheet (plus a strip of his idle
    /// fidgets) and checks the joint angles the overlay promises. Flags: -mw-poses [-mw-out dir]; or from the editor,
    /// Poses.Out = dir; Game.I.gameObject.AddComponent<Poses>().
    public class Poses : MonoBehaviour
    {
        public static string Out; public static bool Done; public static string Report = "";
        static readonly string[] States = { "idle", "run", "crouch", "jump", "puff", "float", "flail", "land", "clamber", "teeter", "slide", "blink" };
        static readonly string[] Fidgets = { "fidget_key", "fidget_tap", "fidget_moon" };
        // state -> joint, axis (x/y/z, or s for scale y), expected value
        static readonly Dictionary<string, (string j, char a, float v)[]> Expect = new Dictionary<string, (string, char, float)[]>
        {
            { "idle", new[] { ("LegL_U", 'x', 0f), ("LegL_L", 'x', 4f), ("Body", 'x', 0f) } },
            { "run", new[] { ("Body", 'x', 13f) } },
            { "crouch", new[] { ("LegL_U", 'x', -40f), ("LegR_U", 'x', -40f), ("LegL_L", 'x', 70f), ("Body", 'x', 12f) } },
            { "jump", new[] { ("LegL_U", 'x', -46f), ("LegL_L", 'x', 76.25f) } },
            { "puff", new[] { ("LegL_U", 'x', -51f), ("LegL_L", 'x', 85.6f) } },
            { "float", new[] { ("Body", 'x', -4f), ("Head", 'x', -12f) } },
            { "flail", new[] { ("Head", 'x', 10f), ("LegR_L", 'z', 0f) } },
            { "land", new[] { ("LegL_U", 'x', -30f), ("LegR_U", 'x', -30f), ("LegL_L", 'x', 59f), ("LegR_L", 'x', 59f), ("Body", 'x', 8f) } },
            { "clamber", new[] { ("Body", 'x', 18f), ("Head", 'x', -10f), ("LegL_L", 'x', 60f) } },
            { "teeter", new[] { ("Head", 'x', 15f) } },
            { "slide", new[] { ("Body", 'x', -12f), ("Head", 'x', 8f), ("LegL_U", 'x', -30f) } },
            { "blink", new[] { ("EyeL", 's', .1f), ("EyeR", 's', .1f) } },
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (Args.Has("-mw-poses")) new GameObject("Poses").AddComponent<Poses>(); }

        static float Signed(float a) => Mathf.DeltaAngle(0, a);

        IEnumerator Start()
        {
            Done = false;
            while (!Game.I || Game.I.state != Game.State.Title) yield return null;
            string dir = Out ?? Args.Get("-mw-out", Path.Combine(Application.persistentDataPath, "poses"));
            Directory.CreateDirectory(dir);
            var g = Game.I; var w = g.wick; var rig = w.GetComponent<WickRig>(); var cam = g.rig;
            Vector3 p0 = w.transform.position; float yaw0 = w.yaw; bool frozen0 = w.frozen;   // put back as found
            var was = g.state; g.state = Game.State.Ending; g.ui.Clear();
            Vector3 at = new Vector3(200, 500, 200);
            var stage = GameObject.CreatePrimitive(PrimitiveType.Cube); stage.name = "Pose stage";
            stage.transform.position = at + Vector3.down * .5f; stage.transform.localScale = new Vector3(6, 1, 6);
            stage.GetComponent<Renderer>().sharedMaterial = Kit.StandIn(new Color(.42f, .44f, .48f));
            Physics.SyncTransforms();
            cam.cinematic = true;

            var sb = new StringBuilder(); int pass = 0, checks = 0;
            const int TW = 640, TH = 480;
            var sheet = new Texture2D(TW * 4, TH * 3, TextureFormat.RGB24, false);
            var strip = new Texture2D(TW * 3, TH, TextureFormat.RGB24, false);
            var rt = new RenderTexture(TW, TH, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
            var all = new List<string>(States); all.AddRange(Fidgets);
            for (int i = 0; i < all.Count; i++)
            {
                string s = all[i];
                // on the edge, toes over it, for the teeter; in the middle for the rest
                Vector3 spot = s == "teeter" ? at + new Vector3(0, 0, 2.85f) : at;
                w.Teleport(spot + Vector3.up * .02f, 0); w.transform.position = spot; Physics.SyncTransforms();
                rig.Force(s);
                float wait = s is "teeter" or "run" ? 1.2f : .5f;
                for (float t = 0; t < wait; t += Time.unscaledDeltaTime) yield return null;
                // camera: front three-quarter, a little above
                Vector3 cp = spot + Quaternion.Euler(0, 35, 0) * Vector3.forward * 1.75f + Vector3.up * .85f;
                if (s == "fidget_key") cp = spot + Quaternion.Euler(0, 150, 0) * Vector3.forward * 1.75f + Vector3.up * .85f;
                cam.cinePos = cp; cam.cineLook = spot + Vector3.up * .48f;
                cam.transform.SetPositionAndRotation(cp, Quaternion.LookRotation(cam.cineLook - cp));
                yield return null;
                cam.transform.SetPositionAndRotation(cp, Quaternion.LookRotation(cam.cineLook - cp));

                // angles
                var line = new StringBuilder($"{s,-12} pose={rig.pose,-12}");
                foreach (var n in new[] { "Body", "Head", "LegL_U", "LegL_L", "LegR_U", "LegR_L", "ArmL_U", "ArmR_U" })
                {
                    var p = Kit.Find(w.transform, "P_" + n); if (!p) continue;
                    var e = p.localEulerAngles; line.Append($" {n}({Signed(e.x):0.0},{Signed(e.y):0.0},{Signed(e.z):0.0})");
                }
                var el = Kit.Find(w.transform, "P_EyeL"); if (el) line.Append($" eyeY {el.localScale.y:0.00}");
                if (Expect.TryGetValue(s, out var ex))
                    foreach (var (j, a, v) in ex)
                    {
                        var p = Kit.Find(w.transform, "P_" + j); checks++;
                        if (!p) { line.Append($"  [{j} MISSING]"); continue; }
                        float got = a == 's' ? p.localScale.y : Signed(a == 'x' ? p.localEulerAngles.x : a == 'y' ? p.localEulerAngles.y : p.localEulerAngles.z);
                        bool ok = Mathf.Abs(got - v) <= (a == 's' ? .02f : 3f); if (ok) pass++;
                        line.Append($"  [{j}.{a} {got:0.0} vs {v:0.0} {(ok ? "ok" : "FAIL")}]");
                    }
                if (s != rig.pose) line.Append("  [pose name FAIL]"); else { pass++; } checks++;
                sb.AppendLine(line.ToString());

                // render the tile
                var old = cam.cam.targetTexture; cam.cam.targetTexture = rt; for (int k = 0; k < 6; k++) cam.cam.Render(); cam.cam.targetTexture = old;   // a few times, so temporal history settles
                var prev = RenderTexture.active; RenderTexture.active = rt;
                if (i < States.Length) sheet.ReadPixels(new Rect(0, 0, TW, TH), (i % 4) * TW, (2 - i / 4) * TH);
                else strip.ReadPixels(new Rect(0, 0, TW, TH), (i - States.Length) * TW, 0);
                RenderTexture.active = prev;
            }
            sheet.Apply(); strip.Apply();
            File.WriteAllBytes(Path.Combine(dir, "poses.png"), sheet.EncodeToPNG());
            File.WriteAllBytes(Path.Combine(dir, "fidgets.png"), strip.EncodeToPNG());
            rt.Release(); Destroy(rt); Destroy(sheet); Destroy(strip); Destroy(stage);
            rig.Release(); w.Teleport(p0, yaw0); w.frozen = frozen0;
            sb.Insert(0, $"MW POSES {pass}/{checks} checks ok; sheet order: {string.Join(", ", States)}\n");
            Report = sb.ToString();
            File.WriteAllText(Path.Combine(dir, "poses.txt"), Report);
            Debug.Log(Report);
            g.state = was; cam.cinematic = was == Game.State.Title;
            Done = true;
            if (Args.Has("-mw-quit")) Application.Quit();
        }
    }
}
