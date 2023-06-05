using System;

namespace BugseePlugin.Symbols.Formats.Mapping
{
    internal sealed class MappingSequencePoint
    {
        internal MappingSequencePoint() { }

        public int Offset { get; set; }
        public int LineNumber { get; set; }
        public int FileIndex { get; set; }
    }
}
