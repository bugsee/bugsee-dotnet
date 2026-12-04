using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Adapters.Droid;

namespace BugseePlugin.Internal.Facade.ViewHierarchy
{
    /// <summary>Plain net8.0: no native SDK, nothing is asked and nothing can be answered.</summary>
    internal sealed class NeutralViewHierarchy : INativeViewHierarchy
    {
        public static NeutralViewHierarchy Instance { get; } = new NeutralViewHierarchy();

        public bool CaptureNow() => false;

        public void SetManagedSource(IViewHierarchySource? source)
        {
        }

        public IViewHierarchyHost Host { get; } = new NeutralHost();

        public IGeometryProbe Probe { get; } = new NeutralProbe();

        public ISecureRegions SecureRegions { get; } = new NeutralSecureRegions();

        private sealed class NeutralHost : IViewHierarchyHost
        {
            public bool IsOnMainThread() => false;

            public bool IsBlackout() => false;
        }

        private sealed class NeutralProbe : IGeometryProbe
        {
            public BoundsRounding Rounding => BoundsRounding.Integer;

            public ProbeResult[] Probe(IReadOnlyList<object> handles) => new ProbeResult[handles.Count]; // Ok = false: nothing is on screen
        }

        private sealed class NeutralSecureRegions : ISecureRegions
        {
            public IReadOnlyList<ScreenRect> Snapshot() => Array.Empty<ScreenRect>();
        }
    }
}
