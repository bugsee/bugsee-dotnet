using System;
using System.Collections.Generic;

namespace BugseePlugin.Symbols.Formats.Mapping
{
    internal sealed class Mapping : IDebugSymbolsFormatEntry
    {
        internal Mapping()
        {
            Files = new List<string>();
            Methods = new SortedList<string, MappingMethod>();
        }

        public int Version { get; set; }

        public string ModuleId { get; set; }
        public string ModuleArch { get; set; }
        public string ModuleName { get; set; }
        public string ModuleVersion { get; set; }
        public IEnumerable<string> ModuleSignatures { get; set; }

        public List<string> Files { get; private set; }
        public SortedList<string, MappingMethod> Methods { get; private set; }
    }
}
