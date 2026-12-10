using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace MW
{
    /// Captures every menu page and settings tab at several screen shapes, with the layout check on each.
    /// Flags: -mw-pages <dir> [-mw-quit]; in the editor: Pages.Run(dir, "1920x1080,1024x768").
    public class Pages : MonoBehaviour
    {
        public static string Dir, Sizes = "1920x1080,1024x768", Only;
        public static string Summary = "";
        public static readonly string[] All = { "title", "hud", "pause", "settings0", "settings1", "settings2", "settings3", "stats", "confirm", "credits", "loading" };

        public static void Run(string dir, string sizes = null, string only = null)
        {
            Dir = dir; if (sizes != null) Sizes = sizes; Only = only; Summary = "";
            Game.I.gameObject.AddComponent<Pages>();
        }

        IEnumerator Start()
        {
            string dir = Dir ?? Args.Get("-mw-pages", "Pages"); Directory.CreateDirectory(dir);
            var g = Game.I; var sb = new StringBuilder(); int bad = 0;
            var keep = g.state;
            foreach (var p in All)
            {
                if (Only != null && !("," + Only + ",").Contains("," + p + ",")) continue;
                if (p == "hud") { g.state = Game.State.Play; g.rig.cinematic = false; }
                else if (p != "title") g.state = Game.State.Paused;
                g.ui.ShowPage(p);
                yield return null; yield return null;
                foreach (var size in Sizes.Split(','))
                {
                    var wh = size.Split('x'); int w = int.Parse(wh[0]), h = int.Parse(wh[1]);
                    Shot.Take(Path.Combine(dir, $"{p}_{w}x{h}.png"), true, w, h, true);
                    if (!Shot.LastLayout.StartsWith("MW LAYOUT ok")) bad++;
                    sb.AppendLine(Shot.LastLayout);
                    yield return null;
                }
                if (p == "loading") g.ui.Loading(false);
            }
            g.state = keep; if (keep == Game.State.Title) g.ToTitle();
            Summary = $"MW PAGES done, {bad} with problems\n" + sb;
            File.WriteAllText(Path.Combine(dir, "layout.txt"), Summary);
            Debug.Log(Summary);
            Destroy(this);
            if (Args.Has("-mw-quit")) Application.Quit();
        }
    }
}
