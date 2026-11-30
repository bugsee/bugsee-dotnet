using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BugseePlugin.Internal.Facade.Appearance;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Safety;
using BugseePlugin.Tests.Facade.Core;
using Xunit;

namespace BugseePlugin.Tests.Facade.Appearance;

/// <summary>H1, H2, H4 (facade plan 2.H): the appearance object over the seam; a wrong-platform write is a no-op plus one warning.</summary>
public class AppearanceFacadeTests
{
    private static IDisposable Use(NativePlatform? platform, FakeNativeAppearance fake) =>
        FacadeRuntime.Override(new FacadeRuntime(new FakeNativeCore(platform)).UseAppearance(fake));

    private static IEnumerable<string> NamesOf(Type iface) =>
        iface.GetProperties().Where(p => p.GetCustomAttribute<ObsoleteAttribute>() == null).Select(p => p.Name);

    public static TheoryData<string, string> ReportNamesOnBothPlatforms
    {
        get
        {
            var d = new TheoryData<string, string>();
            foreach (var p in new[] { "Android", "Ios" })
                foreach (var n in NamesOf(typeof(IBugseeReportAppearance)))
                    d.Add(p, n);
            return d;
        }
    }

    public static TheoryData<string, string> FeedbackNamesOnBothPlatforms
    {
        get
        {
            var d = new TheoryData<string, string>();
            foreach (var p in new[] { "Android", "Ios" })
                foreach (var n in NamesOf(typeof(IBugseeFeedbackAppearance)))
                    d.Add(p, n);
            return d;
        }
    }

    private static PropertyInfo Prop(object target, string name) => target.GetType().GetProperty(name)!;

    private static void Exercise(string platform, AppearanceArea area, string name)
    {
        var p = Enum.Parse<NativePlatform>(platform);
        var entry = AppearanceTable.Find(area, name);
        Assert.True(entry != null, "no table entry for " + area + "." + name);
        var key = entry!.KeyFor(p);
        var fake = new FakeNativeAppearance();
        using var log = FacadeDiagnostics.Capture();
        using (Use(p, fake))
        {
            object target = area == AppearanceArea.Report ? Bugsee.Appearance.Report : Bugsee.Appearance.Feedback;
            var prop = Prop(target, name);
            object value = entry.Kind == AppearanceValueKind.Text ? "hello" : (BugseeColor?)BugseeColor.FromArgb(unchecked((int)0xFF112233));
            prop.SetValue(target, value);
            var read = prop.GetValue(target);
            if (key == null)
            {
                Assert.Empty(fake.Calls);
                Assert.Null(read);
                var line = Assert.Single(log.Messages);
                Assert.Contains(name, line);
                Assert.DoesNotContain("hello", line);
            }
            else
            {
                Assert.Equal(value, read);
                Assert.Contains(fake.Calls, c => c.Contains(key));
                Assert.All(fake.Calls, c => Assert.Contains(key, c));
                Assert.Empty(log.Messages);
            }
        }
    }

    [Theory]
    [MemberData(nameof(ReportNamesOnBothPlatforms))]
    public void EveryReportNameIsWrittenAndReadUnderTheRightNativeKeyOrIgnoredWithAWarning(string platform, string name) =>
        Exercise(platform, AppearanceArea.Report, name);

    [Theory]
    [MemberData(nameof(FeedbackNamesOnBothPlatforms))]
    public void EveryFeedbackNameIsWrittenAndReadUnderTheRightNativeKeyOrIgnoredWithAWarning(string platform, string name) =>
        Exercise(platform, AppearanceArea.Feedback, name);

    [Fact]
    public void AColorGoesToNativeAsItsPackedArgbAndNullClearsIt()
    {
        var fake = new FakeNativeAppearance();
        using (Use(NativePlatform.Android, fake))
        {
            Bugsee.Appearance.Report.TextColor = BugseeColor.FromArgb(0x80, 0x11, 0x22, 0x33);
            Assert.Equal(unchecked((int)0x80112233), fake.Colors["Report::TextColor"]);
            Assert.Equal(BugseeColor.FromArgb(0x80, 0x11, 0x22, 0x33), Bugsee.Appearance.Report.TextColor);
            Bugsee.Appearance.Report.TextColor = null;
            Assert.False(fake.Colors.ContainsKey("Report::TextColor"));
            Assert.Null(Bugsee.Appearance.Report.TextColor);
        }
    }

    [Fact]
    public void ATransparentBlackIsAValueNotAnAbsence()
    {
        var fake = new FakeNativeAppearance();
        using (Use(NativePlatform.Ios, fake))
        {
            Bugsee.Appearance.Report.TextColor = BugseeColor.Empty;
            Assert.Equal(BugseeColor.Empty, Bugsee.Appearance.Report.TextColor);
        }
    }

    [Fact]
    public void PlaceholdersAreTextAndNullClearsThem()
    {
        var fake = new FakeNativeAppearance();
        using (Use(NativePlatform.Android, fake))
        {
            Bugsee.Appearance.Report.SummaryPlaceholder = "What happened?";
            Assert.Equal("What happened?", fake.Texts["Report::SummaryPlaceholder"]);
            Bugsee.Appearance.Report.SummaryPlaceholder = null;
            Assert.Empty(fake.Texts);
        }
        var ios = new FakeNativeAppearance();
        using (Use(NativePlatform.Ios, ios))
        {
            Bugsee.Appearance.Report.EmailPlaceholder = "you@example.test";
            Assert.Equal("you@example.test", ios.Texts["reportEmailPlaceholder"]);
        }
    }

