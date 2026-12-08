using System;
using System.Linq;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Tests.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.Exceptions;

/// <summary>Plan F4: InstallExceptionHandlers, UninstallExceptionHandlers and HandleTaskExceptions.</summary>
public class ExceptionHandlerInstallerTests
{
    [Fact]
    public void InstallWithoutArgumentsAttachesTheDefaultHooks()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.InstallExceptionHandlers();
        }
        Assert.Equal(BugseeExceptionHandlers.AppDomain | BugseeExceptionHandlers.Platform, native.FakeHooks.Attached);
        Assert.NotNull(native.FakeHooks.Sink);
    }

    [Fact]
    public void InstallingAgainAddsHooks()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.InstallExceptionHandlers(BugseeExceptionHandlers.AppDomain);
            Bugsee.InstallExceptionHandlers(BugseeExceptionHandlers.UnobservedTask);
        }
        Assert.Equal(BugseeExceptionHandlers.AppDomain | BugseeExceptionHandlers.UnobservedTask, native.FakeHooks.Attached);
    }

    [Fact]
    public void UninstallRemovesEverything()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.InstallExceptionHandlers(BugseeExceptionHandlers.All);
            Bugsee.UninstallExceptionHandlers();
            Assert.False(Bugsee.HandleTaskExceptions);
        }
        Assert.Equal(BugseeExceptionHandlers.None, native.FakeHooks.Attached);
    }

    [Fact]
    public void HandleTaskExceptionsTogglesOnlyTheUnobservedTaskHook()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Assert.False(Bugsee.HandleTaskExceptions);
            Bugsee.InstallExceptionHandlers(BugseeExceptionHandlers.AppDomain);
            Bugsee.HandleTaskExceptions = true;
            Assert.True(Bugsee.HandleTaskExceptions);
            Assert.Equal(BugseeExceptionHandlers.AppDomain | BugseeExceptionHandlers.UnobservedTask, native.FakeHooks.Attached);
            Bugsee.HandleTaskExceptions = false;
            Assert.False(Bugsee.HandleTaskExceptions);
            Assert.Equal(BugseeExceptionHandlers.AppDomain, native.FakeHooks.Attached);
        }
    }

    [Fact]
    public void InstallNoneAttachesNothing()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.InstallExceptionHandlers(BugseeExceptionHandlers.None);
        }
        Assert.Equal(BugseeExceptionHandlers.None, native.FakeHooks.Attached);
    }

    [Fact]
    public void UnknownFlagBitsAreRejectedWithAParameterWarning()
    {
        var native = new FakeNativeExceptions();
        using var log = FacadeDiagnostics.Capture();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.InstallExceptionHandlers((BugseeExceptionHandlers)64);
        }
        Assert.Equal(0, native.FakeHooks.Attaches);
        Assert.Contains(log.Messages, m => m.Contains("'which'"));
    }

    [Fact]
    public void HooksThatFailToAttachNeverEscapeAndWarnWithoutText()
    {
        var native = new FakeNativeExceptions();
        native.FakeHooks.ThrowOnAttach = true;
        using var log = FacadeDiagnostics.Capture();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.InstallExceptionHandlers();
            Bugsee.HandleTaskExceptions = true;
        }
        Assert.NotEmpty(log.Messages);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
    }

    [Fact]
    public void WithoutANativeSdkTheChoiceIsRememberedAndNothingIsHooked()
    {
        using (FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(null))))
        {
            Bugsee.InstallExceptionHandlers();
            Bugsee.HandleTaskExceptions = true;
            Assert.True(Bugsee.HandleTaskExceptions);
            Bugsee.UninstallExceptionHandlers();
            Assert.False(Bugsee.HandleTaskExceptions);
        }
    }

    [Fact]
    public async System.Threading.Tasks.Task TheInstalledSinkRecordsThroughTheSameRuntime()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.InstallExceptionHandlers();
            native.FakeHooks.Sink!.OnAppDomainUnhandled(new InvalidOperationException(), true);
            await System.Threading.Tasks.Task.CompletedTask;
        }
        Assert.True(native.Calls.Single().Terminating);
        Assert.Equal(1, native.FakeTerminator.Aborts);
    }

    [Fact]
    public void TheInstanceFormForwards()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            IBugsee bugsee = Bugsee.GetInstance();
            bugsee.InstallExceptionHandlers(BugseeExceptionHandlers.All);
            bugsee.HandleTaskExceptions = false;
            Assert.False(bugsee.HandleTaskExceptions);
            bugsee.UninstallExceptionHandlers();
        }
        Assert.Equal(BugseeExceptionHandlers.None, native.FakeHooks.Attached);
        Assert.True(native.FakeHooks.Attaches >= 2);
    }

    [Fact]
    public void ConcurrentInstallsEndWithTheUnionOfTheirHooks()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            var runtime = FacadeRuntime.Current;
            System.Threading.Tasks.Parallel.For(0, 3, i =>
                runtime.ExceptionHandlers.Install(i == 0 ? BugseeExceptionHandlers.AppDomain : i == 1 ? BugseeExceptionHandlers.UnobservedTask : BugseeExceptionHandlers.Platform));
        }
        Assert.Equal(BugseeExceptionHandlers.All, native.FakeHooks.Attached);
    }

    [Fact]
    public void ByDefaultTheInstalledAppDomainHookAbortsAfterRecording()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.InstallExceptionHandlers();
            native.FakeHooks.Sink!.OnAppDomainUnhandled(new InvalidOperationException("x"), true);
        }
        Assert.Equal(1, native.FakeTerminator.Aborts);
    }

    [Fact]
    public void DoNotAbortKeepsTheRecordButSkipsTheAbort()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.InstallExceptionHandlers(BugseeExceptionHandlers.Default | BugseeExceptionHandlers.DoNotAbort);
            Assert.Equal(BugseeExceptionHandlers.Default | BugseeExceptionHandlers.DoNotAbort, native.FakeHooks.Attached);
            native.FakeHooks.Sink!.OnAppDomainUnhandled(new InvalidOperationException("x"), true);
        }
        Assert.Single(native.Calls);
        Assert.Equal(0, native.FakeTerminator.Aborts);
    }

    [Fact]
    public void DoNotAbortInstalledAfterTheDefaultHooksTakesEffectOnTheHooksAlreadyAttached()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.InstallExceptionHandlers();
            Bugsee.InstallExceptionHandlers(BugseeExceptionHandlers.DoNotAbort);
            Assert.Equal(BugseeExceptionHandlers.Default | BugseeExceptionHandlers.DoNotAbort, native.FakeHooks.Attached);
            native.FakeHooks.Sink!.OnAppDomainUnhandled(new InvalidOperationException("x"), true);
        }
        Assert.Equal(0, native.FakeTerminator.Aborts);
    }

    [Fact]
    public void UninstallForgetsTheOptOutSoTheNextDefaultInstallAbortsAgain()
    {
        var native = new FakeNativeExceptions();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.InstallExceptionHandlers(BugseeExceptionHandlers.Default | BugseeExceptionHandlers.DoNotAbort);
            Bugsee.UninstallExceptionHandlers();
            Bugsee.InstallExceptionHandlers();
            native.FakeHooks.Sink!.OnAppDomainUnhandled(new InvalidOperationException("x"), true);
        }
        Assert.Equal(1, native.FakeTerminator.Aborts);
    }

    [Fact]
    public void DoNotAbortAloneAttachesNoHookAndIsNotRejected()
    {
        var native = new FakeNativeExceptions();
        using var log = FacadeDiagnostics.Capture();
        using (FacadeRuntime.Override(native.Runtime()))
        {
            Bugsee.InstallExceptionHandlers(BugseeExceptionHandlers.DoNotAbort);
        }
        Assert.DoesNotContain(log.Messages, m => m.Contains("'which'"));
    }
}
