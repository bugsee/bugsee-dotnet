using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace BugseePlugin.Extensions.Logging.Tests;

/// <summary>Registration (plan D6): one provider, options applied, never throws.</summary>
public class AddBugseeTests
{
    private sealed class Builder : ILoggingBuilder
    {
        public IServiceCollection Services { get; } = new ServiceCollection();
    }

    private static BugseeLoggerProvider Resolve(Builder builder)
    {
        var descriptor = Assert.Single(builder.Services, d => d.ServiceType == typeof(ILoggerProvider));
        Assert.NotNull(descriptor.ImplementationFactory);
        return Assert.IsType<BugseeLoggerProvider>(descriptor.ImplementationFactory!(null!));
    }

    [Fact]
    public void AddBugseeRegistersOneProviderAndReturnsTheSameBuilder()
    {
        var builder = new Builder();
        Assert.Same(builder, builder.AddBugsee());
        Resolve(builder);
    }

    [Fact]
    public void CallingItTwiceStillRegistersOneProvider()
    {
        var builder = new Builder();
        builder.AddBugsee();
        builder.AddBugsee(o => o.MinLevel = LogLevel.Error);
        Assert.Single(builder.Services, d => d.ServiceType == typeof(ILoggerProvider));
    }

    [Fact]
    public void TheConfigureCallbackIsApplied()
    {
        var builder = new Builder();
        builder.AddBugsee(o => o.MinLevel = LogLevel.Error);
        var logger = Resolve(builder).CreateLogger("c");
        Assert.False(logger.IsEnabled(LogLevel.Warning));
        Assert.True(logger.IsEnabled(LogLevel.Error));
    }

    [Fact]
    public void AConfigureCallbackThatThrowsFallsBackToTheDefaults()
    {
        var builder = new Builder();
        builder.AddBugsee(o => throw new InvalidOperationException("config broke"));
        Assert.True(Resolve(builder).CreateLogger("c").IsEnabled(LogLevel.Trace));
    }

    [Fact]
    public void ANullBuilderIsReturnedAsIsWithoutThrowing()
    {
        ILoggingBuilder? builder = null;
        Assert.Null(builder!.AddBugsee());
    }
}
