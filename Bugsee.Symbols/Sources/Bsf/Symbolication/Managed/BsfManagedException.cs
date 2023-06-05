using System;
using System.Runtime.Serialization;

namespace BugseePlugin.Symbols.Bsf.Symbolication.Managed
{
    [DataContract]
    internal sealed class BsfManagedException
    {
        [DataMember(Name = "name", IsRequired = true)]
        public string Name { get; set; }
        [DataMember(Name = "reason", IsRequired = true)]
        public string Reason { get; set; }
        [DataMember(Name = "frames", IsRequired = true)]
        public BsfManagedStackFrame[] Frames { get; set; }
    }
}
