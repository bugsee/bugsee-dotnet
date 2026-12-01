using System;
using Microsoft.Maui;

namespace BugseePlugin.Internal.Maui
{
    /// <summary>
    /// Reads the native view behind a MAUI handler without ever throwing. The generic ViewHandler PlatformView throws when it
    /// is unset, so only the interface members (declared as nullable objects) are used: the container view MAUI inserts for
    /// clip, shadow or border (the outermost native view) first, the platform view otherwise.
    /// </summary>
    internal static class MauiHandles
    {
        public static object? Read(IElementHandler? handler)
        {
            if (handler == null)
            {
                return null;
            }
            if (handler is IViewHandler view)
            {
                try
                {
                    var container = view.ContainerView;
                    if (container != null)
                    {
                        return container;
                    }
                }
                catch (Exception)
                {
                    // fall through to the platform view
                }
            }
            try
            {
                return handler.PlatformView;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
