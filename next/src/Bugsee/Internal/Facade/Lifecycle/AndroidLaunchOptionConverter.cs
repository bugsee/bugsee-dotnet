using System.Collections.Generic;
using BugseePlugin.Internal.Options;

namespace BugseePlugin.Internal.Facade.Lifecycle
{
    /// <summary>The Android enum classes an enum-valued launch option is built from.</summary>
    internal enum NativeEnumKind
    {
        FrameRate,
        VideoQuality,
        IssueSeverity,
        LogLevel,
    }

    internal enum AndroidOptionValueKind
    {
        Bool,
        Int,
        Float,
        String,
        Enum,
    }

    /// <summary>One launch option as the Android platform class builds its Java value from. Plain data.</summary>
    internal sealed record AndroidNativeOption(string Key, AndroidOptionValueKind Kind, object Value, NativeEnumKind? EnumKind);

    internal sealed class AndroidOptionConversion
    {
        public AndroidOptionConversion(IReadOnlyList<AndroidNativeOption> options, IReadOnlyList<string> rejected)
        {
            Options = options;
            Rejected = rejected;
        }

        public IReadOnlyList<AndroidNativeOption> Options { get; }

        /// <summary>Keys (names only, never values) that could not be given a native value and were left out.</summary>
        public IReadOnlyList<string> Rejected { get; }
    }

    /// <summary>Plan options (already gated) to typed Android values. Not implemented yet.</summary>
    internal static class AndroidLaunchOptionConverter
    {
        public static AndroidOptionConversion Convert(IReadOnlyDictionary<string, object?> options) =>
            new AndroidOptionConversion(new List<AndroidNativeOption>(), new List<string>());

        public static NativeEnumKind? EnumKindOf(string key) => null;
    }
}
