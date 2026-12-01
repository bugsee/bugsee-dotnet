using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using BugseePlugin.Internal.Facade.ViewHierarchy;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

/// <summary>
/// A fake UI node: managed attributes, the native geometry its probe handle reports, per-member throw switches and read
/// counters (to prove that identifiers of hidden or secure nodes are never read and children below a boundary never enumerated).
/// </summary>
internal sealed class FakeNode : IBugseeViewNode
{
    private readonly HashSet<string> _throws = new();
    private readonly Dictionary<string, int> _reads = new();

    public FakeNode(string type = "MyApp.Thing", BugseeViewNodeKind kind = BugseeViewNodeKind.View)
    {
        TypeNameValue = type;
        KindValue = kind;
        Handle = this;
    }

    public List<FakeNode> Kids { get; } = new();
    public Func<IReadOnlyList<IBugseeViewNode>>? ChildrenOverride { get; set; }

    // managed
    public string TypeNameValue { get; set; }
    public BugseeViewNodeKind KindValue { get; set; }
    public string? BaseType { get; set; }
    public string? Automation { get; set; }
    public string? Style { get; set; }
    public bool Visible { get; set; } = true;
    public double OpacityValue { get; set; } = 1;
    public bool Enabled { get; set; } = true;
    public bool InputTransparentValue { get; set; }
    public int Z { get; set; }
    public bool Secure { get; set; }
    public BugseeViewContentKind ContentValue { get; set; }
    public object? Handle { get; set; }

    // what the probe reports for this node's handle
    public double X { get; set; }
    public double Y { get; set; }
    public double W { get; set; } = 100;
    public double H { get; set; } = 100;
    public bool Attached { get; set; } = true;
    public bool Shown { get; set; } = true;
    public float Alpha { get; set; } = 1f;
    public bool Clips { get; set; }
    public bool NativeSecure { get; set; }
    public bool WindowSecure { get; set; }
    public string? NativeClassValue { get; set; }
    public bool ProbeOk { get; set; } = true;

    public FakeNode At(double x, double y, double w, double h)
    {
        X = x;
        Y = y;
        W = w;
        H = h;
        return this;
    }

    public FakeNode Add(params FakeNode[] kids)
    {
        Kids.AddRange(kids);
        return this;
    }

    public FakeNode ThrowOn(params string[] members)
    {
        foreach (var m in members) _throws.Add(m);
        return this;
    }

    public int Reads(string member) => _reads.TryGetValue(member, out var n) ? n : 0;

    /// <summary>The deepest call stack seen at any member read while <see cref="RecordFrames"/> was on.</summary>
    public int MaxFrames { get; private set; }
    public bool RecordFrames { get; set; }

    private T Get<T>(string member, T value)
    {
        _reads[member] = Reads(member) + 1;
        if (RecordFrames)
        {
            MaxFrames = Math.Max(MaxFrames, new System.Diagnostics.StackTrace().FrameCount);
        }
        if (_throws.Contains(member))
        {
            throw new InvalidOperationException("SECRET-VIEW-TEXT in " + member);
        }
        return value;
    }

    public BugseeViewNodeKind Kind => Get(nameof(Kind), KindValue);
    public string TypeName => Get(nameof(TypeName), TypeNameValue);
    public string? BaseTypeName => Get(nameof(BaseTypeName), BaseType);
    public string? AutomationId => Get(nameof(AutomationId), Automation);
    public string? StyleId => Get(nameof(StyleId), Style);
    public bool IsVisible => Get(nameof(IsVisible), Visible);
    public double Opacity => Get(nameof(Opacity), OpacityValue);
    public bool IsEnabled => Get(nameof(IsEnabled), Enabled);
    public bool InputTransparent => Get(nameof(InputTransparent), InputTransparentValue);
    public int ZIndex => Get(nameof(ZIndex), Z);
    public bool IsSecureBoundary => Get(nameof(IsSecureBoundary), Secure);
    public BugseeViewContentKind Content => Get(nameof(Content), ContentValue);
    public object? PlatformHandle => Get(nameof(PlatformHandle), Handle);

    public IReadOnlyList<IBugseeViewNode> Children =>
        Get(nameof(Children), (ChildrenOverride != null ? ChildrenOverride() : Kids.Cast<IBugseeViewNode>().ToList()));
}

internal sealed class FakeProvider : IBugseeViewHierarchyProvider
{
    public FakeProvider(params FakeNode[] roots) => Roots = roots.ToList();

