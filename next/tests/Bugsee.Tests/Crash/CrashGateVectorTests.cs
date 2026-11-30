using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using BugseePlugin.Internal.Crash;
using BugseePlugin.Internal.Options;
using Xunit;

namespace BugseePlugin.Tests.Crash;

/// <summary>The managed half of the shared table the C harness also checks (native/tests/predicate-vectors.txt).</summary>
public class CrashGateVectorTests
{
    internal static string VectorsPath => Path.Combine(RepoPaths.NextRoot, "src", "Bugsee.Android.Bindings", "crashgate", "native", "tests", "predicate-vectors.txt");

    public static IEnumerable<object[]> Lines()
    {
        foreach (var raw in File.ReadAllLines(VectorsPath))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }
            yield return new object[] { line };
        }
    }

    [Theory]
    [MemberData(nameof(Lines))]
    public void ManagedAndNativeAgreeOnEveryVectorLine(string line)
    {
        var p = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        switch (p[0])
        {
            case "may_recover":
                var arch = p[6] == "1" ? Architecture.X64 : Architecture.Arm64;
                var actual = ForwardFirstPredicate.MayRecover((CrashSignals)int.Parse(p[1]), int.Parse(p[2]), ulong.Parse(p[3]), ulong.Parse(p[4]), ulong.Parse(p[5]), arch);
                Assert.Equal(p[7] == "1", actual);
                break;
            case "recovered":
                Assert.Equal(p[5] == "1", RecoveryCheck.Recovered(ulong.Parse(p[1]), ulong.Parse(p[2]), ulong.Parse(p[3]), ulong.Parse(p[4])));
                break;
            default:
                Assert.Fail("unknown vector kind");
                break;
        }
    }
}
