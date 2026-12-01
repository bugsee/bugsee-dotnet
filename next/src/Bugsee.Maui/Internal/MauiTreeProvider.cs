using System;
using System.Collections.Generic;
using BugseePlugin.Maui;
using Microsoft.Maui.Controls;

namespace BugseePlugin.Internal.Maui
{
    /// <summary>The MAUI side of the view-hierarchy walk: the application's windows (and the app's extra roots) as nodes.</summary>
    internal sealed class MauiTreeProvider : IBugseeViewHierarchyProvider
    {
        private readonly Func<IReadOnlyList<Window>?> _windows;
        private readonly Func<object?> _application;
        private readonly BugseeMauiOptions _options;

        public MauiTreeProvider(Func<IReadOnlyList<Window>?> windows, Func<object?> application, BugseeMauiOptions options)
        {
            _windows = windows;
            _application = application;
            _options = options;
        }

        public string Framework => "maui";

        public string? FrameworkVersion => typeof(Element).Assembly.GetName().Version?.ToString();

        public string RootTypeName
        {
            get
            {
                try
                {
                    var app = _application();
                    return app == null ? "Microsoft.Maui.Controls.Application" : MauiViewNode.PlainName(app.GetType());
                }
                catch (Exception)
                {
                    return "Microsoft.Maui.Controls.Application";
                }
            }
        }

        public IReadOnlyList<IBugseeViewNode> GetRoots()
        {
            var roots = new List<IBugseeViewNode>();
            try
            {
                var factory = new MauiNodeFactory(_options.IncludeAutomationIds);
                var windows = _windows();
                if (windows != null)
                {
                    foreach (var window in windows)
                    {
                        if (window != null)
                        {
                            roots.Add(factory.For(window));
                        }
                    }
                }
                foreach (var extra in _options.ExtraRoots)
                {
                    if (extra != null)
                    {
                        roots.Add(factory.For(extra));
                    }
                }
            }
            catch (Exception)
            {
                // what was collected so far is still a valid answer; nothing the framework said is kept
            }
            return roots;
        }
    }
}
