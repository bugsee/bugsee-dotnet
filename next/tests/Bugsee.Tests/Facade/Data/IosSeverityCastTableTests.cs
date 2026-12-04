using BugseePlugin.Internal.Facade.Data;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>
/// The iOS seam casts the planned int to the binding enum (a [Native] ulong) with no mapping step, so the numbers that
/// cross must equal the native values. Pinned member by member against the extracted native table and as literals.
/// </summary>
public class IosSeverityCastTableTests
{
    [Theory]
    [InlineData(BugseeSeverityLevel.Low, 1, "Low")]
    [InlineData(BugseeSeverityLevel.Medium, 2, "Medium")]
    [InlineData(BugseeSeverityLevel.High, 3, "High")]
    [InlineData(BugseeSeverityLevel.Critical, 4, "Critical")]
    [InlineData(BugseeSeverityLevel.Blocker, 5, "Blocker")]
    public void EveryPublicSeverityCrossesAsTheIosNativeValue(BugseeSeverityLevel level, int native, string iosMember)
    {
        Assert.Equal(native, NativeDataMarshal.PlanNotify("t", null, level, null, false).Severity);
        Assert.Equal(native, NativeDataMarshal.PlanNotify("t", null, level, null, true).Severity);
        Assert.Equal((long)native, NativeEnumTable.Lookup(NativePlatform.Ios, NativeEnumTable.IosSeverityEnum, iosMember));
        Assert.Equal(iosMember, NativeEnumTable.MemberName(NativePlatform.Ios, NativeEnumTable.IosSeverityEnum, native));
    }

    [Fact]
    public void ThePinnedTableCoversEveryPublicSeverity()
    {
        Assert.Equal(5, System.Enum.GetValues(typeof(BugseeSeverityLevel)).Length);
    }
}