    [Fact]
    public void AWrongPlatformWriteWarnsOncePerNameAndPlatformAndNeverEchoesTheValue()
    {
        var fake = new FakeNativeAppearance();
        using var log = FacadeDiagnostics.Capture();
        using (Use(NativePlatform.Android, fake))
        {
            Bugsee.Appearance.Report.CellBackgroundColor = BugseeColor.FromArgb(unchecked((int)0xFF010203));
            Bugsee.Appearance.Report.CellBackgroundColor = BugseeColor.FromArgb(unchecked((int)0xFF040506));
            Bugsee.Appearance.Report.NavigationBarColor = BugseeColor.FromArgb(unchecked((int)0xFF040506));
        }
        Assert.Equal(2, log.Messages.Count);
        Assert.Contains("CellBackgroundColor", log.Messages[0]);
        Assert.Contains("Android", log.Messages[0]);
        Assert.Contains("NavigationBarColor", log.Messages[1]);
        Assert.All(log.Messages, m => Assert.DoesNotContain("FF0", m, StringComparison.OrdinalIgnoreCase));
        Assert.Empty(fake.Calls);
    }

    [Fact]
    public void AWriteWithoutANativeSdkIsDroppedAndAReadIsNull()
    {
        var fake = new FakeNativeAppearance();
        using var log = FacadeDiagnostics.Capture();
        using (Use(null, fake))
        {
            Bugsee.Appearance.Report.TextColor = BugseeColor.FromArgb(1);
            Bugsee.Appearance.Report.SummaryPlaceholder = "x";
            Assert.Null(Bugsee.Appearance.Report.TextColor);
            Assert.Null(Bugsee.Appearance.Report.SummaryPlaceholder);
        }
        Assert.Empty(fake.Calls);
        var line = Assert.Single(log.Messages); // one warning per process for the neutral platform
        Assert.Contains("no native Bugsee SDK", line);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ANativeThatThrowsNeverReachesTheAppAndNamesOnlyTheExceptionClass(bool onSet)
    {
        var fake = new FakeNativeAppearance { ThrowOnSet = onSet, ThrowOnGet = !onSet };
        using var log = FacadeDiagnostics.Capture();
        using (Use(NativePlatform.Android, fake))
        {
            if (onSet) Bugsee.Appearance.Report.TextColor = BugseeColor.FromArgb(1);
            else Assert.Null(Bugsee.Appearance.Report.TextColor);
        }
        var line = Assert.Single(log.Messages);
        Assert.Contains("InvalidOperationException", line);
        Assert.DoesNotContain("SECRET", line);
    }

    [Fact]
    public void TheObsoleteFeedbackAliasIsTheSameValueAsTheNewName()
    {
        var fake = new FakeNativeAppearance();
        using (Use(NativePlatform.Android, fake))
        {
#pragma warning disable CS0618
            Bugsee.Appearance.Feedback.FeedbackVersionChangedTextColor = BugseeColor.FromArgb(7);
#pragma warning restore CS0618
            Assert.Equal(BugseeColor.FromArgb(7), Bugsee.Appearance.Feedback.VersionChangedTextColor);
            Assert.Equal(7, fake.Colors["Feedback::VersionChangedTextColor"]);
        }
    }

    [Fact]
    public void TheAppearanceObjectIsOneInstanceInTheStaticAndTheInstanceForm()
    {
        Assert.Same(Bugsee.Appearance, Bugsee.Appearance);
        Assert.Same(Bugsee.Appearance, Bugsee.GetInstance().Appearance);
        Assert.Same(Bugsee.Appearance.Report, Bugsee.Appearance.Report);
    }

    [Fact]
    public void SetKeyboardVisibilityHasNoEffectAndSaysNothing()
    {
        var fake = new FakeNativeAppearance();
        using var log = FacadeDiagnostics.Capture();
        using (Use(NativePlatform.Android, fake))
        {
#pragma warning disable CS0618
            Bugsee.SetKeyboardVisibility(true);
            Bugsee.GetInstance().SetKeyboardVisibility(false);
#pragma warning restore CS0618
        }
        Assert.Empty(fake.Calls);
        Assert.Empty(log.Messages);
    }

    [Fact]
    public void AnUnknownNameOrTheWrongKindOfValueNeverReachesNative()
    {
        var fake = new FakeNativeAppearance();
        using var log = FacadeDiagnostics.Capture();
        using (Use(NativePlatform.Android, fake))
        {
            AppearanceAccess.SetColor(AppearanceArea.Report, "NoSuchName", BugseeColor.FromArgb(1));
            AppearanceAccess.SetColor(AppearanceArea.Report, "SummaryPlaceholder", BugseeColor.FromArgb(1)); // a text name
            AppearanceAccess.SetString(AppearanceArea.Report, "TextColor", "x");                            // a color name
            Assert.Null(AppearanceAccess.GetColor(AppearanceArea.Report, "NoSuchName"));
            Assert.Null(AppearanceAccess.GetColor(AppearanceArea.Report, "SummaryPlaceholder"));
            Assert.Null(AppearanceAccess.GetString(AppearanceArea.Report, "TextColor"));
        }
        Assert.Empty(fake.Calls);
    }

    [Fact]
    public void TheNeutralSeamKeepsNothing()
    {
        var n = NeutralAppearance.Instance;
        Assert.False(n.SetColor("k", 1));
        Assert.Null(n.GetColor("k"));
        Assert.False(n.SetString("k", "v"));
        Assert.Null(n.GetString("k"));
    }
}
