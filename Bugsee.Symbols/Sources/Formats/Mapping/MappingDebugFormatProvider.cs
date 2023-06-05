using System;
using BugseePlugin.Symbols.SymbolsCollection;
using BugseePlugin.Symbols.Formats.Parsers;

namespace BugseePlugin.Symbols.Formats.Mapping
{
    internal sealed class MappingDebugFormatProvider : IDebugSymbolsFormatProvider
    {
        public MappingDebugFormatProvider()
        {
        }

        public string DebugSymbolsFormat => "bmf";

        public IDebugSymbolsFormatParser CreateParser(SymbolEntry entry)
        {
            return new MappingParser(entry);
        }

        public IDebugSymbolsFormatWriter CreateWriter()
        {
            return new IO.MappingWriter(IO.MappingWriter.MappingOutputMode.Binary);
        }
    }
}
