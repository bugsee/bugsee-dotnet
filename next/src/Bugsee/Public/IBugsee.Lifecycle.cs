#pragma warning disable RS0026 // the old context-provider overload keeps its optional options for source compatibility
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BugseePlugin
{
    public partial interface IBugsee
    {
        /// <summary>See <see cref="Bugsee.LaunchAsync"/>.</summary>
        Task<LaunchResult> LaunchAsync(string appToken, BugseeLaunchOptions? options = null);

        /// <summary>See <see cref="Bugsee.Launch(string, BugseeLaunchOptions)"/>.</summary>
        void Launch(string appToken, BugseeLaunchOptions? options = null);

        /// <summary>The previous SDK's Android launch with a context provider (obsolete).</summary>
        [Obsolete("The application context is used; call Launch(string, BugseeLaunchOptions) or LaunchAsync.", false)]
        void Launch(BugseeLaunchContextProviderHandler contextProvider, string appToken, IBugseeLaunchOptions? options = null);

        /// <summary>See <see cref="Bugsee.Stop"/>.</summary>
        Task Stop();

        /// <summary>See <see cref="Bugsee.RelaunchAsync"/>.</summary>
        Task<LaunchResult> RelaunchAsync(BugseeLaunchOptions? options = null);

        /// <summary>See <see cref="Bugsee.Relaunch"/>.</summary>
        void Relaunch(BugseeLaunchOptions? options);

        /// <summary>See <see cref="Bugsee.Status"/>.</summary>
        BugseeStatus Status { get; }

        /// <summary>See <see cref="Bugsee.IsLaunched"/>.</summary>
        bool IsLaunched { get; }

        /// <summary>See <see cref="Bugsee.StatusChanged"/>.</summary>
        event EventHandler<BugseeStatusChangedEventArgs>? StatusChanged;

        /// <summary>See <see cref="Bugsee.WaitUntilLaunchedAsync"/>.</summary>
        Task<bool> WaitUntilLaunchedAsync(TimeSpan? timeout = null, CancellationToken cancellationToken = default);

        /// <summary>See <see cref="Bugsee.LifecycleEvent"/>.</summary>
        event EventHandler<BugseeLifecycleEventArgs>? LifecycleEvent;

        /// <summary>See <see cref="Bugsee.SetLifecycleEventHandler"/>.</summary>
        void SetLifecycleEventHandler(BugseeLifecycleEventHandler? handler);

        /// <summary>See <see cref="Bugsee.DeleteCollectedDataOnDevice()"/>.</summary>
        Task<bool> DeleteCollectedDataOnDevice();

        /// <summary>See <see cref="Bugsee.DeleteCollectedDataOnDevice(bool, bool)"/>.</summary>
        Task<bool> DeleteCollectedDataOnDevice(bool includingIntermediate, bool includingBundles = false);

        /// <summary>See <see cref="Bugsee.GetLaunchOptions"/>.</summary>
        IReadOnlyDictionary<string, object> GetLaunchOptions();

        /// <summary>See <see cref="Bugsee.GetHostLaunchOptions"/>.</summary>
        IReadOnlyDictionary<string, object> GetHostLaunchOptions();

        /// <summary>See <see cref="Bugsee.Version"/>.</summary>
        BugseeVersionInfo Version { get; }
    }
}

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class BugseeInstance
    {
        public Task<LaunchResult> LaunchAsync(string appToken, BugseeLaunchOptions? options = null) => Bugsee.LaunchAsync(appToken, options);

        public void Launch(string appToken, BugseeLaunchOptions? options = null) => Bugsee.Launch(appToken, options);

#pragma warning disable CS0618 // forwarding the obsolete overload is the point
        public void Launch(BugseeLaunchContextProviderHandler contextProvider, string appToken, IBugseeLaunchOptions? options = null) =>
            Bugsee.Launch(contextProvider, appToken, options);
#pragma warning restore CS0618

        public Task Stop() => Bugsee.Stop();

        public Task<LaunchResult> RelaunchAsync(BugseeLaunchOptions? options = null) => Bugsee.RelaunchAsync(options);

        public void Relaunch(BugseeLaunchOptions? options) => Bugsee.Relaunch(options);

        public BugseeStatus Status => Bugsee.Status;

        public bool IsLaunched => Bugsee.IsLaunched;

        public event EventHandler<BugseeStatusChangedEventArgs>? StatusChanged
        {
            add => Bugsee.StatusChanged += value;
            remove => Bugsee.StatusChanged -= value;
        }

        public Task<bool> WaitUntilLaunchedAsync(TimeSpan? timeout = null, CancellationToken cancellationToken = default) =>
            Bugsee.WaitUntilLaunchedAsync(timeout, cancellationToken);

        public event EventHandler<BugseeLifecycleEventArgs>? LifecycleEvent
        {
            add => Bugsee.LifecycleEvent += value;
            remove => Bugsee.LifecycleEvent -= value;
        }

        public void SetLifecycleEventHandler(BugseeLifecycleEventHandler? handler) => Bugsee.SetLifecycleEventHandler(handler);

        public Task<bool> DeleteCollectedDataOnDevice() => Bugsee.DeleteCollectedDataOnDevice();

        public Task<bool> DeleteCollectedDataOnDevice(bool includingIntermediate, bool includingBundles = false) =>
            Bugsee.DeleteCollectedDataOnDevice(includingIntermediate, includingBundles);

        public IReadOnlyDictionary<string, object> GetLaunchOptions() => Bugsee.GetLaunchOptions();

        public IReadOnlyDictionary<string, object> GetHostLaunchOptions() => Bugsee.GetHostLaunchOptions();

        public BugseeVersionInfo Version => Bugsee.Version;
    }
}
