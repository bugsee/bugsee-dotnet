using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Xunit;

namespace BugseePlugin.Maui.Tests;

/// <summary>
/// Pins the call sites of the Bugsee.Maui assembly itself (design 8.2): no member that carries user-visible text, a binding
/// value or a route may be referenced by anything in the package, and the throwing ViewHandler of T PlatformView is never used.
/// </summary>
public class ReaderDriftGuardTests
{
    private static readonly string[] ForbiddenMembers =
    {
        "get_Text", "set_Text", "get_FormattedText", "get_Placeholder", "get_Title", "get_Description", "get_Detail",
        "get_BindingContext", "get_ClassId", "get_Route", "GetSemanticProperties", "get_Source", "get_ToolTip",
        "GetDescription", "GetHint", "GetHeadingLevel", "GetText",
    };

    private static IEnumerable<(string Type, string Member)> References()
    {
        var path = typeof(BugseeMauiOptions).Assembly.Location;
        using var stream = File.OpenRead(path);
        using var pe = new PEReader(stream);
        var md = pe.GetMetadataReader();
        foreach (var h in md.MemberReferences)
        {
            var m = md.GetMemberReference(h);
            string type = "";
            if (m.Parent.Kind == HandleKind.TypeReference)
            {
                var t = md.GetTypeReference((TypeReferenceHandle)m.Parent);
                type = md.GetString(t.Namespace) + "." + md.GetString(t.Name);
            }
            else if (m.Parent.Kind == HandleKind.TypeSpecification)
            {
                type = "spec";
            }
            yield return (type, md.GetString(m.Name));
        }
    }

    [Fact]
    public void NoTextBearingOrBindingMemberIsReferenced()
    {
        var bad = References().Where(r => ForbiddenMembers.Contains(r.Member)
            && (r.Type.StartsWith("Microsoft.Maui", StringComparison.Ordinal) || r.Type == "spec")).ToList();
        Assert.True(bad.Count == 0, "forbidden member references: " + string.Join(", ", bad.Select(b => b.Type + "::" + b.Member)));
    }

    [Fact]
    public void TheThrowingTypedPlatformViewIsNotReferenced()
    {
        var bad = References().Where(r => r.Member == "get_PlatformView" && r.Type != "Microsoft.Maui.IElementHandler").ToList();
        Assert.True(bad.Count == 0, "typed PlatformView references: " + string.Join(", ", bad.Select(b => b.Type)));
    }

    [Fact]
    public void ObjectToStringIsNeverCalledOnAnElement()
    {
        var bad = References().Where(r => r.Member == "ToString" && r.Type.StartsWith("Microsoft.Maui", StringComparison.Ordinal)).ToList();
        Assert.Empty(bad);
    }

    [Fact]
    public void TheGuardSeesTheAssemblyAtAll()
    {
        Assert.Contains(References(), r => r.Member == "GetVisualChildren");
    }
}
