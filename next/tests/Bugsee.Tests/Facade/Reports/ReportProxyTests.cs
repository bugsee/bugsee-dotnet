using System.Linq;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Reports;
using Xunit;

namespace BugseePlugin.Tests.Facade.Reports;

/// <summary>Plan G5: the report proxy over the native one.</summary>
public class ReportProxyTests
{
    private static (FakeNativeReportProxy Native, ReportProxy Proxy) Make(int attached = 0, string? snapshots = null)
    {
        var native = new FakeNativeReportProxy { AttachmentCount = attached };
        return (native, new ReportProxy(native, snapshots));
    }

    private sealed class Scratch : System.IDisposable
    {
        public Scratch()
        {
            Root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "p5-proxy-" + System.Guid.NewGuid().ToString("N"));
            Snapshots = System.IO.Path.Combine(Root, "snapshots");
            System.IO.Directory.CreateDirectory(Snapshots);
            Source = System.IO.Path.Combine(Root, "app.log");
            System.IO.File.WriteAllBytes(Source, new byte[] { 1, 2, 3 });
        }

        public string Root { get; }
        public string Snapshots { get; }
        public string Source { get; }

        public string[] SnapshotFiles => System.IO.Directory.GetFiles(Snapshots);

        public void Dispose() => System.IO.Directory.Delete(Root, recursive: true);
    }

    [Fact]
    public void AFileCrossesAsAWrapperOwnedSnapshotThatTheSdkTakesOver()
    {
        using var scratch = new Scratch();
        var (native, proxy) = Make(snapshots: scratch.Snapshots);
        Assert.True(proxy.AddAttachment(scratch.Source, "log"));
        var call = Assert.Single(native.FileCalls);
        Assert.NotEqual(scratch.Source, call.Path);
        Assert.Equal(scratch.Snapshots, System.IO.Path.GetDirectoryName(call.Path));
        Assert.True(call.Move);
        Assert.Equal(new byte[] { 1, 2, 3 }, call.Content);
        Assert.True(System.IO.File.Exists(scratch.Source)); // the app did not ask for a move
    }

    [Fact]
    public void AMoveRequestRemovesTheAppsFileOnlyAfterTheSdkAccepted()
    {
        using var scratch = new Scratch();
        var (native, proxy) = Make(snapshots: scratch.Snapshots);
        native.RefuseAttachments = true;
        Assert.False(proxy.AddAttachment(scratch.Source, "log", move: true));
        Assert.True(System.IO.File.Exists(scratch.Source));
        native.RefuseAttachments = false;
        Assert.True(proxy.AddAttachment(scratch.Source, "log", move: true));
        Assert.False(System.IO.File.Exists(scratch.Source));
    }

    [Fact]
    public void ASnapshotTheSdkRefusedOrThrewOnIsDeleted()
    {
        using var scratch = new Scratch();
        var (native, proxy) = Make(snapshots: scratch.Snapshots);
        native.RefuseAttachments = true;
        Assert.False(proxy.AddAttachment(scratch.Source, "refused"));
        native.RefuseAttachments = false;
        native.ThrowOnCall = true;
        Assert.False(proxy.AddAttachment(scratch.Source, "threw"));
        Assert.Equal(2, native.FileCalls.Count);
        Assert.All(native.FileCalls, c => Assert.Equal(scratch.Snapshots, System.IO.Path.GetDirectoryName(c.Path)));
        Assert.Empty(scratch.SnapshotFiles);
        Assert.True(System.IO.File.Exists(scratch.Source));
    }

    [Fact]
    public void PlainFieldsPassThrough()
    {
        var (native, proxy) = Make();
        native.Id = "abc";
        native.Type = BugseeIssueType.Crash;
        native.Attributes = new System.Collections.Generic.Dictionary<string, object> { ["a"] = 1 };
        proxy.Summary = "s";
        proxy.Description = "d";
        proxy.UserIdentifier = "u";
        Assert.Equal(("abc", BugseeIssueType.Crash), (proxy.Id, proxy.Type));
        Assert.Equal(("s", "d", "u"), (native.Summary, native.Description, native.UserIdentifier));
        Assert.Equal(("s", "d", "u"), (proxy.Summary, proxy.Description, proxy.UserIdentifier));
        Assert.Equal(1, proxy.Attributes["a"]);
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(9, null)]
    [InlineData(1, BugseeSeverityLevel.Low)]
    [InlineData(4, BugseeSeverityLevel.Critical)]
    public void TheNativeSeverityMapsByValueAndUnsetIsNull(int native, object? expected)
    {
        var (fake, proxy) = Make();
        fake.NativeSeverity = native;
        Assert.Equal((BugseeSeverityLevel?)expected, proxy.Severity);
    }

    [Fact]
    public void ASeverityIsSetByValue()
    {
        var (native, proxy) = Make();
        proxy.Severity = BugseeSeverityLevel.High;
        Assert.Equal(3, native.NativeSeverity);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void ASeverityOutsideTheEnumLeavesTheReportAndWarnsAboutTheParameter(int bad)
    {
        var (native, proxy) = Make();
        native.NativeSeverity = 2;
        using var log = FacadeDiagnostics.Capture();
        proxy.Severity = (BugseeSeverityLevel)bad;
        proxy.Severity = null;
        Assert.Equal(2, native.NativeSeverity);
        Assert.Single(log.Messages, m => m.Contains("'value'"));
    }

    [Fact]
    public void LabelsAreReplacedAtomicallyWithOneNativeCall()
    {
        var (native, proxy) = Make();
        native.LabelState.Add("old");
        proxy.Labels = new[] { "a", "b", "a" };
        Assert.Equal(new[] { "a", "b" }, Assert.Single(native.LabelReplacements));
        Assert.Equal(new[] { "a", "b" }, proxy.Labels);
    }

    [Fact]
    public void ABlankOrNullLabelRefusesTheWholeSetBeforeAnythingIsWritten()
    {
        var (native, proxy) = Make();
        native.LabelState.Add("old");
        using var log = FacadeDiagnostics.Capture();
        proxy.Labels = new[] { "a", "" };
        proxy.Labels = null!;
        Assert.Empty(native.LabelReplacements);
        Assert.Equal(new[] { "old" }, proxy.Labels);
        Assert.Equal(2, log.Messages.Count(m => m.Contains("'value'")));
    }

    [Fact]
    public void FilesAreLimitedToFiveAndThreeMebibytes()
    {
        var (native, proxy) = Make();
        var dir = System.IO.Path.GetTempPath();
        var small = System.IO.Path.Combine(dir, "p5-small-" + System.Guid.NewGuid().ToString("N"));
        var large = System.IO.Path.Combine(dir, "p5-large-" + System.Guid.NewGuid().ToString("N"));
        System.IO.File.WriteAllBytes(small, new byte[8]);
        using (var f = System.IO.File.Create(large)) f.SetLength(3 * 1024 * 1024 + 1);
        try
        {
            Assert.False(proxy.AddAttachment(large, "large"));
            Assert.False(proxy.AddAttachment("/no/such/file", "missing"));
            for (var i = 0; i < 5; i++) Assert.True(proxy.AddAttachment(small, "f" + i));
            Assert.False(proxy.AddAttachment(small, "sixth"));
            Assert.Equal(5, native.Attached.Count);
        }
        finally
        {
            System.IO.File.Delete(small);
            System.IO.File.Delete(large);
        }
    }

    [Fact]
    public void AttachmentsTheReportAlreadyHoldsCountAgainstTheLimit()
    {
        var (native, proxy) = Make(attached: 4);
        Assert.True(proxy.AddAttachment(new byte[1], "one"));
        Assert.False(proxy.AddAttachment(new byte[1], "two"));
        Assert.Single(native.Attached);
    }

    [Fact]
    public void BytesAtTheLimitAreKeptAndOverItAreRefused()
    {
        var (_, proxy) = Make();
        Assert.True(proxy.AddAttachment(new byte[3 * 1024 * 1024], "edge", "application/octet-stream"));
        Assert.False(proxy.AddAttachment(new byte[3 * 1024 * 1024 + 1], "over"));
    }

    [Fact]
    public void ARefusalByTheSdkGivesTheSlotBack()
    {
        var (native, proxy) = Make(attached: 4);
        native.RefuseAttachments = true;
        Assert.False(proxy.AddAttachment(new byte[1], "refused"));
        native.RefuseAttachments = false;
        Assert.True(proxy.AddAttachment(new byte[1], "accepted"));
    }

    [Fact]
    public void BadAttachmentArgumentsReturnFalseAndWarnWithTheParameterName()
    {
        var (native, proxy) = Make();
        using var log = FacadeDiagnostics.Capture();
        Assert.False(proxy.AddAttachment((byte[])null!, "n"));
        Assert.False(proxy.AddAttachment(new byte[1], ""));
        Assert.False(proxy.AddAttachment((string)null!, "n"));
        Assert.False(proxy.AddAttachment("/tmp/x", null!));
        Assert.Empty(native.Attached);
        Assert.Contains(log.Messages, m => m.Contains("'data'"));
        Assert.Equal(2, log.Messages.Count(m => m.Contains("'name'")));
        Assert.Contains(log.Messages, m => m.Contains("'path'"));
    }

    [Fact]
    public void ClearingFreesEverySlot()
    {
        var (native, proxy) = Make();
        for (var i = 0; i < 5; i++) Assert.True(proxy.AddAttachment(new byte[1], "a" + i));
        proxy.ClearAttachments();
        Assert.Equal(1, native.Clears);
        Assert.True(proxy.AddAttachment(new byte[1], "again"));
    }

    [Fact]
    public void AfterTheSealEveryEditIsIgnoredAndWarnedOnce()
    {
        var (native, proxy) = Make();
        proxy.Seal();
        using var log = FacadeDiagnostics.Capture();
        proxy.Summary = "late";
        proxy.Severity = BugseeSeverityLevel.High;
        proxy.Labels = new[] { "x" };
        Assert.False(proxy.AddAttachment(new byte[1], "late"));
        proxy.ClearAttachments();
        Assert.Null(native.Summary);
        Assert.Equal(0, native.NativeSeverity);
        Assert.Empty(native.LabelReplacements);
        Assert.Empty(native.Attached);
        Assert.Equal(0, native.Clears);
        Assert.Single(log.Messages);
    }

    [Fact]
    public void ANativeThatThrowsNeverEscapesAndIsNeverQuoted()
    {
        var (native, proxy) = Make();
        native.ThrowOnCall = true;
        using var log = FacadeDiagnostics.Capture();
        Assert.False(proxy.AddAttachment(new byte[1], "n"));
        proxy.Labels = new[] { "a" };
        proxy.ClearAttachments();
        Assert.NotEmpty(log.Messages);
        Assert.All(log.Messages, m => Assert.DoesNotContain("SECRET", m));
        native.ThrowOnCall = false;
        Assert.True(proxy.AddAttachment(new byte[1], "n2"));
    }
}
