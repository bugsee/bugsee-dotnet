using System;
using System.Collections.Generic;

namespace BugseePlugin.Tests.Facade.Core;

internal sealed record SweepResult(int Invoked, IReadOnlyList<string> Failures);

/// <summary>STUB (red commit): invokes nothing.</summary>
internal static class FacadeSweep
{
    public static SweepResult Run(Type type, object? instance) => new SweepResult(0, Array.Empty<string>());
}
