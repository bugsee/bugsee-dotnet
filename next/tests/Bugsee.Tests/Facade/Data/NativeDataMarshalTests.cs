using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Data;
using Xunit;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>The host-testable part of the phase (b) Data seams: what crosses is decided here, the platform files only convert.</summary>
public class NativeDataMarshalTests
{
    [Theory]
    [InlineData((sbyte)-3, -3L)]
    [InlineData((byte)200, 200L)]
    [InlineData((short)-300, -300L)]
    [InlineData((ushort)60000, 60000L)]
    [InlineData(70000, 70000L)]
    [InlineData(4000000000u, 4000000000L)]
    [InlineData(long.MaxValue, long.MaxValue)]
    public void IntegersCrossAsLong(object input, long expected)
    {
        var result = NativeDataMarshal.Normalize(input);
        Assert.IsType<long>(result);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void FloatingPointCrossesAsDouble()
    {
        Assert.Equal(2.5, Assert.IsType<double>(NativeDataMarshal.Normalize(2.5f)));
        Assert.Equal(2.25, Assert.IsType<double>(NativeDataMarshal.Normalize(2.25)));
        Assert.Equal(1.5, Assert.IsType<double>(NativeDataMarshal.Normalize(1.5m)));
    }

    [Fact]
    public void StringsAndBooleansCrossUnchangedAndUnknownTypesBecomeNull()
    {
        Assert.Equal("a", NativeDataMarshal.Normalize("a"));
        Assert.Equal(true, NativeDataMarshal.Normalize(true));
        Assert.Null(NativeDataMarshal.Normalize(new object()));
        Assert.Null(NativeDataMarshal.Normalize(null));
    }

    [Fact]
    public void ATreeIsNormalisedDeeplyAndIsACopy()
    {
        var inner = new Dictionary<string, object?> { ["n"] = 5 };
        var list = new List<object?> { 1, "x", inner };
        var source = new Dictionary<string, object?> { ["l"] = list, ["f"] = 1.5f };

        var tree = NativeDataMarshal.NormalizeTree(source)!;
        inner["n"] = 99;
        list.Add(2);

        var copy = Assert.IsAssignableFrom<IReadOnlyList<object?>>(tree["l"]);
        Assert.Equal(3, copy.Count);
        Assert.Equal(1L, copy[0]);
        var nested = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(copy[2]);
        Assert.Equal(5L, nested["n"]);
        Assert.Equal(1.5, tree["f"]);
    }

    [Fact]
    public void ANullTreeStaysNull()
    {
        Assert.Null(NativeDataMarshal.NormalizeTree(null));
    }

    [Fact]
    public void TitleOnlyUsesTheShortestOverload()
    {
        var call = NativeDataMarshal.PlanNotify("t", null, null, null, false);
        Assert.Equal(NotifyShape.Title, call.Shape);
        Assert.Equal("t", call.Title);
    }

    [Fact]
    public void ABodyUsesTheBodyOverload()
    {
        var call = NativeDataMarshal.PlanNotify("t", "b", null, null, false);
        Assert.Equal(NotifyShape.Body, call.Shape);
        Assert.Equal("b", call.Body);
    }

    [Fact]
    public void ASeverityCrossesByItsNativeValue()
    {
        var call = NativeDataMarshal.PlanNotify("t", null, BugseeSeverityLevel.Critical, null, false);
        Assert.Equal(NotifyShape.Severity, call.Shape);
        Assert.Equal(4, call.Severity);
        Assert.Equal(1, NativeDataMarshal.PlanNotify("t", null, BugseeSeverityLevel.Low, null, false).Severity);
    }

    [Fact]
    public void FieldsWithoutASeverityUseTheDocumentedDefaultSeverity()
    {
        var fields = new Dictionary<string, string> { ["k"] = "v" };
        var call = NativeDataMarshal.PlanNotify("t", "b", null, fields, false);
        Assert.Equal(NotifyShape.Fields, call.Shape);
        Assert.Equal(NativeDataMarshal.DefaultNotifySeverity, call.Severity);
        Assert.Equal(2, NativeDataMarshal.DefaultNotifySeverity);
        Assert.Same(fields, call.Fields);
    }

    [Fact]
    public void UrgentNeedsTheFullOverloadAndKeepsEveryArgument()
    {
        var call = NativeDataMarshal.PlanNotify("t", "b", BugseeSeverityLevel.High, null, true);
        Assert.Equal(NotifyShape.Urgent, call.Shape);
        Assert.True(call.Urgent);
        Assert.Equal(3, call.Severity);
        Assert.Equal("b", call.Body);
        Assert.Null(call.Fields);
        Assert.Equal(NativeDataMarshal.DefaultNotifySeverity, NativeDataMarshal.PlanNotify("t", null, null, null, true).Severity);
    }

    [Fact]
    public void AndroidSeverityNamesComeFromTheNativeEnumTable()
    {
        Assert.Equal("VeryLow", NativeDataMarshal.AndroidSeverityName(1));
        Assert.Equal("Medium", NativeDataMarshal.AndroidSeverityName(2));
        Assert.Equal("Blocker", NativeDataMarshal.AndroidSeverityName(5));
        Assert.Null(NativeDataMarshal.AndroidSeverityName(0));
        Assert.Null(NativeDataMarshal.AndroidSeverityName(6));
    }

    [Theory]
    [InlineData(BugseeLogLevel.Error, "Error", 1)]
    [InlineData(BugseeLogLevel.Warning, "Warning", 2)]
    [InlineData(BugseeLogLevel.Info, "Info", 3)]
    [InlineData(BugseeLogLevel.Debug, "Debug", 4)]
    [InlineData(BugseeLogLevel.Verbose, "Verbose", 5)]
    public void LogLevelsCrossByTheirOwnNamesOrValues(BugseeLogLevel level, string android, int ios)
    {
        Assert.Equal(android, NativeDataMarshal.AndroidLogLevelName(level));
        Assert.Equal(ios, NativeDataMarshal.IosLogLevelValue(level));
    }

    [Fact]
    public void AnInvalidLogLevelHasNoNativeValue()
    {
        Assert.Null(NativeDataMarshal.AndroidLogLevelName(BugseeLogLevel.Invalid));
        Assert.Null(NativeDataMarshal.IosLogLevelValue(BugseeLogLevel.Invalid));
        Assert.Null(NativeDataMarshal.IosLogLevelValue((BugseeLogLevel)77));
    }

    [Theory]
    [InlineData("debug", "DEBUG", 4)]
    [InlineData("info", "INFO", 3)]
    [InlineData("warning", "WARNING", 2)]
    [InlineData("error", "ERROR", 1)]
    [InlineData("fatal", "FATAL", 1)]
    public void BreadcrumbLevelsCrossByNameOnAndroidAndByTheChannelTableOnIos(string name, string android, int ios)
    {
        Assert.Equal(android, NativeDataMarshal.AndroidBreadcrumbLevel(name));
        Assert.Equal(ios, NativeDataMarshal.IosBreadcrumbLevel(name));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("verbose")]
    public void AnUnknownBreadcrumbLevelNameDoesNotCross(string? name)
    {
        Assert.Null(NativeDataMarshal.AndroidBreadcrumbLevel(name));
        Assert.Null(NativeDataMarshal.IosBreadcrumbLevel(name));
    }

    [Theory]
    [InlineData("c", "Boolean")]
    [InlineData("B", "Boolean")]
    [InlineData("q", "Integer")]
    [InlineData("i", "Integer")]
    [InlineData("l", "Integer")]
    [InlineData("s", "Integer")]
    [InlineData("Q", "Integer")]
    [InlineData("d", "Floating")]
    [InlineData("f", "Floating")]
    [InlineData("@", "Unknown")]
    [InlineData("", "Unknown")]
    [InlineData(null, "Unknown")]
    public void AnNsNumberIsReadBackByItsObjCTypeCode(string? code, string expected)
    {
        Assert.Equal(expected, NativeDataMarshal.NumberKindForObjCType(code).ToString());
    }

    [Fact]
    public void ACustomerBreadcrumbIsTypedManual()
    {
        Assert.Equal("manual", NativeDataMarshal.CustomerBreadcrumbType);
    }
}
