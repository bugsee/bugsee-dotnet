using System;
using System.Collections.Generic;

namespace BugseePlugin.Symbols.Formats.Bsf
{
    internal sealed class BsfModule
    {
        public BsfModule()
        {
            Files = new List<string>() { "<unknown>" };
            Methods = new List<BsfMethod>();
            SequencePoints = new List<BsfSequencePoint>();
        }

        public BsfModuleTargetType Target { get; set; }
        public BsfModuleArchitecture Architecture { get; set; }

        public string Id { get; set; }
        public string Name { get; set; }

        public List<string> Files { get; private set; }
        public List<BsfMethod> Methods { get; private set; }
        public List<BsfSequencePoint> SequencePoints { get; private set; }
    }
}
