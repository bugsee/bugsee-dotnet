using System;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>
    /// The one place that subscribes the runtime's events (<c>AppDomain.UnhandledException</c>,
    /// <c>TaskScheduler.UnobservedTaskException</c>) and, through an optional platform source, the platform's own hook
    /// (Android raiser, iOS marshalling: phase b). A forwarded event never throws into the runtime.
    /// </summary>
    internal sealed class ClrExceptionHooks : IExceptionHookSource
    {
        private readonly object _gate = new object();
        private readonly IExceptionHookSource? _platform;
        private IExceptionHookSink? _sink;
        private UnhandledExceptionEventHandler? _appDomain;
        private EventHandler<UnobservedTaskExceptionEventArgs>? _tasks;
        private bool _platformAttached;

        public ClrExceptionHooks(IExceptionHookSource? platform = null)
        {
            _platform = platform;
        }

        public void Attach(IExceptionHookSink sink, BugseeExceptionHandlers which)
        {
            DetachPlatform();
            lock (_gate)
            {
                // Detach and subscribe are one step under the gate (no native call in it), so racing attaches cannot leave two
                // equal delegates on a CLR event.
                DetachClrLocked();
                _sink = sink;
                if ((which & BugseeExceptionHandlers.AppDomain) != 0)
                {
                    _appDomain = OnAppDomainEvent;
                    AppDomain.CurrentDomain.UnhandledException += _appDomain;
                }
                if ((which & BugseeExceptionHandlers.UnobservedTask) != 0)
                {
                    _tasks = OnUnobservedTaskEvent;
                    TaskScheduler.UnobservedTaskException += _tasks;
                }
            }
            if (_platform != null && (which & BugseeExceptionHandlers.Platform) != 0)
            {
                _platformAttached = true;
                _platform.Attach(sink, BugseeExceptionHandlers.Platform);
            }
        }

        public void Detach()
        {
            DetachClr();
            DetachPlatform();
        }

        private void DetachClr()
        {
            lock (_gate)
            {
                DetachClrLocked();
            }
        }

        private void DetachClrLocked()
        {
            _sink = null;
            if (_appDomain != null)
            {
                AppDomain.CurrentDomain.UnhandledException -= _appDomain;
                _appDomain = null;
            }
            if (_tasks != null)
            {
                TaskScheduler.UnobservedTaskException -= _tasks;
                _tasks = null;
            }
        }

        private void DetachPlatform()
        {
            if (_platformAttached)
            {
                _platformAttached = false;
                _platform?.Detach();
            }
        }

        internal void OnAppDomainEvent(object? sender, UnhandledExceptionEventArgs args)
        {
            try
            {
                Volatile.Read(ref _sink)?.OnAppDomainUnhandled(args.ExceptionObject, args.IsTerminating);
            }
            catch (Exception error)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("AppDomain hook", error));
            }
        }

        internal void OnUnobservedTaskEvent(object? sender, UnobservedTaskExceptionEventArgs args)
        {
            try
            {
                Volatile.Read(ref _sink)?.OnUnobservedTask(args.Exception);
            }
            catch (Exception error)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("Unobserved task hook", error));
            }
        }
    }
}
