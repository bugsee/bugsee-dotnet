using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Tests.Facade.Core;

/// <summary>
/// The fake of the worked seam example (docs/facade/design-rules.md, "Seams"). Every area's fake follows this shape:
/// it implements the area's INative interface, records what the facade asked, and can be told to throw.
/// </summary>
internal sealed class FakeNativeCore : INativeCore
{
    private readonly NativePlatform? _platform;

    public FakeNativeCore(NativePlatform? platform) => _platform = platform;

    public bool ThrowOnRead { get; set; }

    public int Reads { get; private set; }

    public NativePlatform? Platform
    {
        get
        {
            Reads++;
            if (ThrowOnRead)
            {
                throw new System.InvalidOperationException("native says SECRET-VALUE-123");
            }
            return _platform;
        }
    }
}
