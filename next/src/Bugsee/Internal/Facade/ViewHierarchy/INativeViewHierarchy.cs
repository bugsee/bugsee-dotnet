using BugseePlugin.Internal.Adapters.Droid;

namespace BugseePlugin.Internal.Facade.ViewHierarchy
{
    /// <summary>What the walk needs to know about the moment it runs: the platform's main thread and blackout state.</summary>
    internal interface IViewHierarchyHost
    {
        /// <summary>True on the platform's main (UI) thread. The walk answers only there: a hop would make the reply asynchronous.</summary>
        bool IsOnMainThread();

        /// <summary>True while a blackout is on (Android). iOS has no blackout read here: the SDK checks it before it asks.</summary>
        bool IsBlackout();
    }

    /// <summary>
    /// The seam of the view-hierarchy area (docs/facade/design-rules.md, "Seams"). Phase (b) of the module implements it
    /// per platform under Platforms/&lt;P&gt;/Facade/ViewHierarchy; the plain-net8.0 one is <see cref="NeutralViewHierarchy"/>
    /// and a recording fake lives in tests/Bugsee.Tests/Facade/ViewHierarchy.
    /// </summary>
    internal interface INativeViewHierarchy
    {
        /// <summary>Native <c>captureViewHierarchy</c>: asks the SDK to capture the hierarchy now. False when it could not be asked.</summary>
        bool CaptureNow();

        /// <summary>Registers (or, with null, removes) the managed source the SDK's <c>requestData("vh")</c> is answered from.</summary>
        void SetManagedSource(IViewHierarchySource? source);

        IViewHierarchyHost Host { get; }

        IGeometryProbe Probe { get; }

        ISecureRegions SecureRegions { get; }
    }
}
