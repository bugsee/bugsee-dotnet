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

        public static ProbeResult[] Run(IReadOnlyList<object> handles, Func<object, ProbeResult> probeOne)
        {
            var result = new ProbeResult[handles.Count];
            for (var i = 0; i < result.Length; i++)
            {
                var handle = handles[i];
                if (handle == null)
                {
                    result[i] = Failed;
                    continue;
                }
                try
                {
                    result[i] = probeOne(handle);
                }
                catch (Exception)
                {
                    result[i] = Failed; // nothing of the exception is kept
                }
            }
            return result;
        }
    }

    /// <summary>Computes a value once per root (reference equality), for facts that belong to the window and not to the view (FLAG_SECURE).</summary>
    internal sealed class OncePerRoot
    {
        private readonly Func<object, bool> _compute;
        private readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, object> _cache = new System.Runtime.CompilerServices.ConditionalWeakTable<object, object>();
        private static readonly object True = new object();
        private static readonly object False = new object();

        public OncePerRoot(Func<object, bool> compute)
        {
            _compute = compute ?? throw new ArgumentNullException(nameof(compute));
        }

        public bool Get(object? root)
        {
            if (root == null)
            {
                return true; // no root to ask: fail closed
            }
            if (_cache.TryGetValue(root, out var known))
            {
                return ReferenceEquals(known, True);
            }
            bool value;
            try
            {
                value = _compute(root);
            }
            catch (Exception)
            {
                value = true; // an unreadable window flag is secure
            }
            _cache.AddOrUpdate(root, value ? True : False);
            return value;
        }
    }

    /// <summary>Android <c>InputType</c> constants, as plain numbers so the check is host-testable.</summary>
    internal static class AndroidInputTypes
    {
        public static bool IsPassword(int inputType)
        {
            const int ClassMask = 0xF;
            const int VariationMask = 0xFF0;
            const int ClassText = 0x1;
            const int ClassNumber = 0x2;
            var variation = inputType & VariationMask;
            switch (inputType & ClassMask)
            {
                case ClassText:
                    return variation == 0x80 || variation == 0x90 || variation == 0xE0; // password, visible password, web password
                case ClassNumber:
                    return variation == 0x10; // number password
                default:
                    return false;
            }
        }
    }
}
