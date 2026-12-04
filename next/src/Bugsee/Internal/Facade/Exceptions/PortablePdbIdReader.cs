using System;
using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using System.Reflection.PortableExecutable;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>
    /// Reads the portable PDB id of a module, the key a symbol server and the Bugsee symbolication use: the CodeView
    /// GUID in "N" form followed by the debug directory stamp as 8 hex digits (40 hex characters). Needs the module file on
    /// disk; a bundled mobile assembly has none, and the answer is then null (the MVID still identifies the module).
    /// Never throws.
    /// </summary>
    internal static class PortablePdbIdReader
    {
        private static readonly ConcurrentDictionary<Guid, string?> Cache = new ConcurrentDictionary<Guid, string?>();

        public static string? ForModule(Module module)
        {
            try
            {
                var mvid = module.ModuleVersionId;
                if (Cache.TryGetValue(mvid, out var cached))
                {
                    return cached;
                }
#pragma warning disable IL3000 // A bundled (single-file) assembly has no location: the empty string is handled as "no id".
                var path = module.Assembly.Location;
#pragma warning restore IL3000
                var id = string.IsNullOrEmpty(path) ? null : ReadFile(path);
                Cache[mvid] = id;
                return id;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public static string? ReadFile(string path)
        {
            try
            {
                if (!File.Exists(path))
                {
                    return null;
                }
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new PEReader(stream);
                foreach (var entry in reader.ReadDebugDirectory())
                {
                    if (entry.Type == DebugDirectoryEntryType.CodeView)
                    {
                        var codeView = reader.ReadCodeViewDebugDirectoryData(entry);
                        return codeView.Guid.ToString("N") + entry.Stamp.ToString("x8");
                    }
                }
                return null;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
