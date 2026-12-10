using System.Globalization;
using System.Text;
using UnityEngine;

namespace MW
{
    /// A fingerprint of the generated course, to check every platform builds the same spire from the seed. It reads each
    /// piece and stop with its mechanic at rest (the pose the course was laid out in), so it doesn't matter how long the
    /// game has been running. Two hashes: `exact` over the raw float bits, and `cm` over positions rounded to centimetres.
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
                Both(p.transform.position); Both(p.transform.eulerAngles); Both(p.transform.lossyScale);
                pieceList.Append("piece ").Append(p.def.model).Append(' ').Append(F(p.transform.position)).Append(' ')
                      .Append(F(p.transform.eulerAngles)).Append(' ').Append(F(p.transform.lossyScale)).Append('\n');
            }
            foreach (var n in c.nodes)
            {
                Vector3 land = Rest(n.piece, n.landOn, n.landLocal), dep = Rest(n.piece, n.departOn, n.departLocal);
                ex = Fnv.Int(ex, (int)n.hop); cm = Fnv.Int(cm, (int)n.hop);
                ex = Fnv.Int(ex, n.beacon); cm = Fnv.Int(cm, n.beacon);
                Both(land); Both(dep);
                sb.Append(n.index.ToString(CultureInfo.InvariantCulture)).Append(' ').Append(n.zone != null ? n.zone.id : "?").Append(' ')
                  .Append(n.hop).Append(' ').Append(n.piece ? n.piece.def.model : "?").Append(' ')
                  .Append(F(land)).Append(" -> ").Append(F(dep)).Append('\n');
            }
            foreach (var b in c.beacons) if (b) Both(b.transform.position);
            foreach (var e in c.embers) if (e) Both(e.transform.position);
            foreach (var kv in c.assists) { ex = Fnv.Int(ex, kv.Key); cm = Fnv.Int(cm, kv.Key); Both(kv.Value.at); }
            return new Result
            {
                exact = ex.ToString("x16"), cm = cm.ToString("x16"), nodes = c.nodes.Count, pieces = c.pieces.Count,
                beacons = c.beacons.Count, embers = c.embers.Count, assists = c.assists.Count, list = sb.ToString() + pieceList
            };
        }

        /// Full precision (a float written with 9 digits reads back as the same float), so a diff shows the first bit.
        static string F(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "{0:G9},{1:G9},{2:G9}", v.x, v.y, v.z);

        /// Where a local point on a piece sits with the piece's mechanic at rest.
        static Vector3 Rest(Piece piece, Transform on, Vector3 local)
        {
            if (!on) return local;
            Matrix4x4 m = Matrix4x4.identity;
            for (var t = on; t; t = t.parent)
            {
                bool mover = piece && t == piece.mover;
                m = Matrix4x4.TRS(mover ? piece.basePos : t.localPosition, mover ? piece.baseRot : t.localRotation, t.localScale) * m;
                if (piece && t == piece.transform) { m = (t.parent ? t.parent.localToWorldMatrix : Matrix4x4.identity) * m; break; }
            }
            return m.MultiplyPoint3x4(local);
        }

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
