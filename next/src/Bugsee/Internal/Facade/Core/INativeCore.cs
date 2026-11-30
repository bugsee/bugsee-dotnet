using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Core
{
    /// <summary>
    /// The worked example of the seam pattern (docs/facade/design-rules.md, "Seams"). One tiny internal interface
    /// that says what the facade needs from the native side for one area; the Android and iOS implementations live
    /// under Platforms/&lt;P&gt;/Facade/Core, the plain-net8.0 one here, a recording fake under tests/Bugsee.Tests/Facade/Core.
    /// </summary>
    internal interface INativeCore
    {
        /// <summary>The native SDK behind this build, or null when there is none (plain net8.0).</summary>
        NativePlatform? Platform { get; }
    }

    /// <summary>Plain net8.0: no native SDK.</summary>
    internal sealed class NeutralNativeCore : INativeCore
    {
        public static NeutralNativeCore Instance { get; } = new NeutralNativeCore();

        public NativePlatform? Platform => null;
    }
}
