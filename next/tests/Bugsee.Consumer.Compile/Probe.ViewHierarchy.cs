// Old-style customer code for the view-hierarchy area (module P6), plus the extension point a UI framework package uses.
using System.Collections.Generic;
using BugseePlugin;

namespace MyApp
{
    internal sealed class ProbeNode : IBugseeViewNode
    {
        public BugseeViewNodeKind Kind => BugseeViewNodeKind.Window;
        public string TypeName => "MyApp.MainWindow";
        public string? BaseTypeName => null;
        public string? AutomationId => null;
        public string? StyleId => null;
        public bool IsVisible => true;
        public double Opacity => 1;
        public bool IsEnabled => true;
        public bool InputTransparent => false;
        public int ZIndex => 0;
        public bool IsSecureBoundary => false;
        public BugseeViewContentKind Content => BugseeViewContentKind.None;
        public object? PlatformHandle => null;
        public IReadOnlyList<IBugseeViewNode> Children => new IBugseeViewNode[0];
    }

    internal sealed class ProbeProvider : IBugseeViewHierarchyProvider
    {
        public string Framework => "custom";
        public string? FrameworkVersion => null;
        public string RootTypeName => "MyApp.App";
        public IReadOnlyList<IBugseeViewNode> GetRoots() => new IBugseeViewNode[] { new ProbeNode() };
    }

    internal static class ViewHierarchyProbe
    {
        internal static void Run()
        {
            Bugsee.CaptureViewHierarchy();
            Bugsee.SetViewHierarchyProvider(new ProbeProvider());
            Bugsee.GetInstance().SetViewHierarchyProvider(null);
        }
    }
}
