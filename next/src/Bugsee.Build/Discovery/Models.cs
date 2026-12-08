using System;
using System.Collections.Generic;

namespace Bugsee.Build.Discovery;

internal enum SymbolKind
{
    ManagedPdb,
    AppleDsym,
    AndroidMapping,
    NativeSymbols,
}

internal enum SkipReason
{
    /// <summary>The PDB next to an assembly does not carry the assembly's debug id: a stale file (workbook 16.7, 16.18).</summary>
    StalePdb,
    /// <summary>A Windows (non-portable) PDB. Not handled; see the open questions.</summary>
    NonPortablePdb,
    /// <summary>The symbols are embedded in the assembly: there is no separate file to upload.</summary>
    EmbeddedPdb,
    NoPdbFile,
    NoDebugDirectory,
    /// <summary>A native library with no symbol table and no debug info. A symbol table cannot recover it (16.6).</summary>
    PreStrippedNative,
    DsymWithoutDwarf,
    NotAMappingFile,
    NotAnElfFile,
    UnreadableFile,
    /// <summary>Resolves outside the root the user named (symlink or traversal).</summary>
    OutsideRoot,
    TooLarge,
    /// <summary>Over the per-run file count, or a dSYM whose DWARF entries exceed the per-root entry cap.</summary>
    TooMany,
    UnrecognizedExplicitFile,
    MissingExplicitFile,
}

/// <summary>One thing that can be uploaded. <see cref="Path"/> is a file, or a directory for a dSYM bundle.</summary>
internal sealed record SymbolCandidate(
    SymbolKind Kind,
    string Path,
    string Name,
    long Size,
    string? DebugId,
    bool IsDirectory,
    IReadOnlyList<string> Notes);

internal sealed record SkippedItem(SymbolKind Kind, string Name, SkipReason Reason)
{
    /// <summary>True when the skipped item was named by the user with an explicit file argument.</summary>
    public bool Explicit { get; init; }
}

internal sealed class DiscoveryResult
{
    public List<SymbolCandidate> Included { get; } = new();
    public List<SkippedItem> Skipped { get; } = new();
    public List<string> Warnings { get; } = new();
    /// <summary>The run hit the entry cap while walking a root.</summary>
    public bool Truncated { get; set; }
}

internal sealed record DiscoveryOptions(
    IReadOnlyList<string> Roots,
    IReadOnlyList<string> ExplicitFiles,
    IReadOnlySet<SymbolKind> Kinds,
    long MaxFileBytes = DiscoveryOptions.DefaultMaxFileBytes,
    int MaxFiles = 200,
    int MaxDepth = 8,
    int MaxEntriesPerRoot = 50_000)
{
    /// <summary>A local safety cap, NOT a server limit (the workbook states none; open question).</summary>
    public const long DefaultMaxFileBytes = 512L * 1024 * 1024;
}
