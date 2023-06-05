using System;
using System.Text.RegularExpressions;

namespace BugseePlugin.Internals.Platform
{
    internal sealed class RuntimeInfo
    {
        public RuntimeInfo(
            string? name = null,
            string? version = null,
            string? raw = null,
            string? identifier = null)
        {
            Name = name;
            Version = version;
            Raw = raw;
            Identifier = identifier;
        }

        public string? Name { get; }
        public string? Version { get; }
        public string? Raw { get; }
        public string? Identifier { get; }

        public bool IsNetFx() => this.CheckIf(".NET Framework");
        public bool IsNetCore() =>
            this.CheckIf(".NET Core") ||
            (this.CheckIf(".NET") && !this.CheckIf(".NET Framework"));
        public bool IsMono() => this.CheckIf("Mono");
        private bool CheckIf(string runtimeName) =>
            this?.Name?.StartsWith(runtimeName, StringComparison.OrdinalIgnoreCase) == true ||
            this?.Raw?.StartsWith(runtimeName, StringComparison.OrdinalIgnoreCase) == true;
    }
}

