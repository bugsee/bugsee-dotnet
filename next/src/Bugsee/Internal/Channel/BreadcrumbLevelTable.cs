using System;
using System.Collections.Generic;

namespace BugseePlugin.Internal.Channel
{
    /// <summary>
    /// Breadcrumb level mapping by NAME (workbook 5.3.5). The two SDKs number their levels in opposite
    /// directions, so a number is never passed from one platform's table to the other's.
    ///
    /// IMPORTANT: the numbers in this file are TEST-FIXTURE values taken from the workbook and the two sync
    /// reports (Android <c>Breadcrumb.Level</c> 1..5, iOS <c>BugseeLogLevel</c> Error=1..Verbose=5). They have
    /// NOT been extracted from the SDKs by a build step. A later task replaces <see cref="AndroidValues"/>,
    /// <see cref="IosValues"/> and <see cref="IosVerbose"/> with generated values; this file is the single
    /// place that holds them, and the tests assert the two tables stay consistent with the names.
    /// </summary>
    internal static class BreadcrumbLevelTable
    {
        public const string Debug = "debug";
        public const string Info = "info";
        public const string Warning = "warning";
        public const string Error = "error";
        public const string Fatal = "fatal";

        /// <summary>The managed names, i.e. the shared lowercase wire names.</summary>
        public static readonly IReadOnlyList<string> ManagedNames = new[] { Debug, Info, Warning, Error, Fatal };

        // ---- fixture values: the ONE place ----

        /// <summary>Android 7.7.0 <c>Breadcrumb.Level</c>. Every managed name has a rung.</summary>
        public static readonly IReadOnlyDictionary<string, int> AndroidValues = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            { Debug, 1 }, { Info, 2 }, { Warning, 3 }, { Error, 4 }, { Fatal, 5 },
        };

        /// <summary>iOS 7.2.0 <c>BugseeLogLevel</c>. There is no fatal rung: fatal is stored as error.</summary>
        public static readonly IReadOnlyDictionary<string, int> IosValues = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            { Debug, 4 }, { Info, 3 }, { Warning, 2 }, { Error, 1 }, { Fatal, 1 },
        };

        /// <summary>iOS <c>BugseeLogLevelVerbose</c>. Not a managed name; a stored verbose reads back as debug.</summary>
        public const int IosVerbose = 5;

        // ---- mapping ----

        public static IReadOnlyDictionary<string, int> ValuesFor(ChannelPlatform platform)
            => platform == ChannelPlatform.Android ? AndroidValues : IosValues;

        /// <summary>
        /// Managed name to the platform's number. Unknown names (including null, empty and any name not
        /// in <see cref="ManagedNames"/>, such as "verbose") are rejected BEFORE anything crosses.
        /// The comparison ignores case; the result does not depend on the culture.
        /// </summary>
        public static bool TryToNative(ChannelPlatform platform, string? name, out int native)
        {
            native = 0;
            if (name == null) return false;
            var table = ValuesFor(platform);
            foreach (var managed in ManagedNames)
            {
                if (string.Equals(managed, name, StringComparison.OrdinalIgnoreCase))
                {
                    native = table[managed];
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The platform's number back to a managed name. iOS 4 and verbose both read back as debug; iOS 1 reads
        /// back as error (a stored fatal comes back as error). Unknown numbers return false.
        /// </summary>
        public static bool TryFromNative(ChannelPlatform platform, int native, out string name)
        {
            name = string.Empty;
            if (platform == ChannelPlatform.Ios && native == IosVerbose)
            {
                name = Debug;
                return true;
            }
            // Prefer the non-fatal name when two names share a number (iOS error/fatal).
            for (var i = 0; i < ManagedNames.Count; i++)
            {
                var managed = ManagedNames[i];
                if (ValuesFor(platform)[managed] == native)
                {
                    name = managed;
                    return true;
                }
            }
            return false;
        }
    }
}
