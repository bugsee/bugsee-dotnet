#pragma warning disable RS0026 // the old context-provider overload keeps its optional options for source compatibility
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Lifecycle;

namespace BugseePlugin
{
    /// <summary>Lifecycle members: launch, stop, relaunch, status, lifecycle events, data deletion, versions and launch option reads.</summary>
    public static partial class Bugsee
    {
        private static LifecycleController Controller => FacadeRuntime.Current.LifecycleController;

        private static void Dropped(string member) => Guard.Run(() => FacadeRuntime.Current.NoteDropped(member), member);

        // ---- launch ----

        /// <summary>
        /// Launches Bugsee and completes when the native SDK has answered. Call it as early as you can, once. The result says
        /// what happened: <see cref="LaunchResult.Launched"/> means the SDK accepted the launch (use
        /// <see cref="WaitUntilLaunchedAsync"/> to confirm capture), <see cref="LaunchResult.AlreadyRunning"/> that it was
        /// running and your options were not applied. Native calls happen inline on your thread; the task completes on an SDK
        /// thread, not your synchronization context.
        /// </summary>
        /// <param name="appToken">Your application token. A null, empty or blank token gives <see cref="LaunchResult.InvalidToken"/>.</param>
        /// <param name="options">The options (<see cref="AndroidLaunchOptions"/> or <see cref="IOSLaunchOptions"/>), or null for the defaults.</param>
        /// <returns>The outcome. The task never faults and is never canceled.</returns>
        /// <remarks>Without a native SDK: <see cref="LaunchResult.Unsupported"/>, nothing is called. Never throws.</remarks>
        public static Task<LaunchResult> LaunchAsync(string appToken, BugseeLaunchOptions? options = null)
        {
            Dropped(nameof(LaunchAsync));
            return Guard.RunAsync(() => Controller.LaunchAsync(appToken, options), LaunchResult.Refused);
        }

        /// <summary>Launches Bugsee and does not wait for the result. Same as <see cref="LaunchAsync"/>, for code that does not care.</summary>
        /// <param name="appToken">Your application token.</param>
        /// <param name="options">The options, or null for the defaults.</param>
        /// <remarks>Without a native SDK: does nothing. Never throws.</remarks>
        public static void Launch(string appToken, BugseeLaunchOptions? options = null)
        {
            _ = LaunchAsync(appToken, options);
        }

        /// <summary>The previous SDK's Android launch with a context provider. The provider is not called: the application context is used.</summary>
        /// <param name="contextProvider">Ignored.</param>
        /// <param name="appToken">Your application token.</param>
        /// <param name="options">The options. Only <see cref="BugseeLaunchOptions"/> objects are used; any other implementation is ignored with a warning.</param>
        /// <remarks>Without a native SDK: does nothing. Never throws.</remarks>
        [Obsolete("The application context is used; call Launch(string, BugseeLaunchOptions) or LaunchAsync.", false)]
        public static void Launch(Func<object> contextProvider, string appToken, IBugseeLaunchOptions? options = null)
        {
            var concrete = options as BugseeLaunchOptions;
            if (options != null && concrete == null)
            {
                FacadeDiagnostics.Warn("Launch: argument 'options' is not a BugseeLaunchOptions and was ignored.");
            }
            _ = LaunchAsync(appToken, concrete);
        }

        // ---- stop and relaunch ----

        /// <summary>
        /// Stops Bugsee. Completes when the SDK is stopped, or at once when it is not running. A launch while a stop is in
        /// progress gives <see cref="LaunchResult.StopInProgress"/>.
        /// </summary>
        /// <remarks>
        /// Without a native SDK: completes at once. Never throws; the task never faults.
        /// After a stop that actually stopped a running SDK, everything the app records is discarded until the next launch is accepted:
        /// events, traces, logs, breadcrumbs, attributes, user identifier, network events, spans, exceptions and reports are not kept
        /// for a later launch and are not uploaded, and what was still queued at the stop is dropped. Clearing an attribute or the
        /// user identifier is not discarded. Items produced before the first launch are kept and sent after launch.
        /// </remarks>
        public static Task Stop()
        {
            Dropped(nameof(Stop));
            return Guard.RunAsync(() => Controller.StopAsync());
        }

