using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Bugsee.Build.Discovery;
using Xunit;

namespace Bugsee.Build.Tests;

public class DiscoveryTests
{
    private static DiscoveryOptions Opts(TempDir t, params SymbolKind[] kinds) =>
        new(new[] { t.Path }, Array.Empty<string>(), new HashSet<SymbolKind>(kinds.Length == 0 ? Enum.GetValues<SymbolKind>() : kinds));

    private static void Copy(string from, TempDir t, string rel) => t.WriteFile(rel, File.ReadAllBytes(from));

    // ---------------------------------------------------------------- managed pdb pairing

    [Fact]
    public void A_matching_dll_and_portable_pdb_is_found_with_a_debug_id()
    {
        using var t = new TempDir();
        var lib = Assemblies.Library;
        Copy(lib.Dll, t, "out/App.dll");
        Copy(lib.Pdb, t, "out/App.pdb");

        var r = SymbolDiscovery.Run(Opts(t, SymbolKind.ManagedPdb));

        var c = Assert.Single(r.Included);
        Assert.Equal(SymbolKind.ManagedPdb, c.Kind);
        Assert.Equal("App.pdb", c.Name);
        Assert.True(Guid.TryParse(c.DebugId, out var g) && g != Guid.Empty);
        Assert.Empty(r.Skipped);
    }

    [Fact]
    public void A_pdb_from_another_build_is_stale_and_never_included()
    {
        // Workbook 16.7/16.18: a file whose id matches nothing the program loaded must not be uploaded.
        using var t = new TempDir();
        Copy(Assemblies.Library.Dll, t, "out/App.dll");
        Copy(Assemblies.Tests.Pdb, t, "out/App.pdb"); // a real portable pdb, but not App.dll's

        var r = SymbolDiscovery.Run(Opts(t, SymbolKind.ManagedPdb));

        Assert.Empty(r.Included);
        Assert.Equal(SkipReason.StalePdb, Assert.Single(r.Skipped).Reason);
    }

    [Fact]
    public void A_pdb_with_the_right_guid_but_a_different_stamp_is_stale_too()
    {
        // The portable PDB id is 20 bytes (GUID + stamp); both halves must match the assembly's debug directory.
        using var t = new TempDir();
        Copy(Assemblies.Library.Dll, t, "out/App.dll");
        var pdb = File.ReadAllBytes(Assemblies.Library.Pdb);
        byte[] id;
        using (var provider = System.Reflection.Metadata.MetadataReaderProvider.FromPortablePdbStream(new MemoryStream(pdb)))
        {
            id = provider.GetMetadataReader().DebugMetadataHeader!.Id.ToArray();
        }
        var at = pdb.AsSpan().IndexOf(id);
        Assert.True(at >= 0);
        pdb[at + 19] ^= 0xFF; // flip the last stamp byte only
        t.WriteFile("out/App.pdb", pdb);

        var r = SymbolDiscovery.Run(Opts(t, SymbolKind.ManagedPdb));

        Assert.Empty(r.Included);
        Assert.Equal(SkipReason.StalePdb, Assert.Single(r.Skipped).Reason);
    }

    [Fact]
    public void A_non_portable_pdb_is_skipped_not_misread()
    {
        using var t = new TempDir();
        Copy(Assemblies.Library.Dll, t, "App.dll");
        t.WriteText("App.pdb", "Microsoft C/C++ MSF 7.00 not a portable pdb");

        var r = SymbolDiscovery.Run(Opts(t, SymbolKind.ManagedPdb));

        Assert.Empty(r.Included);
        Assert.Equal(SkipReason.NonPortablePdb, Assert.Single(r.Skipped).Reason);
    }

    [Fact]
    public void A_dll_without_a_pdb_file_is_reported_and_a_native_dll_is_ignored()
    {
        using var t = new TempDir();
        Copy(Assemblies.Library.Dll, t, "App.dll");
        t.WriteText("native.dll", "MZ this is not a managed assembly");

        var r = SymbolDiscovery.Run(Opts(t, SymbolKind.ManagedPdb));

        Assert.Empty(r.Included);
        Assert.Contains(r.Skipped, s => s.Name == "App.dll" && s.Reason == SkipReason.NoPdbFile);
        Assert.DoesNotContain(r.Skipped, s => s.Name == "native.dll" && s.Reason == SkipReason.StalePdb);
    }

