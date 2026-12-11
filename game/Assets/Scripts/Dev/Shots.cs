using System.Collections;
using System.IO;
using UnityEngine;

namespace MW
{
    /// A screenshot tour for checking the look: the title, then for every zone a play view from behind Wick and a wide view
    /// of the spire around him, then the moon. Flags: -mw-shots <dir> [-mw-zones 1,5,9] [-mw-node N] [-mw-quit]
    /// (or Shots.Nodes, a list of nodes to shoot, set from an eval: tools/seqshots.sh shoots every sequence)
    public class Shots : MonoBehaviour
    {
        IEnumerator Start()
        {
            var g = Game.I; var c = g.course; var w = g.wick; var rig = g.rig;
            string dir = OutDir ?? Args.Get("-mw-shots", "Shots"); if (dir.StartsWith("-")) dir = "Shots";
            Directory.CreateDirectory(dir);
            yield return new WaitForSeconds(.5f);

            if (Mode == "mechs" || Args.Has("-mw-mechs")) { yield return Mechs(dir); Done(); yield break; }
            if (Mode == "beacons" || Args.Has("-mw-beacons")) { yield return Beacons(dir); Done(); yield break; }

            if (Nodes != null)
            {
                // a list of nodes, e.g. the first hop of every sequence (Shots.Nodes = ...; set from an eval)
                foreach (var (i, name) in Nodes) yield return At(c.nodes[Mathf.Clamp(i, 0, c.nodes.Count - 1)], dir, name);
                Nodes = null; Done(); yield break;
            }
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

        public static string OutDir, Only, Mode;
        public static System.Collections.Generic.List<(int node, string name)> Nodes;

        // ---------------------------------------------------------------- -mw-mechs: every hazard caught mid-telegraph

        static Piece FindPiece(Mech m, System.Func<Piece, bool> ok = null)
        {
            foreach (var p in Course.I.pieces) if (p && p.mech == m && p.node > 0 && (ok == null || ok(p))) return p;
            foreach (var p in Piece.Active) if (p && p.mech == m && (ok == null || ok(p))) return p;
            return null;
        }
        /// Sets the mechanic clock so `phase + T` sits at `c` in a cycle of `len` seconds.
        static void ClockTo(Piece p, float c, float len) { World.T += Mathf.Repeat(c - (World.T + p.phase), len); }

        /// Parks Wick 6 m from the piece (frozen, in the air if need be) with the camera behind him looking at it.
        static IEnumerator Park(Piece p, Vector3 look, float away = 6, float settle = .4f)
        {
            var g = Game.I; var w = g.wick; var rig = g.rig;
            Vector3 from = p.node > 0 ? Course.I.nodes[p.node - 1].Land : look - p.transform.forward * 6;
            Vector3 d = (look - from).Flat(); d = d.sqrMagnitude > .01f ? d.normalized : Vector3.forward;
            Vector3 at = look - d * away; at.y = Mathf.Min(look.y, at.y + 1);
            w.frozen = false; w.Teleport(at, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); w.frozen = true; w.extForce = Vector3.zero;
            g.zoneIndex = -1;
            rig.cinematic = true; rig.cinePos = at - d * 4.5f + Vector3.up * 2.4f + Vector3.Cross(Vector3.up, d) * 1.5f; rig.cineLook = look;
            rig.transform.position = rig.cinePos; rig.transform.LookAt(rig.cineLook);
            yield return new WaitForSeconds(settle);
        }
        static IEnumerator Stand(Node n, Vector3 look, float camAway = 7)
        {
            var g = Game.I; var w = g.wick; var rig = g.rig;
            Vector3 d = (look - n.Land).Flat(); if (d.sqrMagnitude < .5f) d = n.Land.Flat().normalized; d.Normalize();
            w.frozen = false; w.Teleport(n.Land + Vector3.up * .05f, 0); w.extForce = Vector3.zero; g.zoneIndex = -1;
            Vector3 side = Vector3.Cross(Vector3.up, d);
            rig.cinematic = true; rig.cinePos = n.Land - d * camAway + side * 3 + Vector3.up * 3.2f; rig.cineLook = look;
            rig.transform.position = rig.cinePos; rig.transform.LookAt(rig.cineLook);
            yield return null;
        }

        // ---------------------------------------------------------------- -mw-beacons: beams, the next glimmer, the ignition
        IEnumerator Beacons(string dir)
        {
            var g = Game.I; var c = g.course; var w = g.wick; var rig = g.rig;
            g.state = Game.State.Play; g.ui.Clear(); Save.Data.zonesSeen = -1; Keeper.I.Hush();
            int k = 0;
            foreach (int zi in new[] { 5, 8, 10 })
            {
                // the highest beacon in that zone that has one above it
                int n = -1; for (int i = 0; i + 1 < c.beacons.Count; i++) if (c.beacons[i].node != null && c.beacons[i].node.zone.index == zi) n = i;
                if (n < 0) continue;
                Save.Data.beacon = n; for (int i = 0; i < c.beacons.Count; i++) c.beacons[i].SetLit(i <= n, false);
                var b = c.beacons[n]; Vector3 at = b.transform.position, outw = at.Flat().normalized;
                w.frozen = true; w.Teleport(b.Spawn, b.Face);
                rig.cinematic = true;
                rig.cinePos = at + Vector3.down * 60 + outw * 30; rig.cineLook = at + Vector3.up * 8;
                rig.transform.position = rig.cinePos; rig.transform.LookAt(rig.cineLook);
                yield return new WaitForSeconds(.6f);
                Debug.Log($"MW beams active {Beacon.ActiveBeams} (z{zi + 1} up, beacon {n})");
                yield return Grab(dir, $"b{++k:00}_z{zi + 1:00}_up");
                rig.cinePos = at + Vector3.up * 30 + outw * 18; rig.cineLook = at + Vector3.down * 30;
                rig.transform.position = rig.cinePos; rig.transform.LookAt(rig.cineLook);
                yield return new WaitForSeconds(.6f);
                Debug.Log($"MW beams active {Beacon.ActiveBeams} (z{zi + 1} down)");
                yield return Grab(dir, $"b{++k:00}_z{zi + 1:00}_down");
                // the next one: its glimmer, then lighting it
                var nx = c.beacons[n + 1]; Vector3 na = nx.transform.position, side = Vector3.Cross(Vector3.up, na.Flat().normalized);
                rig.cinePos = na + na.Flat().normalized * 16 + side * 6 + Vector3.up * 3; rig.cineLook = na + Vector3.up * 6;
                rig.transform.position = rig.cinePos; rig.transform.LookAt(rig.cineLook);
                yield return new WaitForSeconds(.5f); yield return Grab(dir, $"b{++k:00}_z{zi + 1:00}_next");
                rig.cineLook = na + Vector3.up * 1.5f; rig.transform.LookAt(rig.cineLook);
                nx.SetLit(true, true); Save.Data.beacon = n + 1;
                yield return new WaitForSeconds(.25f); yield return Grab(dir, $"b{++k:00}_z{zi + 1:00}_ignite");
                yield return new WaitForSeconds(.5f); yield return Grab(dir, $"b{++k:00}_z{zi + 1:00}_ignite2");
            }
            w.frozen = false; rig.cinematic = false; g.ui.Hud();
        }

        IEnumerator Mechs(string dir)
        {
            var g = Game.I; var c = g.course; var w = g.wick;
            g.state = Game.State.Play; g.ui.Clear(); Save.Data.zonesSeen = -1; Keeper.I.Hush();
            Piece p;
            // the horn breathing in, then blowing
            if (p = FindPiece(Mech.Horn))
            {
                yield return Park(p, p.volBase + p.volDir * 5, 9);
                Game.I.rig.cinePos = p.volBase + Vector3.Cross(Vector3.up, p.volDir) * 12 + p.volDir * 6 + Vector3.up * 4; Game.I.rig.cineLook = p.volBase + p.volDir * 6;
                Game.I.rig.transform.position = Game.I.rig.cinePos; Game.I.rig.transform.LookAt(Game.I.rig.cineLook);
                ClockTo(p, 3.1f, 5.5f); yield return new WaitForSeconds(.65f); yield return Grab(dir, "m01_horn_inhale");
                yield return new WaitForSeconds(.6f); yield return Grab(dir, "m02_horn_blast");
            }
            // a rod charging (its knock tube filling), then the strike
            if (p = FindPiece(Mech.Lightning))
            {
                yield return Park(p, p.volBase + Vector3.down * 2, 9);
                ClockTo(p, 5.3f, 7.5f); yield return new WaitForSeconds(.75f); yield return Grab(dir, "m03_rod_charge");
                while (Mathf.Repeat(World.T + p.phase, 7.5f) < 6.4f) yield return null;
                yield return Grab(dir, "m04_rod_strike");
            }
            // standing on sugar
            if (p = FindPiece(Mech.Crumble))
            {
                var n = c.nodes[p.node]; yield return Stand(n, p.bounds.center);
                yield return new WaitForSeconds(.6f); yield return Grab(dir, "m05_crumble");
            }
            // a book about to slam
            if (p = FindPiece(Mech.Flap, q => q.flaps != null && q.flaps.Length > 0))
            {
                yield return Park(p, p.bounds.center, 7);
                ClockTo(p, 2.92f, 6.8f); yield return new WaitForSeconds(.25f); yield return Grab(dir, "m06_flap_shudder");
            }
            // dropped onto a drum
            if (p = FindPiece(Mech.Bounce, q => q.def.part == null))
            {
                var n = c.nodes[p.node]; yield return Stand(n, p.bounds.center, 8);
                w.Teleport(n.Land + Vector3.up * 3, 0);
                float t0 = Time.time; bool down = false;
                while (Time.time - t0 < 3) { if (w.vel.y < -1) down = true; if (down && w.vel.y > 4) break; yield return null; }
                yield return new WaitForSeconds(.08f); yield return Grab(dir, "m07_bounce");
            }
            // under icicles: the crack and the drop
            Piece ic = null; Node under = null;
            foreach (var q in Piece.Active) if (q && q.mech == Mech.Icicle && q.node < 0)
            {
                foreach (var n in c.nodes) if (n.zone.index == 9 && (n.Land - q.mover.position).Flat().magnitude < 1.5f && q.mover.position.y - n.Land.y < 12 && q.mover.position.y > n.Land.y) { ic = q; under = n; break; }
                if (ic) break;
            }
            if (ic)
            {
                yield return Stand(under, under.Land + Vector3.up * 4, 9);
                var rig = g.rig; Vector3 sd = Vector3.Cross(Vector3.up, under.Land.Flat().normalized);
                rig.cinePos = under.Land + under.Land.Flat().normalized * 8 + sd * 5 + Vector3.up * 1.2f; rig.cineLook = under.Land + Vector3.up * 3.5f;
                rig.transform.position = rig.cinePos; rig.transform.LookAt(rig.cineLook);
                yield return new WaitForSeconds(.35f); yield return Grab(dir, "m08_icicle_crack");
                yield return new WaitForSeconds(.32f); yield return Grab(dir, "m09_icicle_drop");
            }
            // a gust in the orchard: the tell, then the push
            Node orchard = null; foreach (var n in c.nodes) if (n.zone.wind > 0 && n.Land.y > n.zone.y0 + 40) { orchard = n; break; }
            if (orchard != null)
            {
                var nx = c.nodes[orchard.index + 1];
                yield return Stand(orchard, nx.Land + Vector3.up, 9);
                World.T += Mathf.Repeat(-World.T + .1f, Gust.Cycle); g.node = orchard.index;
                yield return new WaitForSeconds(1.0f); yield return Grab(dir, "m10_gust_tell");
                yield return new WaitForSeconds(1.0f); yield return Grab(dir, "m11_gust_blow");
            }
            // hot air
            if (p = FindPiece(Mech.Updraft))
            {
                yield return Park(p, p.volBase + Vector3.up * 4, 8, 1.2f);
                yield return Grab(dir, "m12_updraft");
            }
            w.frozen = false; g.rig.cinematic = false; g.ui.Hud();
        }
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
