using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Facade.ViewHierarchy;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

internal sealed class FakeHost : IViewHierarchyHost
{
    public bool OnMain { get; set; } = true;
    public bool Blackout { get; set; }
    public bool ThrowOnMain { get; set; }
    public bool ThrowOnBlackout { get; set; }

    public bool IsOnMainThread() => ThrowOnMain ? throw new InvalidOperationException("SECRET") : OnMain;

    public bool IsBlackout() => ThrowOnBlackout ? throw new InvalidOperationException("SECRET") : Blackout;
}

/// <summary>Records what the facade asked of the native side and can be told to throw.</summary>
internal sealed class FakeNativeViewHierarchy : INativeViewHierarchy
{
    public FakeHost HostFake { get; } = new();
    public FakeProbe ProbeFake { get; } = new();
    public FakeSecure SecureFake { get; } = new();
    public int CaptureCalls { get; private set; }
    public List<IViewHierarchySource?> SourcesSet { get; } = new();
    public bool ThrowOnCapture { get; set; }
    public bool ThrowOnSetSource { get; set; }

    public IViewHierarchySource? CurrentSource => SourcesSet.Count == 0 ? null : SourcesSet[^1];

    public bool CaptureNow()
    {
        CaptureCalls++;
        return ThrowOnCapture ? throw new InvalidOperationException("SECRET-NATIVE") : true;
    }

    public void SetManagedSource(IViewHierarchySource? source)
    {
        SourcesSet.Add(source);
        if (ThrowOnSetSource) throw new InvalidOperationException("SECRET-NATIVE");
    }

    public IViewHierarchyHost Host => HostFake;
    public IGeometryProbe Probe => ProbeFake;
    public ISecureRegions SecureRegions => SecureFake;
}
