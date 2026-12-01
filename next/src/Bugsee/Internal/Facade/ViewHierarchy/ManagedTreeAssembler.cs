using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BugseePlugin.Internal.Facade.ViewHierarchy
{
    /// <summary>
    /// The neutral core of the managed view tree (design 5): collect, probe, assemble. Pure managed code over the
    /// <see cref="IBugseeViewNode"/> interface and the probe seam, so it is tested on the host with fakes.
    /// Phase 1 (collect) walks the provider's nodes iteratively and prunes by managed flags; phase 2 (probe) makes ONE
    /// native call for every handle; phase 3 (assemble) decides what is emitted, with what, and writes the JSON.
    /// </summary>
    internal sealed class ManagedTreeAssembler
    {
        private static readonly Regex ClassNameShape = new Regex("^[A-Za-z_][A-Za-z0-9_.+]*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private const double HiddenOpacity = 0.001;

        private readonly IGeometryProbe _probe;
        private readonly ISecureRegions _secure;
        private readonly IWalkClock _clock;
        private readonly ViewTreeLimits _limits;
        private IReadOnlyCollection<string> _lastFaults = Array.Empty<string>();

        public ManagedTreeAssembler(IGeometryProbe probe, ISecureRegions secure, IWalkClock clock, ViewTreeLimits? limits = null)
        {
            _probe = probe ?? throw new ArgumentNullException(nameof(probe));
            _secure = secure ?? throw new ArgumentNullException(nameof(secure));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _limits = limits ?? ViewTreeLimits.Default;
        }

        /// <summary>The names of the node members that threw during the last <see cref="Build"/> (names only, never what they said).</summary>
        public IReadOnlyCollection<string> FaultedMembers => _lastFaults;

        /// <summary>The payload JSON, or null when there is nothing to report. Lets a probe exception escape (the source answers null).</summary>
        public string? Build(IBugseeViewHierarchyProvider provider)
        {
            var started = _clock.NowMs;
            var top = new Collected(null, null);
            var walk = new Walk(top, started);
            _lastFaults = walk.Faults;
            IReadOnlyList<IBugseeViewNode>? roots;
            try
            {
                roots = provider.GetRoots();
            }
            catch (Exception)
            {
                walk.Faults.Add("GetRoots");
                return null;
            }
            if (roots == null || roots.Count == 0)
            {
                return null;
            }

            // Phase 1: collect.
            var handles = new List<object>();
            var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
            var visited = 0;
            var stack = new Stack<(IBugseeViewNode Node, Collected Parent, int Depth)>();
            for (var i = roots.Count - 1; i >= 0; i--)
            {
                if (roots[i] != null)
                {
                    stack.Push((roots[i], top, 1));
                }
            }
            while (stack.Count > 0)
            {
                var (node, parent, depth) = stack.Pop();
                if (parent != top)
                {
                    // The windows are exempt: whatever a limit cuts, the reply still names the root and its windows.
                    if (depth > _limits.MaxDepth)
                    {
                        walk.Truncate(parent);
                        continue;
                    }
                    if (visited >= _limits.MaxVisited || OutOfTime(walk))
                    {
                        walk.Truncate(parent);
                        break; // every node still on the stack hangs off the chain just marked
                    }
                }
                if (!seen.Add(node))
                {
                    continue; // a cycle, or a node reachable twice: reported once
                }
                visited++;
                if (!walk.Read(node, static n => n.IsVisible, false, "IsVisible"))
                {
                    continue;
                }
                var opacity = walk.Read(node, static n => n.Opacity, 0d, "Opacity");
                if (!(opacity > HiddenOpacity) || opacity > double.MaxValue)
                {
                    continue; // hidden, or an opacity that is not a number
                }
                var kind = walk.Read(node, static n => n.Kind, (BugseeViewNodeKind)(-1), "Kind");
                if (!Enum.IsDefined(typeof(BugseeViewNodeKind), kind))
                {
                    continue; // a node that cannot say what it is is dropped with its subtree
                }
                var handle = walk.Read(node, static n => n.PlatformHandle, null, "PlatformHandle");
                if (handle == null && kind != BugseeViewNodeKind.Composite)
                {
                    continue;
                }

                var c = new Collected(node, parent) { Kind = kind, Secure = walk.Read(node, static n => n.IsSecureBoundary, true, "IsSecureBoundary") };
                parent.Kids.Add(c);
                if (handle != null)
                {
                    c.HandleIndex = handles.Count;
                    handles.Add(handle);
                }

                if (c.Secure)
                {
                    continue; // a secure boundary is reported alone: its children are never even enumerated
                }
                var content = walk.Read(node, static n => n.Content, BugseeViewContentKind.None, "Content");
                if (content != BugseeViewContentKind.None && content != BugseeViewContentKind.Image)
                {
                    continue; // content that is not made of views is a leaf: its inside is never walked
                }
                var children = ReadChildren(node, walk);
                if (children == null)
                {
                    walk.Truncate(c); // the children cannot be known: the node stays as a marked leaf
                    continue;
                }
                for (var i = children.Count - 1; i >= 0; i--)
                {
                    stack.Push((children[i].Node, c, depth + 1));
                }
            }

            // Phase 2: probe, one crossing.
            var results = handles.Count == 0 ? Array.Empty<ProbeResult>() : _probe.Probe(handles);
            if (results == null || results.Length != handles.Count)
            {
                walk.Faults.Add("Probe");
                return null; // a probe that does not answer for every handle cannot be trusted for any
            }

            // Phase 3: assemble.
            var regions = ReadRegions();
            var windows = new List<Emitted>();
            foreach (var c in top.Kids)
            {
                Assemble(c, results, Clip.Unbounded, regions, walk, windows);
            }
            if (windows.Count == 0)
            {
                return null;
            }

            var root = new Emitted
            {
                ClassName = ClassNameOf(ReadFact(provider, static p => p.RootTypeName, walk, "RootTypeName"), null),
                Rect = Union(windows),
            };
            root.Options.Add(("kind", "root"));
            var framework = ReadFact(provider, static p => p.Framework, walk, "Framework");
            if (framework != null && FrameworkShape.IsMatch(framework))
            {
                root.Options.Add(("framework", framework));
            }
            var version = ReadFact(provider, static p => p.FrameworkVersion, walk, "FrameworkVersion");
            if (version != null && VersionShape.IsMatch(version))
            {
                root.Options.Add(("framework_version", version));
            }
            if (walk.Any)
            {
                root.Options.Add(("truncated", true));
            }
            root.Options.Add(("walk_ms", Math.Round(_clock.NowMs - started, 1)));
            root.Kids.AddRange(windows);

            var json = Write(root, _probe.Rounding);
            if (Encoding.UTF8.GetByteCount(json) <= _limits.MaxBytes)
            {
                return json;
            }

            // Over the size cap: the root and its windows only, marked.
            foreach (var w in windows)
            {
                w.Kids.Clear();
                w.Truncated = true;
            }
            if (!walk.Any)
            {
                root.Options.Insert(root.Options.Count - 1, ("truncated", true));
            }
            json = Write(root, _probe.Rounding);
            return Encoding.UTF8.GetByteCount(json) <= _limits.MaxBytes ? json : null;
        }

        /// <summary>
        /// Decides one collected node and everything below it. It adds to <paramref name="into"/> either the node (with what it
        /// holds), or, when the node itself is off screen but not clipping, the nodes that came back on screen below it, or nothing.
        /// The walk keeps its own stack of open nodes: the depth of the tree never becomes the depth of the call stack
        /// (a stack overflow cannot be caught, and the iOS main thread has 1 MB).
        /// </summary>
        private void Assemble(Collected root, ProbeResult[] results, Clip clip, Regions regions, Walk walk, List<Emitted> into)
        {
            var open = new Stack<Open>();
            Descend(root, clip, into, results, regions, walk, open);
            while (open.Count > 0)
            {
                var f = open.Peek();
                if (f.Next < f.Source.Kids.Count)
                {
                    var k = f.Source.Kids[f.Next++];
                    Descend(k, f.ChildClip, f.Target, results, regions, walk, open);
                    continue;
                }
                open.Pop();
                if (f.E != null)
                {
                    Finish(f, regions, walk);
                }
            }
        }

        /// <summary>One open node: its kids are still to be visited, then (when it is emitted itself) it is finished.</summary>
        private sealed class Open
        {
            public Collected Source = null!;
            public Emitted? E;                // null: the node is not emitted, its kids go straight to the parent's list
            public Clip ChildClip;
            public Rect? NodeRect;
            public List<Emitted> Target = null!;
            public List<Emitted> Into = null!;
            public int Next;
        }

        /// <summary>Everything the recursive walk did before it visited the kids; pushes a frame when there are kids to visit.</summary>
        private void Descend(Collected c, Clip clip, List<Emitted> into, ProbeResult[] results, Regions regions, Walk walk, Stack<Open> open)
        {
            var node = c.Node!;
            var e = new Emitted();
            var childClip = clip;
            Rect? nodeRect = null;
            var topLevel = c.Parent == walk.Top;
            if (!topLevel && (walk.Stopped || OutOfTime(walk)))
            {
                walk.Truncate(c.Parent);
                walk.Stopped = true;
                return;
            }
            if (c.HandleIndex < 0 && c.Secure)
            {
                if (Reserve(c, walk))
                {
                    EmitSecure(node, null, null, walk, into);
                }
                return;
            }
            if (c.HandleIndex >= 0)
            {
                var r = results[c.HandleIndex];
                if (!r.Ok || !r.Attached || !r.Shown || r.Alpha <= (float)HiddenOpacity || r.WindowSecure)
                {
                    return;
                }
                var secure = c.Secure || r.NativeSecure;

                Rect? rect = null;
                if (IsFinite(r.X) && IsFinite(r.Y) && IsFinite(r.Width) && IsFinite(r.Height))
                {
                    rect = new Rect(r.X, r.Y, r.Width, r.Height);
                }

                var onScreen = rect == null || clip.Admits(rect.Value);
                if (!onScreen)
                {
                    if (secure || c.Kind == BugseeViewNodeKind.Page || r.ClipsChildren)
                    {
                        return;
                    }

                    // Not emitted itself; what a translated or re-parented child shows is still on screen.
                    open.Push(new Open { Source = c, E = null, ChildClip = clip, Target = into, Into = into });
                    return;
                }

                if (!Reserve(c, walk))
                {
                    return;
                }
                if (secure)
                {
                    EmitSecure(node, rect, r.NativeClass, walk, into);
                    return;
                }

                e.Rect = rect;
                nodeRect = rect;
                if (rect != null)
                {
                    childClip = c.Kind == BugseeViewNodeKind.Window
                        ? Clip.Of(rect.Value)
                        : (r.ClipsChildren ? clip.Intersect(rect.Value) : clip);
                }
                if (r.NativeClass != null && NativeClassShape.IsMatch(r.NativeClass))
                {
                    e.Options.Add(("native_class", r.NativeClass));
                }
            }

            if (c.HandleIndex < 0 && !Reserve(c, walk))
            {
                return; // a composite takes its slot like any node, and gives it back when it has nothing to show
            }

            open.Push(new Open { Source = c, E = e, ChildClip = childClip, NodeRect = nodeRect, Target = e.Kids, Into = into });
        }

        /// <summary>What the recursive walk did after it had visited the kids.</summary>
        private void Finish(Open f, Regions regions, Walk walk)
        {
            var c = f.Source;
            var node = c.Node!;
            var e = f.E!;
            var into = f.Into;
            var nodeRect = f.NodeRect;

            if (c.Kind == BugseeViewNodeKind.Composite)
            {
                if (e.Kids.Count == 0)
                {
                    walk.Emitted--;
                    return;
                }
                e.Rect = Union(e.Kids);
                e.Options.Insert(0, ("kind", "composite"));
            }
            if (c.Kind == BugseeViewNodeKind.Window)
            {
                e.Options.Insert(0, ("kind", "window"));
            }

            var typeName = walk.Read(node, static n => n.TypeName, null, "TypeName");
            var baseName = walk.Read(node, static n => n.BaseTypeName, null, "BaseTypeName");
            e.ClassName = ClassNameOf(typeName, baseName);
            if (baseName != null && ClassNameShape.IsMatch(baseName) && baseName.Length <= 120 && !string.Equals(baseName, e.ClassName, StringComparison.Ordinal))
            {
                e.BaseClassName = baseName;
            }

            var opacity = walk.Read(node, static n => n.Opacity, 1d, "Opacity");
            if (opacity < 1)
            {
                e.Options.Add(("alpha", Math.Round(opacity, 3)));
            }
            if (!walk.Read(node, static n => n.IsEnabled, true, "IsEnabled"))
            {
                e.Options.Add(("enabled", false));
            }
            if (walk.Read(node, static n => n.InputTransparent, false, "InputTransparent"))
            {
                e.Options.Add(("input_transparent", true));
            }
            var z = walk.Read(node, static n => n.ZIndex, 0, "ZIndex");
            if (z != 0)
            {
                e.Options.Add(("z_index", z));
            }
            var content = ContentKindName(walk.Read(node, static n => n.Content, BugseeViewContentKind.None, "Content"));
            if (content != null)
            {
                e.Options.Add(("content_kind", content));
            }
            if (!regions.Intersects(nodeRect))
            {
                var automation = CleanAutomationId(walk.Read(node, static n => n.AutomationId, null, "AutomationId"));
                if (automation != null)
                {
                    e.Options.Add(("automation_id", automation));
                }
                var name = CleanName(walk.Read(node, static n => n.StyleId, null, "StyleId"));
                if (name != null)
                {
                    e.Options.Add(("name", name));
                }
            }
            e.Truncated = c.Truncated;
            into.Add(e);
        }

        /// <summary>Takes one emitted-node slot in pre-order; at the cap the walk stops and the open ancestors are marked.</summary>
        private bool Reserve(Collected c, Walk walk)
        {
            if (c.Parent != walk.Top && walk.Emitted >= _limits.MaxEmitted)
            {
                walk.Truncate(c.Parent);
                walk.Stopped = true;
                return false;
            }
            walk.Emitted++;
            return true;
        }

        private bool OutOfTime(Walk walk) => _clock.NowMs - walk.Started > _limits.TimeBudgetMs;

        private void EmitSecure(IBugseeViewNode node, Rect? rect, string? nativeClass, Walk walk, List<Emitted> into)
        {
            // A secure boundary is one node: class, bounds, the flag. No identifiers, no other options, nothing below.
            var e = new Emitted
            {
                Rect = rect,
                ClassName = ClassNameOf(walk.Read(node, static n => n.TypeName, null, "TypeName"), walk.Read(node, static n => n.BaseTypeName, null, "BaseTypeName")),
            };
            if (nativeClass != null && NativeClassShape.IsMatch(nativeClass))
            {
                e.Options.Add(("native_class", nativeClass));
            }
            e.Options.Add(("secure", true));
            into.Add(e);
        }

        private Regions ReadRegions()
        {
            try
            {
                return new Regions(_secure.Snapshot(), false);
            }
            catch (Exception)
            {
                return new Regions(null, true); // fail closed: treat every node as intersecting
            }
        }

        private static readonly Regex FrameworkShape = new Regex("^[A-Za-z][A-Za-z0-9_.-]{0,31}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex VersionShape = new Regex("^[A-Za-z0-9][A-Za-z0-9_.+-]{0,39}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private static readonly Regex NativeClassShape = new Regex("^[A-Za-z_$][A-Za-z0-9_.$+]{0,199}$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static string? ReadFact(IBugseeViewHierarchyProvider provider, Func<IBugseeViewHierarchyProvider, string?> get, Walk walk, string member)
        {
            try
            {
                return get(provider);
            }
            catch (Exception)
            {
                walk.Faults.Add(member);
                return null;
            }
        }

        /// <summary>The children back to front by z-index (stable), nulls skipped; null when the child list cannot be read.</summary>
        private static List<(IBugseeViewNode Node, int Index, int Z)>? ReadChildren(IBugseeViewNode node, Walk walk)
        {
            try
            {
                var list = node.Children;
                var result = new List<(IBugseeViewNode Node, int Index, int Z)>();
                if (list != null)
                {
                    var index = 0;
                    foreach (var child in list)
                    {
                        if (child != null)
                        {
                            result.Add((child, index++, walk.Read(child, static n => n.ZIndex, 0, "ZIndex")));
                        }
                    }
                }
                return result.OrderBy(t => t.Z).ThenBy(t => t.Index).ToList();
            }
            catch (Exception)
            {
                walk.Faults.Add("Children");
                return null;
            }
        }

        private const int MaxAutomationIdLength = 99;
        private const int MaxNameLength = 64;
        private static readonly Regex NameShape = new Regex("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private static string? CleanAutomationId(string? raw)
        {
            if (string.IsNullOrEmpty(raw) || raw.Length > MaxAutomationIdLength * 4)
            {
                return null;
            }
            var sb = new System.Text.StringBuilder(raw.Length);
            for (var i = 0; i < raw.Length; i++)
            {
                var ch = raw[i];
                if (char.IsHighSurrogate(ch) && i + 1 < raw.Length && char.IsLowSurrogate(raw[i + 1]))
                {
                    sb.Append(ch).Append(raw[++i]);
                }
                else if (char.IsSurrogate(ch))
                {
                    return null; // a lone surrogate cannot be written as JSON text
                }
                else if (!char.IsControl(ch))
                {
                    sb.Append(ch);
                }
            }
            return sb.Length == 0 || sb.Length > MaxAutomationIdLength ? null : sb.ToString();
        }

        private static string? CleanName(string? raw) =>
            raw != null && raw.Length <= MaxNameLength && NameShape.IsMatch(raw) ? raw : null;

        private static string? ContentKindName(BugseeViewContentKind kind) => kind switch
        {
            BugseeViewContentKind.Image => "image",
            BugseeViewContentKind.Web => "web",
            BugseeViewContentKind.Map => "map",
            BugseeViewContentKind.Media => "media",
            BugseeViewContentKind.Drawing => "drawing",
            BugseeViewContentKind.NativeHost => "native_host",
            _ => null,
        };

        private static string ClassNameOf(string? typeName, string? baseName)
        {
            if (typeName != null && typeName.Length <= 120 && ClassNameShape.IsMatch(typeName))
            {
                return typeName;
            }
            if (baseName != null && baseName.Length <= 120 && ClassNameShape.IsMatch(baseName))
            {
                return baseName;
            }
            return "Unknown";
        }

        private static bool IsFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);

        private static Rect? Union(List<Emitted> items)
        {
            double l = double.MaxValue, t = double.MaxValue, r = double.MinValue, b = double.MinValue;
            var any = false;
            foreach (var i in items)
            {
                if (i.Rect is Rect q)
                {
                    any = true;
                    l = Math.Min(l, q.X);
                    t = Math.Min(t, q.Y);
                    r = Math.Max(r, q.X + q.W);
                    b = Math.Max(b, q.Y + q.H);
                }
            }
            return any ? new Rect(l, t, r - l, b - t) : null;
        }

        private static string Write(Emitted root, BoundsRounding rounding)
        {
            var buffer = new ArrayBufferWriter<byte>();
            using (var w = new Utf8JsonWriter(buffer))
            {
                var counter = 0;
                WriteNode(w, root, rounding, ref counter);
            }
            return System.Text.Encoding.UTF8.GetString(buffer.WrittenSpan);
        }

        private static void WriteNode(Utf8JsonWriter w, Emitted n, BoundsRounding rounding, ref int counter)
        {
            w.WriteStartObject();
            w.WriteString("id", (counter++).ToString(System.Globalization.CultureInfo.InvariantCulture));
            w.WriteString("class_name", n.ClassName);
            if (n.BaseClassName != null)
            {
                w.WriteString("base_class_name", n.BaseClassName);
            }
            if (n.Rect is Rect r)
            {
                w.WriteStartArray("bounds");
                WriteBound(w, r.X, rounding);
                WriteBound(w, r.Y, rounding);
                WriteBound(w, r.W, rounding);
                WriteBound(w, r.H, rounding);
                w.WriteEndArray();
            }
            if (n.Options.Count > 0)
            {
                w.WriteStartObject("options");
                foreach (var (key, value) in n.Options)
                {
                    switch (value)
                    {
                        case string s: w.WriteString(key, s); break;
                        case bool b: w.WriteBoolean(key, b); break;
                        case int i: w.WriteNumber(key, i); break;
                        case double d: w.WriteNumber(key, d); break;
                    }
                }
                w.WriteEndObject();
            }
            if (n.Truncated)
            {
                w.WriteBoolean("truncated", true);
            }
            if (n.Kids.Count > 0)
            {
                w.WriteStartArray("subitems");
                foreach (var k in n.Kids)
                {
                    WriteNode(w, k, rounding, ref counter);
                }
                w.WriteEndArray();
            }
            w.WriteEndObject();
        }

        private static void WriteBound(Utf8JsonWriter w, double v, BoundsRounding rounding)
        {
            if (rounding == BoundsRounding.Integer)
            {
                w.WriteNumberValue((long)Math.Round(v, MidpointRounding.AwayFromZero));
            }
            else
            {
                w.WriteNumberValue(Math.Round(v, 2, MidpointRounding.AwayFromZero));
            }
        }

        private readonly record struct Rect(double X, double Y, double W, double H);

        /// <summary>The registered secure rectangles, read once per walk.</summary>
        private readonly struct Regions
        {
            private readonly IReadOnlyList<ScreenRect>? _rects;
            private readonly bool _failed;

            public Regions(IReadOnlyList<ScreenRect>? rects, bool failed)
            {
                _rects = rects;
                _failed = failed;
            }

            /// <summary>True when the node must lose its identifiers: it overlaps a registered rectangle, or that cannot be known.</summary>
            public bool Intersects(Rect? node)
            {
                if (_failed)
                {
                    return true;
                }
                if (_rects == null || _rects.Count == 0)
                {
                    return false;
                }
                if (node is not Rect n)
                {
                    return true;
                }
                foreach (var q in _rects)
                {
                    if (n.X < q.Right && n.X + n.W > q.Left && n.Y < q.Bottom && n.Y + n.H > q.Top)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        /// <summary>The visible region so far: unbounded, a rectangle, or empty (nothing can intersect).</summary>
        private readonly struct Clip
        {
            private readonly Rect? _rect;
            private readonly bool _empty;

            private Clip(Rect? rect, bool empty)
            {
                _rect = rect;
                _empty = empty;
            }

            public static Clip Unbounded => default;

            public static Clip Of(Rect rect) => new Clip(rect, false);

            /// <summary>True when the rectangle overlaps the region with a positive extent (touching an edge is outside).</summary>
            public bool Admits(Rect r)
            {
                if (_empty) return false;
                if (_rect is not Rect c) return true;
                return r.X < c.X + c.W && r.X + r.W > c.X && r.Y < c.Y + c.H && r.Y + r.H > c.Y;
            }

            public Clip Intersect(Rect r)
            {
                if (_empty) return this;
                if (_rect is not Rect c) return Of(r);
                var l = Math.Max(c.X, r.X);
                var t = Math.Max(c.Y, r.Y);
                var right = Math.Min(c.X + c.W, r.X + r.W);
                var bottom = Math.Min(c.Y + c.H, r.Y + r.H);
                return right > l && bottom > t ? Of(new Rect(l, t, right - l, bottom - t)) : new Clip(null, true);
            }
        }

        /// <summary>State of one walk: its start, whether a limit cut it, and the emitted-node count.</summary>
        private sealed class Walk
        {
            public Walk(Collected top, double started)
            {
                Top = top;
                Started = started;
            }

            public Collected Top { get; }
            public double Started { get; }
            public HashSet<string> Faults { get; } = new HashSet<string>(StringComparer.Ordinal);

            /// <summary>Reads one node member under its own guard: a throw is recorded by NAME and the safe fallback is used.</summary>
            public T Read<T>(IBugseeViewNode node, Func<IBugseeViewNode, T> get, T fallback, string member)
            {
                try
                {
                    return get(node);
                }
                catch (Exception)
                {
                    Faults.Add(member);
                    return fallback;
                }
            }
            public bool Any { get; private set; }
            public bool Stopped { get; set; }
            public int Emitted { get; set; }

            /// <summary>A limit cut the walk here: this node and every open ancestor are marked, and so is the root.</summary>
            public void Truncate(Collected? from)
            {
                Any = true;
                for (var x = from; x != null && x != Top; x = x.Parent)
                {
                    x.Truncated = true;
                }
            }
        }

        private sealed class Collected
        {
            public Collected(IBugseeViewNode? node, Collected? parent)
            {
                Node = node;
                Parent = parent;
            }

            public IBugseeViewNode? Node { get; }
            public Collected? Parent { get; }
            public BugseeViewNodeKind Kind { get; set; }
            public bool Secure { get; set; }
            public bool Truncated { get; set; }
            public int HandleIndex { get; set; } = -1;
            public List<Collected> Kids { get; } = new List<Collected>();
        }

        private sealed class Emitted
        {
            public string ClassName { get; set; } = "Unknown";
            public string? BaseClassName { get; set; }
            public Rect? Rect { get; set; }
            public bool Truncated { get; set; }
            public List<(string Key, object Value)> Options { get; } = new List<(string, object)>();
            public List<Emitted> Kids { get; } = new List<Emitted>();
        }
    }
}
