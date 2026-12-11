using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    /// Sound effects by name from Resources/Audio. Names with variants (_1, _2, _3) pick one at random.
    /// World sounds pause with the game and get the zone's reverb; 2D interface sounds play on through the pause menu, dry.
    public static class Sfx
    {
        static readonly Dictionary<string, AudioClip[]> clips = new Dictionary<string, AudioClip[]>();
        static readonly List<AudioSource> pool = new List<AudioSource>();
        static readonly Dictionary<AudioSource, AudioLowPassFilter> lowpass = new Dictionary<AudioSource, AudioLowPassFilter>();
        static Transform root; static int next;
        public static float Volume = .9f;
        public static bool Space;            // up among the stars: world sounds lose their top end (a 2.5 kHz lowpass)
        public const float SpaceCutoff = 2500;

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
            if (pool.Count < 24)
            {
                var s = new GameObject("src").AddComponent<AudioSource>(); s.transform.SetParent(root); s.playOnAwake = false; pool.Add(s);
                var f = s.gameObject.AddComponent<AudioLowPassFilter>(); f.cutoffFrequency = SpaceCutoff; f.enabled = false; lowpass[s] = f;
                return s;
            }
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
            s.clip = clip; s.volume = vol * Volume; s.pitch = pitch * (1 + Random.Range(-pitchVar, pitchVar)); s.loop = false; s.panStereo = 0;
            s.spatialBlend = pos.HasValue ? 1 : 0;
            s.ignoreListenerPause = !pos.HasValue; s.reverbZoneMix = pos.HasValue ? 1 : 0;
            if (lowpass.TryGetValue(s, out var f)) f.enabled = Space && pos.HasValue;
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
            public AudioSource s; float target; AudioLowPassFilter f;
            public Loop(string name)
            {
                var clip = Clip(name); if (!clip) return;
                s = new GameObject("loop " + name).AddComponent<AudioSource>(); Object.DontDestroyOnLoad(s.gameObject); s.clip = clip; s.loop = true; s.volume = 0; s.Play();
                f = s.gameObject.AddComponent<AudioLowPassFilter>(); f.cutoffFrequency = SpaceCutoff; f.enabled = false;
            }
            public void Set(float vol, float pitch = 1, float speed = 8)
            {
                if (!s) return; target = vol * Volume;
                s.volume = Ext.Damp(s.volume, target, speed, Time.unscaledDeltaTime); s.pitch = pitch;
                if (f.enabled != Space) f.enabled = Space;
            }
        }
    }

    /// The mix: zone music and ambience, and how they react to the climb.
    ///  - Music crossfades with an equal-power curve, and breathes: after two times round a zone's loop it rests for 40-80 s
    ///    (seeded) of ambience alone, then comes back in at the top of the loop.
    ///  - A long fall drains it: a lowpass closes from 22 kHz to 700 Hz over the first 75 m, falls past 50 m duck it to .3,
    ///    and it comes back over 3 s after landing (with a low land_huge under a fall over 80 m).
    ///  - A wind layer rises with altitude and with how open the air is around Wick (silent in space).
    ///  - Reverb on the camera for the hall-like zones; world sounds lose their top end in space.
    /// Music and the Keeper keep playing on the pause menu; the world's sounds pause with it.
    public class Music : MonoBehaviour
    {
        public static Music I;
        AudioSource a, b, ambA, ambB, wind; AudioLowPassFilter lpf; AudioReverbZone reverb;
        string current, currentAmb; public float volume = .7f, ambVolume = .55f;
        float duck = 1, duckTarget = 1, fallDuck = 1, la, lb, logCut = Mathf.Log(22000), maxFall, lastFallTop, windVol, open = 1, nextOpen, lastTime, restEnd;
        int cycles, rests, reverbZone = -1; bool loopTrack, resting;
        public const float XFade = 3, Rest0 = 40, Rest1 = 80;
        public float MusicVolume => a ? Mathf.Sqrt(a.volume * a.volume + b.volume * b.volume) : 0;   // power sum: steady through a crossfade
        public float Cutoff => lpf ? lpf.cutoffFrequency : 22000;
        public float WindVolume => wind ? wind.volume : 0;
        public float AmbienceVolume => ambA ? ambA.volume + ambB.volume : 0;
        public float Openness => open;
        public float DuckTarget => duckTarget;
        public bool Resting => resting;
        public bool Playing => a && a.isPlaying;
        public bool NoRest;      // tests: keep the music on

        void Awake()
        {
            I = this;
            var mg = new GameObject("Music"); mg.transform.SetParent(transform, false);
            var ag = new GameObject("Ambience"); ag.transform.SetParent(transform, false);
            a = mg.AddComponent<AudioSource>(); b = mg.AddComponent<AudioSource>();
            lpf = mg.AddComponent<AudioLowPassFilter>(); lpf.cutoffFrequency = 22000; lpf.lowpassResonanceQ = 1;
            ambA = ag.AddComponent<AudioSource>(); ambB = ag.AddComponent<AudioSource>(); wind = ag.AddComponent<AudioSource>();
            foreach (var s in new[] { a, b, ambA, ambB, wind }) { s.loop = true; s.playOnAwake = false; s.volume = 0; s.reverbZoneMix = 0; s.spatialBlend = 0; }
            a.ignoreListenerPause = b.ignoreListenerPause = true;   // the music plays on under the pause menu
            wind.clip = Sfx.Clip("wind_loop");
        }

        public void Play(string track, bool loop = true)
        {
            if (track == current) return;
            current = track;
            var clip = track == null ? null : Resources.Load<AudioClip>("Music/" + track);
            (a, b) = (b, a); (la, lb) = (lb, la);
            a.clip = clip; a.loop = loop; la = 0; if (clip) { a.time = 0; a.Play(); }
            loopTrack = loop && track != null && track.StartsWith("z");
            cycles = 0; lastTime = 0; resting = false;
        }
        public void Ambience(string name)
        {
            if (name == currentAmb) return;
            currentAmb = name;
            var clip = name == null ? null : Sfx.Clip(name);
            (ambA, ambB) = (ambB, ambA);
            ambA.clip = clip; ambA.volume = 0; if (clip) { ambA.time = Random.Range(0, clip.length * .8f); ambA.Play(); }
        }
        public void Duck(float to) => duckTarget = to;
        static float EqualPower(float x) => Mathf.Sin(Mathf.Clamp01(x) * Mathf.PI * .5f);

        void Update()
        {
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
            var g = Game.I; var w = Wick.I;
            bool play = g && w && g.state == Game.State.Play;

            // breathing: two times round the loop, then a rest of ambience alone, then back in at the top
            if (loopTrack && a.clip && !resting)
            {
                if (a.isPlaying && a.time < lastTime - 1) cycles++;
                lastTime = a.time;
                if (cycles >= 2 && !NoRest)
                {
                    var rng = new Rng(Course.Seed + (uint)(++rests) * 7919u + (uint)current.GetHashCode());
                    float rest = rng.Range(Rest0, Rest1);
                    resting = true; restEnd = now + XFade + rest;
                    Debug.Log($"MW MUSIC rest {rest:0}s in {current}");
                }
            }
            if (resting && (now >= restEnd || NoRest))
            {
                resting = false; cycles = 0; lastTime = 0; la = 0;
                if (a.clip) { a.time = 0; a.Play(); }
                Debug.Log($"MW MUSIC back in {current}");
            }
            la = Mathf.MoveTowards(la, a.clip && !resting ? 1 : 0, dt / XFade);
            lb = Mathf.MoveTowards(lb, 0, dt / XFade);
            if (resting && la <= 0 && a.isPlaying) a.Stop();

            // a long fall drains the music; it comes back after the landing
            float fall = play && !w.grounded && !w.clambering && !w.frozen ? Mathf.Max(0, w.fallTop - w.transform.position.y) : 0;
            if (w && w.frozen) maxFall = 0;
            logCut = Ext.Damp(logCut, Mathf.Log(Mathf.Lerp(22000, 700, Mathf.Clamp01((fall - 15) / 60))), 10, dt);
            lpf.cutoffFrequency = Mathf.Exp(logCut);
            if (fall > 50) fallDuck = Mathf.MoveTowards(fallDuck, .3f, dt * 1.4f);
            else fallDuck = Mathf.MoveTowards(fallDuck, 1, dt * .7f / 3f);
            // a clamber or a bounce ends a fall without a landing (a bounce resets fallTop below where it was)
            bool bounced = w && w.fallTop < lastFallTop - .01f && !w.grounded; if (w) lastFallTop = w.fallTop;
            if (play && (w.clambering || bounced)) maxFall = 0;
            if (play && !w.grounded) maxFall = Mathf.Max(maxFall, fall);
            else if (play && w.grounded)
            {
                if (maxFall > 80) Sfx.Play("land_huge", w.transform.position, 1, .02f, .7f);
                maxFall = 0;
            }

            duck = Ext.Damp(duck, duckTarget, 6, dt);
            float v = volume * duck * fallDuck;
            a.volume = EqualPower(la) * v; b.volume = EqualPower(lb) * v;
            ambA.volume = Mathf.MoveTowards(ambA.volume, ambA.clip ? ambVolume * Sfx.Volume : 0, dt * .3f);
            ambB.volume = Mathf.MoveTowards(ambB.volume, 0, dt * .3f);
            if (b.volume <= 0 && lb <= 0 && b.isPlaying) b.Stop();
            if (ambB.volume <= 0 && ambB.isPlaying) ambB.Stop();

            Wind(w, play, dt, now);
            Room(w);
        }

        /// Wind: altitude times openness (how many of 8 level 6 m rays around Wick hit nothing), silent in space.
        void Wind(Wick w, bool play, float dt, float now)
        {
            if (!wind.clip) return;
            if (w && now >= nextOpen)
            {
                nextOpen = now + .25f; int miss = 0; Vector3 o = w.transform.position + Vector3.up * .6f;
                for (int i = 0; i < 8; i++)
                    if (!Physics.Raycast(o, Quaternion.Euler(0, i * 45, 0) * Vector3.forward, 6, Wick.Mask, QueryTriggerInteraction.Ignore)) miss++;
                open = miss / 8f;
            }
            float y = w ? w.transform.position.y : 0;
            float alt = Mathf.Lerp(.15f, .8f, Mathf.Clamp01(y / 700f)) * (1 - Mathf.Clamp01((y - 1240) / 25f));
            windVol = Ext.Damp(windVol, play ? alt * open : 0, 2, dt);
            wind.volume = windVol * Sfx.Volume;
            wind.pitch = Mathf.Lerp(.8f, 1.1f, Mathf.Clamp01(windVol / .8f));
            if (windVol > .002f && !wind.isPlaying) { wind.time = Random.Range(0, wind.clip.length * .9f); wind.Play(); }
            else if (windVol <= .002f && wind.isPlaying) wind.Stop();
        }

        /// Reverb on the camera for the zones that are rooms of a kind, and the thin air of space.
        void Room(Wick w)
        {
            var cam = CameraRig.I; if (!cam) return;
            if (!reverb) { reverb = cam.gameObject.AddComponent<AudioReverbZone>(); reverb.minDistance = 500; reverb.maxDistance = 600; }
            int z = Zones.At(w ? w.transform.position.y : cam.transform.position.y).index;
            Sfx.Space = z == 11;
            if (z == reverbZone) return;
            reverbZone = z;
            reverb.reverbPreset = z switch
            {
                4 => AudioReverbPreset.Hallway,   // Clockwork Belfry
                5 => AudioReverbPreset.Room,      // Drowned Library
                6 => AudioReverbPreset.Arena,     // Carnival Adrift
                10 => AudioReverbPreset.Cave,     // Moth-Glass Dark
                _ => AudioReverbPreset.Off,
            };
        }
    }

    /// The old keeper, talking through the brass tube on Wick's back. Sparse: he waits between lines, never repeats one
    /// until the rest of its group has been said, never says a group's line again within 20 minutes, and keeps the
    /// one-off lines to once per save. The tube itself (a 280 Hz highpass and a little distortion) is on his source.
    public class Keeper : MonoBehaviour
    {
        public static Keeper I;
        public static bool Log;                                   // -mw-log-keeper: log each line; under the bot, say it silently
        public static bool Sim;                                   // tests: run the choice of lines silently, on Clock
        public static bool Sure;                                  // tests: ignore the chance a line is said
        public static System.Func<float> Clock = () => Time.unscaledTime;
        public const float Cooldown = 1200;                       // a group's line can't come round again within 20 minutes
        AudioSource src; float quiet; public string subtitle; public float subtitleUntil; public float volume = 1;
        readonly Dictionary<string, List<string>> bag = new Dictionary<string, List<string>>();
        readonly Dictionary<string, float> lastSaid = new Dictionary<string, float>();
        public readonly List<(float t, string group, string id, float len, float gap)> History = new List<(float, string, string, float, float)>();
        float unduckAt = -1;
        public float LineLength { get; private set; }   // seconds of the last line said
        public void ResetGap() => quiet = 0;             // tests: let the next line through
        public bool Ready => Save.Data.settings.keeper != 0 && Clock() >= quiet && (In.Bot || Sim || !src.isPlaying);   // free to say something now
        readonly List<string> fresh = new List<string>();   // reused: Say can be tried every frame, so it allocates nothing
        void Awake()
        {
            I = this; Log = Log || Args.Has("-mw-log-keeper");
            var tube = new GameObject("Keeper tube"); tube.transform.SetParent(transform, false);
            src = tube.AddComponent<AudioSource>(); src.playOnAwake = false; src.spatialBlend = 0; src.ignoreListenerPause = true; src.reverbZoneMix = 0;
            tube.AddComponent<AudioHighPassFilter>().cutoffFrequency = 280;
            tube.AddComponent<AudioDistortionFilter>().distortionLevel = .12f;
        }
        void Update() { if (unduckAt > 0 && Time.unscaledTime >= unduckAt) { unduckAt = -1; Music.I?.Duck(1); } }   // unscaled, so a pause can't leave the music ducked

        /// Says one line from a group (e.g. "fall_m"); `once` lines are only ever said once per climb.
        public bool Say(string group, float minGap = 14, bool once = false, float chance = 1)
        {
            bool silent = In.Bot || Sim;
            if (Save.Data.settings.keeper == 0 || In.Bot && !Log && !Sim) return false;
            float now = Clock();
            if (now < quiet || !silent && src.isPlaying) { if (Log) Debug.Log($"MW KEEPER gap {group} ({quiet - now:0.0}s left)"); return false; }
            if (!Sure && Random.value > chance) return false;
            string id = group;
            if (!Lines.Text.ContainsKey(group))
            {
                if (!bag.TryGetValue(group, out var list) || list.Count == 0)
                {
                    list = new List<string>(); foreach (var k in Lines.Text.Keys) if (k.StartsWith(group + "_")) list.Add(k);
                    bag[group] = list;
                }
                // only lines that haven't been heard in the last 20 minutes; if that's none, he keeps quiet
                fresh.Clear();
                foreach (var k in list) if (!lastSaid.TryGetValue(k, out var t) || now - t >= Cooldown) fresh.Add(k);
                if (fresh.Count == 0) { if (Log && list.Count > 0) Debug.Log($"MW KEEPER rested {group}"); return false; }
                id = fresh[Random.Range(0, fresh.Count)]; list.Remove(id);
            }
            else if (lastSaid.TryGetValue(id, out var last) && now - last < Cooldown) { if (Log) Debug.Log($"MW KEEPER rested {id}"); return false; }
            if (once) { if (Save.Data.said.Contains(id)) { if (Log) Debug.Log($"MW KEEPER once {id} (said before)"); return false; } Save.Data.said.Add(id); }
            var clip = Resources.Load<AudioClip>("Voice/" + id);
            float len = clip ? clip.length : 1.2f + Lines.Text[id].Length * .055f;
            lastSaid[id] = now; LineLength = len;
            quiet = now + len + minGap;
            History.Add((now, group, id, len, minGap));
            if (Log) Debug.Log($"MW KEEPER say {group} -> {id}{(silent ? " (silent)" : "")}: {Lines.Text[id]}");
            if (silent) return true;
            if (clip) { src.clip = clip; src.volume = volume; src.Play(); }
            subtitle = Lines.Text[id]; subtitleUntil = Time.unscaledTime + len + .8f;
            Music.I?.Duck(.55f); unduckAt = Time.unscaledTime + len + .3f;
            return true;
        }
        public void Hush() { src.Stop(); subtitleUntil = 0; quiet = Clock() + 2; }
        /// Tests: forget what's been said this session (not the once-per-save list).
        public void Forget() { bag.Clear(); lastSaid.Clear(); History.Clear(); quiet = 0; }
    }
}
