using System;
namespace BugseePlugin.Symbols.Formats
{
    internal interface IDebugSymbolsFormatParser
    {
        IDebugSymbolsFormatEntry ParseSymbols();
    }
}
