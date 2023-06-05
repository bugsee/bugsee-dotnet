using System;

namespace BugseePlugin.Symbols.Formats.Mapping
{
    public class MappingSequencePointNativeMap
    {
        internal MappingSequencePointNativeMap(int ilOffset, int nativeOffset)
        {
            ILOffset = ilOffset;
            NativeOffset = nativeOffset;
        }

        public int ILOffset { get; private set; }
        public int NativeOffset { get; private set; }
    }
}
