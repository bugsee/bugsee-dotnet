using System;
using System.Reflection;
using System.Reflection.Emit;
using System.Text.RegularExpressions;
using BugseePlugin.Internal.Facade.Exceptions;
using Xunit;

namespace BugseePlugin.Tests.Facade.Exceptions;

/// <summary>Open question 1: the portable PDB id is the symbol key; reading it must never throw.</summary>
public class PortablePdbIdReaderTests
{
    [Fact]
    public void ADebugBuiltModuleYieldsGuidPlusStampInHex()
    {
        var id = PortablePdbIdReader.ForModule(typeof(PortablePdbIdReaderTests).Module);
        Assert.NotNull(id);
        Assert.Matches(new Regex("^[0-9a-f]{40}$"), id);
        Assert.Equal(id, PortablePdbIdReader.ForModule(typeof(PortablePdbIdReaderTests).Module));
    }

    [Fact]
    public void AMissingFileYieldsNull()
    {
        Assert.Null(PortablePdbIdReader.ReadFile("/no/such/file.dll"));
    }

    [Fact]
    public void AFileThatIsNotAPortableExecutableYieldsNull()
    {
        var path = System.IO.Path.GetTempFileName();
        try
        {
            System.IO.File.WriteAllText(path, "not a pe file");
            Assert.Null(PortablePdbIdReader.ReadFile(path));
        }
        finally
        {
            System.IO.File.Delete(path);
        }
    }

    [Fact]
    public void ADynamicModuleYieldsNullInsteadOfThrowing()
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("Dyn"), AssemblyBuilderAccess.Run);
        var module = assembly.DefineDynamicModule("Dyn");
        Assert.Null(PortablePdbIdReader.ForModule(module));
    }
}
