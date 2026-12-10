using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace MW
{
    /// Where the load goes: exclusive time per phase (a phase inside another counts only for itself).
    /// Course.Build logs one 'MW LOAD <phase> ms' line per phase when it's done.
    public static class LoadProf
    {
        static readonly Stopwatch clock = new Stopwatch();
        static readonly Dictionary<string, double> ms = new Dictionary<string, double>();
        static readonly Dictionary<string, int> calls = new Dictionary<string, int>();
        static readonly Stack<string> stack = new Stack<string>();
        static double mark;
        public static bool On;

        public static void Begin() { ms.Clear(); calls.Clear(); stack.Clear(); clock.Restart(); mark = 0; On = true; Push("generate"); }
        static void Charge() { double now = clock.Elapsed.TotalMilliseconds; if (stack.Count > 0) { var k = stack.Peek(); ms[k] = ms.GetValueOrDefault(k) + now - mark; } mark = now; }
        public static void Push(string phase) { if (!On) return; Charge(); stack.Push(phase); calls[phase] = calls.GetValueOrDefault(phase) + 1; }
        public static void Pop() { if (!On || stack.Count == 0) return; Charge(); stack.Pop(); }
        /// Time spent between frames while the build yields: not the build's own work.
        public static void Pause() { if (On) { Charge(); stack.Push("(frames)"); } }
        public static void Resume() { if (On) { Charge(); stack.Pop(); } }

        public static string End()
        {
            Charge(); On = false;
            var sb = new StringBuilder(); double work = 0;
            foreach (var kv in ms) { if (kv.Key != "(frames)") work += kv.Value; }
            foreach (var kv in ms) sb.AppendLine($"MW LOAD {kv.Key} {kv.Value:0} ms ({calls.GetValueOrDefault(kv.Key)} calls)");
            sb.Append($"MW LOAD work {work:0} ms, wall {clock.Elapsed.TotalMilliseconds:0} ms");
            return sb.ToString();
        }
    }
}
