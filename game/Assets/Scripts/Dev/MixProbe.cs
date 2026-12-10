using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MW
{
    /// Measures the mix, since nobody can listen: logs listener RMS, music volume, the music lowpass and the wind every 0.1 s
    /// through a scripted 120 m drop, on the harbour deck and in open air in z10, and (with -mw-mixidle) a 5-minute idle.
    /// Flags: -mw-mixprobe [-mw-mixidle] [-mw-out file]; or MixProbe.Out = file; Game.I.gameObject.AddComponent<MixProbe>().
    public class MixProbe : MonoBehaviour
    {
        public static string Out; public static bool Done, Idle; public static string Report = "";
        readonly StringBuilder log = new StringBuilder(), sum = new StringBuilder();
        readonly float[] buf = new float[1024];
        int fails;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Args.Has("-mw-mixprobe")) new GameObject("MixProbe").AddComponent<MixProbe>();
            if (Args.Has("-mw-mixgauntlet")) new GameObject("MixGauntlet").AddComponent<MixGauntlet>();
        }

        float Rms()
        {
            AudioListener.GetOutputData(buf, 0); double s = 0;
            foreach (var x in buf) s += x * x;
            return Mathf.Sqrt((float)(s / buf.Length));
        }
        void Row(string tag)
        {
            var m = Music.I; var w = Wick.I;
            log.AppendLine($"{tag,-8} t {Time.unscaledTime:0.0} y {w.transform.position.y,7:0.0} grounded {(w.grounded ? 1 : 0)} rms {Rms():0.0000} music {m.MusicVolume:0.000} cutoff {m.Cutoff,6:0} wind {m.WindVolume:0.000} open {m.Openness:0.00} amb {m.AmbienceVolume:0.000}");
        }
        void Check(string what, bool ok) { sum.AppendLine($"MW MIX {(ok ? "ok  " : "FAIL")} {what}"); if (!ok) fails++; }
        static IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }

        IEnumerator Start()
        {
            Done = false;
            while (!Game.I || Game.I.state == Game.State.Loading || !Game.I.wick) yield return null;
            var g = Game.I; var w = g.wick; var m = Music.I;
            if (g.state != Game.State.Play) g.Begin(false);
            In.Bot = true; In.Move = Vector2.zero; In.Jump = In.JumpDown = false;   // hands off, and the Keeper stays quiet
            m.NoRest = !Idle;
            yield return Wait(.5f);

            // wind on the harbour deck
            var n0 = g.course.nodes[0];
            w.Teleport(n0.Land + Vector3.up * .05f, 0); yield return Wait(3);
            for (int i = 0; i < 5; i++) { Row("harbour"); yield return Wait(.1f); }
            float harbour = m.WindVolume;
            Check($"wind on the harbour deck {harbour:0.000} <= .2 (open {m.Openness:0.00})", harbour <= .2f);

            // wind in open air in the Aurora Glasswind (z10), held still in the sky well clear of the spire
            w.Teleport(new Vector3(70, 1070, 0), 0); w.frozen = true;
            yield return Wait(3);
            for (int i = 0; i < 5; i++) { Row("z10air"); yield return Wait(.1f); }
            float air = m.WindVolume;
            Check($"wind in open air in z10 {air:0.000} >= .45 (open {m.Openness:0.00})", air >= .45f);
            w.frozen = false;

            // a 120 m drop onto a slab out in the tea zone's sky
            var slab = GameObject.CreatePrimitive(PrimitiveType.Cube); slab.name = "Probe slab";
            slab.transform.position = new Vector3(160, 279.5f, 160); slab.transform.localScale = new Vector3(14, 1, 14); Physics.SyncTransforms();
            w.Teleport(new Vector3(160, 280.05f, 160), 0); yield return Wait(4);   // stand, let the music settle
            float pre = m.MusicVolume;
            for (int i = 0; i < 5; i++) { Row("pre"); yield return Wait(.1f); }
            w.Teleport(new Vector3(160, 400.05f, 160), 0);
            float minCut = 99999, minVol = 9, landedAt = -1, back = -1, t0 = Time.unscaledTime;
            bool left = false;
            while (Time.unscaledTime - t0 < 14)
            {
                Row(landedAt < 0 ? "fall" : "after");
                if (!w.grounded) left = true;
                if (left && w.grounded && landedAt < 0) landedAt = Time.unscaledTime;
                minCut = Mathf.Min(minCut, m.Cutoff); minVol = Mathf.Min(minVol, m.MusicVolume);
                if (landedAt > 0 && back < 0 && m.MusicVolume >= pre * .95f) back = Time.unscaledTime - landedAt;
                if (back >= 0 && Time.unscaledTime - landedAt > back + 1) break;
                yield return Wait(.1f);
            }
            Check($"120 m drop: landed {(landedAt > 0 ? "yes" : "NO")}, lowpass bottomed at {minCut:0} Hz (< 1500)", landedAt > 0 && minCut < 1500);
            Check($"120 m drop: music {pre:0.000} -> {minVol:0.000}, a dip of {(1 - minVol / Mathf.Max(.0001f, pre)) * 100:0}% (>= 40%)", minVol <= pre * .6f);
            Check($"120 m drop: music back to 95% {back:0.00} s after landing (<= 3.5)", back >= 0 && back <= 3.5f);
            Destroy(slab);

            if (Idle)
            {
                // five minutes standing on the harbour deck: the music should rest at least once for over 40 s
                m.NoRest = false;
                w.Teleport(n0.Land + Vector3.up * .05f, 0);
                g.zoneIndex = -1;   // replay the zone's music from the top
                float quietFrom = -1, longest = 0, start = Time.unscaledTime, ambMin = 9;
                while (Time.unscaledTime - start < 300)
                {
                    bool quiet = m.MusicVolume < .01f;
                    if (quiet) { if (quietFrom < 0) quietFrom = Time.unscaledTime; longest = Mathf.Max(longest, Time.unscaledTime - quietFrom); ambMin = Mathf.Min(ambMin, m.AmbienceVolume); }
                    else quietFrom = -1;
                    if (Mathf.Repeat(Time.unscaledTime - start, 2) < .1f) Row("idle");
                    yield return Wait(.1f);
                }
                Check($"5-minute idle: longest ambience-only stretch {longest:0.0} s (> 40), ambience at least {ambMin:0.000} through it", longest > 40 && ambMin > .02f);
            }

            In.Bot = false; m.NoRest = false;
            Report = $"MW MIX {(fails == 0 ? "all ok" : fails + " FAILED")}\n" + sum + "\n" + log;
            string path = Out ?? Args.Get("-mw-out", Path.Combine(Application.persistentDataPath, "mixprobe.txt"));
            File.WriteAllText(path, Report);
            Debug.Log(sum.ToString());
            Done = true;
            if (Args.Has("-mw-quit")) Application.Quit();
        }
    }

    /// Pause, rumble and ducking edge cases, each logged as 'MW GAUNTLET ok|FAIL'.
    /// (Its own class so it merges with the general Dev/Gauntlet.cs the interface iterations add.)
    public class MixGauntlet : MonoBehaviour
    {
        public static bool Done; public static string Report = "";
        readonly StringBuilder sb = new StringBuilder();
        void Case(string what, bool ok) { string l = $"MW GAUNTLET {(ok ? "ok" : "FAIL")} {what}"; sb.AppendLine(l); Debug.Log(l); }
        static IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.unscaledDeltaTime) yield return null; }

        IEnumerator Start()
        {
            Done = false;
            while (!Game.I || Game.I.state == Game.State.Loading || !Game.I.wick) yield return null;
            var g = Game.I; var w = g.wick; var m = Music.I;
            if (g.state != Game.State.Play) g.Begin(false);
            In.Bot = false; In.Move = Vector2.zero;
            int rumble = Save.Data.settings.rumble, keeper = Save.Data.settings.keeper; Save.Data.settings.rumble = 1; Save.Data.settings.keeper = 1;
            m.NoRest = true;
            yield return Wait(1);

            // 1. pause mid-fall: the world's audio pauses, the music plays on
            w.Teleport(w.transform.position + Vector3.up * 60, w.yaw); yield return Wait(.6f);
            bool falling = !w.grounded;
            g.Pause(true);
            float before = SourceTime(m); yield return Wait(.4f); float after = SourceTime(m);
            Case($"pause mid-fall (falling {falling}): AudioListener.pause {AudioListener.pause}, state {g.state}, music time {before:0.00} -> {after:0.00}",
                 falling && AudioListener.pause && g.state == Game.State.Paused && after > before + .2f);
            g.Pause(false);
            Case($"unpause: AudioListener.pause {AudioListener.pause}", !AudioListener.pause);
            yield return Wait(.2f);

            // 2. pause 0.1 s after a rumble: motors stop and stay stopped
            var pad = InputSystem.AddDevice<Gamepad>("MixGauntletPad");
            yield return Wait(.1f);
            In.Rumble(.7f, .5f, .3f); bool started = In.MotorsOn;
            yield return Wait(.1f);
            g.Pause(true); bool stopped = !In.MotorsOn;
            yield return Wait(.5f); bool still = !In.MotorsOn;
            Case($"pause .1 s into Rumble(.7,.5,.3): motors started {started}, stopped on pause {stopped}, still stopped .5 s later {still}", started && stopped && still);
            g.Pause(false);
            // and a rumble left alone stops on its own (unscaled time)
            In.Rumble(.3f, .2f, .15f); yield return Wait(.3f);
            Case($"rumble stops by itself after .15 s: motors on {In.MotorsOn}", !In.MotorsOn);

            // 3. pulling the pad out pauses the climb
            InputSystem.RemoveDevice(pad); yield return null;
            Case($"gamepad removed: state {g.state}", g.state == Game.State.Paused);
            if (g.state == Game.State.Paused) g.Pause(false);
            yield return Wait(.2f);

            // 4. a Keeper line paused half way still unducks on time
            Keeper.I.Hush(); Keeper.I.ResetGap();
            bool said = Keeper.I.Say("resume", 0);
            float len = Keeper.I.LineLength, t0 = Time.unscaledTime;
            bool ducked = m.DuckTarget < 1;
            yield return Wait(len * .5f);
            g.Pause(true);
            while (Time.unscaledTime - t0 < len + .3f + .25f) yield return null;
            bool unducked = m.DuckTarget >= 1;
            Case($"Keeper line ({len:0.00} s) paused half way: said {said}, ducked {ducked}, unducked on time while paused {unducked}", said && ducked && unducked);
            g.Pause(false);

            Save.Data.settings.rumble = rumble; Save.Data.settings.keeper = keeper; m.NoRest = false;
            Report = sb.ToString(); Done = true;
            if (Args.Has("-mw-quit")) Application.Quit();
        }

        static float SourceTime(Music m)
        {
            float best = 0;
            foreach (var s in m.GetComponentsInChildren<AudioSource>()) if (s.ignoreListenerPause && s.isPlaying) best = Mathf.Max(best, s.time);
            return best;
        }
    }
}
