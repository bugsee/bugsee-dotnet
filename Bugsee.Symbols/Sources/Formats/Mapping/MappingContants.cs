using System;

namespace BugseePlugin.Symbols.Formats.Mapping
{
    internal class MappingContants
    {
        internal MappingContants()
        {
        }

        public static readonly byte[] MappingHeaderSignature = { 0x42, 0x4d, 0x46, 0x48 };
    }
}
