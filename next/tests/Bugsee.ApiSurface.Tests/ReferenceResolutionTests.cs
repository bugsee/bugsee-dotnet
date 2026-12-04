using System;
using System.Linq;
using Xunit;

namespace BugseePlugin.ApiSurface.Tests;

/// <summary>
/// The reflection guards read every shipped assembly through MetadataLoadContext; a NuGet-only dependency (the MAUI
/// controls) is not in the output folder, so the resolver must also find it in the package cache.
/// </summary>
public class ReferenceResolutionTests
{
    [Theory]
    [MemberData(nameof(PublicSurfaceTests.PackageTfms), MemberType = typeof(PublicSurfaceTests))]
    public void EveryReferencedAssemblyOfAShippedPackageResolves(string package, string tfm)
    {
        using var asm = ShippedPackages.Get(package).Open(tfm);
        var unresolved = new System.Collections.Generic.List<string>();
        foreach (var t in asm.Assembly.GetTypes())
        {
            try
            {
                _ = t.BaseType;
                _ = t.GetInterfaces();
                foreach (var m in t.GetMembers(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.DeclaredOnly))
                {
                    switch (m)
                    {
                        case System.Reflection.MethodBase mb:
                            foreach (var prm in mb.GetParameters()) { _ = prm.ParameterType.FullName; }
                            if (mb is System.Reflection.MethodInfo mi) { _ = mi.ReturnType.FullName; }
                            break;
                        case System.Reflection.PropertyInfo pi: _ = pi.PropertyType.FullName; break;
                        case System.Reflection.FieldInfo fi: _ = fi.FieldType.FullName; break;
                        case System.Reflection.EventInfo ei: _ = ei.EventHandlerType?.FullName; break;
                    }
                }
            }
            catch (System.IO.FileNotFoundException e)
            {
                unresolved.Add(t.FullName + ": " + e.Message);
            }
        }
        Assert.True(unresolved.Count == 0, "unresolved: " + string.Join(", ", unresolved));
    }
}
