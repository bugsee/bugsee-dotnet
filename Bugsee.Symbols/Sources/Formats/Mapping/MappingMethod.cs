using System;
using System.Collections.Generic;

namespace BugseePlugin.Symbols.Formats.Mapping
{
    internal sealed class MappingMethod : IComparable<MappingMethod>
    {
        internal MappingMethod()
        {
            ManagedSequencePoints = new List<MappingSequencePoint>();
            NativeSequencePoints = new List<MappingSequencePointNativeMap>();
            Signatures = new List<string>();
        }

        public List<string> Signatures { get; private set; }
        public List<MappingSequencePoint> ManagedSequencePoints { get; private set; }
        public List<MappingSequencePointNativeMap> NativeSequencePoints { get; private set; }

        public int CompareTo(MappingMethod other)
        {
            if (this.Signatures.Count > 0 && other.Signatures.Count > 0)
            {
                return String.Compare(this.Signatures[0], other.Signatures[0]);
            }

            return this.Signatures.Count - other.Signatures.Count;
        }
    }
}
