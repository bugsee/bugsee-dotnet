using System;
using System.Linq;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.ViewHierarchy
{
    /// <summary>
    /// The managed answer to the SDK's <c>requestData("vh")</c> (design 4): gates, then the walk, one reply. It runs on the
    /// caller's (main) thread and replies before <see cref="Capture"/> returns, so the SDK's own timer never starts. It never
    /// hops, waits or blocks, and nothing it does can throw into the SDK.
    /// </summary>
    internal sealed class ManagedTreeSource : IViewHierarchySource
    {
        private readonly Func<IBugseeViewHierarchyProvider?> _provider;
        private readonly IViewHierarchyHost _host;
        private readonly IGeometryProbe _probe;
        private readonly ISecureRegions _secure;
        private readonly IWalkClock _clock;
        private readonly ViewTreeLimits? _limits;

        public ManagedTreeSource(
            Func<IBugseeViewHierarchyProvider?> provider,
            IViewHierarchyHost host,
            IGeometryProbe probe,
            ISecureRegions secure,
            IWalkClock? clock = null,
            ViewTreeLimits? limits = null)
        {
            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _probe = probe ?? throw new ArgumentNullException(nameof(probe));
            _secure = secure ?? throw new ArgumentNullException(nameof(secure));
            _clock = clock ?? new StopwatchWalkClock();
            _limits = limits;
        }

        public void Capture(Action<string?> reply)
        {
            if (reply == null)
            {
                return;
            }

            string? answer = null;
            try
            {
                answer = Walk();
            }
            catch (Exception ex)
            {
                // The last-resort backstop: the SDK is answered without a managed tree, the developer is told the class only.
                FacadeDiagnostics.Warn(SafeError.Describe("The view-hierarchy walk", ex) + " The SDK was answered without a managed tree.");
            }

            try
            {
                reply(answer);
            }
            catch (Exception)
            {
                // the SDK's callback must not unwind into the walk; nothing from it is kept
            }
        }

        private string? Walk()
        {
            if (!_host.IsOnMainThread())
            {
                return null; // a hop would make the reply asynchronous: the SDK would lose it on some paths
            }
            if (_host.IsBlackout())
            {
                return null;
            }
            var provider = _provider();
            if (provider == null)
            {
                return null;
            }

            var assembler = new ManagedTreeAssembler(_probe, _secure, _clock, _limits);
            try
            {
                return assembler.Build(provider);
            }
            finally
            {
                var faulted = assembler.FaultedMembers;
                if (faulted.Count > 0)
                {
                    FacadeDiagnostics.WarnOnce(
                        "view-hierarchy-faulted-members",
                        "view hierarchy: these members of your IBugseeViewNode or IBugseeViewHierarchyProvider threw: "
                        + string.Join(", ", faulted.OrderBy(x => x, StringComparer.Ordinal))
                        + ". The affected nodes were reduced or dropped (fail closed).");
                }
            }
        }
    }
}
