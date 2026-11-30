using System;
using System.Threading.Tasks;
using BugseePlugin.Internal.Reports;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>The managed logic of the exceptions area over its seam. SKELETON (red): answers false.</summary>
    internal sealed class ExceptionService
    {
        public const string DefaultDomain = "DotNet";

        public static readonly TimeSpan DefaultDeadline = TimeSpan.FromSeconds(10);

        public ExceptionService(INativeExceptions native, IDeadlineScheduler? scheduler = null, TimeSpan? deadline = null)
        {
        }

        public Task<bool> ReportHandledAsync(Exception exception, string? domain) => Task.FromResult(false);

        public Task<bool> ReportUnhandledAsync(Exception exception) => Task.FromResult(false);

        public void Assert(bool condition, string? description, string? location)
        {
        }
    }
}
