using System;
using System.Threading.Tasks;
using Android.Runtime;
// using BugseePlugin.Internals;

namespace Com.Bugsee.Library
{
    public partial class Bugsee
    {
        private static bool handleTaskExceptions = true;
        private static bool isAttached = false;
        private static object syncObject = new object();
        private static Action<object, bool>? exceptionHandlingCallback = null;
        private static Func<Exception, string>? exceptionSerializerCallback = null;

        private static volatile WeakReference<Exception?> lastException = new WeakReference<Exception?>(null);


        internal static void AttachExceptionHandlers()
        {
            lock (syncObject)
            {
                if (isAttached)
                {
                    return;
                }

                AndroidEnvironment.UnhandledExceptionRaiser += OnUnhandledEnvironmentExceptionRaiser;
                AppDomain.CurrentDomain.UnhandledException += OnUnhandledDomainException;
                TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

                isAttached = true;
            }
        }

        internal static void DetachExceptionHandlers()
        {
            lock (syncObject)
            {
                if (!isAttached)
                {
                    return;
                }

                AndroidEnvironment.UnhandledExceptionRaiser -= OnUnhandledEnvironmentExceptionRaiser;
                AppDomain.CurrentDomain.UnhandledException -= OnUnhandledDomainException;
                TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;

                isAttached = false;
            }
        }

        internal static void SetExceptionHandlingCallback(Action<object, bool> callback)
        {
            exceptionHandlingCallback = callback;
        }

        internal static void SetExceptionSerializerCallback(Func<Exception, string> callback)
        {
            exceptionSerializerCallback = callback;
        }

        private static void OnUnhandledEnvironmentExceptionRaiser(object? sender, RaiseThrowableEventArgs e)
        {
            lastException.SetTarget(e.Exception);
            LogUnhandledException(e.Exception);
        }

        private static void OnUnhandledDomainException(object sender, UnhandledExceptionEventArgs e)
        {
            if (e.ExceptionObject is Exception ex)
            {
                lastException.TryGetTarget(out var lastEx);

                if (lastEx == null || ex != lastEx)
                {
                    LogUnhandledException(ex);
                }
            }
        }

        private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
        {
            if (handleTaskExceptions)
            {
                // Starting from .NET 4.5 unobserved exceptions do not terminate a process, that's why exception is logged as handled here.
                LogHandledException(e.Exception);
            }
        }



        private static void LogHandledException(object e)
        {
            var throwable = GetThrowableFromException(e as Exception);

            if (throwable != null)
            {
                LogException(throwable);
            }
        }

        private static bool LogUnhandledException(Exception? exception)
        {
            var throwable = GetThrowableFromException(exception);

            if (throwable != null)
            {
                OnUncaughtException(Java.Lang.Thread.CurrentThread(), throwable);

                return true;
            }

            return false;
        }

        private static Java.Lang.Throwable? GetThrowableFromException(Exception? exception)
        {
            if (exception == null)
            {
                Console.WriteLine("Not valid exception!");
                return null;
            }

            if (exceptionSerializerCallback != null)
            {
                return new DotnetManagedException(exception, exceptionSerializerCallback(exception));
            }

            return null;
        }

        internal static bool HandleTaskExceptions
        {
            get { return handleTaskExceptions; }
            set { handleTaskExceptions = value; }
        }
    }
}
