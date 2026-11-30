using System;
using System.Collections.Generic;

namespace BugseePlugin.Internal.Facade.ViewHierarchy
{
    /// <summary>
    /// The batch loop of a geometry probe, kept out of the platform file: one pass over every handle, each in its own try/catch.
    /// A handle that cannot be read (null, wrong type, a throw) is a result with <c>Ok == false</c>, which the assembler drops and
    /// strips (fail closed both ways). The result array always has the length of the input.
    /// </summary>
    internal static class GuardedProbeBatch
    {
        public static ProbeResult Failed { get; } = default;

        public static ProbeResult[] Run(IReadOnlyList<object> handles, Func<object, ProbeResult> probeOne) => throw new NotImplementedException();
    }

    /// <summary>Computes a value once per root (reference equality), for facts that belong to the window and not to the view (FLAG_SECURE).</summary>
    internal sealed class OncePerRoot
    {
        private readonly Func<object, bool> _compute;

        public OncePerRoot(Func<object, bool> compute)
        {
            _compute = compute ?? throw new ArgumentNullException(nameof(compute));
        }

        public bool Get(object? root) => throw new NotImplementedException();
    }

    /// <summary>Android <c>InputType</c> constants, as plain numbers so the check is host-testable.</summary>
    internal static class AndroidInputTypes
    {
        public static bool IsPassword(int inputType) => throw new NotImplementedException();
    }
}
