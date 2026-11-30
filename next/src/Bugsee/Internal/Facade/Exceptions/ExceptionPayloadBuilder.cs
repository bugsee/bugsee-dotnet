using System;
using System.Reflection;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>Turns a managed exception into the payload the native SDK files (plan F1, open question 1).</summary>
    internal static class ExceptionPayloadBuilder
    {
        public const int MaxDepth = 16;

        public static bool IsLibraryType(Type type) => false;

        public static ManagedExceptionPayload Build(Exception exception, string? explicitReason = null, Func<Module, string?>? pdbIdOf = null)
        {
            return new ManagedExceptionPayload("", "", "");
        }
    }
}
