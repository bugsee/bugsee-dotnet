using System;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using BugseePlugin.Internal.Facade.Exceptions;
using Xunit;

namespace BugseePlugin.Tests.Facade.Exceptions;

/// <summary>Plan F1 and open question 1: the payload document, its symbolication ids, and what it must never carry.</summary>
public class ExceptionPayloadBuilderTests
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Exception Thrown(string message, Exception? inner = null)
    {
        try
        {
            throw new InvalidOperationException(message, inner);
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private static JsonElement Doc(ManagedExceptionPayload payload) => JsonDocument.Parse(payload.ReasonJson).RootElement.Clone();

    [Fact]
    public void TheCarrierNameIsTheOneThePreviousSdkUsed()
    {
        var payload = ExceptionPayloadBuilder.Build(Thrown("x"));
        Assert.Equal("DotnetManagedException", payload.Name);
        Assert.Equal("DotnetManagedException", ManagedExceptionPayload.CarrierName);
    }

    [Fact]
    public void TheDocumentNamesTheExceptionTypeAndCarriesItsMessageAsReason()
    {
        var ex = Thrown("SECRET-VALUE-123");
        ex.Data["token"] = "SECRET-DATA-456";
        var payload = ExceptionPayloadBuilder.Build(ex);
        Assert.Equal("System.InvalidOperationException", Doc(payload).GetProperty("name").GetString());
        Assert.Equal("SECRET-VALUE-123", Doc(payload).GetProperty("reason").GetString());
        Assert.DoesNotContain("SECRET-DATA", payload.ReasonJson);
        Assert.DoesNotContain("SECRET", payload.Name);
    }

    [Fact]
    public void AnInnerExceptionCarriesItsOwnMessage()
    {
        var outer = new InvalidOperationException("outer-msg", new ArgumentException("inner-msg"));
        var doc = Doc(ExceptionPayloadBuilder.Build(outer));
        Assert.Equal("outer-msg", doc.GetProperty("reason").GetString());
        Assert.Equal("inner-msg", doc.GetProperty("inner").GetProperty("reason").GetString());
    }

    [Fact]
    public void AMessageThatThrowsLeavesReasonEmpty()
    {
        var doc = Doc(ExceptionPayloadBuilder.Build(new ThrowingMessage()));
        Assert.Equal("", doc.GetProperty("reason").GetString());
    }

    private sealed class ThrowingMessage : Exception
    {
        public override string Message => throw new InvalidOperationException("boom");
    }

    [Fact]
    public void AnExplicitReasonTheAppSuppliedOnPurposeIsKept()
    {
        var payload = ExceptionPayloadBuilder.Build(Thrown("x"), "assertion text");
        Assert.Equal("assertion text", Doc(payload).GetProperty("reason").GetString());
    }

    [Fact]
    public void FramesCarryTheSymbolicationIds()
    {
        var method = typeof(ExceptionPayloadBuilderTests).GetMethod("Thrown", BindingFlags.NonPublic | BindingFlags.Static)!;
        var payload = ExceptionPayloadBuilder.Build(Thrown("x"), pdbIdOf: _ => "abc123");
        var frame = Doc(payload).GetProperty("frames").EnumerateArray().First();
        Assert.Equal(method.MetadataToken, frame.GetProperty("method_token").GetInt32());
        Assert.Equal(method.Module.ModuleVersionId.ToString("N"), frame.GetProperty("mvid").GetString());
        Assert.True(frame.GetProperty("il_offset").GetInt32() >= 0);
        Assert.Equal("abc123", frame.GetProperty("pdb_id").GetString());
        Assert.Contains("Thrown", frame.GetProperty("trace").GetString());
        Assert.True(frame.GetProperty("user").GetBoolean());
    }

    [Fact]
    public void AFrameWithoutAPdbIdOmitsTheField()
    {
        var payload = ExceptionPayloadBuilder.Build(Thrown("x"), pdbIdOf: _ => null);
        var frame = Doc(payload).GetProperty("frames").EnumerateArray().First();
        Assert.False(frame.TryGetProperty("pdb_id", out _));
    }

    [Fact]
    public void AFrameInTheFrameworkIsNotAUserFrame()
    {
        Exception? caught = null;
        try { _ = int.Parse("not a number"); } catch (Exception ex) { caught = ex; }
        var frames = Doc(ExceptionPayloadBuilder.Build(caught!)).GetProperty("frames").EnumerateArray().ToList();
        Assert.False(frames.First().GetProperty("user").GetBoolean());
        Assert.True(frames.Last().GetProperty("user").GetBoolean());
    }

    [Fact]
    public void AnInnerExceptionIsNestedWithItsOwnFrames()
    {
        var doc = Doc(ExceptionPayloadBuilder.Build(Thrown("outer", Thrown("inner"))));
        var inner = doc.GetProperty("inner");
        Assert.Equal("System.InvalidOperationException", inner.GetProperty("name").GetString());
        Assert.True(inner.GetProperty("frames").GetArrayLength() > 0);
        Assert.DoesNotContain("inner\"", inner.GetProperty("reason").GetString());
    }

    [Fact]
    public void AnAggregateExceptionListsEveryInnerException()
    {
        var aggregate = new AggregateException(Thrown("a"), new ArgumentException("b"));
        var doc = Doc(ExceptionPayloadBuilder.Build(aggregate));
        Assert.Equal("System.AggregateException", doc.GetProperty("name").GetString());
        var inners = doc.GetProperty("inners").EnumerateArray().ToList();
        Assert.Equal(2, inners.Count);
        Assert.Equal("System.ArgumentException", inners[1].GetProperty("name").GetString());
    }

    [Fact]
    public void AnExceptionThatWasNeverThrownHasAnEmptyFrameList()
    {
        var doc = Doc(ExceptionPayloadBuilder.Build(new InvalidOperationException("x")));
        Assert.Equal(0, doc.GetProperty("frames").GetArrayLength());
    }

    [Fact]
    public void TheSignatureGroupsBySiteAndTypeNotByMessage()
    {
        var a = ExceptionPayloadBuilder.Build(Thrown("one"));
        var b = ExceptionPayloadBuilder.Build(Thrown("two"));
        var other = ExceptionPayloadBuilder.Build(new ArgumentException("one"));
        Assert.Equal(64, a.Signature.Length);
        Assert.Equal(a.Signature, b.Signature);
        Assert.NotEqual(a.Signature, other.Signature);
        Assert.Equal(a.Signature, Doc(a).GetProperty("signature").GetString());
    }

    [Fact]
    public void TheInnerExceptionChangesTheSignature()
    {
        var plain = ExceptionPayloadBuilder.Build(Thrown("x"));
        var withInner = ExceptionPayloadBuilder.Build(Thrown("x", Thrown("y")));
        Assert.NotEqual(plain.Signature, withInner.Signature);
    }

    [Fact]
    public void ADeepChainIsCutOffInsteadOfExhaustingTheStack()
    {
        Exception chain = Thrown("0");
        for (var i = 1; i < 200; i++)
        {
            chain = Thrown(i.ToString(), chain);
        }
        var doc = Doc(ExceptionPayloadBuilder.Build(chain));
        var depth = 0;
        var node = doc;
        while (node.TryGetProperty("inner", out var next))
        {
            depth++;
            node = next;
        }
        Assert.InRange(depth, 1, ExceptionPayloadBuilder.MaxDepth);
    }

    [Fact]
    public void ABrokenSymbolIdProviderStillYieldsAPayload()
    {
        var payload = ExceptionPayloadBuilder.Build(Thrown("x"), pdbIdOf: _ => throw new InvalidOperationException("SECRET"));
        Assert.True(Doc(payload).GetProperty("frames").GetArrayLength() > 0);
    }

    [Fact]
    public void FramesOfTheLibraryItselfAreHidden()
    {
        Assert.True(ExceptionPayloadBuilder.IsLibraryType(typeof(BugseePlugin.Internal.Facade.Exceptions.ExceptionPayloadBuilder)));
        Assert.False(ExceptionPayloadBuilder.IsLibraryType(typeof(ExceptionPayloadBuilderTests)));
    }
}
