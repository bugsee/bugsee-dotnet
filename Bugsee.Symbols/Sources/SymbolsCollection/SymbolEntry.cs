using System;
using System.Collections.Generic;

namespace BugseePlugin.Symbols.SymbolsCollection
{
    /// <summary>
    /// Describes the single symbol entry with binding to the target
    /// assembly and its information
    /// </summary>
    internal sealed class SymbolEntry
    {
        /// <summary>
        /// Full path to the assembly this symbol entry is bound to
        /// </summary>
        /// <value>The assembly path.</value>
        public string AssemblyPath { get; set; }

        /// <summary>
        /// Date and time the assembly was changed
        /// </summary>
        /// <value>The last update.</value>
        public DateTime LastUpdate { get; set; }

        /// <summary>
        /// Full path to the final symbol file (mostly, this is full
        /// path to the BSF)
        /// </summary>
        /// <value>The full path.</value>
        public string FullPath { get; set; }

        /// <summary>
        /// Unique identifier for the referenced assembly (Module
        /// Version IDentifier)
        /// </summary>
        /// <value>The mvid.</value>
        public string Mvid { get; set; }

        /// <summary>
        /// Gets or sets the aot identifier.
        /// </summary>
        /// <value>The aot identifier.</value>
        public string AotId { get; set; }

        /// <summary>
        /// Gets or sets the Ahead-of-Time identifier for the primary
        /// assembly.
        /// </summary>
        public string EntryAssemblyAotId { get; set; }

        /// <summary>
        /// Name of the symbol entry. In mose cases this corresponds
        /// to the actual file name of the assembly.
        /// </summary>
        /// <value>The name.</value>
        public string Name { get; set; }

        /// <summary>
        /// Assembly version
        /// </summary>
        /// <value>The version.</value>
        public string Version { get; set; }

        /// <summary>
        /// Assembly build
        /// </summary>
        /// <value>The build.</value>
        public string Build { get; set; }

        /// <summary>
        /// Gets or sets the debug symbols path.
        /// </summary>
        /// <value>The debug symbols path.</value>
        public string DebugSymbolsPath { get; set; }

        /// <summary>
        /// Gets or sets the debug symbol format
        /// </summary>
        public string DebugSymbolFormat { get; set; }

        /// <summary>
        /// Gets or sets the msym path.
        /// </summary>
        /// <value>The msym path.</value>
        public string MsymPath { get; set; }

        /// <summary>
        /// Gets unique identifier for this symbol entry
        /// </summary>
        /// <returns>The UUID.</returns>
        public string GetUUID()
        {
            return $"{Mvid ?? ""}{AotId ?? ""}";
        }

        public string[] GetUUIDs()
        {
            var uuids = new List<string>
            {
                GetUUID()
            };

            if (!string.IsNullOrEmpty(EntryAssemblyAotId) && (AotId != EntryAssemblyAotId))
            {
                uuids.Add($"{Mvid}{EntryAssemblyAotId}");
            }

            return uuids.ToArray();
        }


        public override string ToString()
        {
            return string.Format("[SymbolEntry: AssemblyPath={0}, LastUpdate={1}, FullPath={2}, Mvid={3}, Name={4}, Version={5}, Build={6}]", AssemblyPath, LastUpdate, FullPath, Mvid, Name, Version, Build);
        }
    }
}
