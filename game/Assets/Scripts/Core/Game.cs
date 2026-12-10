using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    public class Boot : MonoBehaviour
    {
        void Awake() { if (!Game.I) Game.Create(); Destroy(gameObject); }
    }

    /// Runs the game: builds the world, starts Wick, and handles beacons, embers, falls, the sea, zones, saving and the end.
    public class Game : MonoBehaviour
    {
        public static Game I;
        public enum State { Loading, Title, Play, Paused, Ending }
        public State state = State.Loading;
        public Course course; public Wick wick; public CameraRig rig; public Ui ui;
        public int zoneIndex = -1, node;
        float saveTimer, streakNodes; int lastNode; float lastFallTime;
        readonly List<Vector3> recentFalls = new List<Vector3>();
        public bool testing;

        public static void Create()
        {
            var g = new GameObject("Game"); DontDestroyOnLoad(g); g.AddComponent<Game>();
        }

        void Awake()
        {
            I = this;
            Application.targetFrameRate = Application.isMobilePlatform ? 60 : -1;
            Save.Load();
            testing = Args.Has("-mw-bot") || Args.Has("-mw-shots") || Args.Has("-mw-tour");
            if (testing && !Args.Has("-mw-keep")) Save.Data = new SaveData { settings = Save.Data.settings };
        }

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
            yield return course.Build();
            Debug.Log($"MW build took {Time.realtimeSinceStartup - t0:0.0}s");
            for (int i = 0; i < course.beacons.Count; i++) course.beacons[i].SetLit(i <= Save.Data.beacon, false);

            var wg = new GameObject("Wick"); wick = wg.AddComponent<Wick>(); wg.AddComponent<WickRig>();
            wick.Landed += OnLanded;
            Spawn();
            ui.Loading(false);

            if (Args.Has("-mw-bot")) { gameObject.AddComponent<Bot>(); state = State.Play; yield break; }
            if (Args.Has("-mw-shots")) { gameObject.AddComponent<Shots>(); state = State.Play; yield break; }
            if (Args.Has("-mw-play")) { Begin(false); yield break; }
            ToTitle();
        }

        void Spawn()
        {
            var d = Save.Data;
            if (d.started && d.pos != Vector3.zero) wick.Teleport(d.pos, d.yaw);
            else { var n = course.nodes[0]; wick.Teleport(n.Land + Vector3.up * .05f, Face(n)); }
            rig.Snap(wick.yaw);
            UpdateZone(true);
        }
        static float Face(Node n) { var d = n.Depart - n.Land; return d.sqrMagnitude < .01f ? 0 : Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }

        public void ToTitle()
        {
            state = State.Title; Time.timeScale = 1; wick.frozen = true;
            rig.cinematic = true;
            Music.I.Play("title");
            ui.Title();
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        }

        public void Begin(bool fresh)
        {
            if (fresh)
            {
                Save.Reset();
                for (int i = 0; i < course.beacons.Count; i++) course.beacons[i].SetLit(false, false);
                foreach (var e in course.embers) e.gameObject.SetActive(true);
                Spawn();
            }
            bool resumed = Save.Data.started;
            Save.Data.started = true;
            course.beacons[0].SetLit(true, false); if (Save.Data.beacon < 0) Save.Data.beacon = 0;
            state = State.Play; wick.frozen = false; rig.cinematic = false; rig.Snap(wick.yaw);
            ui.Hud();
            Lock(true);
            zoneIndex = -1; UpdateZone(false);
            if (!resumed) Keeper.I.Say("intro_1", 2, true);
            else Keeper.I.Say("resume", 4);
        }

        public static void Lock(bool on)
        {
            if (Application.isMobilePlatform) return;
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on;
        }

        void Update()
        {
            if (state == State.Title) TitleCamera();
            if (state != State.Play && state != State.Paused) return;
            In.Poll();
            if (In.Pause && !In.Bot) { if (state == State.Play) Pause(true); else if (ui.CanUnpause) Pause(false); }
            if (state != State.Play) return;
            float dt = Time.deltaTime;
            Save.Data.time += dt;
            if (!Application.isMobilePlatform && Cursor.lockState != CursorLockMode.Locked && UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame) Lock(true);
            UpdateZone(false);
            TrackNode();
            Save.Data.best = Mathf.Max(Save.Data.best, wick.transform.position.y);
            // saved where you stand
            saveTimer += dt;
            if (saveTimer > 4 && wick.grounded && wick.groundTime > .5f && !testing)
            {
                saveTimer = 0; Save.Data.pos = wick.transform.position; Save.Data.yaw = wick.yaw; Save.Write();
            }
            if (wick.idle > 75) { if (Keeper.I.Say("idle", 30, false)) wick.idle = 0; }
            // the end
            if (course.moonWick && (wick.transform.position - course.moonWick.position).Flat().magnitude < 3.2f && wick.transform.position.y > course.moonWick.position.y - 2) StartCoroutine(Ending());
        }

        /// The title drifts round the spire at the height you've climbed to, so it shows where you left off.
        void TitleCamera()
        {
            float t = Time.time * .025f + 2.2f, y = wick ? wick.transform.position.y : 10;
            Vector3 c = new Vector3(0, y, 0);
            Vector3 pos = c + new Vector3(Mathf.Cos(t) * 58, -6 + Mathf.Sin(t * 1.7f) * 1.5f, Mathf.Sin(t) * 58);
            if (pos.y < Zones.SeaY + 4) pos.y = Zones.SeaY + 4;
            Vector3 fwd = (c - pos).Flat().normalized, right = Vector3.Cross(Vector3.up, fwd);
            rig.cinePos = pos;
            rig.cineLook = c + Vector3.up * 14 - right * 24;   // the spire sits on the right, the menu on the left
        }

        public void Pause(bool on)
        {
            state = on ? State.Paused : State.Play;
            Time.timeScale = on ? 0 : 1;
            AudioListener.pause = false;
            if (on) { ui.Pause(); Lock(false); Sfx.Ui("ui_pause"); }
            else { ui.Hud(); Lock(true); }
        }

        void UpdateZone(bool silent)
        {
            var z = Zones.At(wick.transform.position.y);
            // a little hysteresis so the music doesn't flicker at a boundary
            if (zoneIndex >= 0 && z.index != zoneIndex && Mathf.Abs(wick.transform.position.y - (z.index > zoneIndex ? z.y0 : Zones.All[zoneIndex].y0)) < 3) return;
            if (z.index == zoneIndex) return;
            zoneIndex = z.index;
            for (int i = 0; i < course.zoneRoots.Length; i++) course.zoneRoots[i].gameObject.SetActive(Mathf.Abs(i - z.index) <= 1 || i == course.zoneRoots.Length - 1 && z.index >= 9);
            Music.I.Play(z.music); Music.I.Ambience(z.ambience);
            if (silent) return;
            bool first = (Save.Data.zonesSeen & (1 << z.index)) == 0;
            Save.Data.zonesSeen |= 1 << z.index;
            if (first && state == State.Play)
            {
                ui.ZoneCard(z);
                Sfx.Ui("zone_sting", .8f);
                Keeper.I.Say("zone_" + (z.index + 1).ToString("00"), 6, true);
            }
        }

        /// Which stop on the path Wick is nearest to: for tutorials, streaks and the bot.
        void TrackNode()
        {
            if (!wick.grounded) return;
            Vector3 p = wick.transform.position; float best = 9; int bi = node;
            for (int i = Mathf.Max(0, node - 40); i < Mathf.Min(course.nodes.Count, node + 40); i++)
            {
                float d = (course.nodes[i].Land - p).sqrMagnitude; if (d < best) { best = d; bi = i; }
            }
            if (bi != node)
            {
                if (bi > node) { streakNodes += bi - node; if (streakNodes >= 14) { streakNodes = 0; Keeper.I.Say("streak", 25, false, .35f); } }
                node = bi;
                var next = node + 1 < course.nodes.Count ? course.nodes[node + 1] : null;
                if (next != null)
                {
                    if (next.hop == Hop.Puff) Keeper.I.Say("tut_puff", 3, true);
                    else if (next.hop == Hop.Float) Keeper.I.Say("tut_float", 3, true);
                }
                if (node > 12) Keeper.I.Say("tut_clamber", 20, true, .2f);
            }
        }

        void OnLanded(float fall, Vector3 at)
        {
            if (fall < 8 || state != State.Play) return;
            var d = Save.Data;
            d.falls++; d.fallen += fall; d.biggest = Mathf.Max(d.biggest, fall); streakNodes = 0;
            recentFalls.Add(at); if (recentFalls.Count > 4) recentFalls.RemoveAt(0);
            int same = 0; foreach (var r in recentFalls) if ((r - at).sqrMagnitude < 36) same++;
            if (same >= 3 && Keeper.I.Say("repeat", 10, false, .8f)) { recentFalls.Clear(); return; }
            if (fall > 130) Keeper.I.Say("fall_h", 4);
            else if (fall > 50) Keeper.I.Say("fall_l", 6, false, .9f);
            else if (fall > 20) Keeper.I.Say("fall_m", 12, false, .6f);
            else Keeper.I.Say("fall_s", 20, false, .25f);
            if (fall > 30 && d.embers > 0 && d.recalls == 0) Keeper.I.Say("tut_recall", 8, true);
            lastFallTime = Time.time;
        }

        public void Clambered() { Sfx.Play("clamber", wick.transform.position, .7f); }

        public void LightBeacon(Beacon b)
        {
            if (state != State.Play) return;
            b.SetLit(true, true);
            if (b.index > Save.Data.beacon)
            {
                Save.Data.beacon = b.index;
                ui.Toast("Beacon lit");
                if (b.index > 0) Keeper.I.Say("beacon", 20, false, .55f);
                Save.Data.pos = wick.transform.position; Save.Data.yaw = wick.yaw; Save.Write();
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
            Save.Write();
        }

        /// Spend an ember to go back to the highest lit beacon.
        public bool Recall()
        {
            var d = Save.Data;
            if (d.embers <= 0) { Keeper.I.Say("no_embers", 2); return false; }
            if (d.beacon < 0 || d.beacon >= course.beacons.Count) return false;
            d.embers--; d.recalls++;
            StartCoroutine(Warp(course.beacons[d.beacon], "recall", "recall"));
            return true;
        }

        /// The sea gives you back at the highest beacon you'd lit below where your fall began, never higher.
        public void Sea()
        {
            if (state != State.Play || warping) return;
            Save.Data.seaFalls++;
            float from = wick.fallTop; int pick = 0;
            for (int i = 0; i <= Mathf.Min(Save.Data.beacon, course.beacons.Count - 1); i++) if (course.beacons[i].transform.position.y <= from + 2) pick = i;
            Sfx.Ui("splash", 1);
            StartCoroutine(Warp(course.beacons[pick], "respawn", "sea"));
        }

        bool warping;
        IEnumerator Warp(Beacon b, string sound, string line)
        {
            warping = true; wick.frozen = true;
            Sfx.Ui(sound, .9f);
            yield return ui.Fade(1, .35f);
            wick.Teleport(b.Spawn, b.Face); rig.Snap(wick.yaw);
            wick.heat = Wick.HeatMax;
            UpdateZone(true); zoneIndex = -1; UpdateZone(true);
            yield return new WaitForSecondsRealtime(.15f);
            wick.frozen = false; warping = false;
            yield return ui.Fade(0, .5f);
            Keeper.I.Say(line, 6, false, .8f);
            Save.Data.pos = wick.transform.position; Save.Data.yaw = wick.yaw; Save.Write();
        }

        public void SaveAndQuit(bool toDesktop)
        {
            if (wick.grounded) { Save.Data.pos = wick.transform.position; Save.Data.yaw = wick.yaw; }
            Save.Write();
            Time.timeScale = 1;
            Keeper.I.Say("quit", 1);
            if (toDesktop) { Application.Quit(); return; }
            ToTitle();
        }

        bool ended;
        IEnumerator Ending()
        {
            if (ended) yield break;
            ended = true; state = State.Ending; wick.frozen = true; Lock(false);
            Save.Data.finished = true; if (Save.Data.finishTime <= 0) Save.Data.finishTime = Save.Data.time; Save.Write();
            ui.Clear();
            Music.I.Play("ending", false);
            Sfx.Ui("beacon_light", 1);
            Beacon.Ending(course.moonCentre);   // from 3 s every lit beacon turns its beam to the moon, lowest first
            rig.cinematic = true;
            Vector3 top = course.moonWick.position, flameAt = top + Vector3.up * 6.2f;
            Vector3 side = (wick.transform.position - top).Flat().normalized; if (side.sqrMagnitude < .1f) side = Vector3.right;
            rig.cinePos = top + side * 8 + Vector3.up * 2.5f; rig.cineLook = flameAt;
            // the wick catches: a flame, a halo, and the moon slowly filling with warm light
            var flame = new GameObject("Moon flame").AddComponent<Light>(); flame.type = LightType.Point; flame.range = 90; flame.color = new Color(1, .72f, .42f); flame.transform.position = flameAt + Vector3.up;
            var halo = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(halo.GetComponent<Collider>()); halo.transform.position = flameAt;
            halo.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("MW/Glow")) { color = new Color(3f, 1.4f, .5f) };
            Fx.Burst(flameAt, new Color(1, .7f, .3f), 160);
            var mats = new List<Material>(); foreach (var r in course.moon.renderers) mats.AddRange(r.materials);
            for (float t = 0; t < 9; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / 9);
                flame.intensity = k * 40; Sky.I.moonLit = k;
                halo.transform.localScale = Vector3.one * (.4f + k * 3.2f) * (1 + Mathf.Sin(t * 9) * .04f);
                foreach (var m in mats) if (m.HasProperty("_Emission")) m.SetColor("_Emission", Color.Lerp(new Color(.55f, .6f, .8f) * .16f, new Color(1, .78f, .5f) * .42f, k));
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

        public void ContinueAfterEnding() { ended = false; state = State.Play; wick.frozen = false; rig.cinematic = false; rig.Snap(wick.yaw); ui.Hud(); Lock(true); wick.Teleport(course.beacons[^1].Spawn, wick.yaw); }

        public void ApplySettings()
        {
            var s = Save.Data.settings;
            Music.I.volume = s.music; Sfx.Volume = s.sfx; if (Keeper.I) Keeper.I.volume = s.voice;
            In.Sensitivity = s.sensitivity; In.InvertY = s.invertY == 1 ? -1 : 1;
            Gfx.Apply(s.quality);
        }

        public void StopRumble() { UnityEngine.InputSystem.Gamepad.current?.SetMotorSpeeds(0, 0); }
        void OnApplicationQuit() { StopRumble(); if (state == State.Play && wick && wick.grounded && !testing) { Save.Data.pos = wick.transform.position; Save.Data.yaw = wick.yaw; Save.Write(); } }
        void OnApplicationPause(bool p) { if (p && state == State.Play) { Save.Write(); Pause(true); } }
    }

    /// Graphics levels: Ultra, High, Medium, Low on computers; Phone on phones and tablets.
    public static class Gfx
    {
        public static readonly string[] Names = { "Ultra", "High", "Medium", "Low" };
        public static int Level;
        public static void Init()
        {
            if (Save.Data.settings.quality < 0)
                Save.Data.settings.quality = Application.isMobilePlatform ? 5 : SystemInfo.graphicsMemorySize >= 8000 ? 0 : SystemInfo.graphicsMemorySize >= 4000 ? 1 : 2;
            Apply(Save.Data.settings.quality);
        }
        public static void Apply(int q)
        {
            if (Application.isMobilePlatform) q = 5;
            Level = Mathf.Clamp(q, 0, QualitySettings.names.Length - 1);
            if (QualitySettings.GetQualityLevel() != Level) QualitySettings.SetQualityLevel(Level, true);
            QualitySettings.vSyncCount = Application.isMobilePlatform ? 0 : 1;
        }
    }
}
