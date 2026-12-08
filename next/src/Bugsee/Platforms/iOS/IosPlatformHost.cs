using System;
using BugseePlugin.Internal.Adapters.Ios;
using BugseePlugin.Internal.Lifecycle;

namespace BugseePlugin.Platforms.Ios
{
    /// <summary>
    /// The one entry point of the iOS platform layer. <see cref="EnsureStarted"/> builds the platform-neutral
    /// <see cref="IosAdapterCore"/> over the real binding once and starts it (registers/attaches to the glue, installs the
    /// callbacks, stores the channel). Safe from any thread; idempotent. Everything of substance is in
    /// Internal/Adapters/iOS, where it is unit tested.
    /// </summary>
    internal static class IosPlatformHost
    {
        private static readonly object Gate = new object();
        private static IosAdapterCore? _core;

        public static IosAdapterCore EnsureStarted()
        {
            lock (Gate)
            {
                var core = Current;
                core.Start();
                return core;
            }
        }

        /// <summary>The core, created but not started (so a managed subscriber can attach before the native side is registered).</summary>
        public static IosAdapterCore Current
        {
            get
            {
                lock (Gate)
                {
                    return _core ??= new IosAdapterCore(new BindingBridgeNative(), new UiKitMainThread(), new UiKitScreenProbe(), new NoStatusSource());
                }
            }
        }

        /// <summary>No SDK status is bound (Bugsee.h <c>status</c> is not in the binding); status comes from lifecycle events and the launch/stop callbacks.</summary>
        private sealed class NoStatusSource : IIosStatusSource
        {
            public SdkStatus? Read() => null;
        }
    }
}
