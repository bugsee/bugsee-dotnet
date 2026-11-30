using BugseePlugin.Internal.Facade.Core;

namespace BugseePlugin
{
    public static partial class Bugsee
    {
        /// <summary>
        /// Asks the Bugsee SDK to capture the view hierarchy now (the same capture a report makes). The SDK then asks the
        /// installed <see cref="IBugseeViewHierarchyProvider"/>, if any, for the app's own UI tree.
        /// </summary>
        /// <remarks>Without a native SDK: does nothing (one debug warning per process). Never throws.</remarks>
        public static void CaptureViewHierarchy() => Guard.Run(() =>
        {
            var runtime = FacadeRuntime.Current;
            if (!runtime.IsSupported)
            {
                runtime.NoteDropped(nameof(CaptureViewHierarchy));
                return;
            }
            runtime.ViewHierarchyHub.CaptureNow();
        });

        /// <summary>
        /// Installs (or, with null, removes) the provider of the app's own UI tree. The SDK's request for the view hierarchy is
        /// answered from it, synchronously on the main thread, with a bounded walk that reads no text (see
        /// <see cref="IBugseeViewNode"/>). The <c>Bugsee.Maui</c> package installs one for .NET MAUI.
        /// </summary>
        /// <param name="provider">The provider, or null to remove the current one.</param>
        /// <remarks>Without a native SDK: stored and never invoked (one debug warning per process). Never throws.</remarks>
        public static void SetViewHierarchyProvider(IBugseeViewHierarchyProvider? provider) => Guard.Run(() =>
        {
            var runtime = FacadeRuntime.Current;
            runtime.ViewHierarchyHub.SetProvider(provider, wire: runtime.IsSupported);
            if (!runtime.IsSupported)
            {
                runtime.NoteDropped(nameof(SetViewHierarchyProvider));
            }
        });
    }
}
