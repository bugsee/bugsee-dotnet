using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.Data;

/// <summary>Plan B2: attributes. Validation, read-back, conversion, never throwing, no user values in warnings.</summary>
public class AttributeTests
{
    [Fact]
    public void AValidValueIsStoredAndTrueIsReturned()
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Assert.True(Bugsee.SetAttribute("plan", "pro"));
            Assert.Equal("pro", fake.Attributes["plan"]);
            Assert.Equal("pro", Bugsee.GetAttribute("plan"));
        }
    }

    public static IEnumerable<object[]> ValidValues() => new[]
    {
        new object[] { "text" }, new object[] { true }, new object[] { 7 }, new object[] { 7L }, new object[] { 3.5 },
        new object[] { (byte)1 }, new object[] { 4294967295u }, new object[] { new string('a', 1024) }, new object[] { 9223372036854774784.0 },
    };

    [Theory]
    [MemberData(nameof(ValidValues))]
    public void EveryDocumentedValueKindIsAccepted(object value)
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Assert.True(Bugsee.SetAttribute("k", value));
        }
    }

    public static IEnumerable<object?[]> InvalidValues() => new[]
    {
        new object?[] { null },
        new object?[] { new object() },
        new object?[] { double.NaN },
        new object?[] { double.PositiveInfinity },
        new object?[] { float.NegativeInfinity },
        new object?[] { 9223372036854775808UL },
        new object?[] { 9.3e18 },
        new object?[] { new string('a', 1025) },
        new object?[] { new[] { 1, 2 } },
        new object?[] { DateTime.UnixEpoch },
    };

    [Theory]
    [MemberData(nameof(InvalidValues))]
    public void AnInvalidValueIsRejectedWithoutReachingNative(object? value)
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Assert.False(Bugsee.SetAttribute("k", value!));
        }
        Assert.DoesNotContain("SetAttribute", fake.Calls);
        var line = Assert.Single(log.Messages);
        Assert.Contains("'value'", line);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void AMissingNameIsRejectedWithoutReachingNative(string? name)
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Assert.False(Bugsee.SetAttribute(name!, 1));
        }
        Assert.Empty(fake.Calls);
        Assert.Contains("'name'", Assert.Single(log.Messages));
    }

    [Fact]
    public void TheWarningNamesTheParameterNeverTheNameOrTheValue()
    {
        using var log = FacadeDiagnostics.Capture();
        using (P3Runtime.With(new FakeData()))
        {
            Bugsee.SetAttribute("USER-ATTRIBUTE-NAME-77", new string('z', 2000));
        }
        Assert.All(log.Messages, m => Assert.DoesNotContain("USER-ATTRIBUTE-NAME-77", m));
        Assert.All(log.Messages, m => Assert.DoesNotContain("zzzz", m));
    }

    [Fact]
    public void ALoneSurrogateInANameOrStringValueIsReplaced()
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            Assert.True(Bugsee.SetAttribute("n\uD800", "v\uDC00"));
            Assert.Equal("v�", fake.Attributes["n�"]);
        }
    }

    [Fact]
    public void WhenNativeSaysNoTheResultIsFalse()
    {
        var fake = new FakeData { Answer = false };
        using (P3Runtime.With(fake))
        {
            Assert.False(Bugsee.SetAttribute("k", "v"));
        }
    }

    [Fact]
    public void AValueTheSdkSilentlyDroppedIsDetectedByReadBack()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeData { DropAttributes = true };
        using (P3Runtime.With(fake))
        {
            Assert.False(Bugsee.SetAttribute("k", "v"));
        }
        Assert.Contains("GetAttribute", fake.Calls);
        Assert.Single(log.Messages);
    }

    [Fact]
    public void AFloatThatNativeWidensIsAcceptedWhereWideningIsKnown()
    {
        var widening = new FakeData { WidenFloats = true };
        using (P3Runtime.With(widening))
        {
            Assert.True(Bugsee.SetAttribute("f", 1.1f));
        }
    }

    [Fact]
    public void WideningNotDeclaredMakesAWidenedFloatFail()
    {
        var fake = new FakeData { WidenFloats = true };
        // the fake widens, but the seam reports no widening: the read-back sees 1.100000023841858 != 1.1f
        var seam = new NoWidenReport(fake);
        using (P3Runtime.With(seam))
        {
            Assert.False(Bugsee.SetAttribute("f", 1.1f));
        }
    }

    private sealed class NoWidenReport : Internal.Facade.Data.INativeData
    {
        private readonly FakeData _inner;
        public NoWidenReport(FakeData inner) => _inner = inner;
        public bool AttributesWidenFloats => false;
        public void SetUserIdentifier(string? identifier) => _inner.SetUserIdentifier(identifier);
        public string? GetUserIdentifier() => _inner.GetUserIdentifier();
        public void ClearUserIdentifier() => _inner.ClearUserIdentifier();
        public bool SetAttribute(string name, object value) => _inner.SetAttribute(name, value);
        public object? GetAttribute(string name) => _inner.GetAttribute(name);
        public IReadOnlyDictionary<string, object> GetAllAttributes() => _inner.GetAllAttributes();
        public bool ClearAttribute(string name) => _inner.ClearAttribute(name);
        public bool ClearAllAttributes() => _inner.ClearAllAttributes();
        public bool Event(string name, IReadOnlyDictionary<string, object?>? parameters) => _inner.Event(name, parameters);
        public bool Trace(string name, object value) => _inner.Trace(name, value);
        public void Log(string message, BugseeLogLevel level) => _inner.Log(message, level);
        public bool AddBreadcrumb(string category, string message, string level, IReadOnlyDictionary<string, object?>? data) => _inner.AddBreadcrumb(category, message, level, data);
        public bool Notify(string title, string? body, BugseeSeverityLevel? severity, IReadOnlyDictionary<string, string>? fields, bool urgent) => _inner.Notify(title, body, severity, fields, urgent);
    }

    [Fact]
    public void GetAttributeOfAnUnknownNameIsNull()
    {
        using (P3Runtime.With(new FakeData()))
        {
            Assert.Null(Bugsee.GetAttribute("missing"));
            Assert.Null(Bugsee.GetAttribute(null!));
        }
    }

    [Fact]
    public void TypedGetConvertsWhenTheValueFits()
    {
        var fake = new FakeData();
        fake.Attributes["i"] = 42L;
        fake.Attributes["s"] = "text";
        fake.Attributes["b"] = true;
        fake.Attributes["d"] = 2.5;
        using (P3Runtime.With(fake))
        {
            Assert.True(Bugsee.GetAttribute<int>("i", out var i));
            Assert.Equal(42, i);
            Assert.True(Bugsee.GetAttribute<long>("i", out var l));
            Assert.Equal(42L, l);
            Assert.True(Bugsee.GetAttribute<double>("i", out var di));
            Assert.Equal(42.0, di);
            Assert.True(Bugsee.GetAttribute<int?>("i", out var ni));
            Assert.Equal(42, ni);
            Assert.True(Bugsee.GetAttribute<string>("s", out var s));
            Assert.Equal("text", s);
            Assert.True(Bugsee.GetAttribute<bool>("b", out var b));
            Assert.True(b);
            Assert.True(Bugsee.GetAttribute<double>("d", out var d));
            Assert.Equal(2.5, d);
            Assert.True(Bugsee.GetAttribute<object>("s", out var o));
            Assert.Equal("text", o);
        }
    }

    [Fact]
    public void TypedGetFailsForAMismatchAnOverflowAndAMissingName()
    {
        var fake = new FakeData();
        fake.Attributes["big"] = long.MaxValue;
        fake.Attributes["s"] = "text";
        fake.Attributes["frac"] = 2.5;
        using (P3Runtime.With(fake))
        {
            Assert.False(Bugsee.GetAttribute<int>("big", out var i));
            Assert.Equal(0, i);
            Assert.False(Bugsee.GetAttribute<int>("s", out var si));
            Assert.Equal(0, si);
            Assert.False(Bugsee.GetAttribute<string>("big", out var bs));
            Assert.Null(bs);
            Assert.False(Bugsee.GetAttribute<bool>("s", out _));
            Assert.False(Bugsee.GetAttribute<int>("frac", out _));
            Assert.False(Bugsee.GetAttribute<int>("missing", out _));
            Assert.False(Bugsee.GetAttribute<int>(null!, out _));
        }
    }

    [Fact]
    public void GetAllReturnsACopy()
    {
        var fake = new FakeData();
        fake.Attributes["a"] = "1";
        using (P3Runtime.With(fake))
        {
            var all = Bugsee.GetAllAttributes();
            Assert.Equal("1", all["a"]);
            Assert.Single(all);
            fake.Attributes["b"] = "2";
            Assert.Single(all);
            Assert.Equal(2, Bugsee.GetAllAttributes().Count);
        }
    }

    [Fact]
    public void ClearAndClearAllForwardAndReportNativesAnswer()
    {
        var fake = new FakeData();
        fake.Attributes["a"] = "1";
        fake.Attributes["b"] = "2";
        using (P3Runtime.With(fake))
        {
            Assert.True(Bugsee.ClearAttribute("a"));
            Assert.False(fake.Attributes.ContainsKey("a"));
            Assert.False(Bugsee.ClearAttribute(null!));
            Assert.False(Bugsee.ClearAttribute(""));
            Assert.True(Bugsee.ClearAllAttributes());
            Assert.Empty(fake.Attributes);
            fake.Answer = false;
            Assert.False(Bugsee.ClearAttribute("x"));
            Assert.False(Bugsee.ClearAllAttributes());
        }
    }

    [Fact]
    public void ANativeFailureNeverReachesTheAppAndNeverLeaksItsText()
    {
        using var log = FacadeDiagnostics.Capture();
        var fake = new FakeData { Throws = true };
        using (P3Runtime.With(fake))
        {
            Assert.False(Bugsee.SetAttribute("k", "v"));
            Assert.Null(Bugsee.GetAttribute("k"));
            Assert.False(Bugsee.GetAttribute<int>("k", out var r));
            Assert.Equal(0, r);
            Assert.Empty(Bugsee.GetAllAttributes());
            Assert.False(Bugsee.ClearAttribute("k"));
            Assert.False(Bugsee.ClearAllAttributes());
        }
        Assert.Equal(6, log.Messages.Count);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void TheInstanceFormSharesTheState()
    {
        var fake = new FakeData();
        using (P3Runtime.With(fake))
        {
            var instance = Bugsee.GetInstance();
            Assert.True(instance.SetAttribute("k", 5));
            Assert.Equal(5, Assert.IsType<int>(Bugsee.GetAttribute("k")));
            Assert.True(instance.GetAttribute<long>("k", out var l));
            Assert.Equal(5L, l);
            Assert.Single(instance.GetAllAttributes());
            Assert.True(instance.ClearAttribute("k"));
            Assert.True(instance.ClearAllAttributes());
            Assert.Null(instance.GetAttribute("k"));
        }
    }

    [Fact]
    public void WithoutANativeSdkAttributesAreKeptInMemoryAndStillValidated()
    {
        using (P3Runtime.With(platform: null))
        {
            Assert.True(Bugsee.SetAttribute("k", "v"));
            Assert.Equal("v", Bugsee.GetAttribute("k"));
            Assert.True(Bugsee.SetAttribute("n", 2.5));
            Assert.Equal(2, Bugsee.GetAllAttributes().Count);
            Assert.False(Bugsee.SetAttribute("bad", double.NaN));
            Assert.False(Bugsee.SetAttribute("", 1));
            Assert.True(Bugsee.ClearAttribute("k"));
            Assert.Null(Bugsee.GetAttribute("k"));
            Assert.True(Bugsee.ClearAllAttributes());
            Assert.Empty(Bugsee.GetAllAttributes());
        }
    }

    [Fact]
    public void TwoRuntimesDoNotShareNeutralState()
    {
        using (P3Runtime.With(platform: null))
        {
            Assert.True(Bugsee.SetAttribute("only-here", 1));
        }
        using (P3Runtime.With(platform: null))
        {
            Assert.Null(Bugsee.GetAttribute("only-here"));
        }
    }
}
