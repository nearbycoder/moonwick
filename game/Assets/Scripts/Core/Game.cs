using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MW
{
    public class Boot : MonoBehaviour
    {
        void Awake() { if (!Game.I) Game.Create(); Destroy(gameObject); }
    }

    /// Runs the game: builds the world, starts Wick, and handles beacons, embers, falls, the sea, zones, saving and the end.
    public partial class Game : MonoBehaviour
    {
        public static Game I;
        public enum State { Loading, Title, Play, Paused, Ending }
        public State state = State.Loading;
        public Course course; public Wick wick; public CameraRig rig; public Ui ui;
        public int zoneIndex = -1, node;
        float saveTimer, streakNodes; int lastNode; float lastFallTime;
        readonly List<Vector3> recentFalls = new List<Vector3>();
        public bool testing;
        public bool failed;                 // the course couldn't be built; the error page is up
        bool rescan; float nextScan;        // TrackNode: look along the whole path after a spawn, a warp or a long fall

        public static void Create()
        {
            var g = new GameObject("Game"); DontDestroyOnLoad(g); g.AddComponent<Game>();
        }

        void Awake()
        {
            I = this;
            Application.targetFrameRate = Application.isMobilePlatform ? 60 : -1;
            Save.Load();
            testing = Args.Has("-mw-bot") || Args.Has("-mw-shots") || Args.Has("-mw-tour") || Args.Has("-mw-pages") || Args.Has("-mw-layouts");
            if (testing && !Args.Has("-mw-keep")) Save.Data = new SaveData { settings = Save.Data.settings };
            UnityEngine.InputSystem.InputSystem.onDeviceChange += DeviceChanged;
        }
        void OnDestroy() { UnityEngine.InputSystem.InputSystem.onDeviceChange -= DeviceChanged; }

        IEnumerator Start()
        {
            Gfx.Init();
            gameObject.AddComponent<World>();
            new GameObject("Sky").AddComponent<Sky>().transform.SetParent(transform);
            rig = new GameObject("Camera").AddComponent<CameraRig>(); rig.transform.SetParent(transform);
            gameObject.AddComponent<Music>(); gameObject.AddComponent<Keeper>();
            ApplySettings();
            ui = new GameObject("UI").AddComponent<Ui>(); ui.transform.SetParent(transform);
            ui.Loading(true);
            rig.transform.position = new Vector3(0, 20, -40); rig.transform.LookAt(new Vector3(0, 10, 0));
            yield return null;

            course = new GameObject("Course").AddComponent<Course>(); course.transform.SetParent(transform);
            float t0 = Time.realtimeSinceStartup;
            rig.cam.enabled = false;   // the loading screen covers everything; don't draw the half-built spire behind it
            yield return Guarded(course.Build());
            rig.cam.enabled = true;
            if (failed) yield break;
            Debug.Log($"MW build took {Time.realtimeSinceStartup - t0:0.0}s");
            CheckCourse();
            for (int i = 0; i < course.beacons.Count; i++) course.beacons[i].SetLit(i <= Save.Data.beacon, false);

            var wg = new GameObject("Wick"); wick = wg.AddComponent<Wick>(); wg.AddComponent<WickRig>();
            wick.Landed += OnLanded;
            wick.Landed += (_, __) => In.ClearLatch(); wick.Puffed += In.OnPuff;
            new GameObject("Next stop").AddComponent<NextStop>().transform.SetParent(transform);
            Spawn();
            ui.Loading(false);

            if (Args.Has("-mw-bot")) { gameObject.AddComponent<Bot>(); state = State.Play; yield break; }
            if (Args.Has("-mw-shots")) { gameObject.AddComponent<Shots>(); state = State.Play; yield break; }
            if (Args.Has("-mw-play")) { Begin(false); yield break; }
            ToTitle();
            if (Args.Has("-mw-pages")) Pages.Run(null, Args.Get("-mw-sizes", null));
            if (Args.Has("-mw-layouts")) Pages.Run(Args.Get("-mw-layouts", "Layouts"), Pages.Layouts);
        }

        /// Steps a build by hand so an exception in it is caught: the player gets a page that says so, with the log's path
        /// and a way out, instead of a loading bar that never fills.
        public IEnumerator Guarded(IEnumerator build)
        {
            while (true)
            {
                bool more; object step = null;
                try { more = build.MoveNext(); if (more) step = build.Current; }
                catch (System.Exception e) { Fatal(e); more = false; }
                if (!more) yield break;
                yield return step;
            }
        }

        void Fatal(System.Exception e)
        {
            failed = true;
            Debug.LogError("MW FATAL the course didn't build: " + e);
            ui.Error("The spire wouldn't stack.", Application.consoleLogPath);
            Lock(false);
        }

        // ---------------------------------------------------------------- where Wick is, saved and restored

        /// Puts Wick back where the save says: on the piece he stood on (wherever it has moved to by now), in the air
        /// mid-fall with his speed, on the floor under a plain position, or, failing all that, at the last beacon.
        public void Spawn()
        {
            var d = Save.Data;
            CheckCourse();
            Vector3 at; float yaw = d.yaw; bool fall = false;
            if (!d.started) { var n = course.nodes[0]; at = n.Land + Vector3.up * .05f; yaw = Face(n); }
            else if (d.piece >= 0 && OnPiece(d, out at)) { }
            else if (d.airborne) { at = d.pos; fall = true; }
            else if (d.pos != Vector3.zero) at = Floor(d.pos, ref yaw);
            else { var b = LastBeacon(); at = b.Spawn; yaw = b.Face; }
            Goto(at, yaw);
            // the fall goes on, and it counts from where it began
            if (fall) { wick.vel = d.vel; wick.fallTop = Mathf.Max(d.fallTop, at.y); }
        }
        static float Face(Node n) { var d = n.Depart - n.Land; return d.sqrMagnitude < .01f ? 0 : Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }

        /// The piece the save names, posed for now, and the saved spot on the part of it that was under Wick's feet.
        bool OnPiece(SaveData d, out Vector3 at)
        {
            at = d.pos;
            if (d.piece >= course.pieces.Count || !course.pieces[d.piece]) return false;
            var p = course.pieces[d.piece];
            p.Pose(World.T); Physics.SyncTransforms();
            Transform t = d.part >= 0 && d.part < p.colliders.Count && p.colliders[d.part] ? p.colliders[d.part].transform : p.mover ? p.mover : p.transform;
            at = t.TransformPoint(d.local) + Vector3.up * .03f;
            // a save from another build of the course could name some other piece: trust it only near where it was
            return (at - d.pos).sqrMagnitude < 30 * 30;
        }

        /// A standing save that isn't on a known piece: the floor under it, else the highest still stop below it within
        /// 30 m, else the last beacon.
        Vector3 Floor(Vector3 pos, ref float yaw)
        {
            ShowZones(Zones.At(pos.y).index); Physics.SyncTransforms();
            // Wick may still be standing right there (Continue in the same session): keep him out of his own way
            bool had = wick.cc.enabled; wick.cc.enabled = false;
            bool floor = Physics.Raycast(pos + Vector3.up * .5f, Vector3.down, out var hit, 4, Wick.Mask, QueryTriggerInteraction.Ignore) && !Blocked(hit.point);
            wick.cc.enabled = had;
            if (floor) return hit.point + Vector3.up * .05f;
            Node best = null; float by = float.MinValue;
            foreach (var n in course.nodes)
            {
                if (n.piece && (n.piece.moving || n.piece.surface.bounce > 0)) continue;   // somewhere that won't move or throw you
                var l = n.Land;
                if (l.y <= pos.y + .1f && l.y > by && (l - pos).Flat().sqrMagnitude <= 30 * 30) { best = n; by = l.y; }
            }
            if (best != null) { yaw = Face(best); return best.Land + Vector3.up * .05f; }
            var b = LastBeacon(); yaw = b.Face; return b.Spawn;
        }
        bool Blocked(Vector3 at)
        {
            foreach (var c in Physics.OverlapCapsule(at + Vector3.up * .35f, at + Vector3.up * .65f, .24f, Wick.Mask, QueryTriggerInteraction.Ignore)) if (c != wick.cc) return true;
            return false;
        }
        Beacon LastBeacon() => course.beacons[Mathf.Clamp(Save.Data.beacon, 0, course.beacons.Count - 1)];

        /// Moves Wick somewhere far. The zones around the spot wake first, so there's something there to stand on.
        public void Goto(Vector3 at, float yaw)
        {
            ShowZones(Zones.At(at.y).index);
            wick.Teleport(at, yaw); rig.Snap(wick.yaw);
            zoneIndex = -1; UpdateZone(true); rescan = true;
            KeeperWarped();
        }

        /// Writes where Wick is into the save (Save.Write puts it on disk). On a piece it's kept relative to the part under
        /// his feet, so moving junk carries it; in the air it's his position, speed and the top of the fall.
        public void CaptureStand()
        {
            if (!wick || !course) return;
            var d = Save.Data; Vector3 p = wick.transform.position;
            d.yaw = wick.yaw; d.piece = d.part = -1; d.local = Vector3.zero; d.airborne = false; d.vel = Vector3.zero;
            d.course = course.Fingerprint;
            if (d.beacon >= 0 && d.beacon < course.beacons.Count) d.beaconY = course.beacons[d.beacon].transform.position.y;
            // mid-warp, you're where it's taking you
            if (warping && warpTo) { d.pos = warpTo.Spawn; d.yaw = warpTo.Face; d.fallTop = d.pos.y; return; }
            d.pos = p; d.fallTop = p.y;
            var g = wick.groundPiece;
            if (wick.grounded && g && g.id >= 0 && wick.ground)
            {
                d.piece = g.id; d.part = g.colliders.IndexOf(wick.ground);
                var t = d.part >= 0 ? wick.ground.transform : g.mover ? g.mover : g.transform;
                d.local = t.InverseTransformPoint(p);
            }
            else if (!wick.grounded) { d.airborne = true; d.vel = wick.clambering ? Vector3.zero : wick.vel; d.fallTop = Mathf.Max(wick.fallTop, p.y); }
        }

        /// Saves remember the course they were made on. If the generator has changed since, positions and piece ids mean
        /// nothing, so the climb goes on from the highest beacon of this course that's no higher than the one you'd lit.
        /// Embers you hold carry over; the ones you took are back in their cages.
        public bool CheckCourse()
        {
            var d = Save.Data;
            if (string.IsNullOrEmpty(d.course) || !d.started) { d.course = course.Fingerprint; return false; }   // older saves: same course
            if (d.course == course.Fingerprint) return false;
            int pick = 0; float py = float.MinValue;
            for (int i = 0; i < course.beacons.Count; i++) { float y = course.beacons[i].transform.position.y; if (y <= d.beaconY + .01f && y > py) { pick = i; py = y; } }
            Debug.Log($"MW save migrated: course {d.course} -> {course.Fingerprint}, beacon {d.beacon} at {d.beaconY:0} m -> {pick} at {course.beacons[pick].transform.position.y:0} m, embers {d.embers}");
            d.course = course.Fingerprint; d.beacon = pick; d.beaconY = course.beacons[pick].transform.position.y;
            d.emberTaken.Clear(); d.piece = d.part = -1; d.airborne = false; d.pos = Vector3.zero;
            for (int i = 0; i < course.beacons.Count; i++) course.beacons[i].SetLit(i <= pick, false);
            foreach (var e in course.embers) e.gameObject.SetActive(true);
            return true;
        }

        // ---------------------------------------------------------------- title, climb, pause

        public void ToTitle()
        {
            if (warpRoutine != null)
            {
                // a warp cut short still arrives, and the screen comes back from black
                StopCoroutine(warpRoutine); warpRoutine = null;
                if (warping && warpTo) Goto(warpTo.Spawn, warpTo.Face);
                warping = false; warpTo = null; StartCoroutine(Unfade());
            }
            state = State.Title; Time.timeScale = 1; wick.frozen = true; AudioListener.pause = false;
            rig.cinematic = true;
            Music.I.Play("title");
            ui.Title();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }
        // waits out a fade the stopped warp may have left running, then clears it
        IEnumerator Unfade() { yield return new WaitForSecondsRealtime(.4f); yield return ui.Fade(0, .3f); }

        public void Begin(bool fresh)
        {
            if (fresh)
            {
                Save.Reset(); ResetSession();
                for (int i = 0; i < course.beacons.Count; i++) course.beacons[i].SetLit(false, false);
                foreach (var e in course.embers) e.gameObject.SetActive(true);
                Spawn();
            }
            // back where the save says: the junk kept moving while the title was up
            else if (Save.Data.started) Spawn();
            if (ended) wandering = true;      // back from the credits by way of the title
            bool resumed = Save.Data.started;
            Save.Data.started = true;
            course.beacons[0].SetLit(true, false); if (Save.Data.beacon < 0) Save.Data.beacon = 0;
            state = State.Play; wick.frozen = false; rig.cinematic = false; rig.Snap(wick.yaw);
            Time.timeScale = Assist.Speed;
            ui.Hud();
            Lock(true);
            zoneIndex = -1; UpdateZone(false);
            KeeperBegin(resumed);
        }

        /// A new climb in the same session starts clean: the moon goes dark again and the ending can play again.
        public void ResetSession()
        {
            if (endRoutine != null) { StopCoroutine(endRoutine); endRoutine = null; }
            ended = wandering = wasAtMoon = false; node = 0; streakNodes = 0; recentFalls.Clear();
            if (endFlame) Destroy(endFlame.gameObject);
            if (endHalo) Destroy(endHalo);
            endFlame = null; endHalo = null;
            if (Sky.I) Sky.I.moonLit = 0;
            if (course.moon) foreach (var r in course.moon.renderers) foreach (var m in r.materials) if (m.HasProperty("_Emission")) m.SetColor("_Emission", Course.MoonCold);
        }

        public static void Lock(bool on)
        {
            if (Application.isMobilePlatform) return;
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on;
        }

        void Update()
        {
            if (In.MotorsOn && Time.unscaledTime >= In.RumbleUntil) StopRumble();
            if (state == State.Title) { TitleCamera(); AutoQuality(); }
            if (state == State.Play) Gfx.Tick();
            if (state != State.Play && state != State.Paused) return;
            In.Poll();
            if (In.Pause && !In.Bot) { if (state == State.Play) Pause(true); else if (ui.CanUnpause) Pause(false); }
            else if (state == State.Paused && In.Back && !In.Bot && ui.CanUnpause) Pause(false);   // B (or backspace) closes the pause menu
            if (state != State.Play) return;
            float dt = Time.deltaTime;
            // the clock is real time, so a slowed-down climb isn't a faster one
            Save.Data.time += Time.timeScale > 0 ? dt / Time.timeScale : 0;
            if (!Save.Data.assisted && Assist.Any(Save.Data.settings)) Save.Data.assisted = true;
            if (!Application.isMobilePlatform && Cursor.lockState != CursorLockMode.Locked && UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame) Lock(true);
            UpdateZone(false);
            TrackNode();
            KeeperTick();
            Save.Data.best = Mathf.Max(Save.Data.best, wick.transform.position.y);
            // saved where you are, on the ground or not: quitting mid-fall doesn't undo the fall
            saveTimer += dt;
            // (not mid-clamber: he's hanging off a ledge he's about to stand on, and would wake falling from it)
            if (saveTimer > 4 && !testing && !wick.clambering) { saveTimer = 0; CaptureStand(); Save.Write(); }
            if (wick.idle > 75 && Keeper.I.Ready) { Keeper.I.Say("idle", 30, false); wick.idle = 0; }   // said or resting: ask again in 75 s
            // the end, once a climb; wandering back to the wick after the credits just shows how it went
            bool atMoon = course.moonWick && (wick.transform.position - course.moonWick.position).Flat().magnitude < 3.2f && wick.transform.position.y > course.moonWick.position.y - 2;
            if (atMoon && !ended) endRoutine = StartCoroutine(Ending());
            else if (atMoon && wandering && !wasAtMoon) MoonStats();
            wasAtMoon = atMoon;
        }

        /// The title drifts round the spire at the height you've climbed to, so it shows where you left off.
        /// The title's slow orbit. The camera looks to the left of the spire by however much keeps the spire's near edge
        /// (taken as 18 m out from its axis) right of 55% of the screen's width, whatever shape the screen is: wider
        /// screens see more to each side, so the look has to swing further.
        public void TitleCamera(bool snap = false)
        {
            float t = Time.time * .025f + 2.2f, y = wick ? wick.transform.position.y : 10;
            Vector3 c = new Vector3(0, y, 0);
            const float dist = 58, edge = 18;
            Vector3 pos = c + new Vector3(Mathf.Cos(t) * dist, -6 + Mathf.Sin(t * 1.7f) * 1.5f, Mathf.Sin(t) * dist);
            if (pos.y < Zones.SeaY + 4) pos.y = Zones.SeaY + 4;
            Vector3 fwd = (c - pos).Flat().normalized, right = Vector3.Cross(Vector3.up, fwd);
            float aspect = ui ? ui.W / (float)Mathf.Max(1, ui.H) : rig.cam.aspect;
            float halfW = Mathf.Tan(rig.cam.fieldOfView * .5f * Mathf.Deg2Rad) * aspect;          // tan of half the horizontal view
            float angle = Mathf.Atan(edge / dist) + Mathf.Atan(.1f * halfW) + .02f;              // .1: from the centre to 55%
            float off = dist * Mathf.Tan(angle);
            rig.cinePos = pos;
            rig.cineLook = c + Vector3.up * 14 - right * off;   // the spire sits on the right, the menu on the left
            if (snap) { rig.transform.position = rig.cinePos; rig.transform.LookAt(rig.cineLook); }
        }

        public void Pause(bool on)
        {
            state = on ? State.Paused : State.Play;
            Time.timeScale = on ? 0 : Assist.Speed;
            AudioListener.pause = on;   // the world's sounds stop; music, the Keeper and the menu's own sounds play on
            // a save written from the pause menu (a settings change) carries where you are now
            if (on) { CaptureStand(); StopRumble(); ui.Pause(); Lock(false); Sfx.Ui("ui_pause"); }
            else { ui.Hud(); Lock(true); }
        }

        void UpdateZone(bool silent)
        {
            var z = Zones.At(wick.transform.position.y);
            // a little hysteresis so the music doesn't flicker at a boundary
            if (zoneIndex >= 0 && z.index != zoneIndex && Mathf.Abs(wick.transform.position.y - (z.index > zoneIndex ? z.y0 : Zones.All[zoneIndex].y0)) < 3) return;
            if (z.index == zoneIndex) return;
            zoneIndex = z.index;
            ShowZones(z.index);
            Music.I.Play(z.music); Music.I.Ambience(z.ambience);
            if (silent) return;
            bool first = (Save.Data.zonesSeen & (1 << z.index)) == 0;
            Save.Data.zonesSeen |= 1 << z.index;
            // a split is the first time you reach a zone on this climb
            if (z.index > 0 && z.index < Splits.Count - 1 && Save.Data.splits[z.index] <= 0 && state == State.Play) { Save.Data.splits[z.index] = Save.Data.time; ui.Split(z.index); }
            if (first && state == State.Play)
            {
                ui.ZoneCard(z);
                Sfx.Ui("zone_sting", .8f);
                Keeper.I.Say("zone_" + (z.index + 1).ToString("00"), 6, true);
            }
        }
        /// Only the zones next to you are awake (and the moon from the storm up).
        void ShowZones(int zi)
        {
            for (int i = 0; i < course.zoneRoots.Length; i++) course.zoneRoots[i].gameObject.SetActive(Mathf.Abs(i - zi) <= 1 || i == course.zoneRoots.Length - 1 && zi >= 9);
        }

        /// Which stop on the path Wick is nearest to: for tutorials, streaks and the bot. It looks near the last one; when
        /// nothing's there (after a resume, a warp or a long fall) it looks along the whole path, at most twice a second.
        void TrackNode()
        {
            if (!wick.grounded) return;
            var nodes = course.nodes;
            Vector3 p = wick.transform.position; float best = 9; int bi = node;
            bool full = rescan;
            if (!full)
            {
                for (int i = Mathf.Max(0, node - 40); i < Mathf.Min(nodes.Count, node + 40); i++)
                {
                    float d = (nodes[i].Land - p).sqrMagnitude; if (d < best) { best = d; bi = i; }
                }
                full = best >= 9 && Time.time >= nextScan;
            }
            if (full)
            {
                rescan = false; nextScan = Time.time + .5f;
                for (int i = 0; i < nodes.Count; i++) { float d = (nodes[i].Land - p).sqrMagnitude; if (d < best) { best = d; bi = i; } }
            }
            if (bi != node)
            {
                // a jump found by the long look (a resume, a warp) isn't a streak
                if (bi > node && !full) { streakNodes += bi - node; if (streakNodes >= 14) { streakNodes = 0; Keeper.I.Say("streak", 25, false, .35f); } }
                node = bi;
                KeeperNode();
            }
        }

        // ---------------------------------------------------------------- falls, beacons, embers

        void OnLanded(float fall, Vector3 at)
        {
            if (fall < 8 || state != State.Play) return;
            var d = Save.Data;
            d.falls++; d.fallen += fall; d.biggest = Mathf.Max(d.biggest, fall); streakNodes = 0;
            var rec = Save.Records; if (!In.Bot) { rec.falls++; rec.fallen += fall; rec.biggest = Mathf.Max(rec.biggest, fall); }   // the bot's falls aren't yours
            KeeperLanded(fall, at);
            lastFallTime = Time.time;
        }

        public void Clambered() { Sfx.Play("clamber", wick.transform.position, .7f); KeeperClamber(); }

        public void LightBeacon(Beacon b)
        {
            if (state != State.Play) return;
            b.SetLit(true, true);
            if (b.index > Save.Data.beacon)
            {
                Save.Data.beacon = b.index; Save.Data.beaconY = b.transform.position.y;
                ui.Toast("Beacon lit");
                if (b.index > 0) Keeper.I.Say("beacon", 20, false, .55f);
                CaptureStand(); Save.Write();
            }
        }

        public void TakeEmber(Ember e)
        {
            if (state != State.Play || !e.gameObject.activeSelf) return;
            e.gameObject.SetActive(false);
            Save.Data.embers++; Save.Data.emberTaken.Add(e.id);
            Sfx.Ui("ember_pickup", .9f); Fx.Burst(e.transform.position, new Color(1, .55f, .2f), 30);
            ui.Toast("Ember  ×" + Save.Data.embers);
            Keeper.I.Say("ember", 15, false, .5f);
            // embers are often grabbed mid-jump: the save takes the jump with it, so quitting can't keep the ember and undo the risk
            CaptureStand(); Save.Write();
        }

        /// Spend an ember to go back to the highest lit beacon. Not while a warp is under way, so one press spends one ember.
        public bool Recall()
        {
            var d = Save.Data; bool free = Assist.FreeRecall;   // the free-recalls assist costs no ember
            if (warping || state != State.Play) return false;
            if (d.embers <= 0 && !free) { Keeper.I.Say("no_embers", 2); return false; }
            if (d.beacon < 0 || d.beacon >= course.beacons.Count) return false;
            if (!Warp(course.beacons[d.beacon], "recall", "recall")) return false;
            if (!free) d.embers--;
            d.recalls++;
            return true;
        }

        /// The sea gives you back a beacon below the highest one you'd lit under where your fall began (Course.SeaBeacon).
        public void Sea()
        {
            if (state != State.Play || warping) return;
            // the highest lit beacon you fell from, then one more back (Course.SeaBeacon): the sea costs more than a fall
            float from = wick.fallTop; int pick = course.SeaBeacon(Mathf.Min(Save.Data.beacon, course.beacons.Count - 1), from);
            if (!Warp(course.beacons[pick], "respawn", "sea")) return;
            Save.Data.seaFalls++;
            Sfx.Ui("splash", 1);
            KeeperSea(from);
        }

        bool warping; Beacon warpTo; Coroutine warpRoutine;
        /// Fades out, moves Wick to a beacon and fades back. One at a time, and only while playing.
        bool Warp(Beacon b, string sound, string line)
        {
            if (warping || state != State.Play || !b) return false;
            warping = true; warpTo = b;
            warpRoutine = StartCoroutine(WarpTo(b, sound, line));
            return true;
        }
        IEnumerator WarpTo(Beacon b, string sound, string line)
        {
            wick.frozen = true;
            Sfx.Ui(sound, .9f);
            yield return ui.Fade(1, .35f);
            Goto(b.Spawn, b.Face); warpTo = null;
            wick.heat = Wick.HeatMax;
            yield return new WaitForSecondsRealtime(.15f);
            wick.frozen = false; warping = false;
            yield return ui.Fade(0, .5f);
            Keeper.I.Say(line, 6, false, .8f);
            CaptureStand(); Save.Write();
            warpRoutine = null;
        }

        public void SaveAndQuit(bool toDesktop)
        {
            CaptureStand();
            KeeperQuit();
            Save.Write();
            Time.timeScale = 1;
            Keeper.I.Say("quit", 1);
            if (toDesktop) { Application.Quit(); return; }
            ToTitle();
        }

        // ---------------------------------------------------------------- the end

        bool ended, wandering, wasAtMoon;   // wandering: the credits have rolled and you chose to keep climbing about
        Coroutine endRoutine; Light endFlame; GameObject endHalo;
        IEnumerator Ending()
        {
            if (ended) yield break;
            ended = true; state = State.Ending; wick.frozen = true; Lock(false);
            RecordFinish();
            ui.Clear();
            Music.I.Play("ending", false);
            Sfx.Ui("beacon_light", 1);
            Beacon.Ending(course.moonCentre);   // from 3 s every lit beacon turns its beam to the moon, lowest first
            rig.cinematic = true;
            Vector3 top = course.moonWick.position, flameAt = top + Vector3.up * 6.2f;
            Vector3 side = (wick.transform.position - top).Flat().normalized; if (side.sqrMagnitude < .1f) side = Vector3.right;
            rig.cinePos = top + side * 8 + Vector3.up * 2.5f; rig.cineLook = flameAt;
            // the wick catches: a flame, a halo, and the moon slowly filling with warm light
            var flame = endFlame = new GameObject("Moon flame").AddComponent<Light>(); flame.type = LightType.Point; flame.range = 90; flame.color = new Color(1, .72f, .42f); flame.transform.position = flameAt + Vector3.up;
            var halo = endHalo = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(halo.GetComponent<Collider>()); halo.transform.position = flameAt;
            halo.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("MW/Glow")) { color = new Color(3f, 1.4f, .5f) };
            Fx.Burst(flameAt, new Color(1, .7f, .3f), 160);
            var mats = new List<Material>(); foreach (var r in course.moon.renderers) mats.AddRange(r.materials);
            for (float t = 0; t < 9; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / 9);
                flame.intensity = k * 40; Sky.I.moonLit = k;
                halo.transform.localScale = Vector3.one * (.4f + k * 3.2f) * (1 + Mathf.Sin(t * 9) * .04f);
                foreach (var m in mats) if (m.HasProperty("_Emission")) m.SetColor("_Emission", Color.Lerp(Course.MoonCold, Course.MoonWarm, k));
                if (t > 2.2f && t - Time.deltaTime <= 2.2f) Keeper.I.Say("end_1", 0);
                // pull back and around, level with the top so the sky fills the frame
                float out_ = Mathf.SmoothStep(8, 46, t / 9);
                rig.cinePos = top + Quaternion.Euler(0, t * 9, 0) * side * out_ + Vector3.up * (2.5f + t * .6f);
                rig.cineLook = Vector3.Lerp(flameAt, top + Vector3.up * 2, t / 9);
                yield return null;
            }
            yield return new WaitForSeconds(2.5f); Keeper.I.Say("end_2", 0);
            yield return new WaitForSeconds(5f); Keeper.I.Say("end_3", 0);
            yield return new WaitForSeconds(3.5f);
            // then down the spire, looking back up the beams to the lit moon
            Vector3 p0 = rig.cinePos, l0 = rig.cineLook, p1 = top + side * 70 + Vector3.down * 190;
            for (float t = 0; t < 4; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / 4);
                rig.cinePos = Vector3.Lerp(p0, p1, k); rig.cineLook = Vector3.Lerp(l0, course.moonCentre, Mathf.SmoothStep(0, 1, t / 2.5f));
                yield return null;
            }
            ui.Credits();
        }

        /// Back at the lit wick after the credits: no second ending, just how the climb went.
        void MoonStats()
        {
            var d = Save.Data;
            ui.Toast($"The moon is lit  ·  {Ui.Clock(d.finishTime)}");
            ui.Toast($"{d.falls} falls  ·  {d.fallen:0} m fallen");
        }

        /// The moon is lit: the finish time and split, then the records (not for test or bot runs). Save.Write puts the
        /// records down with the save.
        public void RecordFinish()
        {
            var d = Save.Data;
            d.finished = true;
            if (d.finishTime <= 0)
            {
                d.finishTime = d.time; d.splits[Splits.Count - 1] = d.time;
                if (!testing && !Bot.Running) Splits.Finish(d);
            }
            CaptureStand(); Save.Write();
        }

        // First run only: if the title can't hold 50 frames a second, drop one graphics level and say so.
        readonly List<float> titleFrames = new List<float>(); float titleSince;
        void AutoQuality()
        {
            var s = Save.Data.settings;
            if (s.autoQuality == 1 || Application.isMobilePlatform || testing || Application.isEditor && Gfx.FakeFps <= 0) return;
            if (titleSince <= 0) { titleSince = Time.unscaledTime; titleFrames.Clear(); }
            float t = Time.unscaledTime - titleSince;
            if (t < 1) return;                       // let the first frames settle
            titleFrames.Add(Gfx.FakeFps > 0 ? 1f / Gfx.FakeFps : Time.unscaledDeltaTime);
            if (t < 5) return;
            titleFrames.Sort(); float median = titleFrames[titleFrames.Count / 2] * 1000;
            s.autoQuality = 1;
            if (median > 20 && s.quality >= 0 && s.quality < Gfx.Names.Length - 1)
            {
                s.quality++; Gfx.Apply(s.quality);
                ui.Toast($"Graphics set to {Gfx.Names[s.quality]} to keep it smooth");
                Debug.Log($"MW auto quality: median {median:0.0} ms, now {Gfx.Names[s.quality]}");
            }
            else Debug.Log($"MW auto quality: median {median:0.0} ms, keeping {Gfx.Names[Mathf.Clamp(s.quality, 0, 3)]}");
            Save.Write();
        }

        public void ContinueAfterEnding()
        {
            if (endRoutine != null) { StopCoroutine(endRoutine); endRoutine = null; }
            wandering = true; state = State.Play; wick.frozen = false; rig.cinematic = false; ui.Hud(); Lock(true);
            var b = course.beacons[^1]; Goto(b.Spawn, b.Face);
        }

        public void ApplySettings()
        {
            var s = Save.Data.settings;
            Music.I.volume = s.music; Sfx.Volume = s.sfx; if (Keeper.I) Keeper.I.volume = s.voice;
            In.Sensitivity = s.sensitivity; In.InvertY = s.invertY == 1 ? -1 : 1; In.ToggleFloat = s.toggleFloat == 1;
            Wick.HeatMul = Assist.Heat;
            if (rig) rig.baseFov = Mathf.Clamp(s.fov, 50, 95);
            CameraRig.ShakeOn = s.shake == 1; CameraRig.FallZoomOn = s.fallZoom == 1;
            WickRig.Marker = s.marker == 1;
            if (state == State.Play) Time.timeScale = Assist.Speed;
            Gfx.Apply(s.quality);
            if (rig) Gfx.Culling(rig.cam);
            if (ui) ui.ApplyTouch();
        }

        public void StopRumble() => In.StopRumble();

        /// A pad pulled out, or the window losing focus, pauses the climb (not in tests).
        void DeviceChanged(UnityEngine.InputSystem.InputDevice d, UnityEngine.InputSystem.InputDeviceChange c)
        {
            if (d is UnityEngine.InputSystem.Gamepad && c is UnityEngine.InputSystem.InputDeviceChange.Removed or UnityEngine.InputSystem.InputDeviceChange.Disconnected
                && state == State.Play && !testing && !In.Bot) Pause(true);
        }
        void OnApplicationFocus(bool focus)
        {
            if (!focus && state == State.Play && !testing && !In.Bot && !Application.isMobilePlatform && !Application.isBatchMode && !Application.isEditor) Pause(true);
        }
        void OnApplicationQuit() { StopRumble(); KeeperQuit(); if ((state == State.Play || state == State.Paused) && wick && !testing) { CaptureStand(); Save.Write(); } }
        void OnApplicationPause(bool p)
        {
            // a phone may kill the app in the background without OnApplicationQuit, so the Keeper's note is saved here too
            if (p && (state == State.Play || state == State.Paused) && wick) { KeeperQuit(); CaptureStand(); Save.Write(); if (state == State.Play) Pause(true); }
            else if (!p && (state == State.Play || state == State.Paused)) Save.Data.quitAfterFall = false;   // back, not killed
        }
    }

    /// Graphics levels: Ultra, High, Medium, Low on computers; Phone on phones and tablets.
    public static class Gfx
    {
        public static readonly string[] Names = { "Ultra", "High", "Medium", "Low" };
        public static readonly string[] Caps = { "VSync", "30", "60", "120", "144", "Unlimited" };
        static readonly int[] CapFps = { -1, 30, 60, 120, 144, -1 };
        public static int Level; public static float FakeFps;   // FakeFps: tests pretend the title runs this slowly (-mw-fakefps)
        public static bool Phone => Level == 5;
        public static bool Web => Application.platform == RuntimePlatform.WebGLPlayer;

        // ---------------------------------------------------------------- phones: resolution that follows the frame time
        /// On phones the picture is drawn at a fraction of the screen and scaled up. Adapt() watches how long frames take:
        /// over budget for 2 s, draw 5% smaller (down to 55%); well under for 4 s, 5% larger (up to 85%).
        public static float Scale = .75f; public const float MinScale = .55f, MaxScale = .85f;
        static float ema = -1, over, under;
        public static float Ema => ema;
        public static void ResetAdapt(float scale = .75f) { Scale = scale; ema = -1; over = under = 0; }
        /// One frame: how long its work took (ms), how much time passed (s), and the budget (ms). True when Scale changed.
        public static bool Adapt(float workMs, float dt, float budgetMs)
        {
            ema = ema < 0 ? workMs : Mathf.Lerp(ema, workMs, 1 - Mathf.Exp(-dt / .4f));
            float hi = budgetMs * 1.05f, lo = budgetMs * .78f;   // 17.5 and 13 ms at 60 frames a second
            if (ema > hi) { over += dt; under = 0; } else if (ema < lo) { under += dt; over = 0; } else over = under = 0;
            if (over >= 2 && Scale > MinScale + .001f) { Scale = Mathf.Max(MinScale, Scale - .05f); over = 0; return true; }
            if (under >= 4 && Scale < MaxScale - .001f) { Scale = Mathf.Min(MaxScale, Scale + .05f); under = 0; return true; }
            return false;
        }
        static readonly FrameTiming[] timing = new FrameTiming[1];
        /// Called every frame on phones. Uses the CPU and GPU work time when the device reports it (the frame's length
        /// includes waiting for the display, which can't show a frame that is too quick), otherwise the frame's length.
        public static void Tick()
        {
            if (!Application.isMobilePlatform || !Phone) return;
            FrameTimingManager.CaptureFrameTimings();
            float work = Time.unscaledDeltaTime * 1000;
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0)
                work = (float)System.Math.Max(timing[0].cpuMainThreadFrameTime - timing[0].cpuMainThreadPresentWaitTime, System.Math.Max(timing[0].cpuRenderThreadFrameTime, timing[0].gpuFrameTime));
            float budget = 1000f / Mathf.Max(1, Application.targetFrameRate > 0 ? Application.targetFrameRate : 60);
            if (Adapt(work, Time.unscaledDeltaTime, budget) && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp) rp.renderScale = Scale;
        }

        /// Small scenery stops being drawn 70 m away on phones and 180 m on computers.
        public static void Culling(Camera cam)
        {
            if (!cam) return;
            var d = new float[32]; d[Kit.SmallLayer] = Phone ? 70 : 180;
            cam.layerCullDistances = d; cam.layerCullSpherical = true;
        }
        public static void Init()
        {
            if (Save.Data.settings.quality < 0)
                Save.Data.settings.quality = Application.isMobilePlatform ? 5 : SystemInfo.graphicsMemorySize >= 8000 ? 0 : SystemInfo.graphicsMemorySize >= 4000 ? 1 : 2;
            FakeFps = Args.F("-mw-fakefps", FakeFps);
            Apply(Save.Data.settings.quality);
            ApplyDisplay(Save.Data.settings);
        }
        public static void Apply(int q)
        {
            if (Application.isMobilePlatform) q = 5;
            // A browser build only has the Web and Phone levels, so its list is numbered differently. Level stays the
            // level's place in the full list: Ultra, High and Medium draw as Web there, Low as Phone.
            if (Web) q = q >= 3 ? 5 : 4;
            Level = Mathf.Clamp(q, 0, Web ? 5 : QualitySettings.names.Length - 1);
            int index = Web ? Mathf.Max(0, System.Array.IndexOf(QualitySettings.names, Level == 5 ? "Phone" : "Web")) : Level;
            if (QualitySettings.GetQualityLevel() != index) QualitySettings.SetQualityLevel(index, true);
            if (Bot.Running) return;   // the bot runs flat out
            var s = Save.Data.settings;
            if (Application.isMobilePlatform) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = s.battery == 1 ? 30 : 60; return; }
            int cap = Mathf.Clamp(s.frameCap, 0, Caps.Length - 1);
            QualitySettings.vSyncCount = cap == 0 ? 1 : 0;
            Application.targetFrameRate = CapFps[cap];
        }

        /// Window mode and resolution. Untouched until the player changes one of them.
        public static readonly FullScreenMode[] Modes = Application.platform == RuntimePlatform.WindowsPlayer
            ? new[] { FullScreenMode.FullScreenWindow, FullScreenMode.ExclusiveFullScreen, FullScreenMode.Windowed }
            : new[] { FullScreenMode.FullScreenWindow, FullScreenMode.Windowed };
        public static string ModeName(FullScreenMode m) => m switch { FullScreenMode.ExclusiveFullScreen => "Exclusive", FullScreenMode.Windowed => "Windowed", FullScreenMode.MaximizedWindow => "Windowed", _ => "Fullscreen" };
        public static FullScreenMode Mode(Settings s) => s.windowMode < 0 ? Screen.fullScreenMode : (FullScreenMode)s.windowMode;

        /// Every distinct size the display offers, at least 1280x720, smallest first.
        public static List<Vector2Int> Resolutions()
        {
            var list = new List<Vector2Int>();
            foreach (var r in Screen.resolutions) { var v = new Vector2Int(r.width, r.height); if (v.x >= 1280 && v.y >= 720 && !list.Contains(v)) list.Add(v); }
            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return list;
        }

        public static void ApplyDisplay(Settings s)
        {
            if (Application.isMobilePlatform || Application.isEditor || s.windowMode < 0 && s.resW <= 0) return;
            var mode = Mode(s);
            int w = s.resW, h = s.resH;
            if (w <= 0) { if (mode == FullScreenMode.Windowed) { w = Mathf.Min(1600, Display.main.systemWidth); h = Mathf.Min(900, Display.main.systemHeight); } else { w = Display.main.systemWidth; h = Display.main.systemHeight; } }
            if (Screen.width != w || Screen.height != h || Screen.fullScreenMode != mode) Screen.SetResolution(w, h, mode);
        }
    }
}
