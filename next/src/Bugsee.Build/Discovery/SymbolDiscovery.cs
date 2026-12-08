using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Bugsee.Build.Discovery;

/// <summary>
/// Finds symbol files under the roots the user named and nowhere else. It never walks above a root, never follows
/// directory links, ignores file links that leave the root, and caps depth, entries, file size and file count.
/// What it does NOT prove: that the runtime loaded the paired assembly, or that the dashboard symbolicates.
/// </summary>
internal static class SymbolDiscovery
{
    public static DiscoveryResult Run(DiscoveryOptions options)
    {
        var result = new DiscoveryResult();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var root in options.Roots)
        {
            var canonicalRoot = FileWalker.Canonical(root);
            if (!Directory.Exists(canonicalRoot))
            {
                result.Warnings.Add("Root '" + Path.GetFileName(canonicalRoot) + "' does not exist; nothing was searched there.");
                continue;
            }
            var intermediate = IsIntermediate(canonicalRoot);
            var budget = new FileWalker.EntryBudget(options.MaxEntriesPerRoot);
            foreach (var entry in FileWalker.Walk(canonicalRoot, options.MaxDepth, budget,
                         () => result.Truncated = true,
                         name => name.EndsWith(".dSYM", StringComparison.OrdinalIgnoreCase)))
            {
                Classify(entry.FullPath, entry.IsDirectory, canonicalRoot, options.Kinds, result, seen, intermediate, explicitFile: false, budget);
            }
        }

        foreach (var file in options.ExplicitFiles)
        {
            var full = FileWalker.Canonical(file);
            var isDir = Directory.Exists(full);
            if (!isDir && !File.Exists(full))
            {
                result.Skipped.Add(new SkippedItem(SymbolKind.ManagedPdb, Path.GetFileName(full), SkipReason.MissingExplicitFile) { Explicit = true });
                continue;
            }
            var parent = Path.GetDirectoryName(full) ?? full;
            var before = result.Skipped.Count;
            Classify(full, isDir, parent, options.Kinds, result, seen, IsIntermediate(parent), explicitFile: true,
                new FileWalker.EntryBudget(options.MaxEntriesPerRoot));
            for (var i = before; i < result.Skipped.Count; i++)
            {
                result.Skipped[i] = result.Skipped[i] with { Explicit = true };
            }
        }

