using System;


namespace BugseePlugin.Symbols.Formats.Bsf
{
    internal sealed class BsfConstants
    {
        public static readonly byte[] BsfHeaderSignature = { 0x42, 0x53, 0x46, 0x48 };
        public const int BsfHeaderSize = 14;

        // It does not include prefixes sizes of Id and Name
        public const int BsfFixedModuleHeaderSize = 30;
    }
}
