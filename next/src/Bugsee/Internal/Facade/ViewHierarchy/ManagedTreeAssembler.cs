using System;

namespace BugseePlugin.Internal.Facade.ViewHierarchy
{
    /// <summary>
    /// The neutral core of the managed view tree (design 5): collect, probe, assemble. Pure managed code over the
    /// <see cref="IBugseeViewNode"/> interface and the probe seam, so it is tested on the host with fakes.
    /// </summary>
    internal sealed class ManagedTreeAssembler
    {
        private readonly IGeometryProbe _probe;
        private readonly ISecureRegions _secure;
        private readonly IWalkClock _clock;
        private readonly ViewTreeLimits _limits;

        public ManagedTreeAssembler(IGeometryProbe probe, ISecureRegions secure, IWalkClock clock, ViewTreeLimits? limits = null)
        {
            _probe = probe ?? throw new ArgumentNullException(nameof(probe));
            _secure = secure ?? throw new ArgumentNullException(nameof(secure));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _limits = limits ?? ViewTreeLimits.Default;
        }

        /// <summary>The payload JSON, or null when there is nothing to report. Lets a probe exception escape (the source answers null).</summary>
        public string? Build(IBugseeViewHierarchyProvider provider) => null;
    }
}
