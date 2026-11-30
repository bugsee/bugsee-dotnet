using System;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>SKELETON (red).</summary>
    internal static class ExceptionsFacade
    {
        public static Task<bool> ReportHandledAsync(FacadeRuntime runtime, Exception? exception, string? domain) => Task.FromResult(false);

        public static Task<bool> ReportUnhandledAsync(FacadeRuntime runtime, Exception? exception) => Task.FromResult(false);

        public static void Assert(FacadeRuntime runtime, bool condition, string? description, string? location)
        {
        }
    }
}
