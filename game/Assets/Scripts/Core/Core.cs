using System;
using System.Collections.Generic;
using UnityEngine;

namespace MW
{
    /// Command-line switches for tests and tools, e.g. -mw-bot, -mw-shots dir.
    public static class Args
    {
        static string[] a;
        static string[] All => a ??= Environment.GetCommandLineArgs();
        public static bool Has(string flag) => Array.IndexOf(All, flag) >= 0;
        public static string Get(string flag, string fallback = null)
        {
            int i = Array.IndexOf(All, flag);
            return i >= 0 && i + 1 < All.Length ? All[i + 1] : fallback;
        }
        public static float F(string flag, float fallback) =>
            float.TryParse(Get(flag), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : fallback;
    }

    /// A small deterministic random generator, so the course is the same for every player and every build.
    public class Rng
    {
        uint s;
        public Rng(uint seed) { s = seed * 747796405u + 2891336453u; if (s == 0) s = 1; }
        public uint Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s; }
        public float Value => (Next() & 0xFFFFFF) / 16777216f;
        public float Range(float a, float b) => a + (b - a) * Value;
        public int Range(int a, int bExclusive) => a + (int)(Next() % (uint)Math.Max(1, bExclusive - a));
        public bool Chance(float p) => Value < p;
        public float Sign => Value < .5f ? -1 : 1;
        public T Pick<T>(IList<T> list) => list[Range(0, list.Count)];
        public Vector2 InCircle() { float a = Value * Mathf.PI * 2, r = Mathf.Sqrt(Value); return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }
    }

    public static class Ext
    {
        public static Vector3 Flat(this Vector3 v) => new Vector3(v.x, 0, v.z);
        public static Vector3 WithY(this Vector3 v, float y) => new Vector3(v.x, y, v.z);
        public static float Damp(float a, float b, float lambda, float dt) => Mathf.Lerp(a, b, 1 - Mathf.Exp(-lambda * dt));
        public static Vector3 Damp(Vector3 a, Vector3 b, float lambda, float dt) => Vector3.Lerp(a, b, 1 - Mathf.Exp(-lambda * dt));
        public static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out var c); return c; }
        public static T Get<T>(this GameObject g) where T : Component => g.TryGetComponent<T>(out var t) ? t : g.AddComponent<T>();
        public static void SetLayerRecursive(this GameObject g, int layer) { foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; }
    }
}
