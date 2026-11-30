using System;
using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.Lifecycle
{
    /// <summary>Where the runtime facts come from (a fake in tests).</summary>
    internal interface IRuntimeProbe
    {
        string? DotNetDescription { get; }

        string? MauiVersion { get; }

        bool? IsAot { get; }

        bool? IsDebug { get; }
    }

    /// <summary>The real probe. Stub.</summary>
    internal sealed class SystemRuntimeProbe : IRuntimeProbe
    {
        public static SystemRuntimeProbe Instance { get; } = new SystemRuntimeProbe();

        public string? DotNetDescription => null;

        public string? MauiVersion => null;

        public bool? IsAot => null;

        public bool? IsDebug => null;
    }

    /// <summary>Facade plan A13: what the facade tells the wrapper identity at first use. Stub.</summary>
    internal static class RuntimeFacts
    {
        public static IReadOnlyDictionary<string, string> Collect(IRuntimeProbe probe) => new Dictionary<string, string>();
    }

    /// <summary>The package version, normalized. Stub.</summary>
    internal static class WrapperVersion
    {
        public static string Normalize(string? informationalVersion) => string.Empty;

        public static string Current => string.Empty;
    }
}
