using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

namespace MW
{
    /// A quick check of a built player on any platform: does it load, build the same course as everywhere else, play,
    /// draw, and quit without an exception? Starts itself when the game is run with -mw-smoke [dir], or when a file named
    /// smoke.flag is in the save folder (phones can't be given arguments). It waits for the title, logs the course
    /// fingerprint and the load time, runs the bot over hops 0-60 and 3 hops early in each zone, photographs the title, the
    /// harbour, the carnival and the moon, then writes smoke.json (and course.txt, the full list of stops) and quits.
    [DefaultExecutionOrder(-1000)]   // before World, so the course is hashed before any mechanic moves
    public class Smoke : MonoBehaviour
    {
        CourseHash.Result? hash; StringBuilder world;
        void Update()
        {
            if (hash == null && Game.I && Game.I.course && Game.I.state != Game.State.Loading)
            {
                hash = CourseHash.Of(Game.I.course);
                world = new StringBuilder(); Game.I.course.WorldHash(world);   // every object, at full precision, before anything moves
            }
        }

        static int exceptions, errors; static readonly List<string> firstErrors = new List<string>();
        static string dir;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            string flag = Path.Combine(Application.persistentDataPath, "smoke.flag");
            bool on = Args.Has("-mw-smoke");
            if (!on && !File.Exists(flag)) return;
            dir = Args.Get("-mw-smoke", null);
            if (string.IsNullOrEmpty(dir) || dir.StartsWith("-")) dir = Application.persistentDataPath;
            if (File.Exists(flag)) { try { File.Delete(flag); } catch { } }   // one run per flag
            Application.logMessageReceived += (msg, stack, type) =>
            {
                if (type == LogType.Exception) exceptions++;
                else if (type == LogType.Error || type == LogType.Assert) errors++;
                else return;
                if (firstErrors.Count < 10) firstErrors.Add(type + ": " + msg);
            };
            new GameObject("Smoke").AddComponent<Smoke>();
            Debug.Log("MW SMOKE armed, writing to " + dir);
        }

        void Awake() => DontDestroyOnLoad(gameObject);

        IEnumerator Start()
        {
            var json = new StringBuilder("{\n");
            void Put(string k, string v, bool quote = true) => json.Append($"  \"{k}\": {(quote ? "\"" + Esc(v) + "\"" : v)},\n");
            Put("platform", Application.platform.ToString());
            Put("arch", System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString());
            Put("version", Application.version);
            Put("unity", Application.unityVersion);
            Put("device", SystemInfo.deviceModel);
            Put("gpu", SystemInfo.graphicsDeviceName + " / " + SystemInfo.graphicsDeviceType);
            Put("backend", ScriptingBackend());

            float timeout = 600;
            while (!(Game.I && Game.I.state == Game.State.Title) && Time.realtimeSinceStartup < timeout) yield return null;
            if (!(Game.I && Game.I.state == Game.State.Title)) { Put("result", "never reached the title"); Finish(json); yield break; }
            float load = Time.realtimeSinceStartup;
            var g = Game.I; var c = g.course;
            g.testing = true;   // no autosaves over a real climb
            while (hash == null) yield return null;
            var h = hash.Value;
            Debug.Log($"MW COURSEHASH exact {h.exact} cm {h.cm} hops {h.nodes - 1} pieces {h.pieces} beacons {h.beacons} embers {h.embers} assists {h.assists}");
            Put("load_seconds", load.ToString("0.00", CultureInfo.InvariantCulture), false);
            Put("fingerprint_exact", h.exact); Put("fingerprint_cm", h.cm);
            Put("course_fingerprint", c.Fingerprint);   // the save's fingerprint (Course.Hash), for comparison
            // where the course came from (players load the editor's bake) and its world print (CourseBake.cs)
            Put("course_source", c.Source); Put("world_print", c.WorldPrint); Put("world_exact", c.WorldExact);
            Debug.Log($"MW SMOKE course {c.Source} fingerprint {c.Fingerprint} world {c.WorldPrint} exact {c.WorldExact}");
            Put("hops", (h.nodes - 1).ToString(), false); Put("pieces", h.pieces.ToString(), false);
            Put("beacons", h.beacons.ToString(), false); Put("embers", h.embers.ToString(), false); Put("assists", h.assists.ToString(), false);
            try { File.WriteAllText(Path.Combine(dir, "world.txt"), world.ToString()); } catch (System.Exception e) { Debug.LogWarning("MW SMOKE world.txt: " + e.Message); }
            try { File.WriteAllText(Path.Combine(dir, "course.txt"), h.list); } catch (System.Exception e) { Debug.LogWarning("MW SMOKE course.txt: " + e.Message); }