        /// <summary>
        /// Stops Bugsee and launches it again with the token of the last launch the SDK accepted. This is a managed stop followed
        /// by a launch on both platforms.
        /// </summary>
        /// <param name="options">The options for the new launch, or null to reuse the options object of the last launch.</param>
        /// <returns>The outcome of the launch part; <see cref="LaunchResult.InvalidToken"/> when there was no accepted launch to repeat.</returns>
        /// <remarks>Without a native SDK: <see cref="LaunchResult.Unsupported"/>. Never throws.</remarks>
        public static Task<LaunchResult> RelaunchAsync(BugseeLaunchOptions? options = null)
        {
            Dropped(nameof(RelaunchAsync));
            return Guard.RunAsync(() => Controller.RelaunchAsync(options), LaunchResult.Refused);
        }

        /// <summary>Same as <see cref="RelaunchAsync"/>, without waiting for the result.</summary>
        /// <param name="options">The options for the new launch, or null to reuse the last ones.</param>
        /// <remarks>Without a native SDK: does nothing. Never throws.</remarks>
        public static void Relaunch(BugseeLaunchOptions? options)
        {
            _ = RelaunchAsync(options);
        }

        // ---- status ----

        /// <summary>The status of Bugsee as its lifecycle events reported it.</summary>
        /// <remarks>
        /// The status is seeded once from the native SDK (no change event for the seed), so before the first launch it is
        /// <see cref="BugseeStatus.NotLaunched"/> when the native SDK reports nothing and <see cref="BugseeStatus.Stopped"/> when it
        /// already reports that (the Android SDK does, on a fresh process). Do not test for <c>NotLaunched</c> to mean "never launched":
        /// use <see cref="IsLaunched"/>. Without a native SDK: <see cref="BugseeStatus.NotLaunched"/>. Never throws.
        /// </remarks>
        public static BugseeStatus Status => Guard.Run(() => Controller.Status, BugseeStatus.NotLaunched);

        /// <summary>Whether <see cref="Status"/> is <see cref="BugseeStatus.Launched"/>.</summary>
        /// <remarks>Without a native SDK: false. Never throws.</remarks>
        public static bool IsLaunched => Guard.Run(() => Controller.IsLaunched, false);

        /// <summary>
        /// Raised when <see cref="Status"/> changes. Raised on an SDK thread, not on the UI thread; keep handlers short. A handler
        /// that throws is contained and does not stop the others.
        /// </summary>
        /// <remarks>Without a native SDK: handlers are stored and never called. Never throws.</remarks>
        public static event EventHandler<BugseeStatusChangedEventArgs>? StatusChanged
        {
            add => Guard.Run(() => Controller.AddStatusChanged(value!), nameof(StatusChanged));
            remove => Guard.Run(() => Controller.RemoveStatusChanged(value!), nameof(StatusChanged));
        }

        /// <summary>
        /// Waits until Bugsee is launched.
        /// </summary>
        /// <param name="timeout">How long to wait; null waits until launched or canceled. Zero or negative only checks the status.</param>
        /// <param name="cancellationToken">Cancels the wait; the task then completes with false, it does not become canceled.</param>
        /// <returns>True when launched, false on timeout, cancellation, or when there is no native SDK.</returns>
        /// <remarks>Without a native SDK: false at once. Never throws.</remarks>
        public static Task<bool> WaitUntilLaunchedAsync(TimeSpan? timeout = null, CancellationToken cancellationToken = default)
        {
            Dropped(nameof(WaitUntilLaunchedAsync));
            return Guard.RunAsync(() => Controller.WaitUntilLaunchedAsync(timeout, cancellationToken), false);
        }

        // ---- lifecycle events ----

