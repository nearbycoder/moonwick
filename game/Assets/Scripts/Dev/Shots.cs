using System.Collections;
using System.IO;
using UnityEngine;

namespace MW
{
    /// A screenshot tour for checking the look: the title, then for every zone a play view from behind Wick and a wide view
    /// of the spire around him, then the moon. Flags: -mw-shots <dir> [-mw-zones 1,5,9] [-mw-node N] [-mw-quit]
    public class Shots : MonoBehaviour
    {
        IEnumerator Start()
        {
            var g = Game.I; var c = g.course; var w = g.wick; var rig = g.rig;
            string dir = OutDir ?? Args.Get("-mw-shots", "Shots"); if (dir.StartsWith("-")) dir = "Shots";
            Directory.CreateDirectory(dir);
            yield return new WaitForSeconds(.5f);

            int only = (int)Args.F("-mw-node", -1);
            if (only >= 0)
            {
                yield return At(c.nodes[Mathf.Clamp(only, 0, c.nodes.Count - 1)], dir, $"node{only:0000}");
                Done(); yield break;
            }

            // title
            g.ToTitle(); yield return new WaitForSeconds(2.5f);
            yield return Grab(dir, "00_title");
            g.state = Game.State.Play; rig.cinematic = false; g.ui.Hud();

            string zones = string.IsNullOrEmpty(Only) ? Args.Get("-mw-zones", null) : Only;
            foreach (var z in Zones.All)
            {
                if (zones != null && !("," + zones + ",").Contains("," + (z.index + 1) + ",")) continue;
                Node pick = null;
                foreach (var n in c.nodes) if (n.zone == z && n.Land.y > Mathf.Lerp(z.y0, z.y1, .45f)) { pick = n; break; }
                if (pick == null) continue;
                yield return At(pick, dir, $"{z.index + 1:00}_{z.id}");
            }
            // the moon
            if (c.moonWick)
            {
                var top = c.moonWick.position;
                w.Teleport(c.nodes[^1].Land + Vector3.up * .05f, w.yaw); w.frozen = true;
                g.zoneIndex = -1; yield return null;
                rig.cinematic = true; rig.cinePos = top + new Vector3(70, -10, -70); rig.cineLook = top + Vector3.down * 25;
                yield return new WaitForSeconds(2.5f);
                yield return Grab(dir, "13_moon");
            }
            Done();
        }

        IEnumerator At(Node n, string dir, string name)
        {
            var g = Game.I; var w = g.wick; var rig = g.rig; var c = g.course;
            var next = n.index + 1 < c.nodes.Count ? c.nodes[n.index + 1] : n;
            Vector3 face = (next.Land - n.Land).Flat();
            float yaw = face.sqrMagnitude > .01f ? Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg : w.yaw;
            w.frozen = false; w.Teleport(n.Land + Vector3.up * .05f, yaw);
            rig.cinematic = false; rig.Snap(yaw); rig.pitch = 8;
            yield return new WaitForSeconds(1.6f);
            w.frozen = true;
            yield return Grab(dir, name + "_play");
            // wide: off to the side and below, looking up the spire
            Vector3 p = n.Land, outward = new Vector3(p.x, 0, p.z).normalized; if (outward.sqrMagnitude < .1f) outward = Vector3.forward;
            rig.cinematic = true;
            rig.cinePos = p + outward * 34 + Vector3.Cross(Vector3.up, outward) * 12 + Vector3.down * 6;
            rig.cineLook = p + Vector3.up * 12;
            rig.transform.position = rig.cinePos; rig.transform.LookAt(rig.cineLook);
            yield return new WaitForSeconds(1.2f);
            g.ui.Clear();
            yield return Grab(dir, name + "_wide");
            g.ui.Hud(); rig.cinematic = false;
        }

        public static string OutDir, Only;
        static IEnumerator Grab(string dir, string name)
        {
            yield return null;
            string path = Path.GetFullPath(Path.Combine(dir, name + ".png"));
            Shot.Take(path);
            Debug.Log("MW SHOT " + path);
        }

        static void Done()
        {
            Debug.Log("MW SHOTS done");
            if (Args.Has("-mw-quit")) Application.Quit();
        }
    }
}
