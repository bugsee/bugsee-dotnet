using System;

namespace BugseePlugin.Symbols.Formats
{
    internal interface IDebugSymbolsFormatWriter
    {
        void Write(string fileName, IDebugSymbolsFormatEntry debugData);
    }
}
