using BugseePlugin.Internal.Facade.Capture;
using Xunit;

namespace BugseePlugin.Tests.Facade.Capture;

/// <summary>Name mapping and limits the platform files need (plan phase (b)); pure functions.</summary>
public class NativeCaptureNamesTests
{
    [Theory]
    [InlineData("before", "Before")]
    [InlineData("complete", "Complete")]
    [InlineData("error", "Error")]
    [InlineData("abort", "Cancel")]
    [InlineData("COMPLETE", "Complete")]
    [InlineData("redirect", "redirect")]
    [InlineData("websocket", "websocket")]
    [InlineData(null, null)]
    public void AndroidStagesBecomeManagedNames(string? wire, string? expected)
        => Assert.Equal(expected, NativeCaptureNames.AndroidStage(wire));

    [Theory]
    [InlineData("before", "Before")]
    [InlineData("complete", "Complete")]
    [InlineData("cancel", "Cancel")]
    [InlineData("error", "Error")]
    [InlineData("other", "other")]
    [InlineData(null, null)]
    public void IosStagesBecomeManagedNames(string? native, string? expected)
        => Assert.Equal(expected, NativeCaptureNames.IosStage(native));

    [Theory]
    [InlineData("None", null)]
    [InlineData(null, null)]
    [InlineData("SizeTooLarge", "SizeTooLarge")]
    [InlineData("UnsupportedContentType", "UnsupportedContentType")]
    [InlineData("NoContentType", "NoContentType")]
    [InlineData("CantReadData", "CantReadData")]
    [InlineData("EncodedContent", null)]
    public void AndroidBodyReasonsBecomeManagedNamesAndUnknownOnesAreNotInvented(string? java, string? expected)
        => Assert.Equal(expected, NativeCaptureNames.AndroidBodyReason(java));

    [Theory]
    [InlineData(null, "None")]
    [InlineData("SizeTooLarge", "SizeTooLarge")]
    [InlineData("UnsupportedContentType", "UnsupportedContentType")]
    [InlineData("NoContentType", "NoContentType")]
    [InlineData("CantReadData", "CantReadData")]
    [InlineData("Nonsense", "None")]
    public void ManagedBodyReasonsBecomeJavaEnumNames(string? managed, string expected)
        => Assert.Equal(expected, NativeCaptureNames.ToAndroidBodyReason(managed));

    [Theory]
    [InlineData(null, 102400)]
    [InlineData(0, 0)]
    [InlineData(4096, 4096)]
    [InlineData(-5, 102400)]
    [InlineData(5000000000L, int.MaxValue)]
    [InlineData(2048.0, 2048)]
    [InlineData("8192", 8192)]
    [InlineData("many", 102400)]
    [InlineData(true, 102400)]
    public void TheBodyLimitComesFromTheLaunchOptionOrTheDefault(object? raw, int expected)
        => Assert.Equal(expected, NativeCaptureNames.BodyLimit(raw));

    [Fact]
    public void AReaderThatThrowsFallsBackToTheDefaultAndKeepsTheMessageOut()
        => Assert.Equal(102400, NativeCaptureNames.BodyLimitFrom(() => throw new System.InvalidOperationException("SECRET-VALUE-123")));

    [Fact]
    public void AReaderThatReturnsAValueIsConverted()
        => Assert.Equal(777, NativeCaptureNames.BodyLimitFrom(() => 777L));
}
