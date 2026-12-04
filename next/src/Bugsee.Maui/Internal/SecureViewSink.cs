namespace BugseePlugin.Internal.Maui
{
    /// <summary>Where a secure element's native view is registered (the platform's AddSecureView / RemoveSecureView). A seam so the host tests need no device.</summary>
    internal interface ISecureViewSink
    {
        void Add(object nativeView);

        void Remove(object nativeView);
    }

    /// <summary>The process-wide sink: the platform's one by default, null on the plain net8.0 build (no native view to hide). Tests replace it.</summary>
    internal static class SecureViewSink
    {
        private static ISecureViewSink? s_current = PlatformSecureViewSink.Create();

        public static ISecureViewSink? Current
        {
            get => System.Threading.Volatile.Read(ref s_current);
            set => System.Threading.Volatile.Write(ref s_current, value);
        }
    }

    internal static class PlatformSecureViewSink
    {
        public static ISecureViewSink? Create()
        {
#if IOS
            return new IosSink();
#elif ANDROID
            return new AndroidSink();
#else
            return null;
#endif
        }

#if IOS
        private sealed class IosSink : ISecureViewSink
        {
            public void Add(object nativeView)
            {
                if (nativeView is global::UIKit.UIView v) BugseePlugin.Platforms.BugseeSecureViews.AddSecureView(v);
            }

            public void Remove(object nativeView)
            {
                if (nativeView is global::UIKit.UIView v) BugseePlugin.Platforms.BugseeSecureViews.RemoveSecureView(v);
            }
        }
#elif ANDROID
        private sealed class AndroidSink : ISecureViewSink
        {
            public void Add(object nativeView)
            {
                if (nativeView is global::Android.Views.View v) BugseePlugin.Platforms.BugseeSecureViews.AddSecureView(v);
            }

            public void Remove(object nativeView)
            {
                if (nativeView is global::Android.Views.View v) BugseePlugin.Platforms.BugseeSecureViews.RemoveSecureView(v);
            }
        }
#endif
    }
}
