namespace BugseePlugin.Internal.Facade.ViewHierarchy
{
    /// <summary>The "attached" fact a geometry probe reports for a native view.</summary>
    internal static class ProbeAttachment
    {
        /// <summary>A view is attached when it sits in a window. A window itself has no window above it, so it is attached by being a window.</summary>
        public static bool IsAttached(bool isWindowItself, bool hasWindow) => isWindowItself || hasWindow;
    }
}
