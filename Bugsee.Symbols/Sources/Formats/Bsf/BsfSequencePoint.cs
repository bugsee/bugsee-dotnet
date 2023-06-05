using System;


namespace BugseePlugin.Symbols.Formats.Bsf
{
    internal sealed class BsfSequencePoint : IComparable<BsfSequencePoint>
    {
        public int Offset { get; set; }
        public int LineNumber { get; set; }
        public int FileIndex { get; set; }
        public int MethodToken { get; set; }

        public int CompareTo(BsfSequencePoint other)
        {
            if (this.MethodToken != other.MethodToken)
            {
                return this.MethodToken - other.MethodToken;
            }

            return Offset - other.Offset;
        }
    }
}
