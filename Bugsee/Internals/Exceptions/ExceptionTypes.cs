using System;

namespace BugseePlugin.Internals.Exceptions
{
    [Serializable]
    internal sealed class BugseeStackFrameData
    {
        public string? member = null;
        public string? member_class = null;
        public string? member_type = null;
        public string? source = null;
        public int line = 0;
    }

    [Serializable]
    internal sealed class BugseeStackFrame
    {
        public BugseeStackFrameData? data = null;
        public string trace = "";       // this is the signature which matches the one in BMF
        public string? trace_alt;        // this is the human readable signature
        public bool user = false;
        public bool hidden = false;
        public string mvid = "";
        public string? aotid;
        public int method_token = 0;
        public int il_offset = -1;
        public int native_offset = -1;
        public long? image_address = 0;
        public long? native_ip = 0;
        public string? module;
        public ulong? addr;
    }

    [Serializable]
    internal sealed class BugseeException
    {
        public string name = "";
        public string reason = "";
        public string signature = "";
        public BugseeStackFrame[]? frames = null;
        public BugseeStackFrame[]? frames_alt = null;
        public BugseeException? inner = null;
        public BugseeException[]? inners = null;
        public string? mvid;
        public string? user_info;
        public string? original_stack_trace;
    }
}

