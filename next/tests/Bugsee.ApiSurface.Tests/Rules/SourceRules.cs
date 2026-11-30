using System.Collections.Generic;

namespace BugseePlugin.ApiSurface.Tests.Rules;

/// <summary>STUB (red commit): the source rules of docs/facade/design-rules.md section "Guards" find nothing yet.</summary>
internal static class SourceRules
{
    /// <summary>Rules for every file of the library (S2: no async void).</summary>
    public static IReadOnlyList<Violation> ScanLibraryFile(string file, string source) => new List<Violation>();

    /// <summary>Rules for facade code only (S1 blocking waits, S3 posting, S4 ConfigureAwait, S5 undocumented throw in Public).</summary>
    public static IReadOnlyList<Violation> ScanFacadeFile(string file, string source) => new List<Violation>();
}
