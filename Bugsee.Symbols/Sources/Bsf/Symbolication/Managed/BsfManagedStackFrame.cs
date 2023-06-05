using System;
using System.Runtime.Serialization;

namespace BugseePlugin.Symbols.Bsf.Symbolication.Managed
{
    [DataContract]
    internal sealed class BsfManagedStackFrame
    {
        [DataMember(Name = "hidden")]
        public bool IsHidden { get; set; }
        [DataMember(Name = "user")]
        public bool IsUser { get; set; }
        [DataMember(Name = "native_offset")]
        public int NativeOffset { get; set; }
        [DataMember(Name = "il_ofset")]
        public int ILOffset { get; set; }
        [DataMember(Name = "method_token")]
        public int MethodToken { get; set; }
        [DataMember(Name = "mvid")]
        public string ModuleVersionId { get; set; }
        [DataMember(Name = "trace")]
        public string Trace { get; set; }
    }
}
