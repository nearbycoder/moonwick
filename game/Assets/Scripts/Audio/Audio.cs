using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    /// Sound effects by name from Resources/Audio. Names with variants (_1, _2, _3) pick one at random.
    public static class Sfx
    {
        static readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();
        static readonly List<AudioSource> pool = new List<AudioSource>();
        static Transform root; static int next;
        public static float Volume = .9f;

        public static AudioClip[] Clips(string name)
        {
            if (clips.TryGetValue(name, out var c)) return c;
            var list = new List<AudioClip>();
            var one = Resources.Load<AudioClip>("Audio/" + name);
            if (one) list.Add(one);
            for (int i = 1; i <= 4; i++) { var v = Resources.Load<AudioClip>($"Audio/{name}_{i}"); if (v) list.Add(v); }
            c = list.ToArray(); clips[name] = c; return c;
        }
        public static AudioClip Clip(string name) { var c = Clips(name); return c.Length == 0 ? null : c[Random.Range(0, c.Length)]; }

        static AudioSource Source()
        {
            if (!root) { root = new GameObject("Sfx").transform; Object.DontDestroyOnLoad(root.gameObject); }
            if (pool.Count < 24) { var s = new GameObject("src").AddComponent<AudioSource>(); s.transform.SetParent(root); s.playOnAwake = false; pool.Add(s); return s; }
            for (int i = 0; i < pool.Count; i++) { var s = pool[(next + i) % pool.Count]; if (!s.isPlaying) { next = (next + i + 1) % pool.Count; return s; } }
            next = (next + 1) % pool.Count; return pool[next];
        }

        /// A sound in the world (3D) or on the listener (2D when pos is null).
        public static readonly Dictionary<string, int> Count = new Dictionary<string, int>();   // plays per name, for tests
        public static AudioSource Play(string name, Vector3? pos, float vol = 1, float pitchVar = .06f, float pitch = 1)
        {
            var clip = Clip(name); if (!clip) return null;
            Count[name] = Count.GetValueOrDefault(name) + 1;
            var s = Source();
            s.clip = clip; s.volume = vol * Volume; s.pitch = pitch * (1 + Random.Range(-pitchVar, pitchVar)); s.loop = false;
            s.spatialBlend = pos.HasValue ? 1 : 0;
            if (pos.HasValue) { s.transform.position = pos.Value; s.minDistance = 3; s.maxDistance = 70; s.rolloffMode = AudioRolloffMode.Logarithmic; s.dopplerLevel = 0; }
            s.Play(); return s;
        }
        public static AudioSource At(string name, Vector3 pos, float vol = 1) => Play(name, pos, vol);
        public static AudioSource Ui(string name, float vol = .7f) => Play(name, null, vol, 0);

        public static AudioSource Loop3D(string name, Vector3 pos, float vol, Transform parent = null)
        {
            var clip = Clip(name); if (!clip) return null;
            var g = new GameObject("loop " + name); g.transform.position = pos; if (parent) g.transform.SetParent(parent, true);
            var s = g.AddComponent<AudioSource>(); s.clip = clip; s.loop = true; s.volume = vol * Volume; s.spatialBlend = 1; s.minDistance = 2.5f; s.maxDistance = 40;
            s.rolloffMode = AudioRolloffMode.Linear; s.dopplerLevel = 0; s.time = Random.Range(0, clip.length * .9f); s.Play();
            return s;
        }

        /// A looping sound on the listener whose volume the caller sets every frame (floating hiss, falling wind).
        public class Loop
        {
            public AudioSource s; float target;
            public Loop(string name) { var clip = Clip(name); if (!clip) return; s = new GameObject("loop " + name).AddComponent<AudioSource>(); Object.DontDestroyOnLoad(s.gameObject); s.clip = clip; s.loop = true; s.volume = 0; s.Play(); }
            public void Set(float vol, float pitch = 1, float speed = 8)
            {
                if (!s) return; target = vol * Volume;
                s.volume = Ext.Damp(s.volume, target, speed, Time.unscaledDeltaTime); s.pitch = pitch;
            }
        }
    }

    /// Zone music and ambience, crossfaded as you climb.
    public class Music : MonoBehaviour
    {
        public static Music I;
        AudioSource a, b, ambA, ambB; string current, currentAmb; public float volume = .7f, ambVolume = .55f; float duck = 1;
        void Awake()
        {
            I = this;
            a = gameObject.AddComponent<AudioSource>(); b = gameObject.AddComponent<AudioSource>();
            ambA = gameObject.AddComponent<AudioSource>(); ambB = gameObject.AddComponent<AudioSource>();
            foreach (var s in new[] { a, b, ambA, ambB }) { s.loop = true; s.playOnAwake = false; s.volume = 0; }
        }
        public void Play(string track, bool loop = true)
        {
            if (track == current) return;
            current = track;
            var clip = track == null ? null : Resources.Load<AudioClip>("Music/" + track);
            (a, b) = (b, a);
            a.clip = clip; a.loop = loop; a.volume = 0; if (clip) a.Play();
        }
        public void Ambience(string name)
        {
            if (name == currentAmb) return;
            currentAmb = name;
            var clip = name == null ? null : Sfx.Clip(name);
            (ambA, ambB) = (ambB, ambA);
            ambA.clip = clip; ambA.volume = 0; if (clip) { ambA.time = Random.Range(0, clip.length * .8f); ambA.Play(); }
        }
        public void Duck(float to) => duck = to;
        void Update()
        {
            float dt = Time.unscaledDeltaTime, v = volume * duck;
            a.volume = Mathf.MoveTowards(a.volume, a.clip ? v : 0, dt * .25f);
            b.volume = Mathf.MoveTowards(b.volume, 0, dt * .25f);
            ambA.volume = Mathf.MoveTowards(ambA.volume, ambA.clip ? ambVolume * Sfx.Volume : 0, dt * .3f);
            ambB.volume = Mathf.MoveTowards(ambB.volume, 0, dt * .3f);
            if (b.volume <= 0 && b.isPlaying) b.Stop();
            if (ambB.volume <= 0 && ambB.isPlaying) ambB.Stop();
        }
    }

    /// The old keeper, talking through the brass tube on Wick's back. Sparse: he waits between lines, never repeats one
    /// until the rest of its group has been said, and keeps the one-off lines to once per save.
    public class Keeper : MonoBehaviour
    {
        public static Keeper I;
        AudioSource src; float quiet; public string subtitle; public float subtitleUntil; public float volume = 1;
        readonly Dictionary<string, List<string>> bag = new Dictionary<string, List<string>>();
        void Awake() { I = this; src = gameObject.AddComponent<AudioSource>(); src.playOnAwake = false; src.spatialBlend = 0; }

        /// Says one line from a group (e.g. "fall_m"); `once` lines are only ever said once per climb.
        public bool Say(string group, float minGap = 14, bool once = false, float chance = 1)
        {
            if (Save.Data.settings.keeper == 0 || In.Bot) return false;
            if (Time.unscaledTime < quiet || src.isPlaying || Random.value > chance) return false;
            string id = group;
            if (!Lines.Text.ContainsKey(group))
            {
                if (!bag.TryGetValue(group, out var list) || list.Count == 0)
                {
                    list = new List<string>(); foreach (var k in Lines.Text.Keys) if (k.StartsWith(group + "_")) list.Add(k);
                    bag[group] = list;
                }
                if (list.Count == 0) return false;
                id = list[Random.Range(0, list.Count)]; list.Remove(id);
            }
            if (once) { if (Save.Data.said.Contains(id)) return false; Save.Data.said.Add(id); }
            var clip = Resources.Load<AudioClip>("Voice/" + id);
            float len = clip ? clip.length : 1.2f + Lines.Text[id].Length * .055f;
            if (clip) { src.clip = clip; src.volume = volume; src.Play(); }
            subtitle = Lines.Text[id]; subtitleUntil = Time.unscaledTime + len + .8f;
            quiet = Time.unscaledTime + len + minGap;
            Music.I?.Duck(.55f); CancelInvoke(nameof(Unduck)); Invoke(nameof(Unduck), len + .3f);
            return true;
        }
        void Unduck() => Music.I?.Duck(1);
        public void Hush() { src.Stop(); subtitleUntil = 0; quiet = Time.unscaledTime + 2; }
    }
}
