using System;
using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Lifecycle
{
    /// <summary>
    /// Builds the native option map. A value whose native lookup throws (e.g. a class not found) or yields nothing drops only that
    /// option, never the launch. Nothing of the exception is kept: it may carry option values.
    /// </summary>
    internal static class AndroidOptionMap
    {
        public static Dictionary<string, T> Build<T>(IReadOnlyList<AndroidNativeOption> options, Func<AndroidNativeOption, T?> convert) where T : class
        {
            var map = new Dictionary<string, T>(options.Count);
            foreach (var option in options)
            {
                T? value;
                try { value = convert(option); }
                catch (Exception) { continue; }
                if (value != null) map[option.Key] = value;
            }
            return map;
        }
    }
}
