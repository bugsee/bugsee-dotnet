using System;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>
    /// The state of the installed global hooks and the one place that (re)attaches them. Installs are additive; the desired
    /// set is kept under a lock but applied OUTSIDE it (no lock across a native call), and an apply that raced a newer
    /// request is repeated until the attached set equals the latest one. Without a native SDK the choice is simply remembered.
    /// </summary>
    internal sealed class ExceptionHandlerInstaller
    {
        private readonly INativeExceptions _native;
        private readonly object _gate = new object();
        private readonly ExceptionHookRouter _sink;
        private BugseeExceptionHandlers _desired;
        private int _version;

        public ExceptionHandlerInstaller(INativeExceptions native, ExceptionService service)
        {
            _native = native;
            _sink = new ExceptionHookRouter(service, native, () => (Installed & BugseeExceptionHandlers.DoNotAbort) == 0);
        }

        public BugseeExceptionHandlers Installed
        {
            get
            {
                lock (_gate)
                {
                    return _desired;
                }
            }
        }

        public bool UnobservedTaskInstalled => (Installed & BugseeExceptionHandlers.UnobservedTask) != 0;

        public void Install(BugseeExceptionHandlers which)
        {
            lock (_gate)
            {
                _desired |= which;
                _version++;
            }
            Apply();
        }

        public void Uninstall()
        {
            lock (_gate)
            {
                _desired = BugseeExceptionHandlers.None;
                _version++;
            }
            Apply();
        }

        public void SetUnobservedTask(bool on)
        {
            lock (_gate)
            {
                _desired = on
                    ? _desired | BugseeExceptionHandlers.UnobservedTask
                    : _desired & ~BugseeExceptionHandlers.UnobservedTask;
                _version++;
            }
            Apply();
        }

        private void Apply()
        {
            while (true)
            {
                int version;
                BugseeExceptionHandlers mask;
                lock (_gate)
                {
                    version = _version;
                    mask = _desired;
                }

                var hooks = _native.Hooks;
                if (mask == BugseeExceptionHandlers.None)
                {
                    hooks.Detach();
                }
                else
                {
                    hooks.Attach(_sink, mask);
                }

                lock (_gate)
                {
                    if (version == _version)
                    {
                        return;
                    }
                }
            }
        }
    }
}
