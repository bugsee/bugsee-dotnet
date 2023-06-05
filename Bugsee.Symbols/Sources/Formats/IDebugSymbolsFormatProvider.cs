using System;

namespace BugseePlugin.Symbols.Formats
{
    internal interface IDebugSymbolsFormatProvider
    {
        IDebugSymbolsFormatParser CreateParser(SymbolsCollection.SymbolEntry entry);
        IDebugSymbolsFormatWriter CreateWriter();
        string DebugSymbolsFormat { get; }
    }
}
