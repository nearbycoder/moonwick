using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MW.EditorTools
{
    /// Writes Moonwick's own version information into a built Windows .exe, which otherwise keeps the Unity player's
    /// (no product or company name, Unity's copyright, the engine's version), so Explorer's Properties and Task Manager
    /// credit Unity. Plain C#, so it works the same on a Mac, on Linux CI and on Windows.
    ///
    /// The new VS_VERSIONINFO goes into a small section appended to the file, and the RT_VERSION resource entry is pointed
    /// at it. Resources may live at any RVA in the image, so the old block can stay where it is. Refuses signed files.
    public static class WinVersion
    {
        public static void Stamp(string exe, string product, string company, string version, int build, string copyright, string description = null)
        {
            var b = File.ReadAllBytes(exe);
            int pe = I32(b, 0x3C);
            if (U32(b, pe) != 0x00004550) throw new Exception("not a PE file: " + exe);
            int coff = pe + 4, nSect = U16(b, coff + 2), optSize = U16(b, coff + 16), opt = coff + 20;
            bool plus = U16(b, opt) == 0x20B;
            int dirs = opt + (plus ? 112 : 96);
            uint sectAlign = U32(b, opt + 32), fileAlign = U32(b, opt + 36), sizeOfHeaders = U32(b, opt + 60);
            if (U32(b, dirs + 4 * 8 + 4) != 0) throw new Exception("the exe is signed; stamp it before signing: " + exe);
            uint resRva = U32(b, dirs + 2 * 8);
            int sects = opt + optSize;

            int Off(uint rva)
            {
                for (int i = 0; i < nSect; i++)
                {
                    int s = sects + 40 * i; uint va = U32(b, s + 12), vs = Math.Max(U32(b, s + 8), U32(b, s + 16));
                    if (rva >= va && rva < va + vs) return (int)(rva - va + U32(b, s + 20));
                }
                throw new Exception($"rva {rva:x} is in no section");
            }

            // resource tree: type 16 (RT_VERSION) -> its first name -> its first language -> the data entry
            int root = Off(resRva);
            int Child(int dir, int id)   // offset (within .rsrc) of the entry with this id, or the first one when id < 0
            {
                int named = U16(b, dir + 12), ids = U16(b, dir + 14);
                for (int i = 0; i < named + ids; i++)
                {
                    int e = dir + 16 + 8 * i;
                    if (id < 0 || i >= named && U32(b, e) == id) return (int)(U32(b, e + 4) & 0x7FFFFFFF);
                }
                return -1;
            }
            int t = Child(root, 16); if (t < 0) throw new Exception("no version resource in " + exe);
            int n = Child(root + t, -1), l = Child(root + n, -1);
            int dataEntry = root + l;   // { RVA, Size, CodePage, Reserved }

            byte[] info = Build(product, company, version, build, copyright, description ?? product, Path.GetFileName(exe));

            // a new section after the last one, with its header in the slack after the section table
            int hdr = sects + 40 * nSect;
            if (hdr + 40 > sizeOfHeaders) throw new Exception("no room for another section header in " + exe);
            for (int i = 0; i < nSect; i++) if (U32(b, sects + 40 * i + 20) != 0 && U32(b, sects + 40 * i + 20) < hdr + 40) throw new Exception("section data starts too early in " + exe);
            for (int i = hdr; i < hdr + 40; i++) if (b[i] != 0) throw new Exception("header slack is in use in " + exe);
            uint endVa = 0, endRaw = 0;
            for (int i = 0; i < nSect; i++)
            {
                int s = sects + 40 * i;
                endVa = Math.Max(endVa, U32(b, s + 12) + Math.Max(U32(b, s + 8), 1));
                endRaw = Math.Max(endRaw, U32(b, s + 20) + U32(b, s + 16));
            }
            if (endRaw != b.Length) throw new Exception("the exe has data after its last section: " + exe);
            uint va = Align(endVa, sectAlign), raw = Align((uint)b.Length, fileAlign), rawSize = Align((uint)info.Length, fileAlign);

            var o = new byte[raw + rawSize];
            Buffer.BlockCopy(b, 0, o, 0, b.Length);
            Buffer.BlockCopy(info, 0, o, (int)raw, info.Length);
            Encoding.ASCII.GetBytes(".mwver").CopyTo(o, hdr);
            W32(o, hdr + 8, (uint)info.Length); W32(o, hdr + 12, va); W32(o, hdr + 16, rawSize); W32(o, hdr + 20, raw);
            W32(o, hdr + 36, 0x40000040);   // initialised data, readable
            W16(o, coff + 2, (ushort)(nSect + 1));
            W32(o, opt + 56, Align(va + (uint)info.Length, sectAlign));             // SizeOfImage
            W32(o, opt + 8, U32(o, opt + 8) + rawSize);                             // SizeOfInitializedData
            W32(o, dataEntry, va); W32(o, dataEntry + 4, (uint)info.Length);
            W32(o, opt + 64, 0); W32(o, opt + 64, Checksum(o, opt + 64));
            File.WriteAllBytes(exe, o);
        }

        /// VS_VERSIONINFO: the fixed block (numeric versions with the build number last, an application) and US English strings.
        static byte[] Build(string product, string company, string version, int build, string copyright, string description, string file)
        {
            ushort[] v = new ushort[4];
            var parts = version.Split('.');
            for (int i = 0; i < 4 && i < parts.Length; i++) ushort.TryParse(parts[i], out v[i]);
            if (parts.Length < 4) v[3] = (ushort)Math.Clamp(build, 0, 65535);   // 0.9.120 build 120 -> 0.9.120.120
            uint ms = (uint)(v[0] << 16 | v[1]), ls = (uint)(v[2] << 16 | v[3]);
            var fixedInfo = new List<byte>();
            foreach (uint x in new uint[] { 0xFEEF04BD, 0x00010000, ms, ls, ms, ls, 0x3F, 0, 0x00040004, 1, 0, 0, 0 }) fixedInfo.AddRange(BitConverter.GetBytes(x));

            var strings = new List<byte[]>();
            foreach (var (k, val) in new[] { ("CompanyName", company), ("FileDescription", description), ("FileVersion", version),
                                             ("InternalName", product), ("LegalCopyright", copyright), ("OriginalFilename", file),
                                             ("ProductName", product), ("ProductVersion", version) })
                strings.Add(Node(k, 1, Encoding.Unicode.GetBytes(val + "\0"), (ushort)(val.Length + 1)));
            var table = Node("040904b0", 1, null, 0, strings.ToArray());
            var sfi = Node("StringFileInfo", 1, null, 0, table);
            var vfi = Node("VarFileInfo", 1, null, 0, Node("Translation", 0, BitConverter.GetBytes(0x04B00409u), 4));
            return Node("VS_VERSION_INFO", 0, fixedInfo.ToArray(), 52, sfi, vfi);
        }

        /// One block: length, value length, type, key, padding to 4, value, padding to 4, children.
        static byte[] Node(string key, ushort type, byte[] value, ushort valueLen, params byte[][] children)
        {
            var o = new List<byte> { 0, 0, (byte)valueLen, (byte)(valueLen >> 8), (byte)type, (byte)(type >> 8) };
            o.AddRange(Encoding.Unicode.GetBytes(key + "\0"));
            while (o.Count % 4 != 0) o.Add(0);
            if (value != null) o.AddRange(value);
            foreach (var c in children) { while (o.Count % 4 != 0) o.Add(0); o.AddRange(c); }
            int len = o.Count; o[0] = (byte)len; o[1] = (byte)(len >> 8);
            while (o.Count % 4 != 0) o.Add(0);   // padding after a block isn't counted in its length
            return o.ToArray();
        }

        /// The PE checksum (as IMAGEHLP's CheckSumMappedFile computes it), with the checksum field itself taken as zero.
        static uint Checksum(byte[] b, int field)
        {
            ulong sum = 0;
            for (int i = 0; i < b.Length; i += 2)
            {
                if (i == field || i == field + 2) continue;
                sum += (uint)(b[i] | (i + 1 < b.Length ? b[i + 1] << 8 : 0));
                sum = (sum & 0xFFFF) + (sum >> 16);
            }
            sum = (sum & 0xFFFF) + (sum >> 16);
            return (uint)sum + (uint)b.Length;
        }

        /// What Stamp wrote, read back the way Windows does (for checks): "Key=Value" lines.
        public static string Read(string exe)
        {
            var b = File.ReadAllBytes(exe); var sb = new StringBuilder();
            int at = IndexOf(b, Encoding.Unicode.GetBytes("StringFileInfo"), LastSection(b));
            if (at < 0) return "";
            foreach (var key in new[] { "CompanyName", "FileDescription", "FileVersion", "LegalCopyright", "ProductName", "ProductVersion" })
            {
                int k = IndexOf(b, Encoding.Unicode.GetBytes(key + "\0"), at); if (k < 0) continue;
                int v = k + (key.Length + 1) * 2; while ((v - (k - 6)) % 4 != 0) v++;
                int e = v; while (e + 1 < b.Length && (b[e] | b[e + 1]) != 0) e += 2;
                sb.AppendLine(key + "=" + Encoding.Unicode.GetString(b, v, e - v));
            }
            return sb.ToString();
        }
        static int LastSection(byte[] b) { int pe = I32(b, 0x3C), coff = pe + 4, n = U16(b, coff + 2), s = coff + 20 + U16(b, coff + 16) + 40 * (n - 1); return (int)U32(b, s + 20); }
        static int IndexOf(byte[] b, byte[] p, int from)
        {
            for (int i = Math.Max(0, from); i <= b.Length - p.Length; i++)
            {
                int j = 0; while (j < p.Length && b[i + j] == p[j]) j++;
                if (j == p.Length) return i;
            }
            return -1;
        }

        static uint Align(uint x, uint a) => (x + a - 1) / a * a;
        static ushort U16(byte[] b, int o) => (ushort)(b[o] | b[o + 1] << 8);
        static uint U32(byte[] b, int o) => (uint)(b[o] | b[o + 1] << 8 | b[o + 2] << 16 | b[o + 3] << 24);
        static int I32(byte[] b, int o) => (int)U32(b, o);
        static void W16(byte[] b, int o, ushort v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); }
        static void W32(byte[] b, int o, uint v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); b[o + 2] = (byte)(v >> 16); b[o + 3] = (byte)(v >> 24); }
    }
}
