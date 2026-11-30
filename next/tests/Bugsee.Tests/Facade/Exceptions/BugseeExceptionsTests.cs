using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Tests.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.Exceptions;

/// <summary>Plan F1 (handled), F2 (explicit unhandled), F3 (assert) through the public members over the fake seam.</summary>
public class BugseeExceptionsTests
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Exception Thrown(string message = "SECRET-VALUE-123")
    {
        try
        {
            throw new InvalidOperationException(message);
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    [Fact]
    public async Task ALaunchedSdkReceivesTheCarrierPayloadAndTheDomain()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Assert.True(await Bugsee.LogException(Thrown(), "payments"));
        }
        var call = Assert.Single(native.Calls);
        Assert.False(call.Unhandled);
        Assert.Equal("payments", call.Domain);
        Assert.Equal("DotnetManagedException", call.Payload.Name);
        Assert.Equal("System.InvalidOperationException", JsonDocument.Parse(call.Payload.ReasonJson).RootElement.GetProperty("name").GetString());
        Assert.Equal("SECRET-VALUE-123", JsonDocument.Parse(call.Payload.ReasonJson).RootElement.GetProperty("reason").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ABlankDomainUsesTheDefault(string? domain)
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            await Bugsee.LogException(Thrown(), domain);
        }
        Assert.Equal("DotNet", native.Calls.Single().Domain);
    }

    [Fact]
    public async Task BeforeLaunchTheAnswerIsFalseAndNothingIsSent()
    {
        var native = new FakeNativeExceptions { Running = false };
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Assert.False(await Bugsee.LogException(Thrown()));
            Assert.False(await Bugsee.LogUnhandledException(Thrown()));
        }
        Assert.Empty(native.Calls);
    }

    [Fact]
    public async Task ANullExceptionWarnsWithTheParameterNameAndSendsNothing()
    {
        var native = new FakeNativeExceptions();
        using var log = FacadeDiagnostics.Capture();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Assert.False(await Bugsee.LogException(null!));
            Assert.False(await Bugsee.LogUnhandledException(null!));
        }
        Assert.Empty(native.Calls);
        Assert.Equal(2, log.Messages.Count(m => m.Contains("'exception'")));
    }

    [Fact]
    public async Task WhenTheSdkSaysNoTheAnswerIsFalse()
    {
        var native = new FakeNativeExceptions { Answer = false };
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Assert.False(await Bugsee.LogException(Thrown()));
        }
    }

    [Fact]
    public async Task ASilentSdkIsCutOffAtTheDeadlineAndALateAnswerIsIgnored()
    {
        var native = new FakeNativeExceptions { Answer = null };
        var scheduler = new FacadeManualScheduler();
        Task<bool> task;
        using (FacadeRuntime.Override(native.Runtime(scheduler)))
        {
            task = Bugsee.LogException(Thrown());
        }
        Assert.False(task.IsCompleted);
        Assert.Equal(TimeSpan.FromSeconds(10), scheduler.LastDelay);
        scheduler.FireAll();
        Assert.False(await task);
        native.Pending.Single()(true);
        Assert.False(await task);
    }

    [Fact]
    public async Task AnAnswerFromAnotherThreadCompletesTheTask()
    {
        var native = new FakeNativeExceptions { Answer = null };
        Task<bool> task;
        using (FacadeRuntime.Override(native.Runtime()))
        {
            task = Bugsee.LogException(Thrown());
        }
        await Task.Run(() => native.Pending.Single()(true));
        Assert.True(await task);
    }

    [Fact]
    public async Task ANativeThatThrowsYieldsFalseAndAWarningWithoutItsText()
    {
        var native = new FakeNativeExceptions { ThrowOnCall = true };
        var scheduler = new FacadeManualScheduler();
        using var log = FacadeDiagnostics.Capture();
        Task<bool> handled, unhandled;
        using (FacadeRuntime.Override(native.Runtime(scheduler)))
        {
            handled = Bugsee.LogException(Thrown());
            unhandled = Bugsee.LogUnhandledException(Thrown());
        }
        // Settled by the failure itself, not by waiting for the deadline (the scheduler is never fired).
        Assert.True(handled.IsCompleted && unhandled.IsCompleted);
        Assert.False(await handled);
        Assert.False(await unhandled);
        Assert.NotEmpty(log.Messages);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public async Task ANativeThatThrowsOnReadYieldsFalse()
    {
        var native = new FakeNativeExceptions { ThrowOnRead = true };
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Assert.False(await Bugsee.LogException(Thrown()));
        }
    }

    [Fact]
    public async Task WithoutANativeSdkNothingIsRecorded()
    {
        using var log = FacadeDiagnostics.Capture();
        using (FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(null))))
        {
            Assert.False(await Bugsee.LogException(Thrown()));
            Assert.False(await Bugsee.LogUnhandledException(Thrown()));
            Bugsee.Assert(false, "x", "y");
        }
        Assert.Single(log.Messages, m => m.Contains("no native Bugsee SDK"));
    }

    [Fact]
    public async Task AnExplicitUnhandledExceptionIsFiledAsUnhandledButTheProcessIsNotTerminating()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Assert.True(await Bugsee.LogUnhandledException(Thrown()));
        }
        var call = Assert.Single(native.Calls);
        Assert.True(call.Unhandled);
        Assert.False(call.Terminating);
    }

    [Fact]
    public void AFailedAssertionFilesOneHandledReportWithTheTextTheAppChose()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.Assert(false, "cart must not be empty", "Checkout.cs:42");
        }
        var call = Assert.Single(native.Calls);
        Assert.False(call.Unhandled);
        var reason = JsonDocument.Parse(call.Payload.ReasonJson).RootElement.GetProperty("reason").GetString();
        Assert.Contains("cart must not be empty", reason);
        Assert.Contains("Checkout.cs:42", reason);
        Assert.True(JsonDocument.Parse(call.Payload.ReasonJson).RootElement.GetProperty("frames").GetArrayLength() > 0);
    }

    [Fact]
    public void APassingAssertionDoesNothing()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.Assert(true, "d", "l");
        }
        Assert.Empty(native.Calls);
    }

    [Fact]
    public void AnAssertionWithNullTextsStillReports()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.Assert(false, null!, null!);
        }
        Assert.Single(native.Calls);
    }

    [Fact]
    public void AnAssertionBeforeLaunchDoesNothingAndNeverThrows()
    {
        var native = new FakeNativeExceptions { Running = false, ThrowOnCall = true };
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.Assert(false, "d", "l");
        }
        Assert.Empty(native.Calls);
    }

    [Fact]
    public async Task TheInstanceFormForwardsToTheStaticOne()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            IBugsee bugsee = Bugsee.GetInstance();
            Assert.True(await bugsee.LogException(Thrown(), "d"));
            Assert.True(await bugsee.LogUnhandledException(Thrown()));
            bugsee.Assert(false);
        }
        Assert.Equal(3, native.Calls.Count);
    }
}
