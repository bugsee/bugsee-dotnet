using System;
using System.IO;
using System.Text;

namespace Bugsee.Build.Discovery;

internal sealed record ElfInfo(bool IsElf, bool Supported, bool HasSymbolTable, bool HasDebugInfo, string? BuildId);

/// <summary>
/// Just enough ELF (little-endian, 32 or 64 bit) to answer: is this native library pre-stripped (no .symtab and no
/// .debug_info: workbook 16.6, "a symbol table does not recover them"), and what is its GNU build id.
/// </summary>
internal static class ElfReader
{
    private const int MaxSections = 4096;
    private const int MaxNameTableBytes = 4 << 20;

    public static ElfInfo Read(string path)
    {
        try
        {
            using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var id = new byte[64];
            var n = s.Read(id, 0, 64);
            if (n < 20 || id[0] != 0x7F || id[1] != (byte)'E' || id[2] != (byte)'L' || id[3] != (byte)'F')
            {
                return new ElfInfo(false, false, false, false, null);
            }
            var is64 = id[4] == 2;
            if ((id[4] != 1 && id[4] != 2) || id[5] != 1 || n < (is64 ? 64 : 52))
            {
                return new ElfInfo(true, false, false, false, null);
            }

            long shoff = is64 ? (long)BitConverter.ToUInt64(id, 0x28) : BitConverter.ToUInt32(id, 0x20);
            int shentsize = BitConverter.ToUInt16(id, is64 ? 0x3A : 0x2E);
            int shnum = BitConverter.ToUInt16(id, is64 ? 0x3C : 0x30);
            int shstrndx = BitConverter.ToUInt16(id, is64 ? 0x3E : 0x32);
            if (shoff <= 0 || shnum == 0 || shnum > MaxSections || shentsize < (is64 ? 64 : 40) || shstrndx >= shnum)
            {
                return new ElfInfo(true, true, false, false, null);
            }

            // Checked against the file length before allocating: a crafted header could otherwise ask for a
            // ~256 MB table (65535 * 4096) from a file of a few hundred bytes.
            if (shoff > s.Length || (long)shentsize * shnum > s.Length - shoff)
            {
                return new ElfInfo(true, false, false, false, null);
            }
            var table = new byte[shentsize * shnum];
            s.Position = shoff;
            if (s.Read(table, 0, table.Length) != table.Length)
            {
                return new ElfInfo(true, false, false, false, null);
            }

            (uint Name, uint Type, long Offset, long Size) Section(int i)
            {
                var o = i * shentsize;
                return is64
                    ? (BitConverter.ToUInt32(table, o), BitConverter.ToUInt32(table, o + 4), (long)BitConverter.ToUInt64(table, o + 0x18), (long)BitConverter.ToUInt64(table, o + 0x20))
                    : (BitConverter.ToUInt32(table, o), BitConverter.ToUInt32(table, o + 4), BitConverter.ToUInt32(table, o + 0x10), BitConverter.ToUInt32(table, o + 0x14));
            }

            var str = Section(shstrndx);
            if (str.Size <= 0 || str.Size > MaxNameTableBytes || str.Offset <= 0 || str.Offset > s.Length || str.Size > s.Length - str.Offset)
            {
                return new ElfInfo(true, true, false, false, null);
            }
            var names = new byte[str.Size];
            s.Position = str.Offset;
            if (s.Read(names, 0, names.Length) != names.Length)
            {
                return new ElfInfo(true, false, false, false, null);
            }

            // Exact match of one known name at a name-table offset: only the name's bytes and its terminator (a NUL,
            // or the end of the table) are looked at, so a table without NULs cannot make every lookup scan it.
            bool NameIs(uint at, ReadOnlySpan<byte> want)
            {
                if (at >= names.Length)
                {
                    return false;
                }
                var rest = names.AsSpan((int)at);
                return rest.StartsWith(want) && (rest.Length == want.Length || rest[want.Length] == 0);
            }

            bool symtab = false, debug = false;
            string? buildId = null;
            for (var i = 0; i < shnum; i++)
            {
                var sec = Section(i);
                if (NameIs(sec.Name, ".symtab"u8) && sec.Size > 0)
                {
                    symtab = true;
                }
                else if (NameIs(sec.Name, ".debug_info"u8) && sec.Size > 0)
                {
                    debug = true;
                }
                else if (NameIs(sec.Name, ".note.gnu.build-id"u8) && sec.Size >= 16 && sec.Size <= 1024)
                {
                    if (sec.Offset < 0 || sec.Offset > s.Length)
                    {
                        return new ElfInfo(true, false, false, false, null);
                    }
                    var note = new byte[sec.Size];
                    s.Position = sec.Offset;
                    if (s.Read(note, 0, note.Length) == note.Length)
                    {
                        var namesz = (int)BitConverter.ToUInt32(note, 0);
                        var descsz = (int)BitConverter.ToUInt32(note, 4);
                        var descAt = 12 + ((namesz + 3) & ~3);
                        if (namesz >= 0 && descsz > 0 && descAt + descsz <= note.Length)
                        {
                            buildId = Convert.ToHexString(note, descAt, descsz).ToLowerInvariant();
                        }
                    }
                }
            }
            return new ElfInfo(true, true, symtab, debug, buildId);
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is OverflowException)
        {
            return new ElfInfo(false, false, false, false, null);
        }
    }
}
