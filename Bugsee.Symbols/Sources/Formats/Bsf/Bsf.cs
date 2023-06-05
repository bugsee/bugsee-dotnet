using System;
using System.Collections.Generic;

namespace BugseePlugin.Symbols.Formats.Bsf
{
    internal sealed class Bsf : IDebugSymbolsFormatEntry
    {
        public Bsf()
        {
            Modules = new List<BsfModule>();
        }

        public byte Version { get; set; }
        public BsfPlatformType PlatformType { get; set; }

        public List<BsfModule> Modules { get; private set; }
    }
}
