using System.Reflection;
using Xunit;

namespace BugseePlugin.Extensions.Logging.Tests;

public class ShellTests
{
    [Fact]
    public void ThePackageAssemblyIsReferencedAndNamedAfterItsProject()
    {
        var assembly = Assembly.Load("Bugsee.Extensions.Logging");
        Assert.Equal("Bugsee.Extensions.Logging", assembly.GetName().Name);
    }
}
