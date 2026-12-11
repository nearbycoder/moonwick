using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace MW
{
    [Serializable]
    public class Settings
    {
        public float music = .7f, sfx = .9f, voice = 1f, sensitivity = 1f;
        public int invertY = 0, quality = -1, subtitles = 1, rumble = 1, keeper = 1, showTimer = 0;   // showTimer: 0 off, 1 climb, 2 climb + splits
        // iteration 18: settings in tabs
        public int subSize = 0;                                       // subtitles 100 / 125 / 150%
        public int toggleFloat = 0, marker = 1;                       // accessibility: float latches after a puff; the landing marker
        public int windowMode = -1, resW = 0, resH = 0, frameCap = 0;  // desktop display; -1 / 0 = leave as the player started
        public float fov = 62; public int shake = 1, fallZoom = 1;
        public int speed = 0, heat = 0, freeRecall = 0, nextStop = 0;  // assists: game speed 100/90/80/70%, heat x1/1.5/2
        public int autoQuality = 0;                                   // 1 once the first-run frame check has been done
        // iteration 19: phones
        public int battery = 0;                                       // battery saver: 30 frames a second
        public int touchSize = 1, touchOpacity = 1;                   // touch buttons: small / medium / large, faint / normal / strong
    }

    [Serializable]
    public class SaveData
    {
        public int version = Save.Version;
        public bool started, finished;
        public Vector3 pos; public float yaw;
        // where you stood: on a piece, relative to the part under your feet, so moving junk carries the save along
        public int piece = -1, part = -1; public Vector3 local;
        // or in the air: quitting mid-fall resumes the fall, and it still counts
        public bool airborne; public Vector3 vel; public float fallTop;
        public float beaconY;               // height of the highest beacon lit, for moving a save onto a changed course
        public string course;               // Course.Fingerprint of the course this save was made on
        public int beacon = -1;            // index of the highest beacon lit
        public int embers = 3;
        public List<int> emberTaken = new List<int>();
        public double time;                 // seconds climbed
        public int falls; public float fallen, biggest, best;
        public int recalls, seaFalls;
        public int zonesSeen;               // bit per zone
        public List<string> said = new List<string>();   // one-off Keeper lines already spoken
        public bool quitAfterFall;          // the last session ended within 20 s of a fall over 30 m (the Keeper notices)
        public double finishTime;
        public bool assisted;               // an assist was on at some point this climb
        public double[] splits = new double[Splits.Count];   // time at the first entry to zones 2-12, then the finish (0 = not yet)
        public Settings settings = new Settings();
    }

    /// What outlives every climb: best times and lifetime totals. Kept in its own file, and a new climb never clears it.
    [Serializable]
    public class Records
    {
        public double bestTime, bestAssisted;                // 0 until there's a finish; assisted climbs are kept apart
        // cumulative times of the best climb, and the fastest each zone has ever been climbed (see Splits)
        public double[] bestSplits = new double[Splits.Count], goldSplits = new double[Splits.Count];
        public int completions, assistedCompletions, falls; public float fallen, biggest;
    }

    /// The climb is saved where you are, on the ground or in the air, every few seconds and when you quit. Writes are
    /// atomic (a temp file swapped in, the last good save kept as .bak), and a save that can't be read or puts you somewhere
    /// impossible falls back to the backup, then to your last beacon.
    public static class Save
    {
        public const int Version = 2;
        public static SaveData Data = new SaveData();
        public static Records Records = new Records();
        public static bool Sandbox;         // tests save to test_*.json so they never touch a real climb
        public static string From;          // the file the last Load used, for tests and the log
        static bool Test => Sandbox || Bot.Running || Args.Has("-mw-bot") || Args.Has("-mw-shots") || Args.Has("-mw-pages") || Args.Has("-mw-layouts");
        public static string PathFor => Path.Combine(Application.persistentDataPath, Test ? "test_save.json" : "save.json");
        public static string RecordsPath => Path.Combine(Application.persistentDataPath, Test ? "test_records.json" : "records.json");
        // JsonUtility may write NaN or Infinity, which it can't always read back; read them as an impossible number instead
        static readonly System.Text.RegularExpressions.Regex NonFinite = new System.Text.RegularExpressions.Regex(@"(?<=[:,\[]\s*)-?(NaN|Infinity)\b");

        public static void Load()
        {
            SaveData rejected = null;
            Data = Read(PathFor, Valid, ref rejected);
            if (Data == null && rejected != null)
            {
                // every copy put you somewhere impossible: keep the climb, wake at the last beacon
                Data = rejected; Data.pos = Vector3.zero; Data.piece = -1; Data.airborne = false; From += " (position dropped)";
                Debug.LogWarning("MW save: no copy had a usable position; waking at the last beacon");
            }
            Data ??= new SaveData();
            Upgrade(Data);
            Records unused = null;
            string from = From;
            Records = Read<Records>(RecordsPath, r => true, ref unused) ?? new Records();
            From = from;
            if (Records.bestSplits == null || Records.bestSplits.Length != Splits.Count) Array.Resize(ref Records.bestSplits, Splits.Count);
            if (Records.goldSplits == null || Records.goldSplits.Length != Splits.Count) Array.Resize(ref Records.goldSplits, Splits.Count);
        }

        /// Tries the file, then its backup, then a temp file a crash left behind. The first one that parses and passes
        /// the check wins; the first that parses but fails it is handed back in `rejected`.
        static T Read<T>(string path, Func<T, bool> valid, ref T rejected) where T : class
        {
            From = null;
            foreach (var f in new[] { path, path + ".bak", path + ".tmp" })
            {
                if (!File.Exists(f)) continue;
                T d;
                try { d = Parse<T>(File.ReadAllText(f)); }
                catch (Exception e) { Debug.LogWarning($"MW save: {Path.GetFileName(f)} unreadable ({e.Message})"); continue; }
                if (d == null) { Debug.LogWarning($"MW save: {Path.GetFileName(f)} is empty"); continue; }
                if (valid(d)) { From = f; return d; }
                Debug.LogWarning($"MW save: {Path.GetFileName(f)} puts you somewhere impossible");
                if (rejected == null) { rejected = d; From = f; }
            }
            return null;
        }

        static T Parse<T>(string text)
        {
            try { return JsonUtility.FromJson<T>(text); }
            catch (Exception) when (NonFinite.IsMatch(text)) { return JsonUtility.FromJson<T>(NonFinite.Replace(text, "1e30")); }
        }

        static bool Ok(float f) => !float.IsNaN(f) && !float.IsInfinity(f);
        static bool Ok(Vector3 v) => Ok(v.x) && Ok(v.y) && Ok(v.z);
        static bool Valid(SaveData d) => Ok(d.pos) && d.pos.y >= Zones.SeaY - 5 && d.pos.y <= 1600 && Mathf.Abs(d.pos.x) < 5000 && Mathf.Abs(d.pos.z) < 5000;

        /// Brings an older save up to date. Version 1 only knew a world position, taken while standing.
        static void Upgrade(SaveData d)
        {
            if (d.version < 2) { d.piece = d.part = -1; d.local = Vector3.zero; d.airborne = false; d.vel = Vector3.zero; d.fallTop = d.pos.y; d.course = null; }
            if (d.version > Version) Debug.LogWarning($"MW save is from a newer Moonwick (version {d.version}); reading what this one knows");
            if (!Ok(d.local)) d.piece = -1;
            if (!Ok(d.vel) || !Ok(d.fallTop)) d.airborne = false;
            d.version = Version;
            d.settings ??= new Settings();
            d.said ??= new List<string>(); d.emberTaken ??= new List<int>();
            if (d.splits == null || d.splits.Length != Splits.Count) Array.Resize(ref d.splits, Splits.Count);   // saves from before splits
        }

        public static void Write()
        {
            if (Args.Has("-mw-nosave")) return;
            try
            {
                Data.version = Version;
                Atomic(PathFor, JsonUtility.ToJson(Data));
                Atomic(RecordsPath, JsonUtility.ToJson(Records));
            }
            catch (Exception e) { Debug.LogWarning("MW save failed: " + e.Message); }
        }

        /// Write beside, then swap in: there's always a whole save on disk, whenever the game is killed.
        static void Atomic(string path, string text)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, text);
            if (!File.Exists(path)) { File.Move(tmp, path); return; }
            try { File.Replace(tmp, path, path + ".bak"); }
            catch (Exception) when (File.Exists(tmp))
            {
                // a file system that can't swap: keep the old one as the backup first, then copy over
                if (File.Exists(path)) File.Copy(path, path + ".bak", true);
                File.Copy(tmp, path, true); File.Delete(tmp);
            }
        }

        /// A new climb keeps the settings, and the records.
        public static void Reset()
        {
            var s = Data.settings;
            Data = new SaveData { settings = s };
            Write();
        }
    }
}
