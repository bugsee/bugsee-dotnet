using System;
using System.Collections.Generic;

namespace BugseePlugin.Symbols.Formats.Mapping
{
    internal sealed class MappingType
    {
        internal MappingType()
        {
            Methods = new List<MappingMethod>();
        }

        public string Name { get; set; }
        public List<MappingMethod> Methods { get; private set; }
    }
}
