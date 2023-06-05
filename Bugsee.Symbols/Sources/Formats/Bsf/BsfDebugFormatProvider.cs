using System;
using BugseePlugin.Symbols.SymbolsCollection;
using BugseePlugin.Symbols.Formats.Parsers;

namespace BugseePlugin.Symbols.Formats.Bsf
{
    internal class BsfDebugFormatProvider : IDebugSymbolsFormatProvider
    {
        public BsfDebugFormatProvider()
        {
        }

        public string DebugSymbolsFormat => "bsf";

        public IDebugSymbolsFormatParser CreateParser(SymbolEntry entry)
        {
            return new BsfParser(entry);
        }

        public IDebugSymbolsFormatWriter CreateWriter()
        {
            return new IO.BsfWriter();
        }
    }
}
