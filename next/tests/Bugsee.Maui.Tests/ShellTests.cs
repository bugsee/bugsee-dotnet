using System.Reflection;
using Xunit;

namespace BugseePlugin.Maui.Tests;

public class ShellTests
{
    [Fact]
    public void ThePackageAssemblyIsReferencedAndNamedAfterItsProject()
    {
        var assembly = Assembly.Load("Bugsee.Maui");
        Assert.Equal("Bugsee.Maui", assembly.GetName().Name);
    }
}
