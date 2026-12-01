namespace BugseePlugin.Internal.Maui
{
    /// <summary>Where a secure element's native view is registered (the platform's AddSecureView / RemoveSecureView). A seam so the host tests need no device.</summary>
    internal interface ISecureViewSink
    {
        void Add(object nativeView);

        void Remove(object nativeView);
    }

    /// <summary>The process-wide sink. Null on the plain net8.0 build (no native view to hide).</summary>
    internal static class SecureViewSink
    {
        public static ISecureViewSink? Current { get; set; }
    }
}
