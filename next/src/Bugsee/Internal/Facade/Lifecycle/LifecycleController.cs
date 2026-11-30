using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Lifecycle
{
    /// <summary>
    /// The managed lifecycle logic of the facade (rows A1 to A14 and E1), over the <see cref="INativeLifecycle"/> seam.
    /// Stub: compiles, does nothing useful.
    /// </summary>
    internal sealed class LifecycleController
    {
        public LifecycleController(
            INativeLifecycle native,
            NativePlatform? platform,
            IScheduler scheduler,
            IRuntimeProbe probe,
            string wrapperVersion,
            Architecture architecture)
        {
        }

        public BugseeStatus Status => BugseeStatus.NotLaunched;

        public bool IsLaunched => false;

        public void AddStatusChanged(EventHandler<BugseeStatusChangedEventArgs> handler)
        {
        }

        public void RemoveStatusChanged(EventHandler<BugseeStatusChangedEventArgs> handler)
        {
        }

        public void AddLifecycleEvent(EventHandler<BugseeLifecycleEventArgs> handler)
        {
        }

        public void RemoveLifecycleEvent(EventHandler<BugseeLifecycleEventArgs> handler)
        {
        }

        public void SetLifecycleHandler(BugseeLifecycleEventHandler? handler)
        {
        }

        public Task<LaunchResult> LaunchAsync(string? token, BugseeLaunchOptions? options) => Task.FromResult(LaunchResult.Unsupported);

        public Task StopAsync() => Task.CompletedTask;

        public Task<LaunchResult> RelaunchAsync(BugseeLaunchOptions? options) => Task.FromResult(LaunchResult.Unsupported);

        public Task<bool> WaitUntilLaunchedAsync(TimeSpan? timeout, CancellationToken cancellationToken) => Task.FromResult(false);

        public Task<bool> DeleteCollectedDataAsync(bool includingIntermediate, bool includingBundles) => Task.FromResult(false);

        public IReadOnlyDictionary<string, object> GetLaunchOptions(bool host) => new Dictionary<string, object>();

        public BugseeVersionInfo Version => new BugseeVersionInfo(string.Empty, string.Empty, null);
    }
}
