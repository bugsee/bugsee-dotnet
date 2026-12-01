using System.Collections.Generic;

namespace BugseePlugin
{
    /// <summary>
    /// Extension point: supplies the app's own UI tree (for example the .NET MAUI element tree, installed by the
    /// <c>Bugsee.Maui</c> package) to the view-hierarchy walk that answers the native SDK's request. The walk runs
    /// synchronously on the main thread inside that request, so a provider must be quick and must not block, wait for
    /// another thread, create views or trigger layout; it should only read what exists.
    /// </summary>
    /// <remarks>Without a native SDK: stored and never invoked.</remarks>
    public interface IBugseeViewHierarchyProvider
    {
        /// <summary>The UI framework's short name, for example "maui". Sent as <c>options.framework</c>.</summary>
        string Framework { get; }

        /// <summary>The UI framework's version, or null. Sent as <c>options.framework_version</c>.</summary>
        string? FrameworkVersion { get; }

        /// <summary>The type name of the application object, sent as the root node's class name.</summary>
        string RootTypeName { get; }

        /// <summary>The top-level windows, back to front. An empty list (or a throw) answers the SDK with nothing.</summary>
        IReadOnlyList<IBugseeViewNode> GetRoots();
    }
}
