using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Core
{
    /// <summary>
    /// Design rule 3: every public member body runs inside one of these helpers, so nothing the native side, a seam or
    /// a user callback throws can reach app code. A failure yields the fallback plus ONE debug-only warning that names
    /// the member and the exception CLASS (via <see cref="SafeError"/>), never a message or a value.
    /// Async variants never return a faulted task and never capture the caller's synchronization context.
    /// </summary>
    internal static class Guard
    {
        public static T Run<T>(Func<T> body, T fallback, [CallerMemberName] string member = "")
        {
            try
            {
                return body();
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe(member, ex));
                return fallback;
            }
        }

        public static void Run(Action body, [CallerMemberName] string member = "")
        {
            try
            {
                body();
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe(member, ex));
            }
        }

        public static async Task<T> RunAsync<T>(Func<Task<T>> body, T fallback, [CallerMemberName] string member = "")
        {
            try
            {
                var task = body();
                if (task == null)
                {
                    FacadeDiagnostics.Warn(SafeError.Describe(member));
                    return fallback;
                }
                return await task.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return fallback;
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe(member, ex));
                return fallback;
            }
        }

        public static async Task RunAsync(Func<Task> body, [CallerMemberName] string member = "")
        {
            try
            {
                var task = body();
                if (task == null)
                {
                    FacadeDiagnostics.Warn(SafeError.Describe(member));
                    return;
                }
                await task.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe(member, ex));
            }
        }

        /// <summary>
        /// Runs a callback the APP supplied (filter, handler, provider). If it throws, the caller gets
        /// <paramref name="failClosed"/> (drop the event, complete the report) and the developer one warning.
        /// </summary>
        public static T Callback<T>(Func<T> userCallback, T failClosed, [CallerMemberName] string member = "")
        {
            try
            {
                return userCallback();
            }
            catch (Exception ex)
            {
                FacadeDiagnostics.Warn(SafeError.Describe(member + ": a callback you supplied", ex) + " Its result was ignored (fail closed).");
                return failClosed;
            }
        }

        /// <summary>Warns that an argument was rejected (parameter NAME only, never its value) and returns false.</summary>
        public static bool InvalidArgument(string parameterName, [CallerMemberName] string member = "")
        {
            FacadeDiagnostics.Warn(member + ": argument '" + parameterName + "' is invalid; the call was ignored.");
            return false;
        }
    }
}
