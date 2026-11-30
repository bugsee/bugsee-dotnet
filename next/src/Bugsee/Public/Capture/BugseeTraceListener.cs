using System.Diagnostics;

namespace BugseePlugin
{
    /// <summary>
    /// A <see cref="TraceListener"/> that records <c>Trace</c> and <c>Debug</c> output as Bugsee log lines (source "custom").
    /// Add it to <c>Trace.Listeners</c> yourself, or call <see cref="Bugsee.InstallTraceListener"/>.
    /// </summary>
    /// <remarks>Without a native SDK: the lines are dropped. Never throws.</remarks>
    public sealed class BugseeTraceListener : TraceListener
    {
        /// <inheritdoc />
        public override void Write(string? message)
        {
        }

        /// <inheritdoc />
        public override void WriteLine(string? message)
        {
        }
    }
}
