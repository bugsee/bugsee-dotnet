using System;
using System.Linq;
using System.Reflection;
using BugseePlugin.Internal.Options;
using BugseePlugin.Internal.Safety;
using Xunit;

namespace BugseePlugin.Tests.Options;

/// <summary>
/// The property-to-key table cannot rot: every public settable option property is accounted for, every mapped key is
/// one the pinned SDKs accept on the platform of the class that declares the property.
/// </summary>
public class LaunchOptionMapTests
{
    private static readonly Type[] OptionClasses = { typeof(BugseeLaunchOptions), typeof(AndroidLaunchOptions), typeof(IOSLaunchOptions) };

    private static string[] PublicSettableProperties(Type t) =>
        t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(p => p.CanWrite).Select(p => p.Name).ToArray();

    [Fact]
    public void EveryPublicSettablePropertyIsMappedStoredOnlySpecialOrAnAlias()
    {
        var accounted = LaunchOptionMap.Entries.Select(e => e.Property)
            .Concat(LaunchOptionMap.StoreOnly).Concat(LaunchOptionMap.Special).Append("DetectAppExit").ToHashSet();
        var missing = OptionClasses.SelectMany(PublicSettableProperties).Where(n => !accounted.Contains(n)).ToList();
        Assert.True(missing.Count == 0, "properties with no row in LaunchOptionMap: " + string.Join(", ", missing));
    }

    [Fact]
    public void EveryRowNamesARealPropertyAndNoRowIsListedTwice()
    {
        var real = OptionClasses.SelectMany(PublicSettableProperties).ToHashSet();
        Assert.All(LaunchOptionMap.Entries, e => Assert.Contains(e.Property, real));
        Assert.All(LaunchOptionMap.StoreOnly, n => Assert.Contains(n, real));
        Assert.All(LaunchOptionMap.Special, n => Assert.Contains(n, real));
        Assert.Equal(LaunchOptionMap.Entries.Count, LaunchOptionMap.Entries.Select(e => e.Property).Distinct().Count());
        Assert.Equal(LaunchOptionMap.Entries.Count, LaunchOptionMap.Entries.Select(e => e.Key.Key).Distinct().Count());
    }

    [Fact]
    public void ASharedClassPropertyMapsToAKeyBothPlatformsAcceptExceptTheDocumentedIosOnlyOne()
    {
        var baseProps = PublicSettableProperties(typeof(BugseeLaunchOptions));
        foreach (var e in LaunchOptionMap.Entries.Where(e => baseProps.Contains(e.Property)))
        {
            if (e.Property == "CaptureDeviceAndNetworkNames")
            {
                Assert.Equal(OptionPlatforms.Ios, e.Key.Platforms);
            }
            else
            {
                Assert.Equal(OptionPlatforms.Both, e.Key.Platforms);
            }
        }
    }

    [Fact]
    public void APlatformClassPropertyMapsToAKeyItsPlatformAccepts()
    {
        foreach (var e in LaunchOptionMap.Entries.Where(e => PublicSettableProperties(typeof(AndroidLaunchOptions)).Contains(e.Property)))
        {
            Assert.True(e.Key.IsAcceptedBy(NativePlatform.Android), e.Property);
        }
        foreach (var e in LaunchOptionMap.Entries.Where(e => PublicSettableProperties(typeof(IOSLaunchOptions)).Contains(e.Property)))
        {
            Assert.True(e.Key.IsAcceptedBy(NativePlatform.Ios), e.Property);
        }
    }

    [Fact]
    public void ValueKindsMatchTheKeyTypesOfThePinnedSdks()
    {
        foreach (var e in LaunchOptionMap.Entries)
        {
            var expected = e.Key.ValueType switch
            {
                OptionValueType.Boolean => LaunchValueKind.Bool,
                OptionValueType.Int => LaunchValueKind.Int,
                OptionValueType.Float => LaunchValueKind.Float,
                OptionValueType.Enum => LaunchValueKind.Enum,
                OptionValueType.String => LaunchValueKind.String,
                _ => throw new InvalidOperationException(),
            };
            Assert.True(expected == e.Kind, e.Property);
        }
    }
}
