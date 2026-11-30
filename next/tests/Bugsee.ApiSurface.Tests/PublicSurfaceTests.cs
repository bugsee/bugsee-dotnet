using System;
using System.Linq;
using Xunit;

namespace BugseePlugin.ApiSurface.Tests;

/// <summary>
/// Facade plan 3.1 and 5.2.2. Only deliberate API may be public. Everything the library merely needs to share
/// across its own files (and across the test assembly via InternalsVisibleTo) is internal.
/// </summary>
public class PublicSurfaceTests
{
    public static TheoryData<string, string> PackageTfms()
    {
        var data = new TheoryData<string, string>();
        foreach (var p in ShippedPackages.All)
        {
            foreach (var tfm in p.Tfms)
            {
                data.Add(p.Name, tfm);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(PackageTfms))]
    public void EveryPublicTypeIsInAnAllowedNamespace(string package, string tfm)
    {
        var p = ShippedPackages.Get(package);
        using var asm = p.Open(tfm);
        var offenders = asm.Assembly.GetExportedTypes()
            .Where(t => !p.AllowedNamespaces.Contains(t.Namespace ?? string.Empty))
            .Select(t => t.FullName)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        Assert.True(offenders.Count == 0,
            $"{package} ({tfm}) exposes public types outside {string.Join(" / ", p.AllowedNamespaces)}; make them internal:\n  "
            + string.Join("\n  ", offenders));
    }

    [Theory]
    [MemberData(nameof(PackageTfms))]
    public void NoPublicTypeLivesUnderAnInternalNamespace(string package, string tfm)
    {
        using var asm = ShippedPackages.Get(package).Open(tfm);
        var offenders = asm.Assembly.GetExportedTypes()
            .Where(t => (t.Namespace ?? string.Empty).Split('.').Contains("Internal"))
            .Select(t => t.FullName)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        Assert.True(offenders.Count == 0,
            $"{package} ({tfm}) leaks internals through public types:\n  " + string.Join("\n  ", offenders));
    }
}

/// <summary>Plan G3/G4: the old public delegate types stay, so customer fields and variables declared with them still compile.</summary>
public class LegacyDelegateTests
{
    [Theory]
    [InlineData("BugseePlugin.BugseeAttachmentsHandler", "System.Collections.Generic.IList`1", "BugseePlugin.IBugseeReport")]
    [InlineData("BugseePlugin.BugseeExtendedReportCreationHandler", "System.Void", "BugseePlugin.IBugseeExtendedReport")]
    public void TheOldDelegateTypeIsPublicWithItsOldSignature(string name, string returns, string parameter)
    {
        foreach (var tfm in ShippedPackages.Library.Tfms)
        {
            using var asm = ShippedPackages.Library.Open(tfm);
            var type = asm.Assembly.GetType(name);
            Assert.True(type != null && type.IsPublic, $"{name} is missing or not public on {tfm}");
            Assert.Equal("System.MulticastDelegate", type!.BaseType!.FullName);
            var invoke = type.GetMethod("Invoke")!;
            Assert.StartsWith(returns, invoke.ReturnType.FullName);
            Assert.Equal(parameter, Assert.Single(invoke.GetParameters()).ParameterType.FullName);
        }
    }

    [Fact]
    public void TheStaticApiTakesTheOldDelegateTypes()
    {
        using var asm = ShippedPackages.Library.Open(ShippedPackages.Library.Tfms.First());
        var bugsee = asm.Assembly.GetType("BugseePlugin.Bugsee")!;
        Assert.Equal("BugseePlugin.BugseeExtendedReportCreationHandler", bugsee.GetMethod("CreateReport")!.GetParameters()[0].ParameterType.FullName);
        Assert.Equal("BugseePlugin.BugseeAttachmentsHandler", bugsee.GetMethod("SetAttachmentsHandler")!.GetParameters()[0].ParameterType.FullName);
    }
}

/// <summary>Every package of the solution is built, named after its project, and keeps off the shadowing namespace.</summary>
public class PackageShellTests
{
    [Theory]
    [MemberData(nameof(PublicSurfaceTests.PackageTfms), MemberType = typeof(PublicSurfaceTests))]
    public void ThePackageIsBuiltForEachTargetAndNamedAfterItsProject(string package, string tfm)
    {
        using var asm = ShippedPackages.Get(package).Open(tfm);
        Assert.Equal(package, asm.Name);
    }

    [Theory]
    [MemberData(nameof(PublicSurfaceTests.PackageTfms), MemberType = typeof(PublicSurfaceTests))]
    public void NoTypeOfThePackageSitsUnderATopLevelBugseeNamespace(string package, string tfm)
    {
        using var asm = ShippedPackages.Get(package).Open(tfm);
        var offenders = asm.Assembly.GetTypes()
            .Select(t => t.Namespace ?? string.Empty)
            .Where(ns => ns == "Bugsee" || ns.StartsWith("Bugsee.", StringComparison.Ordinal))
            .Distinct()
            .ToList();
        Assert.True(offenders.Count == 0, string.Join(", ", offenders));
    }
}
