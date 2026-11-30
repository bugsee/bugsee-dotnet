using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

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

    /// <summary>The real probe. Every fact is best effort: what cannot be read is null (and then left out).</summary>
    internal sealed class SystemRuntimeProbe : IRuntimeProbe
    {
        public static SystemRuntimeProbe Instance { get; } = new SystemRuntimeProbe();

        public string? DotNetDescription => Safe(() => RuntimeInformation.FrameworkDescription);

        /// <summary>The version of the Microsoft.Maui assembly when the app loaded it (no reflection over app types).</summary>
        public string? MauiVersion => Safe(() =>
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var name = assembly.GetName();
                if (string.Equals(name.Name, "Microsoft.Maui", StringComparison.Ordinal))
                {
                    return name.Version?.ToString();
                }
            }
            return null;
        });

        /// <summary>True when code is not compiled at run time (NativeAOT, full AOT on iOS), false on a JIT.</summary>
        public bool? IsAot => RuntimeFeature.IsDynamicCodeCompiled ? false : true;

        /// <summary>Whether the entry assembly was built without optimization; null where there is no entry assembly.</summary>
        public bool? IsDebug => Safe<bool?>(() =>
            Assembly.GetEntryAssembly()?.GetCustomAttribute<DebuggableAttribute>()?.IsJITOptimizerDisabled);

        private static T? Safe<T>(Func<T?> read)
        {
            try
            {
                return read();
            }
            catch (Exception)
            {
                return default;
            }
        }
    }

    /// <summary>Facade plan A13: the runtime facts the facade tells the wrapper identity at first use.</summary>
    internal static class RuntimeFacts
    {
        public static IReadOnlyDictionary<string, string> Collect(IRuntimeProbe probe)
        {
            var facts = new Dictionary<string, string>(StringComparer.Ordinal);
            Add(facts, "dotnet", probe.DotNetDescription);
            Add(facts, "maui", probe.MauiVersion);
            if (probe.IsAot is bool aot)
            {
                facts["runtime"] = aot ? "aot" : "jit";
            }
            if (probe.IsDebug is bool debug)
            {
                facts["configuration"] = debug ? "debug" : "release";
            }
            return facts;
        }

        private static void Add(Dictionary<string, string> facts, string key, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                facts[key] = value!.Trim();
            }
        }
    }

    /// <summary>The package version (facade plan A10).</summary>
    internal static class WrapperVersion
    {
        private const string Unknown = "unknown";

        private static readonly Lazy<string> CurrentVersion = new Lazy<string>(() => Normalize(ReadInformationalVersion()));
        private static readonly Lazy<string?> CurrentBuildMetadata = new Lazy<string?>(() => Metadata(ReadInformationalVersion()));

        /// <summary>The package version without build metadata, or "unknown".</summary>
        public static string Current => CurrentVersion.Value;

        /// <summary>The build metadata after the '+' of the version (a commit id, if the build added one), or null.</summary>
        public static string? CurrentBuild => CurrentBuildMetadata.Value;

        public static string Normalize(string? informationalVersion)
        {
            var trimmed = informationalVersion?.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                return Unknown;
            }
            var plus = trimmed!.IndexOf('+');
            var core = plus >= 0 ? trimmed.Substring(0, plus) : trimmed;
            return core.Length == 0 ? Unknown : core;
        }

        private static string? Metadata(string? informationalVersion)
        {
            var plus = informationalVersion?.IndexOf('+') ?? -1;
            if (plus < 0 || informationalVersion == null)
            {
                return null;
            }
            var meta = informationalVersion.Substring(plus + 1).Trim();
            return meta.Length == 0 ? null : meta;
        }

        private static string? ReadInformationalVersion()
        {
            try
            {
                var assembly = typeof(WrapperVersion).Assembly;
                return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                    ?? assembly.GetName().Version?.ToString();
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
