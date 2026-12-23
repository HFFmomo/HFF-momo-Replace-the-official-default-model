using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace HFFMomo.Updater
{
    // Minimal, defensive ZIP extractor (stored/deflate, no Zip64).
    internal static class ZipExtractor
    {
        private const int MaxEntryBytes = 64 * 1024 * 1024;
        private const long MaxTotalBytes = 256L * 1024 * 1024;

        private static int ReadU16(byte[] b, int offset) { return b[offset] | (b[offset + 1] << 8); }
        private static uint ReadU32(byte[] b, int offset)
        {
            return (uint)(b[offset] | (b[offset + 1] << 8) | (b[offset + 2] << 16) | (b[offset + 3] << 24));
        }
        private static uint ComputeCrc32(byte[] data)
        {
            uint crc = 0xffffffffu;
            for (int i = 0; i < data.Length; i++)
            {
                crc ^= data[i];
                for (int k = 0; k < 8; k++) crc = (crc & 1u) != 0 ? (crc >> 1) ^ 0xedb88320u : crc >> 1;
            }
            return ~crc;
        }

        public static void ExtractZipSafely(string zipPath, string staging)
        {
            Directory.CreateDirectory(staging);
            string stagingFull = Path.GetFullPath(staging);
            if (!stagingFull.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)) stagingFull += Path.DirectorySeparatorChar;
            byte[] zip = File.ReadAllBytes(zipPath);
            if (zip.Length < 22) throw new InvalidDataException("zip too short");
            int tailStart = Math.Max(0, zip.Length - 65557);
            int eocd = -1;
            for (int i = zip.Length - 22; i >= tailStart; i--)
            {
                if (zip[i] == 0x50 && zip[i + 1] == 0x4b && zip[i + 2] == 0x05 && zip[i + 3] == 0x06)
                {
                    int commentLen = ReadU16(zip, i + 20);
                    if (i + 22 + commentLen == zip.Length) { eocd = i; break; }
                }
            }
            if (eocd < 0) throw new InvalidDataException("zip end record not found");
            int disk = ReadU16(zip, eocd + 4), cdDisk = ReadU16(zip, eocd + 6);
            int entriesDisk = ReadU16(zip, eocd + 8), total = ReadU16(zip, eocd + 10);
            uint cdSize = ReadU32(zip, eocd + 12), cdOffset = ReadU32(zip, eocd + 16);
            if (disk != 0 || cdDisk != 0 || entriesDisk != total) throw new InvalidDataException("multi-disk zip not supported");
            if (total == 0xffff || cdSize == 0xffffffffu || cdOffset == 0xffffffffu) throw new InvalidDataException("zip64 not supported");
            long cdStart = cdOffset, cdEnd = cdStart + cdSize;
            if (cdEnd > zip.Length || cdStart < 0) throw new InvalidDataException("invalid zip central directory");
            long pos = cdStart;
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long totalUncompressed = 0;
            for (int e = 0; e < total; e++)
            {
                if (pos + 46 > cdEnd) throw new InvalidDataException("truncated zip central directory");
                int o = (int)pos;
                if (ReadU32(zip, o) != 0x02014b50u) throw new InvalidDataException("invalid zip central entry");
                int flags = ReadU16(zip, o + 8), method = ReadU16(zip, o + 10);
                uint crc = ReadU32(zip, o + 16);
                int compSize = (int)ReadU32(zip, o + 20), uncompSize = (int)ReadU32(zip, o + 24);
                int nameLen = ReadU16(zip, o + 28), extraLen = ReadU16(zip, o + 30), commentLen = ReadU16(zip, o + 32);
                uint localOffset = ReadU32(zip, o + 42);
                long next = pos + 46L + nameLen + extraLen + commentLen;
                if (next > cdEnd) throw new InvalidDataException("truncated zip central directory");
                string rel = Encoding.UTF8.GetString(zip, o + 46, nameLen).Replace('\\', '/');
                pos = next;
                if (rel.Length == 0) continue;
                if ((flags & 1) != 0) throw new InvalidDataException("encrypted zip entry not supported");
                if (compSize < 0 || uncompSize < 0 || uncompSize > MaxEntryBytes) throw new InvalidDataException("zip entry too large");
                totalUncompressed += uncompSize;
                if (totalUncompressed > MaxTotalBytes) throw new InvalidDataException("zip total uncompressed size too large");
                if (rel.StartsWith("/", StringComparison.Ordinal) || rel.IndexOf(':') >= 0 || rel.IndexOf('\0') >= 0) throw new InvalidDataException("unsafe zip entry path: " + rel);
                string relTrim = rel.EndsWith("/", StringComparison.Ordinal) ? rel.Substring(0, rel.Length - 1) : rel;
                foreach (string seg in relTrim.Split('/')) if (seg.Length == 0 || seg == "." || seg == "..") throw new InvalidDataException("unsafe zip entry path: " + rel);
                if (!seen.Add(relTrim)) throw new InvalidDataException("duplicate zip entry: " + rel);
                string dest = Path.GetFullPath(Path.Combine(staging, rel.Replace('/', Path.DirectorySeparatorChar)));
                if (!dest.StartsWith(stagingFull, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("unsafe zip entry path: " + rel);
                if (rel.EndsWith("/", StringComparison.Ordinal)) { Directory.CreateDirectory(dest); continue; }
                if (method != 0 && method != 8) throw new InvalidDataException("unsupported zip compression method " + method);
                long lo = localOffset;
                if (lo + 30 > zip.Length || ReadU32(zip, (int)lo) != 0x04034b50u) throw new InvalidDataException("invalid zip local entry");
                int lName = ReadU16(zip, (int)lo + 26), lExtra = ReadU16(zip, (int)lo + 28);
                long dataOff = lo + 30 + lName + lExtra;
                if (dataOff + compSize > zip.Length) throw new InvalidDataException("truncated zip entry data");
                byte[] data;
                if (method == 0)
                {
                    if (compSize != uncompSize) throw new InvalidDataException("invalid stored zip entry size");
                    data = new byte[uncompSize];
                    if (uncompSize > 0) Buffer.BlockCopy(zip, (int)dataOff, data, 0, uncompSize);
                }
                else
                {
                    using (MemoryStream input = new MemoryStream(zip, (int)dataOff, compSize, false))
                    using (DeflateStream deflate = new DeflateStream(input, CompressionMode.Decompress))
                    using (MemoryStream output = new MemoryStream(Math.Min(uncompSize, 1024 * 1024)))
                    {
                        byte[] buf = new byte[65536]; int n;
                        while ((n = deflate.Read(buf, 0, buf.Length)) > 0)
                        {
                            if (output.Length + n > uncompSize) throw new InvalidDataException("zip entry expands beyond declared size: " + rel);
                            output.Write(buf, 0, n);
                        }
                        data = output.ToArray();
                    }
                    if (data.Length != uncompSize) throw new InvalidDataException("zip entry size mismatch: " + rel);
                }
                if (ComputeCrc32(data) != crc) throw new InvalidDataException("zip entry crc mismatch: " + rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                File.WriteAllBytes(dest, data);
            }
        }
    }
}