    public List<FakeNode> Roots { get; }
    private string _framework = "maui";
    private string? _version = "9.0.120";
    private string _rootType = "Microsoft.Maui.Controls.Application";

    public string Framework { get => ThrowOnFacts ? throw new InvalidOperationException("SECRET") : _framework; set => _framework = value; }
    public string? FrameworkVersion { get => ThrowOnFacts ? throw new InvalidOperationException("SECRET") : _version; set => _version = value; }
    public string RootTypeName { get => ThrowOnFacts ? throw new InvalidOperationException("SECRET") : _rootType; set => _rootType = value; }
    public bool ThrowOnRoots { get; set; }
    public bool ThrowOnFacts { get; set; }

    public IReadOnlyList<IBugseeViewNode> GetRoots() =>
        ThrowOnRoots ? throw new InvalidOperationException("SECRET") : Roots.Cast<IBugseeViewNode>().ToList();
}

/// <summary>Reads what each FakeNode says its native view looks like. Counts crossings.</summary>
internal sealed class FakeProbe : IGeometryProbe
{
    public BoundsRounding Rounding { get; set; } = BoundsRounding.Integer;
    public int Calls { get; private set; }
    public int HandlesSeen { get; private set; }
    public bool Throw { get; set; }
    public Func<IReadOnlyList<object>, ProbeResult[]>? Override { get; set; }

    public ProbeResult[] Probe(IReadOnlyList<object> handles)
    {
        Calls++;
        HandlesSeen += handles.Count;
        if (Throw) throw new InvalidOperationException("SECRET-NATIVE");
        if (Override != null) return Override(handles);
        return handles.Select(h => h is FakeNode n
            ? new ProbeResult(n.ProbeOk, n.Attached, n.Shown, n.X, n.Y, n.W, n.H, n.Alpha, n.Clips, n.NativeSecure, n.WindowSecure, n.NativeClassValue)
            : default).ToArray();
    }
}

internal sealed class FakeClock : IWalkClock
{
    private double _now;

    /// <summary>Added after every read, so a long walk consumes time deterministically.</summary>
    public double StepMs { get; set; }

    public double NowMs
    {
        get
        {
            var v = _now;
            _now += StepMs;
            return v;
        }
    }
}

internal sealed class FakeSecure : ISecureRegions
{
    public List<ScreenRect> Rects { get; } = new();
    public bool Throw { get; set; }
    public int Calls { get; private set; }

    public IReadOnlyList<ScreenRect> Snapshot() => Calls++ >= 0 && Throw ? throw new InvalidOperationException("SECRET") : Rects.ToList();
}

/// <summary>Everything a walk needs, with fakes, and the parsed result.</summary>
internal sealed class WalkHarness
{
    public FakeProbe Probe { get; } = new();
    public FakeSecure Secure { get; } = new();
    public FakeClock Clock { get; } = new();
    public ViewTreeLimits? Limits { get; set; }

    public string? Run(FakeProvider provider) =>
        new ManagedTreeAssembler(Probe, Secure, Clock, Limits).Build(provider);

    public string? Run(params FakeNode[] roots) => Run(new FakeProvider(roots));

    /// <summary>A window root holding the given children (the usual shape of a test).</summary>
    public static FakeNode Window(params FakeNode[] kids) =>
        new FakeNode("MyApp.MainWindow", BugseeViewNodeKind.Window).At(0, 0, 1080, 2400).Add(kids);

    public static JsonElement Parse(string? json)
    {
        Assert.NotNull(json);
        return JsonDocument.Parse(json!, new JsonDocumentOptions { MaxDepth = 2000 }).RootElement.Clone();
    }

    private static class Assert
    {
        public static void NotNull(object? o)
        {
            if (o == null) throw new Xunit.Sdk.XunitException("the walk answered null, a payload was expected");
        }
    }

    public static IEnumerable<JsonElement> Subitems(JsonElement node) =>
        node.TryGetProperty("subitems", out var s) ? s.EnumerateArray().ToList() : Enumerable.Empty<JsonElement>();

    public static IEnumerable<JsonElement> All(JsonElement node)
    {
        yield return node;
        foreach (var c in Subitems(node))
            foreach (var d in All(c))
                yield return d;
    }

    public static string? Opt(JsonElement node, string key) =>
        node.TryGetProperty("options", out var o) && o.TryGetProperty(key, out var v) ? v.ToString() : null;
}
