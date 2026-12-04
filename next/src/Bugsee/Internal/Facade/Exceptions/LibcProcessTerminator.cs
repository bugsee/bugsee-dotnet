using System.Runtime.InteropServices;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>
    /// Ends the process with libc <c>abort()</c> (SIGABRT), the documented workaround for dotnet/runtime#137726: the app's
    /// own handler restores nothing, so after the exception is recorded the process dies the way the runtime would have
    /// killed it and the native crash handler, if it is armed, sees the signal. Used only by the Android and iOS seam
    /// implementations (phase b); never constructed on plain net8.0.
    /// </summary>
    internal sealed class LibcProcessTerminator : IProcessTerminator
    {
        public void Abort() => NativeAbort();

        [DllImport("libc", EntryPoint = "abort")]
        private static extern void NativeAbort();
    }
}
