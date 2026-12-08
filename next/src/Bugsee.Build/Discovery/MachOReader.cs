using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Bugsee.Build.Discovery;

/// <summary>Reads LC_UUID values (one per architecture slice) from a thin or fat Mach-O file; the dSYM debug ids.</summary>
internal static class MachOReader
{
    private const uint LcUuid = 0x1B;
    private const int MaxLoadCommandBytes = 1 << 20;

    public static IReadOnlyList<string> ReadUuids(string path)
    {
        var uuids = new List<string>();
        try
        {
            using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var header = new byte[8];
            if (s.Read(header, 0, 8) != 8)
            {
                return uuids;
            }
            var beMagic = ReadU32(header, 0, bigEndian: true);
            if (beMagic == 0xCAFEBABE || beMagic == 0xCAFEBABF)
            {
                var is64 = beMagic == 0xCAFEBABF;
                var count = ReadU32(header, 4, true);
                if (count == 0 || count > 16)
                {
                    return uuids;
                }
                var entrySize = is64 ? 32 : 20;
                var table = new byte[entrySize * count];
                s.Position = 8;
                if (s.Read(table, 0, table.Length) != table.Length)
                {
                    return uuids;
                }
                for (var i = 0; i < count; i++)
                {
                    long offset = is64 ? (long)ReadU64(table, i * entrySize + 8, true) : ReadU32(table, i * entrySize + 8, true);
                    ReadThin(s, offset, uuids);
                }
            }
            else
            {
                ReadThin(s, 0, uuids);
            }
        }
        catch (Exception e) when (e is ArgumentException || e is OverflowException)
        {
            // Malformed content is "no id". An I/O or access failure is NOT caught: the caller reports the file unreadable.
        }
        return uuids;
    }

    private static void ReadThin(FileStream s, long offset, List<string> uuids)
    {
        var h = new byte[32];
        if (offset < 0 || offset > s.Length)
        {
            return;
        }
        s.Position = offset;
        if (s.Read(h, 0, 32) < 28)
        {
            return;
        }
        var magic = ReadU32(h, 0, false);
        int headerSize;
        if (magic == 0xFEEDFACF)
        {
            headerSize = 32;
        }
        else if (magic == 0xFEEDFACE)
        {
            headerSize = 28;
        }
        else
        {
            return; // big-endian or unknown thin file: not handled, reported as "no id"
        }
        var ncmds = ReadU32(h, 16, false);
        var sizeofcmds = ReadU32(h, 20, false);
        if (sizeofcmds == 0 || sizeofcmds > MaxLoadCommandBytes)
        {
            return;
        }
        var cmds = new byte[sizeofcmds];
        s.Position = offset + headerSize;
        if (s.Read(cmds, 0, cmds.Length) != cmds.Length)
        {
            return;
        }
        var pos = 0;
        for (uint i = 0; i < ncmds && pos + 8 <= cmds.Length; i++)
        {
            var cmd = ReadU32(cmds, pos, false);
            var size = ReadU32(cmds, pos + 4, false);
            if (size < 8 || pos + size > cmds.Length)
            {
                return;
            }
            if (cmd == LcUuid && size >= 24)
            {
                uuids.Add(Format(cmds, pos + 8));
            }
            pos += (int)size;
        }
    }

    private static string Format(byte[] b, int at)
    {
        var sb = new StringBuilder(36);
        for (var i = 0; i < 16; i++)
        {
            if (i == 4 || i == 6 || i == 8 || i == 10)
            {
                sb.Append('-');
            }
            sb.Append(b[at + i].ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }

    private static uint ReadU32(byte[] b, int at, bool bigEndian) =>
        bigEndian
            ? (uint)(b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3])
            : (uint)(b[at] | b[at + 1] << 8 | b[at + 2] << 16 | b[at + 3] << 24);

    private static ulong ReadU64(byte[] b, int at, bool bigEndian)
    {
        var hi = ReadU32(b, bigEndian ? at : at + 4, bigEndian);
        var lo = ReadU32(b, bigEndian ? at + 4 : at, bigEndian);
        return ((ulong)hi << 32) | lo;
    }
}
