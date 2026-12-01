using System;
using System.Linq;
using Microsoft.Extensions.Logging;
using Xunit;

namespace BugseePlugin.Extensions.Logging.Tests;

/// <summary>The ILogger provider (plan D6): mapping, bounds, never throwing.</summary>
public class BugseeLoggerProviderTests
{
    private static (ILogger Logger, RecordingBugsee Sink, BugseeLoggerProvider Provider) Make(Action<BugseeLoggerOptions>? configure = null, string category = "My.App.Service")
    {
        var (proxy, recorder) = RecordingBugsee.Create();
        var options = new BugseeLoggerOptions();
        configure?.Invoke(options);
        var provider = new BugseeLoggerProvider(options, proxy);
        return (provider.CreateLogger(category), recorder, provider);
    }

    [Theory]
    [InlineData(LogLevel.Trace, BugseeLogLevel.Verbose)]
    [InlineData(LogLevel.Debug, BugseeLogLevel.Debug)]
    [InlineData(LogLevel.Information, BugseeLogLevel.Info)]
    [InlineData(LogLevel.Warning, BugseeLogLevel.Warning)]
    [InlineData(LogLevel.Error, BugseeLogLevel.Error)]
    [InlineData(LogLevel.Critical, BugseeLogLevel.Error)]
    public void LevelsMapByName(LogLevel level, BugseeLogLevel expected)
    {
        var (logger, sink, _) = Make();
        logger.Log(level, "hello");
        var entry = Assert.Single(sink.Entries);
        Assert.Equal(expected, entry.Level);
        Assert.Equal("hello", entry.Message);
    }

    [Fact]
    public void TheCategoryIsTheTagUnlessTurnedOff()
    {
        var (logger, sink, _) = Make();
        logger.LogInformation("a");
        Assert.Equal("My.App.Service", Assert.Single(sink.Entries).Tag);

        var (logger2, sink2, _) = Make(o => o.UseCategoryAsTag = false);
        logger2.LogInformation("a");
        Assert.Null(Assert.Single(sink2.Entries).Tag);
    }

    [Fact]
    public void LevelNoneIsNeverRecordedAndMinLevelFilters()
    {
        var (logger, sink, _) = Make(o => o.MinLevel = LogLevel.Warning);
        logger.Log(LogLevel.None, "x");
        logger.LogInformation("below");
        logger.LogWarning("at");
        logger.LogError("above");
        Assert.Equal(new[] { "at", "above" }, sink.Entries.Select(e => e.Message));
        Assert.False(logger.IsEnabled(LogLevel.None));
        Assert.False(logger.IsEnabled(LogLevel.Information));
        Assert.True(logger.IsEnabled(LogLevel.Warning));
    }

    [Fact]
    public void AnExceptionIsAppendedAsItsTypeAndNeverItsMessage()
    {
        var (logger, sink, _) = Make();
        logger.LogError(new InvalidOperationException("password=SECRET-VALUE-123"), "request failed");
        var text = Assert.Single(sink.Entries).Message!;
        Assert.Contains("request failed", text);
        Assert.Contains("System.InvalidOperationException", text);
        Assert.DoesNotContain("SECRET", text);
    }

    [Fact]
    public void AnExceptionFormatterTheAppSuppliesIsUsedAndAThrowingOneFallsBackToTheType()
    {
        var (logger, sink, _) = Make(o => o.ExceptionFormatter = e => "custom:" + e.GetType().Name);
        logger.LogError(new ArgumentException("x"), "boom");
        Assert.Contains("custom:ArgumentException", Assert.Single(sink.Entries).Message);

        var (logger2, sink2, _) = Make(o => o.ExceptionFormatter = e => throw new InvalidOperationException("formatter broke"));
        logger2.LogError(new ArgumentException("x"), "boom");
        var text = Assert.Single(sink2.Entries).Message!;
        Assert.Contains("System.ArgumentException", text);
        Assert.DoesNotContain("formatter broke", text);
    }

    [Fact]
    public void AnExceptionWithNoMessageIsStillRecorded()
    {
        var (logger, sink, _) = Make();
        logger.LogError(new InvalidOperationException("x"), "");
        Assert.Contains("System.InvalidOperationException", Assert.Single(sink.Entries).Message);
    }

    [Fact]
    public void AnEmptyMessageWithoutAnExceptionIsSkipped()
    {
        var (logger, sink, _) = Make();
        logger.LogInformation("");
        Assert.Empty(sink.Entries);
    }

    [Fact]
    public void StructuredMessagesAreFormatted()
    {
        var (logger, sink, _) = Make();
        logger.LogInformation("user {Name} did {Count}", "ann", 3);
        Assert.Equal("user ann did 3", Assert.Single(sink.Entries).Message);
    }

    [Fact]
    public void AFormatterThatThrowsOrIsMissingNeverEscapes()
    {
        var (logger, sink, _) = Make();
        logger.Log<int>(LogLevel.Information, new EventId(1), 5, null, (s, e) => throw new InvalidOperationException("boom"));
        logger.Log<int>(LogLevel.Information, new EventId(1), 5, null, null!);
        Assert.Empty(sink.Entries);
    }

    [Fact]
    public void ASinkThatThrowsNeverEscapes()
    {
        var (logger, sink, _) = Make();
        sink.Throw = true;
        logger.LogError("x");
    }

    [Fact]
    public void BeginScopeReturnsADisposableAndCapturesNothing()
    {
        var (logger, sink, _) = Make();
        using (logger.BeginScope("scope"))
        {
            logger.LogInformation("in scope");
        }
        Assert.Equal("in scope", Assert.Single(sink.Entries).Message);
    }

    [Fact]
    public void ADisposedProviderGoesSilent()
    {
        var (logger, sink, provider) = Make();
        provider.Dispose();
        logger.LogError("late");
        Assert.Empty(sink.Entries);
        Assert.False(logger.IsEnabled(LogLevel.Error));
    }

    [Fact]
    public void ALoggerForANullCategoryStillWorks()
    {
        var (_, sink, provider) = Make();
        var logger = provider.CreateLogger(null!);
        logger.LogInformation("x");
        Assert.Null(Assert.Single(sink.Entries).Tag);
    }

    [Fact]
    public void TheDefaultTargetIsTheBugseeInstanceAndNeverThrowsWithoutANativeSdk()
    {
        var provider = new BugseeLoggerProvider();
        provider.CreateLogger("c").LogError(new InvalidOperationException("x"), "no sdk here");
        new BugseeLoggerProvider(null).CreateLogger("c").LogInformation("x");
    }
}