        ApplyLimits(result, options);
        result.Included.Sort((a, b) =>
        {
            var k = a.Kind.CompareTo(b.Kind);
            return k != 0 ? k : string.CompareOrdinal(a.Path, b.Path);
        });
        return result;
    }

    private static bool IsIntermediate(string root)
    {
        // An obj/ directory is the build's intermediate output; what the program loads may be a later copy
        // (workbook 16.7). A warning, not a refusal: the pair check still has to hold.
        return root.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Any(p => p.Equals("obj", StringComparison.OrdinalIgnoreCase));
    }

    private static void Classify(string path, bool isDirectory, string root, IReadOnlySet<SymbolKind> kinds,
        DiscoveryResult result, HashSet<string> seen, bool intermediate, bool explicitFile, FileWalker.EntryBudget budget)
    {
        var name = Path.GetFileName(path);
        bool Wants(SymbolKind k) => explicitFile || kinds.Contains(k);

        if (isDirectory)
        {
            if (name.EndsWith(".dSYM", StringComparison.OrdinalIgnoreCase) && Wants(SymbolKind.AppleDsym))
            {
                AddDsym(path, root, result, seen, budget);
            }
            else if (explicitFile)
            {
                result.Skipped.Add(new SkippedItem(SymbolKind.AppleDsym, name, SkipReason.UnrecognizedExplicitFile));
            }
            return;
        }

        var ext = Path.GetExtension(name);
        if ((ext.Equals(".dll", StringComparison.OrdinalIgnoreCase) || ext.Equals(".exe", StringComparison.OrdinalIgnoreCase)) && Wants(SymbolKind.ManagedPdb))
        {
            AddManaged(path, root, result, seen, intermediate);
        }
        else if (name.Equals("mapping.txt", StringComparison.OrdinalIgnoreCase) && Wants(SymbolKind.AndroidMapping))
        {
            AddMapping(path, root, result, seen);
        }
        else if (ext.Equals(".so", StringComparison.OrdinalIgnoreCase) && Wants(SymbolKind.NativeSymbols))
        {
            AddNative(path, root, result, seen);
        }
        else if (explicitFile)
        {
            result.Skipped.Add(new SkippedItem(SymbolKind.ManagedPdb, name, SkipReason.UnrecognizedExplicitFile));
        }
    }

    private static bool Contained(string root, string path, SymbolKind kind, DiscoveryResult result)
    {
        if (FileWalker.IsInside(FileWalker.ResolveReal(root), FileWalker.ResolveReal(path)))
        {
            return true;
        }
        result.Skipped.Add(new SkippedItem(kind, Path.GetFileName(path), SkipReason.OutsideRoot));
        return false;
    }

    private static void AddManaged(string dll, string root, DiscoveryResult result, HashSet<string> seen, bool intermediate)
    {
        if (!Contained(root, dll, SymbolKind.ManagedPdb, result))
        {
            return;
        }
        // The sibling PDB is checked against the root BEFORE it is opened, not only once it matched.
        var pair = ManagedPdbReader.Pair(dll, pdb => FileWalker.IsInside(FileWalker.ResolveReal(root), FileWalker.ResolveReal(pdb)));
        var name = Path.GetFileName(dll);
        switch (pair.Pairing)
        {
            case PdbPairing.NotManaged:
                return; // a native dll: not ours to report
            case PdbPairing.Match:
                if (!Contained(root, pair.PdbPath!, SymbolKind.ManagedPdb, result) || !seen.Add(FileWalker.ResolveReal(pair.PdbPath!) ?? FileWalker.Canonical(pair.PdbPath!)))
                {
                    return;
                }
                var notes = new List<string>();
                if (intermediate)
                {
                    notes.Add("found under an obj/ directory: the loaded copy may be a later one (workbook 16.7)");
                }
                result.Included.Add(new SymbolCandidate(SymbolKind.ManagedPdb, FileWalker.Canonical(pair.PdbPath!),
                    Path.GetFileName(pair.PdbPath!), FileWalker.RealLength(pair.PdbPath!), pair.DebugId, false, notes));
                return;
            case PdbPairing.OutsideRoot: result.Skipped.Add(new SkippedItem(SymbolKind.ManagedPdb, Path.GetFileName(pair.PdbPath!), SkipReason.OutsideRoot)); return;
            case PdbPairing.Stale: result.Skipped.Add(new SkippedItem(SymbolKind.ManagedPdb, name, SkipReason.StalePdb)); return;
            case PdbPairing.NonPortablePdb: result.Skipped.Add(new SkippedItem(SymbolKind.ManagedPdb, name, SkipReason.NonPortablePdb)); return;
            case PdbPairing.EmbeddedPdb: result.Skipped.Add(new SkippedItem(SymbolKind.ManagedPdb, name, SkipReason.EmbeddedPdb)); return;
            case PdbPairing.NoPdbFile: result.Skipped.Add(new SkippedItem(SymbolKind.ManagedPdb, name, SkipReason.NoPdbFile)); return;
            case PdbPairing.NoDebugDirectory: result.Skipped.Add(new SkippedItem(SymbolKind.ManagedPdb, name, SkipReason.NoDebugDirectory)); return;
            default: result.Skipped.Add(new SkippedItem(SymbolKind.ManagedPdb, name, SkipReason.UnreadableFile)); return;
        }
    }

    private static void AddMapping(string path, string root, DiscoveryResult result, HashSet<string> seen)
    {
        if (!Contained(root, path, SymbolKind.AndroidMapping, result))
        {
            return;
        }
        var info = MappingReader.Read(path);
        if (!info.LooksLikeMapping)
        {
            result.Skipped.Add(new SkippedItem(SymbolKind.AndroidMapping, Path.GetFileName(path), SkipReason.NotAMappingFile));
            return;
        }
        if (seen.Add(FileWalker.ResolveReal(path) ?? FileWalker.Canonical(path)))
        {
            result.Included.Add(new SymbolCandidate(SymbolKind.AndroidMapping, FileWalker.Canonical(path), Path.GetFileName(path),
                FileWalker.RealLength(path), info.MapId, false, Array.Empty<string>()));
        }
    }

    private static void AddNative(string path, string root, DiscoveryResult result, HashSet<string> seen)
    {
        if (!Contained(root, path, SymbolKind.NativeSymbols, result))
        {
            return;
        }
        var elf = ElfReader.Read(path);
        var name = Path.GetFileName(path);
        if (!elf.IsElf || !elf.Supported)
        {
            result.Skipped.Add(new SkippedItem(SymbolKind.NativeSymbols, name, SkipReason.NotAnElfFile));
            return;
        }
        if (!elf.HasSymbolTable && !elf.HasDebugInfo)
        {
            // Workbook 16.6: a symbol table does not recover a pre-stripped library. Never claim those frames.
            result.Skipped.Add(new SkippedItem(SymbolKind.NativeSymbols, name, SkipReason.PreStrippedNative));
            return;
        }
        if (seen.Add(FileWalker.ResolveReal(path) ?? FileWalker.Canonical(path)))
        {
            result.Included.Add(new SymbolCandidate(SymbolKind.NativeSymbols, FileWalker.Canonical(path), name,
                FileWalker.RealLength(path), elf.BuildId, false, Array.Empty<string>()));
        }
    }

    private static void AddDsym(string dir, string root, DiscoveryResult result, HashSet<string> seen, FileWalker.EntryBudget budget)
    {
        var name = Path.GetFileName(dir);
        if (!FileWalker.IsInside(FileWalker.ResolveReal(root), FileWalker.ResolveReal(dir)) || new DirectoryInfo(dir).LinkTarget != null)
        {
            result.Skipped.Add(new SkippedItem(SymbolKind.AppleDsym, name, SkipReason.OutsideRoot));
            return;
        }
        var contents = Path.Combine(dir, "Contents");
        var resources = Path.Combine(contents, "Resources");
        var dwarf = Path.Combine(resources, "DWARF");
        var realDir = FileWalker.ResolveReal(dir);
        foreach (var part in new[] { contents, resources, dwarf })
        {
            if (Directory.Exists(part) && (new DirectoryInfo(part).LinkTarget != null || !FileWalker.IsInside(realDir, FileWalker.ResolveReal(part))))
            {
                result.Skipped.Add(new SkippedItem(SymbolKind.AppleDsym, name, SkipReason.OutsideRoot));
                return;
            }
        }
        if (!Directory.Exists(dwarf))
        {
            result.Skipped.Add(new SkippedItem(SymbolKind.AppleDsym, name, SkipReason.DsymWithoutDwarf));
            return;
        }
        long size = 0;
        var ids = new List<string>();
        try
        {
            // Every DWARF entry is charged to the root's cap BEFORE it is collected, so a huge bundle is neither listed
            // in full nor published half measured: it truncates the root like any other over-cap directory.
            var files = new List<FileInfo>();
            foreach (var entry in new DirectoryInfo(dwarf).EnumerateFileSystemInfos())
            {
                if (!budget.TryTake())
                {
                    result.Truncated = true;
                    // Named, so an explicitly given bundle that is dropped is a file problem for the run.
                    result.Skipped.Add(new SkippedItem(SymbolKind.AppleDsym, name, SkipReason.TooMany));
                    return;
                }
                if (entry is FileInfo file)
                {
                    files.Add(file);
                }
            }
            files.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            foreach (var file in files)
            {
                if (file.LinkTarget != null)
                {
                    continue;
                }
                size += file.Length;
                ids.AddRange(MachOReader.ReadUuids(file.FullName));
            }
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            // One bundle that cannot be listed or measured is that bundle's problem, not the whole scan's.
            result.Skipped.Add(new SkippedItem(SymbolKind.AppleDsym, name, SkipReason.UnreadableFile));
            return;
        }
        if (size == 0)
        {
            result.Skipped.Add(new SkippedItem(SymbolKind.AppleDsym, name, SkipReason.DsymWithoutDwarf));
            return;
        }
        if (seen.Add(FileWalker.Canonical(dir)))
        {
            result.Included.Add(new SymbolCandidate(SymbolKind.AppleDsym, FileWalker.Canonical(dir), name, size,
                ids.Count == 0 ? null : string.Join(",", ids), true, Array.Empty<string>()));
        }
    }

    private static void ApplyLimits(DiscoveryResult result, DiscoveryOptions options)
    {
        var kept = new List<SymbolCandidate>();
        foreach (var c in result.Included.OrderBy(c => c.Path, StringComparer.Ordinal))
        {
            if (c.Size > options.MaxFileBytes)
            {
                result.Skipped.Add(new SkippedItem(c.Kind, c.Name, SkipReason.TooLarge));
            }
            else if (kept.Count >= options.MaxFiles)
            {
                result.Skipped.Add(new SkippedItem(c.Kind, c.Name, SkipReason.TooMany));
            }
            else
            {
                kept.Add(c);
            }
        }
        result.Included.Clear();
        result.Included.AddRange(kept);
    }
}
