using System;
namespace BugseePlugin.Internals.Net
{
    [Flags]
    internal enum HttpHeaderKind
    {
        None = 0,
        Request = 1,
        Response = 1 << 1,
        Content = 1 << 2
    }
}
