using System;
using System.Security;
using System.Runtime.InteropServices;
using Foundation;
using ObjCRuntime;
using System.Threading.Tasks;
using System.Reflection;
using Signal = BugseePlugin.iOS.Bindings.NativeImports.Signal;
using System.Collections.Generic;

namespace BugseePlugin.iOS.Bindings
{
    internal partial class Bugsee
    {
        private static bool isLaunched = false;
        private static bool isStarted = false;
        private static readonly object setupLock = new object();
        private static bool handleTaskExceptions = true;
        private static Func<Exception, string>? exceptionSerializerCallback = null;

        private Bugsee()
        {
        }

        internal void SetExceptionSerializerCallback(Func<Exception, string> callback)
        {
            exceptionSerializerCallback = callback;
        }

        internal static string SerializeException(Exception e)
        {
            if (exceptionSerializerCallback != null)
            {
                return exceptionSerializerCallback(e);
            }

            return "";
        }

        public void Launch(string token, IDictionary<string, object> options)
        {
            if (isStarted)
            {
                return;
            }

            lock (setupLock)
            {
                if (isStarted)
                {
                    return;
                }

                LaunchInternal(token, options);

                isStarted = true;
                isLaunched = true;
            }
        }

        public Task Stop()
        {
            if (!isStarted || !isLaunched)
            {
                return Task.FromResult<bool>(false);
            }

            isStarted = false;

            this.DetachExceptionHandlers();

            var t = new TaskCompletionSource<bool>();

            StopInternal(() => t.SetResult(true));

            return t.Task;
        }

        public void Relaunch(IDictionary<string, object> options)
        {
            if (!isLaunched)
            {
                return;
            }

            if (!isStarted)
            {
                this.AttachExceptionHandlers();
                isStarted = true;
            }

            var nsDictOptions = Utils.ToNSDictionary(options);

            RelaunchInternal(nsDictOptions);
        }

        private void LaunchInternal(string token, IDictionary<string, object> options)
        {
            AttachExceptionHandlers();

            var installSH = Utils.GetPlatformMethod("InstallSignalHandlers", BindingFlags.Public | BindingFlags.Static);
            var removeSH = Utils.GetPlatformMethod("RemoveSignalHandlers", BindingFlags.Public | BindingFlags.Static);
            var nsDictOptions = Utils.ToNSDictionary(options);

            if (installSH != null && removeSH != null)
            {
                try { }
                finally
                {
                    removeSH.Invoke(null, null);

                    try
                    {
                        if (nsDictOptions != null)
                        {
                            LaunchWithToken(token, nsDictOptions);
                        }
                        else
                        {
                            LaunchWithToken(token);
                        }
                    }
                    finally
                    {
                        installSH.Invoke(null, null);
                    }
                }
            }
            else
            {
                Utils.InterruptSignals(() =>
                {
                    if (nsDictOptions != null)
                    {
                        LaunchWithToken(token, nsDictOptions);
                    }
                    else
                    {
                        LaunchWithToken(token);
                    }
                }, Signal.SIGBUS, Signal.SIGSEGV, Signal.SIGFPE);
            }
        }

        private void AttachExceptionHandlers()
        {
            ObjCRuntime.Runtime.MarshalManagedException += HandleMarshalManagedException;
            AppDomain.CurrentDomain.UnhandledException += HandleException;
            TaskScheduler.UnobservedTaskException += HandleUnobservedTask;
        }

        private void DetachExceptionHandlers()
        {
            ObjCRuntime.Runtime.MarshalManagedException -= HandleMarshalManagedException;
            AppDomain.CurrentDomain.UnhandledException -= HandleException;
            TaskScheduler.UnobservedTaskException -= HandleUnobservedTask;
        }

        [SecurityCritical]
        private void HandleMarshalManagedException(object sender, MarshalManagedExceptionEventArgs args)
        {
            args.ExceptionMode = ObjCRuntime.MarshalManagedExceptionMode.UnwindNativeCode;
        }

        [SecurityCritical]
        private void HandleException(object sender, UnhandledExceptionEventArgs e)
        {
            if (!isStarted)
            {
                return;
            }

            if (e.ExceptionObject is Exception ex)
            {
                LogUnhandledException("DotnetManagedException", SerializeException(ex), null);
            }
        }

        [SecurityCritical]
        private void HandleUnobservedTask(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            if (handleTaskExceptions)
            {
                LogException("DotnetManagedException", SerializeException(e.Exception), null, null);
            }
        }

        public bool HandleTaskExceptions
        {
            get { return handleTaskExceptions; }
            set { handleTaskExceptions = value; }
        }
    }
}
