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
        public int invertY = 0, quality = -1, subtitles = 1, rumble = 1, keeper = 1, showTimer = 0;
    }

    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public bool started, finished;
        public Vector3 pos; public float yaw;
        public int beacon = -1;            // index of the highest beacon lit
        public int embers = 3;
        public List<int> emberTaken = new List<int>();
        public double time;                 // seconds climbed
        public int falls; public float fallen, biggest, best;
        public int recalls, seaFalls;
        public int zonesSeen;               // bit per zone
        public List<string> said = new List<string>();   // one-off Keeper lines already spoken
        public double finishTime;
        public Settings settings = new Settings();
    }

    /// The climb is saved where you stand, every few seconds while you are on the ground, and when you quit.
    public static class Save
    {
        public static SaveData Data = new SaveData();
        static string PathFor => System.IO.Path.Combine(Application.persistentDataPath, Args.Has("-mw-bot") || Args.Has("-mw-shots") ? "test_save.json" : "save.json");

        public static void Load()
        {
            try
            {
                if (File.Exists(PathFor)) Data = JsonUtility.FromJson<SaveData>(File.ReadAllText(PathFor)) ?? new SaveData();
            }
            catch (Exception e) { Debug.LogWarning("MW save unreadable, starting fresh: " + e.Message); Data = new SaveData(); }
            Data.settings ??= new Settings();
            Data.said ??= new List<string>(); Data.emberTaken ??= new List<int>();
        }

        public static void Write()
        {
            if (Args.Has("-mw-nosave")) return;
            try
            {
                string tmp = PathFor + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(Data));
                if (File.Exists(PathFor)) File.Delete(PathFor);
                File.Move(tmp, PathFor);
            }
            catch (Exception e) { Debug.LogWarning("MW save failed: " + e.Message); }
        }

        /// A new climb keeps the settings.
        public static void Reset()
        {
            var s = Data.settings;
            Data = new SaveData { settings = s };
            Write();
        }
    }
}
