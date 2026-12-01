using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using BugseePlugin.Maui;
using Microsoft.Maui;
using Microsoft.Maui.Controls;

namespace BugseePlugin.Internal.Maui
{
    /// <summary>
    /// The MAUI element as the neutral view-hierarchy walk sees it. It reads flags, identifiers and the native handle only:
    /// never a text, title, placeholder, binding value, route, semantic string or ToString (the drift guard pins that).
    /// Every member may throw (the walk guards each one); none of them forces layout, creates a view or waits.
    /// </summary>
    internal sealed class MauiViewNode : IBugseeViewNode
    {
        private static readonly Regex Arity = new Regex("`\\d+", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private readonly Element _element;
        private readonly MauiNodeFactory _factory;

        public MauiViewNode(Element element, MauiNodeFactory factory)
        {
            _element = element;
            _factory = factory;
        }

        public BugseeViewNodeKind Kind
        {
            get
            {
                switch (_element)
                {
                    case Window _: return BugseeViewNodeKind.Window;
                    case Page _: return BugseeViewNodeKind.Page;
                    case Microsoft.Maui.ILayout _: return BugseeViewNodeKind.Layout;
                    case BaseShellItem _:
                    case Cell _:
                        return BugseeViewNodeKind.Composite;
                    default: return BugseeViewNodeKind.View;
                }
            }
        }

        public string TypeName => PlainName(_element.GetType());

        public string? BaseTypeName
        {
            get
            {
                var own = _element.GetType();
                if (own.Namespace != null && own.Namespace.StartsWith("Microsoft.Maui", StringComparison.Ordinal))
                {
                    return null;
                }
                for (var t = own.BaseType; t != null; t = t.BaseType)
                {
                    if (t.Namespace != null && t.Namespace.StartsWith("Microsoft.Maui", StringComparison.Ordinal))
                    {
                        return PlainName(t);
                    }
                }
                return null;
            }
        }

        public string? AutomationId => _factory.IncludeAutomationIds ? _element.AutomationId : null;

        public string? StyleId => _element.StyleId;

        public bool IsVisible => !(_element is VisualElement v) || v.IsVisible;

        public double Opacity => _element is VisualElement v ? v.Opacity : 1d;

        public bool IsEnabled => !(_element is VisualElement v) || v.IsEnabled;

        public bool InputTransparent => _element is VisualElement v && v.InputTransparent;

        public int ZIndex => _element is VisualElement v ? v.ZIndex : 0;

        public bool IsSecureBoundary => (_element is Entry e && e.IsPassword) || BugseeSecure.GetIsSecure(_element);

        public BugseeViewContentKind Content
        {
            get
            {
                switch (_element)
                {
                    case Image _:
                    case ImageButton _:
                        return BugseeViewContentKind.Image;
                    case WebView _:
                        return BugseeViewContentKind.Web;
                    case GraphicsView _:
                        return BugseeViewContentKind.Drawing;
                }
                for (var t = _element.GetType(); t != null; t = t.BaseType)
                {
                    switch (t.FullName)
                    {
                        case "Microsoft.AspNetCore.Components.WebView.Maui.BlazorWebView":
                        case "Microsoft.Maui.Controls.HybridWebView":
                            return BugseeViewContentKind.Web;
                        case "Microsoft.Maui.Controls.Maps.Map":
                            return BugseeViewContentKind.Map;
                        case "CommunityToolkit.Maui.Views.MediaElement":
                            return BugseeViewContentKind.Media;
                    }
                }
                return BugseeViewContentKind.None;
            }
        }

        public object? PlatformHandle => MauiHandles.Read(_element.Handler);

        public IReadOnlyList<IBugseeViewNode> Children
        {
            get
            {
                var list = new List<IBugseeViewNode>();
                foreach (var child in ((IVisualTreeElement)_element).GetVisualChildren())
                {
                    if (child is Element e)
                    {
                        list.Add(_factory.For(e));
                    }
                }
                return list;
            }
        }

        internal static string PlainName(Type t)
        {
            var def = t.IsGenericType ? t.GetGenericTypeDefinition() : t;
            return Arity.Replace(def.FullName ?? def.Name, string.Empty);
        }
    }
}
