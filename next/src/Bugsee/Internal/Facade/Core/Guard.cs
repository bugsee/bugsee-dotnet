using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace BugseePlugin.Internal.Facade.Core
{
    /// <summary>STUB (red commit): runs the body and lets everything escape.</summary>
    internal static class Guard
    {
        public static T Run<T>(Func<T> body, T fallback, [CallerMemberName] string member = "") => body();

        public static void Run(Action body, [CallerMemberName] string member = "") => body();

        public static Task<T> RunAsync<T>(Func<Task<T>> body, T fallback, [CallerMemberName] string member = "") => body();

        public static Task RunAsync(Func<Task> body, [CallerMemberName] string member = "") => body();

        public static T Callback<T>(Func<T> userCallback, T failClosed, [CallerMemberName] string member = "") => userCallback();

        public static bool InvalidArgument(string parameterName, [CallerMemberName] string member = "") => true;
    }
}
