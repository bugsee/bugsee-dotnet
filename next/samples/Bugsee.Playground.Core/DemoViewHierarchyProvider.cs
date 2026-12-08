using BugseePlugin;

namespace Bugsee.Playground.Core;

/// <summary>
/// A tiny <see cref="IBugseeViewHierarchyProvider"/> for the Reports tab: one window, one page, two views and a secure box.
/// Shows what the extension point needs (<c>Bugsee.Maui</c> installs a real one for the MAUI tree). No text of any view is exposed.
/// </summary>
public sealed class DemoViewHierarchyProvider : IBugseeViewHierarchyProvider
{
    public string Framework => "playground";
    public string? FrameworkVersion => "1.0";
    public string RootTypeName => "Bugsee.Playground.DemoApplication";

    public IReadOnlyList<IBugseeViewNode> GetRoots() => new IBugseeViewNode[]
    {
        new Node(BugseeViewNodeKind.Window, "Demo.Window", children: new IBugseeViewNode[]
        {
            new Node(BugseeViewNodeKind.Page, "Demo.Page", "demo.page", children: new IBugseeViewNode[]
            {
                new Node(BugseeViewNodeKind.View, "Demo.Title", "demo.title"),
                new Node(BugseeViewNodeKind.View, "Demo.Image", "demo.image", content: BugseeViewContentKind.Image),
                new Node(BugseeViewNodeKind.View, "Demo.CardEntry", "demo.card", secure: true),
            }),
        }),
    };

    private sealed class Node : IBugseeViewNode
    {
        public Node(BugseeViewNodeKind kind, string typeName, string? automationId = null, IReadOnlyList<IBugseeViewNode>? children = null,
            BugseeViewContentKind content = BugseeViewContentKind.None, bool secure = false)
        {
            Kind = kind;
            TypeName = typeName;
            AutomationId = automationId;
            Children = children ?? Array.Empty<IBugseeViewNode>();
            Content = content;
            IsSecureBoundary = secure;
        }

        public BugseeViewNodeKind Kind { get; }
        public string TypeName { get; }
        public string? BaseTypeName => null;
        public string? AutomationId { get; }
        public string? StyleId => null;
        public bool IsVisible => true;
        public double Opacity => 1;
        public bool IsEnabled => true;
        public bool InputTransparent => false;
        public int ZIndex => 0;
        public bool IsSecureBoundary { get; }
        public BugseeViewContentKind Content { get; }
        public object? PlatformHandle => null;
        public IReadOnlyList<IBugseeViewNode> Children { get; }
    }
}