            yield return new WaitForSeconds(2.5f);
            var shots = new List<string>();
            yield return Grab("title", shots);
            string perf = "";
            try { perf = Perf.Measure(); } catch (System.Exception e) { perf = "failed: " + e.Message; }
            Put("perf", perf);

            // the bot: the first sixty hops, then three hops just into each zone
            g.state = Game.State.Play; g.wick.frozen = false; g.rig.cinematic = false; g.ui.Hud();
            var ranges = new List<(int a, int b)> { (0, 60) };
            foreach (var z in Zones.All)
            {
                int s = c.nodes.FindIndex(n => n.zone == z);
                if (s >= 0 && s + 13 < c.nodes.Count && s + 10 > 60) ranges.Add((s + 10, s + 13));
            }
            int passed = 0, total = 0; var failed = new List<string>(); var botLines = new StringBuilder();
            // The bot doesn't need to see. Drawn into a 16 px target, a software-rendered emulator gets through it in minutes,
            // not hours. (The camera stays on: World ticks the mechanics near it, so turning it off would freeze far pieces.)
            var cam = Camera.main; var tiny = new RenderTexture(16, 16, 16) { antiAliasing = Shot.Msaa };
            if (cam) cam.targetTexture = tiny;
            foreach (var (a, b) in ranges)
            {
                string outPath = Path.Combine(dir, $"smoke_bot_{a}.txt");
                Bot.From = a; Bot.To = b; Bot.Out = outPath; Bot.Verbose = false;
                var bot = g.gameObject.AddComponent<Bot>();
                yield return null; yield return null;
                float t0 = Time.realtimeSinceStartup;
                while (Bot.Running && Time.realtimeSinceStartup - t0 < 300) yield return null;
                Destroy(bot);
                string txt = File.Exists(outPath) ? File.ReadAllText(outPath) : "";
                var m = Regex.Match(txt, @"done: (\d+)/(\d+)");
                if (m.Success) { passed += int.Parse(m.Groups[1].Value); total += int.Parse(m.Groups[2].Value); }
                else { total += b - a; failed.Add($"{a}-{b}: no result"); }
                var fm = Regex.Match(txt, @"failed: ([0-9, ]*)");
                if (fm.Success && fm.Groups[1].Value.Trim().Length > 0) failed.Add(fm.Groups[1].Value.Trim());
                foreach (var line in txt.Split('\n')) if (line.StartsWith("ok") || line.StartsWith("FAIL")) botLines.AppendLine(line.TrimEnd());
                try { File.Delete(outPath); } catch { }
            }
            if (cam) cam.targetTexture = null;
            tiny.Release(); Destroy(tiny);
            Time.captureDeltaTime = 0; Application.targetFrameRate = Application.isMobilePlatform ? 60 : -1;
            In.Bot = false;
            try { File.WriteAllText(Path.Combine(dir, "smoke_bot.txt"), botLines.ToString()); } catch { }
            Put("bot_passed", passed.ToString(), false); Put("bot_total", total.ToString(), false);
            Put("bot_failed", string.Join(", ", failed));