    [Fact]
    public void Something_under_obj_is_found_but_carries_the_intermediate_warning()
    {
        using var t = new TempDir();
        Copy(Assemblies.Library.Dll, t, "proj/obj/Release/App.dll");
        Copy(Assemblies.Library.Pdb, t, "proj/obj/Release/App.pdb");

        var r = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Combine("proj", "obj") }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.ManagedPdb }));

        var c = Assert.Single(r.Included);
        Assert.Contains(c.Notes, n => n.Contains("obj/", StringComparison.Ordinal));
    }

    // ---------------------------------------------------------------- dSYM, mapping, native

    [Fact]
    public void A_dsym_bundle_reports_its_uuid_from_the_macho_and_is_one_directory_item()
    {
        using var t = new TempDir();
        t.WriteFile("out/App.app.dSYM/Contents/Resources/DWARF/App", Builders.MachO(Builders.Uuid(1)));
        t.WriteText("out/App.app.dSYM/Contents/Info.plist", "<plist/>");

        var r = SymbolDiscovery.Run(Opts(t, SymbolKind.AppleDsym));

        var c = Assert.Single(r.Included);
        Assert.True(c.IsDirectory);
        Assert.Equal("01020304-0506-0708-090A-0B0C0D0E0F10", c.DebugId);
    }

    [Fact]
    public void A_fat_macho_yields_one_uuid_per_slice()
    {
        using var t = new TempDir();
        t.WriteFile("App.dSYM/Contents/Resources/DWARF/App", Builders.FatMachO(Builders.Uuid(0x10), Builders.Uuid(0x20)));

        var c = Assert.Single(SymbolDiscovery.Run(Opts(t, SymbolKind.AppleDsym)).Included);

        var ids = c.DebugId!.Split(',');
        Assert.Equal(2, ids.Length);
        Assert.StartsWith("10111213", ids[0], StringComparison.Ordinal);
        Assert.StartsWith("20212223", ids[1], StringComparison.Ordinal);
    }

    [Fact]
    public void A_dsym_without_dwarf_is_skipped()
    {
        using var t = new TempDir();
        t.WriteText("App.dSYM/Contents/Info.plist", "<plist/>");

        var r = SymbolDiscovery.Run(Opts(t, SymbolKind.AppleDsym));

        Assert.Empty(r.Included);
        Assert.Equal(SkipReason.DsymWithoutDwarf, Assert.Single(r.Skipped).Reason);
    }

    [Fact]
    public void A_mapping_file_is_recognised_by_content_and_read_for_its_map_id()
    {
        using var t = new TempDir();
        t.WriteText("out/mapping.txt", Builders.Mapping("abc123"));
        t.WriteText("other/mapping.txt", "this is not a mapping file at all\n");

        var r = SymbolDiscovery.Run(Opts(t, SymbolKind.AndroidMapping));

        var c = Assert.Single(r.Included);
        Assert.Equal("abc123", c.DebugId);
        Assert.Equal(SkipReason.NotAMappingFile, Assert.Single(r.Skipped).Reason);
    }

    [Fact]
    public void A_stripped_native_library_is_never_included_and_an_unstripped_one_carries_its_build_id()
    {
        // Workbook 16.6: a symbol table does not recover a pre-stripped library; do not claim those frames.
        using var t = new TempDir();
        t.WriteFile("lib/arm64-v8a/libstripped.so", Builders.Elf(symtab: false, debugInfo: false, buildIdHex: "aabbccdd"));
        t.WriteFile("lib/arm64-v8a/libfull.so", Builders.Elf(symtab: true, debugInfo: true, buildIdHex: "0102030405060708"));
        t.WriteText("lib/arm64-v8a/libnotelf.so", "plain text");

        var r = SymbolDiscovery.Run(Opts(t, SymbolKind.NativeSymbols));

        var c = Assert.Single(r.Included);
        Assert.Equal("libfull.so", c.Name);
        Assert.Equal("0102030405060708", c.DebugId);
        Assert.Contains(r.Skipped, s => s.Name == "libstripped.so" && s.Reason == SkipReason.PreStrippedNative);
        Assert.Contains(r.Skipped, s => s.Name == "libnotelf.so" && s.Reason == SkipReason.NotAnElfFile);
    }

    [Fact]
    public void Only_the_requested_kinds_are_searched()
    {
        using var t = new TempDir();
        t.WriteText("mapping.txt", Builders.Mapping(null));
        t.WriteFile("libfull.so", Builders.Elf(true, false, null));

        var r = SymbolDiscovery.Run(Opts(t, SymbolKind.AndroidMapping));

        Assert.Equal(SymbolKind.AndroidMapping, Assert.Single(r.Included).Kind);
    }

    // ---------------------------------------------------------------- only what the user asked for

    [Fact]
    public void A_file_link_that_leaves_the_root_is_not_followed()
    {
        using var t = new TempDir();
        using var outside = new TempDir();
        var target = outside.WriteText("mapping.txt", Builders.Mapping("secretish"));
        Directory.CreateDirectory(t.Combine("root"));
        File.CreateSymbolicLink(t.Combine("root", "mapping.txt"), target);

        var r = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Combine("root") }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AndroidMapping }));

        Assert.Empty(r.Included);
        Assert.Equal(SkipReason.OutsideRoot, Assert.Single(r.Skipped).Reason);
    }

    [Fact]
    public void A_file_link_that_goes_through_a_directory_link_to_outside_the_root_is_not_included()
    {
        using var t = new TempDir();
        using var outside = new TempDir();
        outside.WriteText("mapping.txt", Builders.Mapping("secretish"));
        Directory.CreateDirectory(t.Combine("root"));
        Directory.CreateSymbolicLink(t.Combine("root", "dirlink"), outside.Path);
        File.CreateSymbolicLink(t.Combine("root", "mapping.txt"), "dirlink/mapping.txt");

        var r = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Combine("root") }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AndroidMapping }));

        Assert.Empty(r.Included);
        Assert.Equal(SkipReason.OutsideRoot, Assert.Single(r.Skipped).Reason);
    }

    [Fact]
    public void A_link_target_whose_dot_dot_follows_a_directory_link_is_resolved_in_filesystem_order()
    {
        // root/mapping.txt -> "sub/../real.txt" with root/sub -> outside/deep. The kernel resolves sub first, so ".."
        // lands in outside/, not in root/; a lexical clean-up before resolving would check root/real.txt instead.
        using var t = new TempDir();
        using var outside = new TempDir();
        outside.WriteText("real.txt", Builders.Mapping("secretish"));
        Directory.CreateDirectory(outside.Combine("deep"));
        t.WriteText("root/real.txt", "decoy: the lexical reading of the target"); // exists, so a lexical check "passes"
        Directory.CreateSymbolicLink(t.Combine("root", "sub"), outside.Combine("deep"));
        File.CreateSymbolicLink(t.Combine("root", "mapping.txt"), "sub/../real.txt");
        Assert.Equal(Builders.Mapping("secretish"), File.ReadAllText(t.Combine("root", "mapping.txt"))); // what an open really reads

        var r = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Combine("root") }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AndroidMapping }));

        Assert.Empty(r.Included);
        Assert.Equal(SkipReason.OutsideRoot, Assert.Single(r.Skipped).Reason);
    }

    [Fact]
    public void A_link_to_an_oversized_file_inside_the_root_is_measured_by_its_target_and_refused()
    {
        using var t = new TempDir();
        var real = t.WriteText("root/real/mapping.txt", Builders.Mapping("big") + new string('x', 4096));
        File.CreateSymbolicLink(t.Combine("root", "mapping.txt"), real);

        var r = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Combine("root") }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AndroidMapping }, 1024));

        Assert.Empty(r.Included);
        Assert.All(r.Skipped, s => Assert.Equal(SkipReason.TooLarge, s.Reason));
        Assert.NotEmpty(r.Skipped);
    }

    [Fact]
    public void A_link_and_its_target_inside_the_root_are_one_candidate_with_the_target_size()
    {
        using var t = new TempDir();
        var real = t.WriteText("root/real/mapping.txt", Builders.Mapping("same"));
        File.CreateSymbolicLink(t.Combine("root", "mapping.txt"), real);

        var r = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Combine("root") }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AndroidMapping }));

        Assert.Equal(new FileInfo(real).Length, Assert.Single(r.Included).Size);
    }

    [Fact]
    public void A_directory_link_is_never_descended_into()
    {
        using var t = new TempDir();
        using var outside = new TempDir();
        outside.WriteText("mapping.txt", Builders.Mapping("x"));
        Directory.CreateDirectory(t.Combine("root"));
        Directory.CreateSymbolicLink(t.Combine("root", "escape"), outside.Path);

        var r = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Combine("root") }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AndroidMapping }));

        Assert.Empty(r.Included);
        Assert.Empty(r.Skipped);
    }

    [Fact]
    public void Dot_dot_in_a_root_does_not_widen_the_search_beyond_the_named_directory()
    {
        using var t = new TempDir();
        t.WriteText("a/b/mapping.txt", Builders.Mapping("x"));
        t.WriteText("a/sibling/mapping.txt", Builders.Mapping("y"));

        var r = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Combine("a", "b", "..", "b") }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AndroidMapping }));

        Assert.Equal("x", Assert.Single(r.Included).DebugId);
    }

    [Fact]
    public void Depth_size_and_count_limits_hold()
    {
        using var t = new TempDir();
        t.WriteText("1/2/3/4/mapping.txt", Builders.Mapping("deep"));
        var shallow = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Path }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AndroidMapping }, MaxDepth: 2));
        Assert.Empty(shallow.Included);

        t.WriteText("big/mapping.txt", Builders.Mapping("big") + new string('x', 5000));
        var tooBig = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Combine("big") }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AndroidMapping }, MaxFileBytes: 1000));
        Assert.Equal(SkipReason.TooLarge, Assert.Single(tooBig.Skipped).Reason);

        for (var i = 0; i < 4; i++) t.WriteText("many/" + i + "/mapping.txt", Builders.Mapping("m" + i));
        var many = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Combine("many") }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AndroidMapping }, MaxFiles: 2));
        Assert.Equal(2, many.Included.Count);
        Assert.Equal(2, many.Skipped.Count(s => s.Reason == SkipReason.TooMany));

        var cap = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Combine("many") }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AndroidMapping }, MaxEntriesPerRoot: 2));
        Assert.True(cap.Truncated);
    }

    [Fact]
    public void The_files_inside_a_dsym_count_against_the_per_root_entry_cap()
    {
        using var t = new TempDir();
        for (var i = 0; i < 20; i++)
        {
            t.WriteFile("Big.dSYM/Contents/Resources/DWARF/Part" + i.ToString("D2"), Builders.MachO(Builders.Uuid((byte)i)));
        }

        var r = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Path }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AppleDsym }, MaxEntriesPerRoot: 10));

        Assert.True(r.Truncated);
        Assert.Empty(r.Included); // never a partially measured bundle

        var roomy = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Path }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AppleDsym }, MaxEntriesPerRoot: 21));
        Assert.False(roomy.Truncated);
        Assert.Equal(20, Assert.Single(roomy.Included).DebugId!.Split(',').Length);
    }

    [Fact]
    public void Subdirectories_inside_a_dsym_dwarf_directory_count_against_the_entry_cap_too()
    {
        using var t = new TempDir();
        t.WriteFile("Big.dSYM/Contents/Resources/DWARF/App", Builders.MachO(Builders.Uuid(1)));
        for (var i = 0; i < 20; i++)
        {
            Directory.CreateDirectory(t.Combine("Big.dSYM", "Contents", "Resources", "DWARF", "d" + i.ToString("D2")));
        }

        var r = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Path }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AppleDsym }, MaxEntriesPerRoot: 10));

        Assert.True(r.Truncated);
        Assert.Empty(r.Included);
    }

    [Fact]
    public void An_explicitly_named_dsym_over_the_entry_cap_is_reported_as_an_explicit_skip()
    {
        // Truncated alone names no file: an explicitly named bundle that is dropped must be a file problem for the run.
        using var t = new TempDir();
        for (var i = 0; i < 20; i++)
        {
            t.WriteFile("Big.dSYM/Contents/Resources/DWARF/Part" + i.ToString("D2"), Builders.MachO(Builders.Uuid((byte)i)));
        }

        var r = SymbolDiscovery.Run(new DiscoveryOptions(Array.Empty<string>(), new[] { t.Combine("Big.dSYM") }, new HashSet<SymbolKind> { SymbolKind.AppleDsym }, MaxEntriesPerRoot: 10));

        Assert.True(r.Truncated);
        Assert.Empty(r.Included);
        var s = Assert.Single(r.Skipped);
        Assert.Equal("Big.dSYM", s.Name);
        Assert.True(s.Explicit);
    }

    [Fact]
    public void Explicit_files_must_exist_and_be_a_known_kind()
    {
        using var t = new TempDir();
        var map = t.WriteText("out/mapping.txt", Builders.Mapping("e"));
        t.WriteText("out/notes.txt", "hello");

        var ok = SymbolDiscovery.Run(new DiscoveryOptions(Array.Empty<string>(), new[] { map }, new HashSet<SymbolKind>()));
        Assert.Single(ok.Included);

        var bad = SymbolDiscovery.Run(new DiscoveryOptions(Array.Empty<string>(), new[] { t.Combine("out", "notes.txt"), t.Combine("out", "gone.txt") }, new HashSet<SymbolKind>()));
        Assert.Empty(bad.Included);
        Assert.Contains(bad.Skipped, s => s.Reason == SkipReason.UnrecognizedExplicitFile);
        Assert.Contains(bad.Skipped, s => s.Reason == SkipReason.MissingExplicitFile);
    }

    [Fact]
    public void A_missing_root_is_a_warning_not_a_crash_and_overlapping_roots_do_not_duplicate()
    {
        using var t = new TempDir();
        t.WriteText("out/mapping.txt", Builders.Mapping("d"));

        var r = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Path, t.Combine("out"), t.Combine("nope") }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AndroidMapping }));

        Assert.Single(r.Included);
        Assert.Single(r.Warnings);
    }

    // ---------------------------------------------------------------- malformed binaries must be skipped, not abort the run

    [Fact]
    public void An_elf_with_a_huge_section_offset_is_skipped_and_the_other_files_are_still_found()
    {
        using var t = new TempDir();
        var bad = Builders.Elf(true, true, "0102030405060708");
        Assert.Equal(2, bad[4]); // the fixture is ELF64
        var shoff = (int)BitConverter.ToUInt64(bad, 0x28);
        var shentsize = BitConverter.ToUInt16(bad, 0x3A);
        var shnum = BitConverter.ToUInt16(bad, 0x3C);
        var patched = false;
        for (var i = 0; i < shnum; i++)
        {
            var at = shoff + i * shentsize;
            if (BitConverter.ToUInt32(bad, at + 4) == 7) // the build-id note: sh_offset gets the high bit (negative as a long)
            {
                bad[at + 0x18 + 7] = 0x80;
                patched = true;
            }
        }
        Assert.True(patched);
        t.WriteFile("lib/libbad.so", bad);
        t.WriteFile("lib/libgood.so", Builders.Elf(true, true, "0102030405060708"));

        var r = SymbolDiscovery.Run(Opts(t, SymbolKind.NativeSymbols));

        Assert.Equal("libgood.so", Assert.Single(r.Included).Name);
    }

    [Fact]
    public void An_elf_whose_section_table_runs_past_the_end_of_the_file_is_rejected_before_the_table_is_allocated()
    {
        // A crafted header (shentsize 65535, shnum 4096) asks for a ~256 MB section table from a file of a few hundred bytes.
        using var t = new TempDir();
        var bad = Builders.Elf(true, true, "0102030405060708");
        Assert.Equal(2, bad[4]); // the fixture is ELF64
        BitConverter.TryWriteBytes(bad.AsSpan(0x3A), ushort.MaxValue); // e_shentsize
        BitConverter.TryWriteBytes(bad.AsSpan(0x3C), (ushort)4096);    // e_shnum
        var path = t.WriteFile("libhuge.so", bad);
        ElfReader.Read(path); // JIT and first-call allocations out of the way

        var before = GC.GetAllocatedBytesForCurrentThread();
        var info = ElfReader.Read(path);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(info.IsElf);
        Assert.False(info.Supported);
        Assert.True(allocated < 1 << 20, "ElfReader allocated " + allocated + " bytes for a " + bad.Length + "-byte file");
    }

    [Fact]
    public void Section_names_are_matched_without_decoding_the_rest_of_an_unterminated_name_table()
    {
        // 1024 sections all naming offset 0 of a 256 KiB table with no NUL: decoding "the rest of the table" per lookup
        // would allocate ~512 MiB from a 320 KiB file.
        const int tableBytes = 256 * 1024, sections = 1024;
        var bytes = new byte[64 + tableBytes + sections * 64];
        bytes[0] = 0x7F; bytes[1] = (byte)'E'; bytes[2] = (byte)'L'; bytes[3] = (byte)'F'; bytes[4] = 2; bytes[5] = 1; bytes[6] = 1;
        Array.Fill(bytes, (byte)'A', 64, tableBytes);
        long shoff = 64 + tableBytes;
        BitConverter.TryWriteBytes(bytes.AsSpan(0x28), (ulong)shoff);
        BitConverter.TryWriteBytes(bytes.AsSpan(0x3A), (ushort)64);
        BitConverter.TryWriteBytes(bytes.AsSpan(0x3C), (ushort)sections);
        BitConverter.TryWriteBytes(bytes.AsSpan(0x3E), (ushort)0); // section 0 is the name table
        BitConverter.TryWriteBytes(bytes.AsSpan((int)shoff + 4), 3u);
        BitConverter.TryWriteBytes(bytes.AsSpan((int)shoff + 0x18), 64UL);
        BitConverter.TryWriteBytes(bytes.AsSpan((int)shoff + 0x20), (ulong)tableBytes);
        using var t = new TempDir();
        var path = t.WriteFile("libnames.so", bytes);
        ElfReader.Read(path);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var info = ElfReader.Read(path);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(info.IsElf && info.Supported);
        Assert.False(info.HasSymbolTable || info.HasDebugInfo);
        Assert.True(allocated < 2 << 20, "ElfReader allocated " + allocated + " bytes for a " + bytes.Length + "-byte file");
    }

    [Fact]
    public void A_section_name_that_only_starts_with_symtab_is_not_a_symbol_table()
    {
        var elf = Builders.Elf(symtab: true, debugInfo: false, buildIdHex: null);
        var at = IndexOf(elf, System.Text.Encoding.ASCII.GetBytes(".symtab\0"));
        Assert.True(at > 0);
        elf[at + 7] = (byte)'X'; // ".symtabX..." : a longer name, not ".symtab"
        using var t = new TempDir();

        Assert.True(ElfReader.Read(t.WriteFile("libok.so", Builders.Elf(symtab: true, debugInfo: false, buildIdHex: null))).HasSymbolTable);
        Assert.False(ElfReader.Read(t.WriteFile("libprefix.so", elf)).HasSymbolTable);
    }

    private static int IndexOf(byte[] haystack, byte[] needle)
    {
        for (var i = 0; i + needle.Length <= haystack.Length; i++)
        {
            if (haystack.AsSpan(i, needle.Length).SequenceEqual(needle)) return i;
        }
        return -1;
    }

    [Fact]
    public void A_mapping_file_with_one_huge_line_is_inspected_within_a_fixed_budget()
    {
        using var t = new TempDir();
        var path = t.WriteText("mapping.txt", new string('x', 32 << 20) + "\n" + Builders.Mapping("late"));
        t.WriteText("small/mapping.txt", Builders.Mapping("small"));
        MappingReader.Read(t.Combine("small", "mapping.txt"));

        var before = GC.GetAllocatedBytesForCurrentThread();
        var info = MappingReader.Read(path);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.True(allocated < 4 << 20, "MappingReader allocated " + allocated + " bytes for a 32 MiB line");
        Assert.False(info.LooksLikeMapping); // the header is not where a header is
        Assert.Equal("small", MappingReader.Read(t.Combine("small", "mapping.txt")).MapId);
    }

    [Fact]
    public void A_dsym_whose_contents_directory_is_a_link_out_of_the_root_is_skipped()
    {
        using var t = new TempDir();
        using var outside = new TempDir();
        outside.WriteFile("Resources/DWARF/App", Builders.MachO(Builders.Uuid(7)));
        Directory.CreateDirectory(t.Combine("root", "App.dSYM"));
        Directory.CreateSymbolicLink(t.Combine("root", "App.dSYM", "Contents"), outside.Path);

        var r = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Combine("root") }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AppleDsym }));

        Assert.Empty(r.Included);
        Assert.Equal(SkipReason.OutsideRoot, Assert.Single(r.Skipped).Reason);
    }

    [Fact]
    public void A_fat64_macho_with_a_huge_slice_offset_does_not_abort_discovery()
    {
        using var t = new TempDir();
        var fat = new byte[8 + 32];
        new byte[] { 0xCA, 0xFE, 0xBA, 0xBF }.CopyTo(fat, 0); // FAT_MAGIC_64
        fat[7] = 1;                                           // one arch
        fat[8 + 8] = 0x80;                                    // slice offset 0x8000_0000_0000_0000
        t.WriteFile("Bad.dSYM/Contents/Resources/DWARF/Bad", fat);
        t.WriteFile("Good.dSYM/Contents/Resources/DWARF/Good", Builders.MachO(Builders.Uuid(1)));

        var r = SymbolDiscovery.Run(Opts(t, SymbolKind.AppleDsym));

        Assert.Contains(r.Included, c => c.Name == "Good.dSYM");
    }

    [Fact]
    public void A_pdb_that_is_plain_metadata_without_a_pdb_stream_is_unreadable_not_a_crash()
    {
        using var t = new TempDir();
        Copy(Assemblies.Library.Dll, t, "out/App.dll");
        byte[] metadata;
        using (var pe = new System.Reflection.PortableExecutable.PEReader(File.OpenRead(Assemblies.Library.Dll)))
        {
            metadata = pe.GetMetadata().GetContent().ToArray(); // BSJB magic, no #Pdb stream
        }
        t.WriteFile("out/App.pdb", metadata);
        Copy(Assemblies.Library.Dll, t, "other/Other.dll");
        Copy(Assemblies.Library.Pdb, t, "other/Other.pdb");

        var r = SymbolDiscovery.Run(Opts(t, SymbolKind.ManagedPdb));

        Assert.Equal("Other.pdb", Assert.Single(r.Included).Name);
        Assert.Contains(r.Skipped, s => s.Name == "App.pdb" || s.Reason == SkipReason.UnreadableFile);
    }

    [Fact]
    public void A_sibling_pdb_that_links_out_of_the_root_is_refused_before_it_is_read()
    {
        // The outside PDB is a real portable PDB that does not match App.dll: if it were opened, the pairing would say
        // "stale". Refusing it before the read means the only verdict is "outside the root".
        using var t = new TempDir();
        using var outside = new TempDir();
        var foreign = outside.WriteFile("Other.pdb", File.ReadAllBytes(Assemblies.Tests.Pdb));
        Copy(Assemblies.Library.Dll, t, "root/App.dll");
        File.CreateSymbolicLink(t.Combine("root", "App.pdb"), foreign);

        var r = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Combine("root") }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.ManagedPdb }));

        Assert.Empty(r.Included);
        Assert.Equal(SkipReason.OutsideRoot, Assert.Single(r.Skipped).Reason);
    }

    // ---------------------------------------------------------------- one bad candidate must not abort the scan

    [Fact]
    public void A_link_loop_is_skipped_as_outside_the_root_and_the_other_files_are_still_found()
    {
        using var t = new TempDir();
        t.WriteText("root/good/mapping.txt", Builders.Mapping("good"));
        Directory.CreateDirectory(t.Combine("root", "loop"));
        File.CreateSymbolicLink(t.Combine("root", "loop", "mapping.txt"), "other.txt");
        File.CreateSymbolicLink(t.Combine("root", "loop", "other.txt"), "mapping.txt");

        var r = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Combine("root") }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AndroidMapping }));

        Assert.Equal("good", Assert.Single(r.Included).DebugId);
        Assert.Contains(r.Skipped, s => s.Name == "mapping.txt" && s.Reason == SkipReason.OutsideRoot);
    }

    [Fact]
    public void A_directory_whose_listing_fails_part_way_is_skipped_and_the_rest_of_the_root_is_still_searched()
    {
        if (OperatingSystem.IsWindows())
        {
            return; // Unix permissions
        }
        // Read but not search permission: the directory opens, but consuming its listing throws (each entry's status
        // cannot be read). Walked first (the stack is LIFO), it must not end the scan of the root.
        using var t = new TempDir();
        t.WriteText("root/a/mapping.txt", Builders.Mapping("good"));
        t.WriteText("root/z/sub/x.txt", "x");
        var z = t.Combine("root", "z");
        File.SetUnixFileMode(z, UnixFileMode.UserRead);
        try
        {
            var r = SymbolDiscovery.Run(new DiscoveryOptions(new[] { t.Combine("root") }, Array.Empty<string>(), new HashSet<SymbolKind> { SymbolKind.AndroidMapping }));

            Assert.Equal("good", Assert.Single(r.Included).DebugId);
        }
        finally
        {
            File.SetUnixFileMode(z, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public void A_dsym_whose_dwarf_file_cannot_be_read_is_unreadable_and_the_other_bundles_are_still_found()
    {
        if (OperatingSystem.IsWindows())
        {
            return; // Unix permissions
        }
        using var t = new TempDir();
        t.WriteFile("Good.dSYM/Contents/Resources/DWARF/Good", Builders.MachO(Builders.Uuid(1)));
        var locked = t.WriteFile("Locked.dSYM/Contents/Resources/DWARF/Locked", Builders.MachO(Builders.Uuid(2)));
        File.SetUnixFileMode(locked, UnixFileMode.None);
        try
        {
            try
            {
                File.ReadAllBytes(locked);
                return; // the runner bypasses mode bits (root): the file is readable, nothing to test
            }
            catch (UnauthorizedAccessException)
            {
            }

            var r = SymbolDiscovery.Run(Opts(t, SymbolKind.AppleDsym));

            Assert.Equal("Good.dSYM", Assert.Single(r.Included).Name);
            Assert.Contains(r.Skipped, s => s.Name == "Locked.dSYM" && s.Reason == SkipReason.UnreadableFile);
        }
        finally
        {
            File.SetUnixFileMode(locked, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    [Fact]
    public void A_dsym_whose_dwarf_directory_cannot_be_listed_is_unreadable_and_the_other_bundles_are_still_found()
    {
        if (OperatingSystem.IsWindows())
        {
            return; // Unix permissions
        }
        using var t = new TempDir();
        t.WriteFile("Good.dSYM/Contents/Resources/DWARF/Good", Builders.MachO(Builders.Uuid(1)));
        t.WriteFile("Locked.dSYM/Contents/Resources/DWARF/Locked", Builders.MachO(Builders.Uuid(2)));
        var dwarf = t.Combine("Locked.dSYM", "Contents", "Resources", "DWARF");
        File.SetUnixFileMode(dwarf, UnixFileMode.None);
        try
        {
            try
            {
                _ = Directory.GetFileSystemEntries(dwarf);
                return; // the runner bypasses mode bits (root, CAP_DAC_OVERRIDE): the directory still lists, nothing to test
            }
            catch (UnauthorizedAccessException)
            {
            }

            var r = SymbolDiscovery.Run(Opts(t, SymbolKind.AppleDsym));

            Assert.Equal("Good.dSYM", Assert.Single(r.Included).Name);
            Assert.Contains(r.Skipped, s => s.Name == "Locked.dSYM" && s.Reason == SkipReason.UnreadableFile);
        }
        finally
        {
            File.SetUnixFileMode(dwarf, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }
}
