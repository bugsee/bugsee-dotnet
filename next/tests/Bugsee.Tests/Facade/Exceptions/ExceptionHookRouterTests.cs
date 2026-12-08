using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Exceptions;
using Xunit;

namespace BugseePlugin.Tests.Facade.Exceptions;

/// <summary>Plan F4: what the hooks do with what they observe (record first, abort after, one incident one report).</summary>
public class ExceptionHookRouterTests
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Exception Thrown()
    {
        try { throw new InvalidOperationException("SECRET-VALUE-123"); } catch (Exception ex) { return ex; }
    }

    private static (FakeNativeExceptions Native, ExceptionHookRouter Router, ExceptionService Service) Make()
    {
        var native = new FakeNativeExceptions();
        var service = new ExceptionService(native);
        return (native, new ExceptionHookRouter(service, native), service);
    }

    [Fact]
    public void ATerminatingAppDomainExceptionIsRecordedThenTheProcessIsAborted()
    {
        var (native, router, _) = Make();
        router.OnAppDomainUnhandled(Thrown(), true);
        var call = Assert.Single(native.Calls);
        Assert.True(call.Unhandled);
        Assert.True(call.Terminating);
        Assert.Equal(new[] { "record", "abort" }, native.FakeTerminator.Order);
    }

    [Fact]
    public void ANonTerminatingAppDomainExceptionIsRecordedAndTheProcessLives()
    {
        var (native, router, _) = Make();
        router.OnAppDomainUnhandled(Thrown(), false);
        Assert.False(Assert.Single(native.Calls).Terminating);
        Assert.Equal(0, native.FakeTerminator.Aborts);
    }

    [Fact]
    public void ANonExceptionObjectRecordsNothingAndSoDoesNotAbort()
    {
        var (native, router, _) = Make();
        router.OnAppDomainUnhandled("not an exception", true);
        router.OnAppDomainUnhandled(null, false);
        Assert.Empty(native.Calls);
        Assert.Equal(0, native.FakeTerminator.Aborts);
    }

    [Fact]
    public void WhenTheSdkIsNotRunningNothingIsRecordedAndTheJavaChainIsNotCutShortByAnAbort()
    {
        // On Android the event is raised inside the Java uncaught-exception chain; aborting there would skip the platform
        // default handler and other crash reporters, for nothing, because we recorded nothing.
        var (native, router, _) = Make();
        native.Running = false;
        router.OnAppDomainUnhandled(Thrown(), true);
        Assert.Empty(native.Calls);
        Assert.Equal(0, native.FakeTerminator.Aborts);
    }

    [Fact]
    public void OneExceptionSeenByTwoHooksIsRecordedOnce()
    {
        var (native, router, _) = Make();
        var ex = Thrown();
        router.OnPlatformUnhandled(ex, true);
        router.OnAppDomainUnhandled(ex, true);
        Assert.Single(native.Calls);
        Assert.Equal(1, native.FakeTerminator.Aborts);
    }

    [Fact]
    public async System.Threading.Tasks.Task AnExceptionTheAppAlreadyReportedAsUnhandledIsNotReportedAgainButStillAborts()
    {
        var (native, router, service) = Make();
        var ex = Thrown();
        await service.ReportUnhandledAsync(ex);
        router.OnAppDomainUnhandled(ex, true);
        Assert.Single(native.Calls);
        Assert.Equal(1, native.FakeTerminator.Aborts);
    }

    [Fact]
    public void TheProcessIsAbortedAtMostOnce()
    {
        var (native, router, _) = Make();
        router.OnAppDomainUnhandled(Thrown(), true);
        router.OnAppDomainUnhandled(Thrown(), true);
        Assert.Equal(2, native.Calls.Count);
        Assert.Equal(1, native.FakeTerminator.Aborts);
    }

    [Fact]
    public void AnAbortThatThrowsNeverEscapes()
    {
        var (native, router, _) = Make();
        native.FakeTerminator.Throw = true;
        using var log = FacadeDiagnostics.Capture();
        router.OnAppDomainUnhandled(Thrown(), true);
        Assert.Contains(log.Messages, m => m.Contains("InvalidOperationException"));
    }

    [Fact]
    public void ANativeThatThrowsWhileRecordingStillAllowsTheAbort()
    {
        var (native, router, _) = Make();
        native.ThrowOnCall = true;
        using var log = FacadeDiagnostics.Capture();
        router.OnAppDomainUnhandled(Thrown(), true);
        Assert.Equal(1, native.FakeTerminator.Aborts);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void ANativeWhoseRunningStateCannotBeReadIsTreatedAsNotRunningAndNotAborted()
    {
        var (native, router, _) = Make();
        native.ThrowOnRead = true;
        router.OnAppDomainUnhandled(Thrown(), true);
        Assert.Equal(0, native.FakeTerminator.Aborts);
    }

    [Fact]
    public void ThePlatformHookRecordsButNeverAborts()
    {
        var (native, router, _) = Make();
        router.OnPlatformUnhandled(Thrown(), true);
        Assert.True(Assert.Single(native.Calls).Unhandled);
        Assert.Equal(0, native.FakeTerminator.Aborts);
    }

    [Fact]
    public void AnUnobservedTaskIsAnErrorReportWithTheAggregateAndNeverAnAbort()
    {
        var (native, router, _) = Make();
        router.OnUnobservedTask(new AggregateException(Thrown()));
        var call = Assert.Single(native.Calls);
        Assert.False(call.Unhandled);
        Assert.Equal("DotNet", call.Domain);
        Assert.Equal("System.AggregateException", JsonDocument.Parse(call.Payload.ReasonJson).RootElement.GetProperty("name").GetString());
        Assert.Equal(0, native.FakeTerminator.Aborts);
    }

    [Fact]
    public async System.Threading.Tasks.Task AnUnobservedTaskTheAppAlreadyLoggedIsNotLoggedAgain()
    {
        var (native, router, service) = Make();
        var aggregate = new AggregateException(Thrown());
        await service.ReportHandledAsync(aggregate, null);
        router.OnUnobservedTask(aggregate);
        router.OnUnobservedTask(aggregate);
        Assert.Single(native.Calls);
    }

    [Fact]
    public void NothingIsRecordedBeforeLaunch()
    {
        var (native, router, _) = Make();
        native.Running = false;
        router.OnUnobservedTask(new AggregateException(Thrown()));
        router.OnPlatformUnhandled(Thrown(), false);
        Assert.Empty(native.Calls);
    }

    [Fact]
    public void NullArgumentsNeverEscape()
    {
        var (_, router, _) = Make();
        router.OnUnobservedTask(null!);
        router.OnPlatformUnhandled(null!, true);
    }

    [Fact]
    public void WithTheAbortOptedOutTheExceptionIsStillRecordedButTheProcessIsNotAborted()
    {
        var native = new FakeNativeExceptions();
        var router = new ExceptionHookRouter(new ExceptionService(native), native, () => false);
        router.OnAppDomainUnhandled(Thrown(), true);
        var call = Assert.Single(native.Calls);
        Assert.True(call.Unhandled);
        Assert.True(call.Terminating);
        Assert.Equal(0, native.FakeTerminator.Aborts);
    }

    [Fact]
    public void WithTheAbortOptedOutLaterSubscribersOfTheEventStillRun()
    {
        var native = new FakeNativeExceptions();
        var router = new ExceptionHookRouter(new ExceptionService(native), native, () => false);
        var order = new System.Collections.Generic.List<string>();
        System.UnhandledExceptionEventHandler chain = (_, e) => router.OnAppDomainUnhandled(e.ExceptionObject, e.IsTerminating);
        chain += (_, _) => order.Add("later");
        chain(this, new UnhandledExceptionEventArgs(Thrown(), true));
        Assert.Equal(new[] { "later" }, order);
        Assert.Equal(0, native.FakeTerminator.Aborts);
    }

    [Fact]
    public void TheOptOutIsReadWhenTheExceptionArrivesNotWhenTheRouterIsBuilt()
    {
        var native = new FakeNativeExceptions();
        var abort = true;
        var router = new ExceptionHookRouter(new ExceptionService(native), native, () => abort);
        abort = false;
        router.OnAppDomainUnhandled(Thrown(), true);
        Assert.Equal(0, native.FakeTerminator.Aborts);
    }

    [Fact]
    public void AnOptOutThatThrowsFallsBackToTheDefaultAbort()
    {
        var native = new FakeNativeExceptions();
        var router = new ExceptionHookRouter(new ExceptionService(native), native, () => throw new InvalidOperationException("SECRET-VALUE-123"));
        router.OnAppDomainUnhandled(Thrown(), true);
        Assert.Equal(1, native.FakeTerminator.Aborts);
    }
}
