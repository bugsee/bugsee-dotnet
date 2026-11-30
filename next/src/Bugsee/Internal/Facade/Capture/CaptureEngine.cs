using System;
using BugseePlugin.Internal.Channel;

namespace BugseePlugin.Internal.Facade.Capture
{
    /// <summary>
    /// The capture logic: submits logs, network events and breadcrumbs through the wrapper channel (always with
    /// requiresFiltering = true, so the app's native filters still run) and owns the user filter slots, the console echo
    /// table and the composite native filters. Everything under it is the existing wrapper layer (Internal/Channel).
    /// </summary>
    internal sealed class CaptureEngine
    {
        public CaptureEngine(INativeCapture native, IClock clock, IScheduler scheduler)
        {
        }

        /// <summary>False on plain net8.0: nothing to submit to.</summary>
        public bool IsAvailable => false;

        public ConsoleEchoTable Echo => throw new NotImplementedException();

        public int MaxNetworkBodyBytes => 0;

        public bool AddLog(string? tag, string? text, LogLevel? level, LogSource source) => false;

        public bool AddNetworkEvent(NetworkEventRecord networkEvent) => false;

        public bool AddBreadcrumb(BreadcrumbRecord breadcrumb) => false;

        /// <summary>The user's log filter (native slot, composite with the echo drop). Null removes it.</summary>
        public void SetUserLogFilter(ManagedFilter<LogEvent>? filter)
        {
        }

        public void SetUserNetworkFilter(ManagedFilter<NetworkEventRecord>? filter)
        {
        }

        public void SetUserBreadcrumbFilter(ManagedFilter<BreadcrumbRecord>? filter)
        {
        }

        /// <summary>Wrapper filters that run BEFORE submit (Flutter style); the native filters still run after.</summary>
        public void SetPreSubmitLogFilter(ManagedFilter<LogEvent>? filter)
        {
        }

        public void SetPreSubmitNetworkFilter(ManagedFilter<NetworkEventRecord>? filter)
        {
        }

        public void SetPreSubmitBreadcrumbFilter(ManagedFilter<BreadcrumbRecord>? filter)
        {
        }

        /// <summary>Console capture needs the echo drop: the composite native log filter is installed while this is true.</summary>
        public void SetEchoDropRequired(bool required)
        {
        }
    }
}
