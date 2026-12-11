using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MW
{
    /// Marketing captures for the website, the README and the trailer (tools/marketing.sh drives it).
    ///   stills: for each zone a hero view from just behind and below Wick looking up the climb, a view of his face,
    ///           and a wide view of the spire; plus the whole spire, the title backdrop and the moon. No UI.
    ///   clips:  for each zone, Wick climbs a few hops on autopilot (the same steering as Bot, but he walks between
    ///           hops instead of teleporting) while the follow camera trails him. Frames go to <dir>/clips/<zone>/.
    ///   ascent (opt-in, not part of "all"): a slow camera rise up the spire. Only the zones near the camera are loaded, so it is mostly sky.
    /// Set the statics, then add the component:  MW.Promo.OutDir="..."; MW.Promo.Mode="stills"; MW.Game.I.gameObject.AddComponent<MW.Promo>();
    /// Logs "MW PROMO done" when finished. Never writes the player's save.
    [DefaultExecutionOrder(-190)]
    public class Promo : MonoBehaviour
    {
        public static string OutDir = "Promo", Mode = "all", Only = "";
        public static int W = 2560, H = 1440, ClipW = 1280, ClipH = 720, AscentW = 1920, AscentH = 1080, Hops = 8;
        public static float ClipSecs = 14, AscentSecs = 36;

        RenderTexture rt; Texture2D tex;

        IEnumerator Start()
        {
            var g = Game.I; var c = g.course; var w = g.wick; var rig = g.rig;
            g.testing = true;                       // never save
            Directory.CreateDirectory(OutDir);
            Gfx.Apply(0);
            Application.targetFrameRate = -1; QualitySettings.vSyncCount = 0;
            yield return null;

            bool all = Mode == "all";
            if (all || Mode.Contains("stills")) yield return Stills(true);
            else if (Mode.Contains("spire")) yield return Stills(false);
            if (all || Mode.Contains("clips")) yield return Clips();
            if (all || Mode.Contains("reel")) yield return Reel();
            if (Mode.Contains("ascent")) yield return Ascent();

            Time.captureDeltaTime = 0; In.Bot = false; In.Move = Vector2.zero; In.Jump = In.JumpDown = false;
            rig.cinematic = false; w.frozen = false; SetZones(true, -1);
            if (rt) { rt.Release(); Destroy(rt); }
            Debug.Log("MW PROMO done");
            if (Args.Has("-mw-quit")) Application.Quit();
            Destroy(this);
        }

        bool Want(Zone z) => string.IsNullOrEmpty(Only) || ("," + Only + ",").Contains("," + (z.index + 1) + ",");

        // ---------------------------------------------------------------- stills

        /// zones: false skips the per-zone pictures and takes only the title, the spire and the moon.
        IEnumerator Stills(bool zones)
        {
            var g = Game.I; var c = g.course; var w = g.wick; var rig = g.rig;

            // the title backdrop, with and without the menu
            if (string.IsNullOrEmpty(Only))
            {
                Node mid = c.nodes[c.nodes.Count * 3 / 4];
                w.frozen = false; w.Teleport(mid.Land + Vector3.up * .05f, w.yaw); w.frozen = true;
                g.ToTitle(); yield return new WaitForSeconds(3f);
                Grab("title_ui", W, H, true);
                g.ui.Clear(); yield return null;
                Grab("title", W, H, false);
                g.state = Game.State.Play; g.ui.Clear();
            }

            g.state = Game.State.Play; g.ui.Clear();
            foreach (var z in global::MW.Zones.All)
            {
                if (!zones || !Want(z)) continue;
                var list = new List<Node>(); foreach (var n in c.nodes) if (n.zone == z) list.Add(n);
                if (list.Count < 4) continue;
                string id = $"{z.index + 1:00}_{z.id}";
                g.zoneIndex = -1; SetZones(false, z.index);
                // two stops in the zone: one for the climb views, one for the face
                int ia = (int)(list.Count * .55f), ib = (int)(list.Count * .3f);
                Node a = list[ia], b = list[ib];
                yield return Pose(a);
                for (int k = 1; k < 5 && !g.wick.grounded && ia + k < list.Count; k++) { a = list[ia + k]; yield return Pose(a); }
                // boxed in (crystals, walls): walk on to a stop with a clear view, for a few stops at most
                for (int k = 1; k < 8 && ia + k < list.Count && !(g.wick.grounded && HeroSpot(a, out _, out _)); k++) { a = list[ia + k]; yield return Pose(a); }
                yield return Hero(a, id + "_hero");
                yield return Hero(a, id + "_tall", 1080, 1920);
                yield return Pose(b);
                for (int k = 1; k < 5 && !g.wick.grounded && ib + k < list.Count; k++) { b = list[ib + k]; yield return Pose(b); }
                yield return Face(b, id + "_face");
                yield return Wide(a, id + "_wide");
            }

            if (string.IsNullOrEmpty(Only))
            {
                // the whole spire from a long way off, every zone switched on
                SetZones(true, -1);
                Node top = c.nodes[^1];
                float hgt = top.Land.y;
                w.frozen = false; w.Teleport(c.nodes[c.nodes.Count / 2].Land + Vector3.up * .05f, w.yaw); w.frozen = true;
                rig.cinematic = true;
                foreach (var (name, y, look, dist) in new[] { ("spire_low", 40f, 130f, 120f), ("spire_mid", 600f, 680f, 110f), ("spire_top", 1150f, 1260f, 110f) })
                {
                    Vector3 at = Axis(look), pos = Axis(y) + new Vector3(dist * .7f, 0, -dist * .7f); pos.y = y;
                    Place(pos, at, 58);
                    yield return new WaitForSeconds(1.2f);
                    Grab(name, W, H, false);
                }
                SetZones(false, -1);
                // the moon from below
                if (c.moonWick)
                {
                    var m = c.moonWick.position;
                    w.frozen = false; w.Teleport(top.Land + Vector3.up * .05f, w.yaw); w.frozen = true;
                    g.zoneIndex = -1; SetZones(false, global::MW.Zones.All.Count - 1);
                    Place(m + new Vector3(70, -10, -70), m + Vector3.down * 25, 58); yield return new WaitForSeconds(1.5f);
                    Grab("moon", W, H, false);
                }
            }
            rig.cam.fieldOfView = rig.baseFov;
        }

        IEnumerator Pose(Node n)
        {
            var g = Game.I; var w = g.wick; var c = g.course;
            var next = n.index + 1 < c.nodes.Count ? c.nodes[n.index + 1] : n;
            Vector3 face = (next.Land - n.Land).Flat();
            float yaw = face.sqrMagnitude > .01f ? Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg : w.yaw;
            w.frozen = false; w.Teleport(n.Land + Vector3.up * .05f, yaw);
            g.rig.cinematic = false; g.rig.Snap(yaw);
            yield return new WaitForSeconds(1.4f);   // let him land, the sky and probes catch up
            w.frozen = true;
        }

        /// Just behind, beside and below Wick, looking past him up the climb.
        IEnumerator Hero(Node n, string name, int ww = 0, int hh = 0)
        {
            HeroSpot(n, out var pos, out var look);
            Place(pos, look, 54);
            yield return new WaitForSeconds(.6f);
            Grab(name, ww > 0 ? ww : W, hh > 0 ? hh : H, false);
        }

        /// Just behind and below Wick, looking up the climb. False when every candidate spot is boxed in.
        static bool HeroSpot(Node n, out Vector3 pos, out Vector3 look)
        {
            var g = Game.I; var w = g.wick; var c = g.course;
            Vector3 p = w.transform.position, head = p + Vector3.up * .9f;
            var next = n.index + 2 < c.nodes.Count ? c.nodes[n.index + 2] : n;
            Vector3 fwd = Quaternion.Euler(0, w.yaw, 0) * Vector3.forward, right = Vector3.Cross(Vector3.up, fwd);
            Vector3 up = (next.Land - p);
            var tries = new[] { -fwd * 3.4f + right * 1.4f + Vector3.down * .3f, -fwd * 3.4f - right * 1.4f + Vector3.down * .3f,
                                -fwd * 2.8f + right * 2.2f + Vector3.up * .4f, -fwd * 2.8f - right * 2.2f + Vector3.up * .4f, -fwd * 2.2f + Vector3.up * 1.2f };
            look = head + fwd * 5 + Vector3.up * (1.3f + Mathf.Clamp(up.y, 0, 6) * .3f);
            pos = Clear(head, tries, look);
            return cleared;
        }

        /// In front of Wick, a little above, so you can see his face and the drop behind him.
        IEnumerator Face(Node n, string name)
        {
            var g = Game.I; var w = g.wick;
            Vector3 p = w.transform.position, head = p + Vector3.up * .85f;
            Vector3 fwd = Quaternion.Euler(0, w.yaw, 0) * Vector3.forward, right = Vector3.Cross(Vector3.up, fwd);
            var tries = new[] { fwd * 2.6f + right * 1.2f + Vector3.up * .25f, fwd * 2.6f - right * 1.2f + Vector3.up * .25f, fwd * 2f + Vector3.up * .6f,
                                right * 2.6f + Vector3.up * .3f, -right * 2.6f + Vector3.up * .3f };
            Vector3 pos = Clear(head, tries);
            Place(pos, head - Vector3.up * .15f, 46);
            yield return new WaitForSeconds(.6f);
            Grab(name, W, H, false);
        }

        /// Off to the side and below, looking up the spire.
        IEnumerator Wide(Node n, string name)
        {
            Vector3 p = n.Land, outward = new Vector3(p.x, 0, p.z).normalized; if (outward.sqrMagnitude < .1f) outward = Vector3.forward;
            Place(p + outward * 36 + Vector3.Cross(Vector3.up, outward) * 13 + Vector3.down * 7, p + Vector3.up * 13, 60);
            yield return new WaitForSeconds(1f);
            Grab(name, W, H, false);
        }

        /// The first camera spot that Wick can be seen from and that can see what it looks at: the way out from his head
        /// is open, and so is the view from the spot to the look point (a crystal right in front of the lens counts).
        static bool cleared;
        static Vector3 Clear(Vector3 from, Vector3[] offsets, Vector3? look = null)
        {
            cleared = true;
            foreach (var o in offsets)
            {
                if (Physics.SphereCast(from, .3f, o.normalized, out _, o.magnitude + .3f, Wick.Mask, QueryTriggerInteraction.Ignore)) continue;
                Vector3 pos = from + o;
                if (look.HasValue)
                {
                    Vector3 d = look.Value - pos; float len = d.magnitude;
                    if (len > .5f && Physics.SphereCast(pos, .2f, d / len, out _, Mathf.Min(len, 6), Wick.Mask, QueryTriggerInteraction.Ignore)) continue;
                }
                return pos;
            }
            cleared = false;
            return from + offsets[0].normalized * 1.2f;
        }

        void Place(Vector3 pos, Vector3 look, float fov)
        {
            var rig = Game.I.rig;
            rig.cinematic = true; rig.cinePos = pos; rig.cineLook = look;
            rig.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos));
            rig.cam.fieldOfView = fov;
        }

        /// Turns zone roots on: all of them, or the one we're in and its neighbours (as the game does).
        void SetZones(bool every, int around)
        {
            var roots = Game.I.course.zoneRoots; if (roots == null) return;
            for (int i = 0; i < roots.Length; i++)
                roots[i].gameObject.SetActive(every || around < 0 || Mathf.Abs(i - around) <= 1 || i == roots.Length - 1 && around >= 9);
        }

        // ---------------------------------------------------------------- clips

        IEnumerator Clips()
        {
            var g = Game.I; var c = g.course; var w = g.wick; var rig = g.rig;
            g.state = Game.State.Play; g.ui.Clear(); rig.cam.fieldOfView = rig.baseFov;
            foreach (var z in global::MW.Zones.All)
            {
                if (!Want(z)) continue;
                var list = new List<Node>(); foreach (var n in c.nodes) if (n.zone == z) list.Add(n);
                if (list.Count < Hops + 2) continue;
                string id = $"{z.index + 1:00}_{z.id}";
                string dir = Path.Combine(OutDir, "clips", id);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Directory.CreateDirectory(dir);
                g.zoneIndex = -1; SetZones(false, z.index);
                int start = list[(int)(list.Count * .4f)].index;
                yield return Climb(start, start + Hops, dir);
            }
        }

        enum Phase { Walk, Run, Air, Done }
        Phase phase; float t; Node from, to; Vector3 target; float lowY; bool ok; string why;

        IEnumerator Climb(int a, int b, string dir)
        {
            var g = Game.I; var c = g.course; var w = g.wick; var rig = g.rig;
            In.Bot = true;
            Time.captureDeltaTime = 1 / 60f;
            var cuts = new StringBuilder();
            int frame = 0, saved = 0;
            float maxT = ClipSecs;
            // start standing on the first stop, the camera behind
            var first = c.nodes[a];
            Vector3 d0 = (c.nodes[a + 1].Land - first.Land).Flat();
            float yaw0 = d0.sqrMagnitude > .01f ? Mathf.Atan2(d0.x, d0.z) * Mathf.Rad2Deg : w.yaw;
            w.frozen = false; w.Teleport(first.Land + Vector3.up * .05f, yaw0);
            camYaw = yaw0 + 18; camFocus = w.transform.position + Vector3.up * .9f; camPitch = 13;
            for (int k = 0; k < 40; k++) { yield return null; Chase(w, 1 / 60f); }
            float clock = 0;
            for (int i = a; i < b && clock < maxT; i++)
            {
                from = c.nodes[i]; to = c.nodes[i + 1];
                bool assisted = c.assists.TryGetValue(i + 1, out var stone);
                var hops = new List<Node>();
                if (assisted) hops.Add(new Node { index = -1, piece = stone.piece, zone = to.zone, hop = Hop.Jump, landLocal = stone.at, departLocal = stone.at });
                hops.Add(to);
                var realFrom = from;
                foreach (var h in hops)
                {
                    to = h;
                    var routine = Hop1(w);
                    while (routine.MoveNext())
                    {
                        yield return routine.Current;
                        Chase(w, Time.deltaTime);
                        clock += Time.deltaTime;
                        if ((frame++ & 1) == 0) Frame(Path.Combine(dir, $"f{saved++:00000}.jpg"));
                    }
                    if (!ok)
                    {
                        // missed: put him on the next stop and mark a cut
                        cuts.AppendLine(saved.ToString());
                        var n = c.nodes[i + 1];
                        w.Teleport(n.Land + Vector3.up * .05f, w.yaw); camFocus = n.Land + Vector3.up * .9f; camYaw = w.yaw + 18;
                        Debug.Log($"MW PROMO miss at hop {i + 1}: {why}");
                        break;
                    }
                    from = h;
                }
                from = realFrom;
            }
            // a beat of standing at the end
            for (int k = 0; k < 30; k++) { yield return null; Chase(w, Time.deltaTime); if ((frame++ & 1) == 0) Frame(Path.Combine(dir, $"f{saved++:00000}.jpg")); }
            File.WriteAllText(Path.Combine(dir, "cuts.txt"), cuts.ToString());
            Time.captureDeltaTime = 0; In.Bot = false; In.Move = Vector2.zero; In.Jump = In.JumpDown = false;
            Debug.Log($"MW PROMO clip {dir}: {saved} frames");
        }

        float camYaw, camPitch; Vector3 camFocus;
        /// A steady third-person chase camera, like a player who keeps the view behind Wick and a touch to the side.
        void Chase(Wick w, float dt)
        {
            Vector3 target = w.transform.position + Vector3.up * .9f;
            camFocus.x = Ext.Damp(camFocus.x, target.x, 9, dt); camFocus.z = Ext.Damp(camFocus.z, target.z, 9, dt);
            camFocus.y = Ext.Damp(camFocus.y, target.y, w.grounded ? 6 : 3.5f, dt);
            Vector3 hv = w.vel.Flat();
            float head = hv.sqrMagnitude > 1 ? Mathf.Atan2(hv.x, hv.z) * Mathf.Rad2Deg : w.yaw;
            camYaw = Mathf.LerpAngle(camYaw, head + 18, 1 - Mathf.Exp(-1.6f * dt));
            camPitch = Mathf.Lerp(camPitch, w.vel.y < -8 ? 24 : 13, 1 - Mathf.Exp(-2 * dt));
            Quaternion rot = Quaternion.Euler(camPitch, camYaw, 0);
            Vector3 back = rot * Vector3.back; float want = 4.3f, d = want;
            if (Physics.SphereCast(camFocus, .25f, back, out var hit, want, Wick.Mask, QueryTriggerInteraction.Ignore)) d = Mathf.Max(1.2f, hit.distance - .05f);
            Vector3 pos = camFocus + back * d;
            var rig = Game.I.rig;
            rig.cinematic = true; rig.cinePos = pos; rig.cineLook = pos + rot * Vector3.forward * 10;
            rig.transform.SetPositionAndRotation(pos, rot);
            rig.cam.fieldOfView = 56;
        }

        /// One hop: walk to the run-up spot, run, jump, then steer the air (Bot's air logic: puff at the top if short,
        /// float if dropping short, ride updrafts).
        IEnumerator Hop1(Wick w)
        {
            ok = false; why = "";
            Vector3 dep = from.Depart, land = to.Land;
            Vector3 dir = (land - dep).Flat(); float dist = dir.magnitude; dir = dist > .01f ? dir / dist : Vector3.forward;
            Vector3 runup = dep - dir * .5f;
            lowY = Mathf.Max(Mathf.Min(dep.y, land.y) - 7, global::MW.Zones.SeaY - 1);
            bool rideOnly = from.piece && from.piece.def.mech is Mech.Bounce or Mech.Bell or Mech.Updraft;
            phase = Phase.Walk; t = 0; bool pressed = false; float jumpAt = .18f;
            while (phase != Phase.Done)
            {
                t += Time.deltaTime;
                target = to.Land;
                In.Move = Vector2.zero; In.Jump = false; In.JumpDown = false;
                var p = w.transform.position;
                Vector3 to3 = (target - p).Flat(); float d = to3.magnitude; Vector3 wdir = d > .01f ? to3 / d : dir;
                switch (phase)
                {
                    case Phase.Walk:
                    {
                        Vector3 r = (runup - p).Flat();
                        if (r.magnitude < .35f || t > 3 || rideOnly || !w.grounded) { phase = Phase.Run; t = 0; break; }
                        In.Move = new Vector2(r.x, r.z).normalized * Mathf.Clamp01(r.magnitude / .8f + .35f);
                        break;
                    }
                    case Phase.Run:
                        In.Move = new Vector2(wdir.x, wdir.z);
                        if (rideOnly)
                        {
                            if (!w.grounded && p.y > dep.y + .3f) { phase = Phase.Air; t = 0; }
                            if (from.piece.def.mech == Mech.Updraft)
                            {
                                Vector3 cc = (from.piece.volBase - p).Flat(); In.Move = cc.magnitude > .3f ? new Vector2(cc.x, cc.z).normalized : Vector2.zero;
                                if (t > .1f) { In.Jump = true; In.JumpDown = !pressed; pressed = true; }
                            }
                        }
                        else if (t >= jumpAt || !w.grounded) { In.Jump = In.JumpDown = true; pressed = true; phase = Phase.Air; t = 0; }
                        if (t > 4) { why = "never left"; phase = Phase.Done; }
                        break;
                    case Phase.Air:
                        if (from.piece && from.piece.def.mech == Mech.Updraft && p.y < target.y + 1.2f && w.vel.y > -2 && t < 4)
                        {
                            Vector3 cc = (from.piece.volBase - p).Flat(); In.Move = cc.magnitude > .3f ? new Vector2(cc.x, cc.z) * .6f : Vector2.zero; In.Jump = true;
                        }
                        else Air(w, p, d, wdir);
                        if (to.piece && to.piece.def.mech is Mech.Bounce or Mech.Bell && w.groundPiece == to.piece && t > .15f) { ok = true; phase = Phase.Done; }
                        else if (w.grounded && t > .15f)
                        {
                            if (w.groundPiece && w.groundPiece == to.piece) { ok = true; phase = Phase.Done; }
                            else if (p.y >= target.y - .4f && (p - target).Flat().magnitude < 2.5f) { ok = true; phase = Phase.Done; }
                            else if (w.groundTime > .35f)
                            {
                                if (rideOnly && w.groundPiece == from.piece && t < 5) { }
                                else { why = "landed short"; phase = Phase.Done; }
                            }
                        }
                        if (p.y < lowY) { why = "fell"; phase = Phase.Done; }
                        if (t > 9) { why = "timeout"; phase = Phase.Done; }
                        break;
                }
                yield return null;
            }
            In.Move = Vector2.zero; In.Jump = In.JumpDown = false;
        }

        void Air(Wick w, Vector3 p, float d, Vector3 wdir)
        {
            float k = Mathf.Clamp01(d / .6f);
            Vector3 h = w.vel.Flat();
            Vector3 want = wdir * k;
            if (d < 1.2f && Vector3.Dot(h, wdir) > d * 4) want = -h.normalized * .5f;
            In.Move = new Vector2(want.x, want.z);
            float above = target.y - p.y;
            float vy = w.vel.y, g = w.Gravity;
            float disc = vy * vy - 2 * g * above;
            float tLand = disc < 0 ? 0 : (vy + Mathf.Sqrt(disc)) / g;
            float reach = tLand * Wick.Run;
            if (w.puffReady && vy < 1.2f && w.airTime > .15f && (d > reach + .3f || disc < 0)) { In.JumpDown = true; In.Jump = true; }
            else if (!w.puffReady && vy < 0 && d > reach * .8f + .2f && w.heat > 0) In.Jump = true;
            else In.Jump = false;
            if (In.JumpDown && w.puffReady) t = Mathf.Max(t, .16f);
        }

        // ---------------------------------------------------------------- reel

        public static string ReelZones = "1,2,3,4,5,7,8,10,12"; public static float ReelSecs = 4.5f;
        /// For the hero background: a slow drift past the spire in a run of zones, one shot each, Wick standing on his
        /// stop in the middle of it. Frames go to <dir>/clips/reel/<zone>/ and media.py joins them with dissolves.
        IEnumerator Reel()
        {
            var g = Game.I; var c = g.course; var w = g.wick;
            g.state = Game.State.Play; g.ui.Clear();
            foreach (var z in global::MW.Zones.All)
            {
                if (!("," + ReelZones + ",").Contains("," + (z.index + 1) + ",")) continue;
                if (!Want(z)) continue;
                var list = new List<Node>(); foreach (var n in c.nodes) if (n.zone == z) list.Add(n);
                if (list.Count < 4) continue;
                string dir = Path.Combine(OutDir, "clips", "reel", $"{z.index + 1:00}");
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Directory.CreateDirectory(dir);
                g.zoneIndex = -1; SetZones(false, z.index);
                Node a = list[(int)(list.Count * .55f)];
                yield return Pose(a);
                Vector3 p = a.Land, outward = new Vector3(p.x, 0, p.z).normalized; if (outward.sqrMagnitude < .1f) outward = Vector3.forward;
                Vector3 side = Vector3.Cross(Vector3.up, outward);
                Time.captureDeltaTime = 1 / 30f;
                int frames = Mathf.RoundToInt(ReelSecs * 30);
                for (int f = 0; f < frames; f++)
                {
                    float u = f / (frames - 1f);
                    Vector3 pos = p + outward * Mathf.Lerp(38, 33, u) + side * Mathf.Lerp(16, 6, u) + Vector3.down * Mathf.Lerp(8, 5.5f, u);
                    Place(pos, p + Vector3.up * Mathf.Lerp(12, 14, u) + side * 2, 58);
                    yield return null;
                    Frame(Path.Combine(dir, $"f{f:00000}.jpg"), AscentW, AscentH);
                }
                Time.captureDeltaTime = 0;
                Debug.Log($"MW PROMO reel {dir}: {frames} frames");
            }
        }

        // ---------------------------------------------------------------- ascent

        IEnumerator Ascent()
        {
            var g = Game.I; var c = g.course; var w = g.wick; var rig = g.rig;
            string dir = Path.Combine(OutDir, "clips", "ascent");
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            Directory.CreateDirectory(dir);
            g.state = Game.State.Play; g.ui.Clear();
            SetZones(true, -1);
            w.frozen = false; w.Teleport(c.nodes[c.nodes.Count / 2].Land + Vector3.up * .05f, w.yaw); w.frozen = true;
            float top = c.moonWick ? c.moonWick.position.y : 1400;
            Time.captureDeltaTime = 1 / 30f;
            int frames = Mathf.RoundToInt(AscentSecs * 30);
            rig.cinematic = true; rig.cam.fieldOfView = 56;
            for (int f = 0; f < frames; f++)
            {
                float u = f / (frames - 1f), e = u * u * (3 - 2 * u) * .7f + u * .3f;
                float y = Mathf.Lerp(4, top - 60, e), ang = 2.2f + u * 2.4f, rad = Mathf.Lerp(48, 62, Mathf.Sin(u * Mathf.PI));
                Vector3 axis = Axis(y + 10);
                Vector3 pos = axis + new Vector3(Mathf.Cos(ang) * rad, 0, Mathf.Sin(ang) * rad); pos.y = y;
                Vector3 look = axis; look.y = y + 16;
                Place(pos, look, 56);
                yield return null;
                Frame(Path.Combine(dir, $"f{f:00000}.jpg"), AscentW, AscentH);
            }
            Time.captureDeltaTime = 0;
            SetZones(false, -1);
            Debug.Log($"MW PROMO ascent: {frames} frames");
        }

        /// The spire wanders: the middle of the course at a height is the average of the stops near it.
        static Vector3 Axis(float y)
        {
            Vector3 sum = Vector3.zero; float wsum = 0;
            foreach (var n in Course.I.nodes)
            {
                float d = Mathf.Abs(n.Land.y - y); if (d > 60) continue;
                float k = 1 - d / 60; sum += new Vector3(n.Land.x, 0, n.Land.z) * k; wsum += k;
            }
            var a = wsum > 0 ? sum / wsum : Vector3.zero; a.y = y; return a;
        }

        // ---------------------------------------------------------------- capture

        void Grab(string name, int ww, int hh, bool ui)
        {
            string path = Path.GetFullPath(Path.Combine(OutDir, name + ".png"));
            Shot.Take(path, ui, ww, hh);
            Debug.Log("MW PROMO " + path);
        }

        /// One clip frame, as a JPEG, reusing its buffers.
        void Frame(string path, int fw = 0, int fh = 0)
        {
            var cam = Camera.main; if (!cam) return;
            if (fw == 0) { fw = ClipW; fh = ClipH; }
            if (rt && (rt.width != fw || rt.height != fh)) { rt.Release(); Destroy(rt); Destroy(tex); rt = null; }
            if (!rt) { rt = new RenderTexture(fw, fh, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 }; tex = new Texture2D(fw, fh, TextureFormat.RGB24, false); }
            var old = cam.targetTexture;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
            var prev = RenderTexture.active; RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, fw, fh), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(path, tex.EncodeToJPG(94));
        }
    }
}
