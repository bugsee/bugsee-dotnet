using System;
using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Feedback
{
    /// <summary>Copies the message list a native callback hands over. It runs inside a JNI callback, so it never throws.</summary>
    internal static class NativeMessages
    {
        public static string[] CopyOrEmpty(IList<string>? messages)
        {
            if (messages == null) return Array.Empty<string>();
            try
            {
                var copy = new string[messages.Count];
                messages.CopyTo(copy, 0);
                return copy;
            }
            catch (Exception)
            {
                return Array.Empty<string>();
            }
        }
    }
}
