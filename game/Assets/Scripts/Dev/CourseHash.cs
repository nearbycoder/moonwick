using System.Globalization;
using System.Text;
using UnityEngine;

namespace MW
{
    /// A fingerprint of the generated course, to check every platform builds the same spire from the seed. Take it on the
    /// first frame after loading, before World moves any mechanic (Smoke does), so everything is in the pose the course was
    /// laid out in; later, moving pieces and what rides them are wherever the clock has put them. Two hashes: `exact` over the raw float bits (rotations as quaternions), and `cm` over positions (and Euler angles) rounded to centimetres.
    /// If `exact` matches, the platforms agree to the last bit. If only `cm` matches, they differ in rounding that doesn't
    /// move anything. If neither matches, the course is different. course.txt lists every stop and piece at full precision; diff two of them
    /// to find the first that differs.
    public static class CourseHash
    {
        public struct Result { public string exact, cm; public int nodes, pieces, beacons, embers, assists; public string list; }

        public static Result Of(Course c)
        {
            ulong ex = Fnv.Offset, cm = Fnv.Offset;
            var sb = new StringBuilder(); var pieceList = new StringBuilder();
            void Both(Vector3 v) { ex = Fnv.Bits(ex, v); cm = Fnv.Cm(cm, v); }
            foreach (var p in c.pieces)
            {
                if (!p) continue;
                ex = Fnv.Str(ex, p.def.model); cm = Fnv.Str(cm, p.def.model);
                // the rotation goes in as the quaternion itself: eulerAngles is a native atan2/asin conversion whose last bits
                // differ between platforms (Android's libm) even when the rotation is the same to the bit
                var q = p.transform.rotation;
                Both(p.transform.position); ex = Fnv.Bits(Fnv.Bits(ex, new Vector3(q.x, q.y, q.z)), new Vector3(q.w, 0, 0));
                cm = Fnv.Cm(cm, p.transform.eulerAngles); Both(p.transform.lossyScale);
                pieceList.Append("piece ").Append(p.def.model).Append(' ').Append(F(p.transform.position)).Append(' ')
                      .Append(F(q)).Append(' ').Append(F(p.transform.lossyScale)).Append('\n');
            }
            foreach (var n in c.nodes)
            {
                Vector3 land = n.Land, dep = n.Depart;
                ex = Fnv.Int(ex, (int)n.hop); cm = Fnv.Int(cm, (int)n.hop);
                ex = Fnv.Int(ex, n.beacon); cm = Fnv.Int(cm, n.beacon);
                Both(land); Both(dep);
                sb.Append(n.index.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(n.zone != null ? n.zone.id : "?").Append(' ')
                  .Append(n.hop).Append(' ').Append(n.piece ? n.piece.def.model : "?").Append(' ')
                  .Append(F(land)).Append(" -> ").Append(F(dep)).Append('\n');
            }
            foreach (var b in c.beacons) if (b) { var v = b.transform.position; Both(v); pieceList.Append("beacon ").Append(F(v)).Append('\n'); }
            foreach (var e in c.embers) if (e) { var v = e.transform.position; Both(v); pieceList.Append("ember ").Append(F(v)).Append('\n'); }
            foreach (var kv in c.assists) { ex = Fnv.Int(ex, kv.Key); cm = Fnv.Int(cm, kv.Key); Both(kv.Value.at); }
            return new Result
            {
                exact = ex.ToString("x16"), cm = cm.ToString("x16"), nodes = c.nodes.Count, pieces = c.pieces.Count,
                beacons = c.beacons.Count, embers = c.embers.Count, assists = c.assists.Count, list = sb.ToString() + pieceList
            };
        }

        /// Full precision (a float written with 9 digits reads back as the same float), so a diff shows the first bit.
        static string F(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "{0:G9},{1:G9},{2:G9}", v.x, v.y, v.z);
        static string F(Quaternion q) => string.Format(CultureInfo.InvariantCulture, "{0:G9},{1:G9},{2:G9},{3:G9}", q.x, q.y, q.z, q.w);

        static class Fnv
        {
            public const ulong Offset = 14695981039346656037UL; const ulong Prime = 1099511628211UL;
            public static ulong Int(ulong h, int v) { unchecked { for (int i = 0; i < 4; i++) { h ^= (byte)(v >> (8 * i)); h *= Prime; } } return h; }
            public static ulong Str(ulong h, string s) { if (s != null) foreach (char ch in s) h = Int(h, ch); return h; }
            public static ulong Bits(ulong h, Vector3 v) => Int(Int(Int(h, Bf(v.x)), Bf(v.y)), Bf(v.z));
            public static ulong Cm(ulong h, Vector3 v) => Int(Int(Int(h, Mathf.RoundToInt(v.x * 100)), Mathf.RoundToInt(v.y * 100)), Mathf.RoundToInt(v.z * 100));
            static int Bf(float f) => System.BitConverter.SingleToInt32Bits(f);
        }
    }
}
