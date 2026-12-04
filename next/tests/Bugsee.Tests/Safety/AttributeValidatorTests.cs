using System;
using System.Numerics;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Safety;

public class AttributeValidatorTests
{
    [Theory]
    [InlineData("text")]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(42)]
    [InlineData(-7L)]
    [InlineData(0.5)]
    [InlineData(1e18)]
    public void AcceptsStringNumberBoolean(object value)
    {
        Assert.True(AttributeValidator.Validate("k", value).IsValid);
    }

    [Fact]
    public void LargestAndSmallestAcceptedMagnitudes()
    {
        Assert.True(AttributeValidator.Validate("k", long.MaxValue).IsValid);
        Assert.True(AttributeValidator.Validate("k", long.MinValue + 1).IsValid);
        Assert.True(AttributeValidator.Validate("k", 9223372036854774784.0).IsValid); // largest double below 2^63
    }

    [Fact]
    public void RejectsUnsupportedTypes()
    {
        foreach (var v in new object?[] { null, new object(), new[] { "a" }, 'c', DateTime.UnixEpoch })
        {
            Assert.Equal(AttributeRejection.UnsupportedType, AttributeValidator.Validate("k", v).Reason);
        }
    }

    [Fact]
    public void RejectsNonFinite()
    {
        foreach (var v in new object[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, float.NaN })
        {
            Assert.Equal(AttributeRejection.NonFinite, AttributeValidator.Validate("k", v).Reason);
        }
    }

    [Fact]
    public void RejectsMagnitudeAtOrAbove2Pow63()
    {
        Assert.Equal(AttributeRejection.OutOfRange, AttributeValidator.Validate("k", 9223372036854775808.0).Reason); // exactly 2^63
        Assert.Equal(AttributeRejection.OutOfRange, AttributeValidator.Validate("k", -9223372036854775808.0).Reason);
        Assert.Equal(AttributeRejection.OutOfRange, AttributeValidator.Validate("k", 1e19).Reason);
        Assert.Equal(AttributeRejection.OutOfRange, AttributeValidator.Validate("k", ulong.MaxValue).Reason);
        Assert.Equal(AttributeRejection.OutOfRange, AttributeValidator.Validate("k", (ulong)long.MaxValue + 1UL).Reason);
        Assert.Equal(AttributeRejection.OutOfRange, AttributeValidator.Validate("k", long.MinValue).Reason); // |v| == 2^63
        Assert.Equal(AttributeRejection.OutOfRange, AttributeValidator.Validate("k", 1e19m).Reason);
    }

    [Fact]
    public void StringCapIs1024Utf16Units()
    {
        Assert.True(AttributeValidator.Validate("k", new string('a', 1024)).IsValid);
        Assert.Equal(AttributeRejection.StringTooLong, AttributeValidator.Validate("k", new string('a', 1025)).Reason);
        // Units, not code points: 513 emoji are 1026 units.
        Assert.Equal(AttributeRejection.StringTooLong, AttributeValidator.Validate("k", string.Concat(System.Linq.Enumerable.Repeat("😀", 513))).Reason);
    }

    [Fact]
    public void SafeBoundaryIsAbout800Ascii()
    {
        Assert.Equal(StringFit.Safe, AttributeValidator.Validate("k", new string('a', 800)).Fit);
        Assert.Equal(StringFit.MayBeDroppedOnIos, AttributeValidator.Validate("k", new string('a', 801)).Fit);
        Assert.Equal(StringFit.MayBeDroppedOnIos, AttributeValidator.Validate("k", new string('a', 1024)).Fit);
        Assert.Equal(StringFit.MayBeDroppedOnIos, AttributeValidator.Validate("k", "café").Fit);
        Assert.Equal(StringFit.TooLong, AttributeValidator.ClassifyString(new string('a', 1025)));
    }

    [Fact]
    public void BoundIsPrintedAsExactDecimalFromBigInteger()
    {
        Assert.Equal("9223372036854775808", AttributeValidator.MagnitudeBoundText);
        Assert.Equal(BigInteger.Pow(2, 63), AttributeValidator.MagnitudeBound);
        var text = AttributeValidator.Validate("k", 1e19).Text!;
        Assert.Contains("9223372036854775808", text);
        // The lossy rendering that a double/template conversion would print must not appear.
        Assert.DoesNotContain("9223372036854776000", text);
    }

    [Fact]
    public void MessagesNameTheIdentifierAndNeverTheValue()
    {
        var secretString = "SECRET-" + new string('x', 2000);
        Assert.DoesNotContain("SECRET", AttributeValidator.Validate("plan", secretString).Text!);
        Assert.Contains("'plan'", AttributeValidator.Validate("plan", secretString).Text!);

        var number = AttributeValidator.Validate("plan", 12345678901234567890.0).Text!;
        Assert.DoesNotContain("1234567890123456", number);
        Assert.DoesNotContain("12345678901234567000", number);
        Assert.DoesNotContain("1E+19", number);

        var ulongText = AttributeValidator.Validate("plan", 18446744073709551615UL).Text!;
        Assert.DoesNotContain("18446744073709551615", ulongText);

        var unsupported = AttributeValidator.Validate("plan", new Uri("http://secret.example/")).Text!;
        Assert.DoesNotContain("secret", unsupported);
    }

    [Fact]
    public void EmptyNameIsRejected()
    {
        Assert.Equal(AttributeRejection.NameMissing, AttributeValidator.Validate("", 1).Reason);
        Assert.Equal(AttributeRejection.NameMissing, AttributeValidator.Validate(null, 1).Reason);
    }
}
