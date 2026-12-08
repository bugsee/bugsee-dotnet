using System;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Bugsee.Build.Discovery;

internal enum PdbPairing
{
    Match,
    Stale,
    NonPortablePdb,
    EmbeddedPdb,
    NoPdbFile,
    NoDebugDirectory,
    NotManaged,
    Unreadable,
    /// <summary>The sibling PDB resolves outside the root; it was not opened.</summary>
    OutsideRoot,
}

internal sealed record PdbPair(PdbPairing Pairing, string? PdbPath, string? DebugId);

/// <summary>
/// Pairs a managed assembly with its portable PDB and proves they belong together: the CodeView entry in the
/// assembly's debug directory carries the PDB id, and the PDB's own header carries the same id. A PDB left over from
/// an earlier build fails this (workbook 16.7/16.8/16.18: the id on the file you upload must equal the id the
/// program loaded). That equality is the LOCAL half only: it proves the pair is consistent, not that the runtime
/// loaded THIS assembly (trimming or an assembly store can replace it) and not that the dashboard symbolicates.
/// </summary>
internal static class ManagedPdbReader
{
    /// <param name="mayOpen">Asked before the sibling PDB is opened (the containment check); false means it is never read.</param>
    public static PdbPair Pair(string assemblyPath, Func<string, bool>? mayOpen = null)
    {
        try
        {
            using var stream = new FileStream(assemblyPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var pe = new PEReader(stream);
            if (!pe.HasMetadata)
            {
                return new PdbPair(PdbPairing.NotManaged, null, null);
            }

            var entries = pe.ReadDebugDirectory();
            var codeView = entries.Where(e => e.Type == DebugDirectoryEntryType.CodeView).ToArray();
            var hasEmbedded = entries.Any(e => e.Type == DebugDirectoryEntryType.EmbeddedPortablePdb);
            if (codeView.Length == 0)
            {
                return new PdbPair(hasEmbedded ? PdbPairing.EmbeddedPdb : PdbPairing.NoDebugDirectory, null, null);
            }

            var entry = codeView[0];
            var data = pe.ReadCodeViewDebugDirectoryData(entry);
            var sibling = Path.ChangeExtension(assemblyPath, ".pdb");
            if (!File.Exists(sibling))
            {
                return new PdbPair(hasEmbedded ? PdbPairing.EmbeddedPdb : PdbPairing.NoPdbFile, null, null);
            }
            if (mayOpen != null && !mayOpen(sibling))
            {
                return new PdbPair(PdbPairing.OutsideRoot, sibling, null);
            }
            if (!entry.IsPortableCodeView)
            {
                return new PdbPair(PdbPairing.NonPortablePdb, sibling, null);
            }

            using var pdbStream = new FileStream(sibling, FileMode.Open, FileAccess.Read, FileShare.Read);
            Span<byte> magic = stackalloc byte[4];
            if (pdbStream.Read(magic) != 4 || magic[0] != (byte)'B' || magic[1] != (byte)'S' || magic[2] != (byte)'J' || magic[3] != (byte)'B')
            {
                return new PdbPair(PdbPairing.NonPortablePdb, sibling, null);
            }
            pdbStream.Position = 0;
            using var provider = MetadataReaderProvider.FromPortablePdbStream(pdbStream, MetadataStreamOptions.LeaveOpen);
            var reader = provider.GetMetadataReader();
            if (reader.DebugMetadataHeader == null)
            {
                return new PdbPair(PdbPairing.Unreadable, sibling, null);
            }
            var id = reader.DebugMetadataHeader.Id.ToArray();
            if (id.Length != 20)
            {
                return new PdbPair(PdbPairing.Unreadable, sibling, null);
            }

            var pdbGuid = new Guid(id.AsSpan(0, 16));
            var pdbStamp = BitConverter.ToUInt32(id, 16);
            // Both halves of the 20 byte id: the GUID and the stamp (the PE debug entry stores the stamp as its time field).
            var same = pdbGuid == data.Guid && pdbStamp == entry.Stamp;
            return same
                ? new PdbPair(PdbPairing.Match, sibling, pdbGuid.ToString("D"))
                : new PdbPair(PdbPairing.Stale, sibling, null);
        }
        catch (Exception e) when (e is IOException || e is BadImageFormatException || e is UnauthorizedAccessException || e is InvalidOperationException || e is ArgumentException)
        {
            return new PdbPair(PdbPairing.Unreadable, null, null);
        }
    }
}
