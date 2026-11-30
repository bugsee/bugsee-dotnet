using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Data
{
    /// <summary>Deep, validated copy of an app-supplied payload (events, breadcrumb data). STUB (red commit).</summary>
    internal static class PayloadCopier
    {
        public const int MaxDepth = 16;

        public const int MaxNodes = 10000;

        public static bool TryCopy(IEnumerable<KeyValuePair<string, object?>>? source, out IReadOnlyDictionary<string, object?>? copy)
        {
            copy = null;
            return false;
        }
    }
}
