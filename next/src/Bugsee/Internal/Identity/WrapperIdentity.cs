using System;
using System.Collections.Generic;

namespace Bugsee.Internal.Identity
{
    /// <summary>
    /// The identity the wrapper tells the SDK (workbook Part 3): type, version, build, context.
    /// Immutable; a refinement is a NEW value that replaces the old one (2.4.2), and the native
    /// side builds a new wrapper object (and therefore receives a new channel) for it.
    /// </summary>
    internal sealed class WrapperIdentity
    {
        /// <summary>
        /// The one place the wrapper type is spelled in managed code. "DOTNET" is the WORKING value:
        /// the backend-agreed string is an open question. iOS .NET crash handling keys off
        /// <c>wrapper_info.type</c> being exactly "DOTNET" or "XAMARIN" (iOS sync report 3.2).
        /// The native copies must be checked against this with <see cref="IsSameTypeSpelling"/> (2.4.3).
        /// </summary>
        public const string TypeString = "DOTNET";

        /// <summary>What a missing fact is reported as (3.3). Never an empty string.</summary>
        public const string Unknown = "unknown";

        private WrapperIdentity(string version, string build, IReadOnlyDictionary<string, string> context)
        {
            Version = version;
            Build = build;
            Context = context;
        }

        public string Type => TypeString;
        public string Version { get; }
        public string Build { get; }

        /// <summary>String to string only (3.2). Never null; may be empty.</summary>
        public IReadOnlyDictionary<string, string> Context { get; }

        /// <summary>
        /// What can be known before the managed runtime is up (2.4.1): type and version.
        /// </summary>
        public static WrapperIdentity Bootstrap(string? version)
            => Create(version, null, null);

        /// <summary>
        /// Builds an identity. Missing or blank version/build become <see cref="Unknown"/> (3.3).
        /// Context values that are not strings are DROPPED, never stringified (3.2, and 3.4: Android
        /// would stringify them through the launch option, so dropping them here makes both routes agree).
        /// Entries with a null or empty key are dropped too.
        /// </summary>
        public static WrapperIdentity Create(
            string? version,
            string? build,
            IEnumerable<KeyValuePair<string, object?>>? context)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            if (context != null)
            {
                foreach (var pair in context)
                {
                    if (string.IsNullOrEmpty(pair.Key)) continue;
                    if (pair.Value is string value) map[pair.Key] = value;
                }
            }
            return new WrapperIdentity(OrUnknown(version), OrUnknown(build), map);
        }

        /// <summary>A refinement keeps the type constant and replaces everything else.</summary>
        public WrapperIdentity Refine(string? version, string? build, IEnumerable<KeyValuePair<string, object?>>? context)
            => Create(version, build, context);

        /// <summary>
        /// Test hook (2.4.3): does a native copy of the type string spell it exactly like the managed
        /// one? Ordinal, no trimming, no case folding: two spellings register two different wrappers.
        /// </summary>
        public static bool IsSameTypeSpelling(string? nativeCopy)
            => string.Equals(nativeCopy, TypeString, StringComparison.Ordinal);

        private static string OrUnknown(string? value)
            => string.IsNullOrWhiteSpace(value) ? Unknown : value!;
    }
}