            // pictures along the way
            yield return Place(c, Zones.All[0], shots, "harbour");
            yield return Place(c, Zones.All.Find(z => z.id == "z07_carnival") ?? Zones.All[6], shots, "carnival");
            if (c.moonWick)
            {
                var top = c.moonWick.position;
                g.wick.Teleport(c.nodes[^1].Land + Vector3.up * .05f, g.wick.yaw); g.wick.frozen = true;
                g.zoneIndex = -1; yield return null;
                g.rig.cinematic = true; g.rig.cinePos = top + new Vector3(70, -10, -70); g.rig.cineLook = top + Vector3.down * 25;
                yield return new WaitForSeconds(2.5f);
                yield return Grab("moon", shots);
            }
            json.Append("  \"shots\": [").Append(string.Join(", ", shots)).Append("],\n");
            Finish(json);
        }

        IEnumerator Place(Course c, Zone z, List<string> shots, string name)
        {
            var g = Game.I; Node pick = null;
            foreach (var n in c.nodes) if (n.zone == z && n.Land.y > Mathf.Lerp(z.y0, z.y1, .45f)) { pick = n; break; }
            if (pick == null) yield break;
            var next = pick.index + 1 < c.nodes.Count ? c.nodes[pick.index + 1] : pick;
            Vector3 face = (next.Land - pick.Land).Flat();
            float yaw = face.sqrMagnitude > .01f ? Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg : g.wick.yaw;
            g.wick.frozen = false; g.wick.Teleport(pick.Land + Vector3.up * .05f, yaw);
            g.rig.cinematic = false; g.rig.Snap(yaw);
            yield return new WaitForSeconds(1.6f);
            g.wick.frozen = true;
            yield return Grab(name, shots);
        }

        /// A photograph, plus its mean colour and the share of pure magenta (Unity's missing-shader pink) to check by eye
        /// and by number.
        IEnumerator Grab(string name, List<string> shots)
        {
            yield return null;
            string path = Path.Combine(dir, "smoke_" + name + ".png"), entry;
            try
            {
                Shot.Take(path, true, 960, 540);
                var tex = new Texture2D(2, 2); tex.LoadImage(File.ReadAllBytes(path));
                var px = tex.GetPixels32(); double r = 0, gg = 0, b = 0; int pink = 0;
                foreach (var p in px) { r += p.r; gg += p.g; b += p.b; if (p.r > 200 && p.b > 200 && p.g < 60) pink++; }
                int n = Mathf.Max(1, px.Length); Destroy(tex);
                entry = string.Format(CultureInfo.InvariantCulture, "{{\"name\": \"{0}\", \"mean\": [{1:0.0}, {2:0.0}, {3:0.0}], \"pink\": {4:0.0000}}}",
                                      name, r / n, gg / n, b / n, pink / (double)n);
            }
            catch (System.Exception e) { entry = $"{{\"name\": \"{name}\", \"error\": \"{Esc(e.Message)}\"}}"; }
            shots.Add(entry);
            Debug.Log("MW SMOKE shot " + entry);
        }

        static void Finish(StringBuilder json)
        {
            json.Append($"  \"exceptions\": {exceptions},\n  \"errors\": {errors},\n  \"first_errors\": [");
            for (int i = 0; i < firstErrors.Count; i++) json.Append(i > 0 ? ", " : "").Append('"').Append(Esc(firstErrors[i])).Append('"');
            json.Append("],\n  \"seconds\": ").Append(Time.realtimeSinceStartup.ToString("0.0", CultureInfo.InvariantCulture)).Append("\n}\n");
            string path = Path.Combine(dir, "smoke.json");
            File.WriteAllText(path, json.ToString());
            Debug.Log("MW SMOKE done " + path + "\n" + json);
            Application.Quit();
        }

        static string ScriptingBackend()
        {
#if ENABLE_IL2CPP
            return "IL2CPP";
#else
            return "Mono";
#endif
        }

        static string Esc(string s) => (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", " ").Replace("\r", "");
    }
}
