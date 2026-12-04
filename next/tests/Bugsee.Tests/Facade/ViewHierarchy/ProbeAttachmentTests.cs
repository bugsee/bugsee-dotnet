using BugseePlugin.Internal.Facade.ViewHierarchy;
using Xunit;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

/// <summary>
/// V finding (iOS simulator): the managed tree never reached the capture data because the probe reported the top-level UIWindow as not attached
/// (UIView.Window of a UIWindow is null), so the assembler dropped every window and answered null.
/// </summary>
public class ProbeAttachmentTests
{
    [Fact]
    public void AWindowIsAttachedEvenThoughItHasNoWindowAboveIt() => Assert.True(ProbeAttachment.IsAttached(isWindowItself: true, hasWindow: false));

    [Fact]
    public void AViewInAWindowIsAttached() => Assert.True(ProbeAttachment.IsAttached(false, true));

    [Fact]
    public void AViewOutsideAnyWindowIsNotAttached() => Assert.False(ProbeAttachment.IsAttached(false, false));
}
