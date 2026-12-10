using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace MW
{
    /// Captures every menu page and settings tab, the HUD (alone, with the touch overlay, and with every lane filled at
    /// once) at several screen shapes, with the layout check on each, the title's text contrast against what's behind
    /// it, and the rail's beacon ticks against the save. Flags: -mw-pages <dir> [-mw-sizes WxH,...] or -mw-layouts <dir>
    /// (every shape below), [-mw-quit]; in the editor: Pages.Run(dir, Pages.Layouts).
    public class Pages : MonoBehaviour
    {
        public static string Dir, Sizes = "1920x1080,1024x768", Only;
        public static string Summary = "";
        public const string Layouts = "1920x1080,2560x1600,3440x1440,1024x768,2556x1179,2360x1640,2400x1080,1640x2360";   // the last: an iPad held upright (iPad windows can be any shape)
        public static readonly string[] All = { "title", "hud", "hudtouch", "lanes", "pause", "settings0", "settings1", "settings2", "settings3", "stats", "confirm", "credits", "loading", "error" };
        /// Notches and home bars (left, right, bottom, top, in pixels): an iPhone 15 Pro held sideways.
        static Vector4 Insets(int w, int h) => w == 2556 && h == 1179 ? new Vector4(59, 59, 21, 0) : Vector4.zero;

        public static void Run(string dir, string sizes = null, string only = null)
        {
            Dir = dir; if (sizes != null) Sizes = sizes; Only = only; Summary = "";
            Game.I.gameObject.AddComponent<Pages>();
        }

        IEnumerator Start()
        {
            string dir = Dir ?? Args.Get("-mw-pages", "Pages"); Directory.CreateDirectory(dir);
            var g = Game.I; var sb = new StringBuilder(); int bad = 0;
            var keep = g.state; bool sandbox = Save.Sandbox; Save.Sandbox = true;   // whatever the pages write goes to the test files
            var device = In.Last;
            foreach (var p in All)
            {
                if (Only != null && !("," + Only + ",").Contains("," + p + ",")) continue;
                if (p.StartsWith("hud") || p == "lanes") { g.state = Game.State.Play; g.rig.cinematic = false; }
                else if (p != "title") g.state = Game.State.Paused;
                else { g.ToTitle(); yield return new WaitForSecondsRealtime(.3f); }
                In.Last = p == "hudtouch" ? Device.Touch : Device.Keyboard;   // the touch overlay and the menu bullet follow the last device
                g.ui.ShowPage(p);
                yield return null; yield return null;
                foreach (var size in Sizes.Split(','))
                {
                    var wh = size.Split('x'); int w = int.Parse(wh[0]), h = int.Parse(wh[1]);
                    Ui.SafeInsets = Insets(w, h);
                    g.ui.Fit(w, h);
                    if (p == "title") g.TitleCamera(true);
                    Shot.Laid = null;
                    List<(string, RectInt, Color)> boxes = null;
                    if (p == "title") Shot.Laid = () => boxes = TitleBoxes(w, h);
                    string path = Path.Combine(dir, $"{p}_{w}x{h}.png");
                    Shot.Take(path, true, w, h, true);
                    if (!Shot.LastLayout.StartsWith("MW LAYOUT ok")) bad++;
                    sb.AppendLine(Shot.LastLayout);
                    if (boxes != null) { var c = Contrast(path, boxes, w); if (c.Contains("FAIL")) bad++; sb.Append(c); }
                    if (p == "hud") { var ticks = g.ui.RailReport(out bool ok); string l = $"MW RAIL {w}x{h} {(ok ? "ok" : "FAIL")} beacon {Save.Data.beacon}: {ticks}"; Debug.Log(l); sb.AppendLine(l); if (!ok) bad++; }
                    Ui.SafeInsets = Vector4.zero;
                    yield return null;
                }
                if (p == "loading") g.ui.Loading(false);
                if (p == "lanes" || p == "hudtouch") g.ui.ShowPage("hud");
            }
            g.ui.Lanes(false);
            g.state = keep; if (keep == Game.State.Title) g.ToTitle();
            Summary = $"MW PAGES done, {bad} with problems\n" + sb;
            File.WriteAllText(Path.Combine(dir, "layout.txt"), Summary);
            Debug.Log(Summary);
            Save.Sandbox = sandbox; In.Last = device;
            Destroy(this);
            if (Args.Has("-mw-quit")) Application.Quit();
        }

        /// The title's words, as pixel boxes around their glyphs (y from the bottom), with the colour they're drawn in.
        static List<(string name, RectInt box, Color colour)> TitleBoxes(int w, int h)
        {
            var list = new List<(string, RectInt, Color)>();
            var ui = Ui.I; var root = (RectTransform)ui.transform; var c = new Vector3[4];
            foreach (var t in ui.GetComponentsInChildren<Text>(false))
            {
                if (string.IsNullOrEmpty(t.text) || !t.isActiveAndEnabled) continue;
                float seen = t.color.a; foreach (var cg in t.GetComponentsInParent<CanvasGroup>()) seen *= cg.alpha;
                if (seen < .05f) continue;   // a faded-out card or toast still holding its words
                string n = t.name == "Text" ? t.text : t.name; if (n == "Version") continue;
                t.rectTransform.GetWorldCorners(c);
                Vector2 a = root.InverseTransformPoint(c[0]), b = root.InverseTransformPoint(c[2]);
                float pw = Mathf.Min(t.preferredWidth, b.x - a.x), ph = Mathf.Min(t.preferredHeight * .78f, b.y - a.y);   // glyphs sit inside the line height
                int al = (int)t.alignment; float ax = al % 3 * .5f, ay = 1 - al / 3 * .5f;
                float x0 = Mathf.Lerp(a.x, b.x - pw, ax), y0 = Mathf.Lerp(a.y, b.y - ph, ay);
                var r = root.rect; float sx = w / r.width, sy = h / r.height;
                list.Add((n, new RectInt(Mathf.RoundToInt((x0 - r.xMin) * sx), Mathf.RoundToInt((y0 - r.yMin) * sy), Mathf.RoundToInt(pw * sx), Mathf.RoundToInt(ph * sy)), t.color));
            }
            return list;
        }

        /// WCAG contrast of each title text against the 8 px of picture around its glyph box: the mean, and the 95th
        /// percentile of brightness (the worst of the background). Needs 4.5:1 at the 95th percentile.
        static string Contrast(string path, List<(string name, RectInt box, Color colour)> boxes, int w)
        {
            var tex = new Texture2D(2, 2); tex.LoadImage(File.ReadAllBytes(path)); int W = tex.width, H = tex.height; var px = tex.GetPixels32(); Object.Destroy(tex);
            static float Lin(float c) => c <= .04045f ? c / 12.92f : Mathf.Pow((c + .055f) / 1.055f, 2.4f);
            static float Lum(Color c) => .2126f * Lin(c.r) + .7152f * Lin(c.g) + .0722f * Lin(c.b);
            var sb = new StringBuilder();
            foreach (var (name, b, colour) in boxes)
            {
                var ring = new List<float>(); var mix = new List<Color>();
                for (int y = b.yMin - 8; y < b.yMax + 8; y++) for (int x = b.xMin - 8; x < b.xMax + 8; x++)
                    {
                        if (x < 0 || y < 0 || x >= W || y >= H) continue;
                        if (x >= b.xMin && x < b.xMax && y >= b.yMin && y < b.yMax) continue;
                        Color p = px[y * W + x]; ring.Add(Lum(p)); mix.Add(p);
                    }
                if (ring.Count == 0) continue;
                ring.Sort(); float mean = 0; foreach (var l in ring) mean += l; mean /= ring.Count; float p95 = ring[(int)(ring.Count * .95f)];
                // the text's own colour over that background (its alpha blends it in)
                Color bg = Color.black; foreach (var m in mix) bg += m; bg /= mix.Count;
                float lt = Lum(Color.Lerp(bg, colour, colour.a));
                float cMean = (Mathf.Max(lt, mean) + .05f) / (Mathf.Min(lt, mean) + .05f), cWorst = (Mathf.Max(lt, p95) + .05f) / (Mathf.Min(lt, p95) + .05f);
                string l2 = $"MW CONTRAST {W}x{H} {(cWorst >= 4.5f ? "ok" : "FAIL")} '{(name.Length > 28 ? name.Substring(0, 28) : name)}' {cWorst:0.0}:1 (mean {cMean:0.0}:1)";
                Debug.Log(l2); sb.AppendLine(l2);
            }
            return sb.ToString();
        }
    }
}
