using System;
using BugseePlugin.Internal.Facade.Reports;
using Xunit;

namespace BugseePlugin.Tests.Facade.Reports;

public class ReportNativeRulesTests
{
    [Fact]
    public void NothingGivenIsTheNoArgumentForm() =>
        Assert.Equal(ReportCallShape.None, ReportNativeRules.ShapeFor(false, null, null));

    [Fact]
    public void TextOnlyIsTheTextForm() =>
        Assert.Equal(ReportCallShape.Text, ReportNativeRules.ShapeFor(true, null, null));

    [Fact]
    public void SeverityWithoutTextStillNeedsTheSeverityForm() =>
        Assert.Equal(ReportCallShape.TextSeverity, ReportNativeRules.ShapeFor(false, 3, null));

    [Fact]
    public void SeverityWithTextIsTheSeverityForm() =>
        Assert.Equal(ReportCallShape.TextSeverity, ReportNativeRules.ShapeFor(true, 2, null));

    [Fact]
    public void LabelsNeedTheFullFormWithOrWithoutSeverity()
    {
        var labels = new[] { "a" };
        Assert.Equal(ReportCallShape.Full, ReportNativeRules.ShapeFor(true, null, labels));
        Assert.Equal(ReportCallShape.Full, ReportNativeRules.ShapeFor(false, 4, labels));
    }

    [Fact]
    public void EmptyLabelsAreNoLabels() =>
        Assert.Equal(ReportCallShape.Text, ReportNativeRules.ShapeFor(true, null, Array.Empty<string>()));

    [Fact]
    public void ValueKinds()
    {
        Assert.Equal(ReportValueKind.Text, ReportNativeRules.Classify("x"));
        Assert.Equal(ReportValueKind.Boolean, ReportNativeRules.Classify(true));
        Assert.Equal(ReportValueKind.Integer, ReportNativeRules.Classify(5));
        Assert.Equal(ReportValueKind.Integer, ReportNativeRules.Classify(5L));
        foreach (var integer in new object[] { (sbyte)1, (byte)1, (short)1, (ushort)1, 1u })
        {
            Assert.Equal(ReportValueKind.Integer, ReportNativeRules.Classify(integer));
        }
        Assert.Equal(ReportValueKind.Number, ReportNativeRules.Classify(1.5));
        Assert.Equal(ReportValueKind.Number, ReportNativeRules.Classify(1.5f));
        Assert.Equal(ReportValueKind.Number, ReportNativeRules.Classify(1.5m));
    }

    [Fact]
    public void OtherValuesAreUnsupportedNeverStringified()
    {
        Assert.Equal(ReportValueKind.Unsupported, ReportNativeRules.Classify(null));
        Assert.Equal(ReportValueKind.Unsupported, ReportNativeRules.Classify(new object()));
        Assert.Equal(ReportValueKind.Unsupported, ReportNativeRules.Classify(DateTime.UnixEpoch));
        Assert.Equal(ReportValueKind.Unsupported, ReportNativeRules.Classify(ulong.MaxValue));
    }
}
