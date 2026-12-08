using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace BugseePlugin.Tests.Facade.ViewHierarchy;

/// <summary>
/// Device finding (iOS simulator): a top-level UIWindow has <c>UIView.Window == null</c>, so the probe reported every window as detached and the managed tree was dropped.
/// The platform file cannot run on the host, so this pins that <c>ReadOne</c> keeps treating a UIWindow as attached through <c>ProbeAttachment</c>.
/// </summary>
public class IosGeometryProbeSourceTests
{
    private static string Code()
    {
        var path = Path.Combine(RepoPaths.NextRoot, "src", "Bugsee", "Platforms", "iOS", "Facade", "ViewHierarchy", "FacadeRuntime.ViewHierarchy.iOS.cs");
        return Regex.Replace(File.ReadAllText(path), @"//[^\n]*|/\*.*?\*/", string.Empty, RegexOptions.Singleline);
    }

    [Fact]
    public void AttachmentIsDecidedByProbeAttachmentWithTheWindowItselfCase() => Assert.Contains("ProbeAttachment.IsAttached(view is UIWindow", Code());

    [Fact]
    public void ARootWindowIsItsOwnWindowForTheScreenConversion() => Assert.Contains("view as UIWindow ?? view.Window", Code());
}