        /// <summary>
        /// Raised for every lifecycle event of the SDK (<see cref="BugseeLifecycleEventType"/>), also the ones this version does not
        /// know (type <see cref="BugseeLifecycleEventType.Unknown"/>, name kept). Raised on an SDK thread, not on the UI thread.
        /// An event is never proof that a report exists.
        /// </summary>
        /// <remarks>Without a native SDK: handlers are stored and never called. Never throws.</remarks>
        public static event EventHandler<BugseeLifecycleEventArgs>? LifecycleEvent
        {
            add => Guard.Run(() => Controller.AddLifecycleEvent(value!), nameof(LifecycleEvent));
            remove => Guard.Run(() => Controller.RemoveLifecycleEvent(value!), nameof(LifecycleEvent));
        }

        /// <summary>
        /// Sets the one handler of the previous SDK's form, which gets the type of every known event. It replaces the previous one;
        /// null removes it. Prefer <see cref="LifecycleEvent"/>.
        /// </summary>
        /// <param name="handler">The handler, or null.</param>
        /// <remarks>Without a native SDK: stored, never called. Never throws.</remarks>
        public static void SetLifecycleEventHandler(Action<BugseeLifecycleEventType>? handler)
        {
            Guard.Run(() => Controller.SetLifecycleHandler(handler));
        }

        // ---- data, options, versions ----

        /// <summary>
        /// Deletes the data Bugsee collected on the device (intermediate files included, bundles kept). Only possible while Bugsee is
        /// stopped or was never launched: while it runs the result is false at once. Gives up after 1.5 seconds.
        /// </summary>
        /// <returns>True when the data was deleted.</returns>
        /// <remarks>Without a native SDK: false. Never throws.</remarks>
        public static Task<bool> DeleteCollectedDataOnDevice() => DeleteCollectedDataOnDevice(true, false);

        /// <summary>Deletes the data Bugsee collected on the device. See <see cref="DeleteCollectedDataOnDevice()"/> for the rules.</summary>
        /// <param name="includingIntermediate">Also delete intermediate files.</param>
        /// <param name="includingBundles">Also delete report bundles that were not uploaded yet.</param>
        /// <returns>True when the data was deleted.</returns>
        /// <remarks>Without a native SDK: false. Never throws.</remarks>
        public static Task<bool> DeleteCollectedDataOnDevice(bool includingIntermediate, bool includingBundles = false)
        {
            Dropped(nameof(DeleteCollectedDataOnDevice));
            return Guard.RunAsync(() => Controller.DeleteCollectedDataAsync(includingIntermediate, includingBundles), false);
        }

        /// <summary>The launch options the SDK runs with, by native key. Hidden wrapper keys are never included.</summary>
        /// <returns>A read-only copy; empty when unavailable.</returns>
        /// <remarks>Without a native SDK: an empty dictionary. Never throws.</remarks>
        public static IReadOnlyDictionary<string, object> GetLaunchOptions() =>
            Guard.Run(() => Controller.GetLaunchOptions(host: false), EmptyOptions);

        /// <summary>The launch options the host application passed to the native SDK itself (without this wrapper), by native key.</summary>
        /// <returns>A read-only copy; empty when unavailable.</returns>
        /// <remarks>Without a native SDK: an empty dictionary. Never throws.</remarks>
        public static IReadOnlyDictionary<string, object> GetHostLaunchOptions() =>
            Guard.Run(() => Controller.GetLaunchOptions(host: true), EmptyOptions);

        /// <summary>The versions of this package and of the native Bugsee SDK behind it.</summary>
        /// <remarks>Without a native SDK: the native version reads "unknown". Never throws.</remarks>
        public static BugseeVersionInfo Version => Guard.Run(() => Controller.Version, UnknownVersion);

        private static readonly IReadOnlyDictionary<string, object> EmptyOptions =
            new System.Collections.ObjectModel.ReadOnlyDictionary<string, object>(new Dictionary<string, object>());

        private static readonly BugseeVersionInfo UnknownVersion = new BugseeVersionInfo("unknown", "unknown", null);
    }
}
