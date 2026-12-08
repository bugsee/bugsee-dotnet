using System;
using System.Collections.Generic;
using System.IO;
using BugseePlugin.Internal.Facade.Reports;
using Xunit;

namespace BugseePlugin.Tests.Facade.Reports;

/// <summary>
/// Upload of an extended report: a file attachment crosses as the limiter's wrapper-owned snapshot with move = true, so a file
/// the app is still writing cannot grow past 3 MB before the SDK reads it; a snapshot the SDK did not take over is deleted.
/// </summary>
public sealed class ExtendedUploadSnapshotTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "p5-upload-" + Guid.NewGuid().ToString("N"));
    private readonly string _snapshots;
    private readonly string _source;
    private readonly FakeReportsApi _api = new();
    private readonly ReportService _service;

    public ExtendedUploadSnapshotTests()
    {
        _snapshots = Path.Combine(_root, "snapshots");
        Directory.CreateDirectory(_snapshots);
        _source = Path.Combine(_root, "app.log");
        File.WriteAllBytes(_source, new byte[] { 4, 5, 6 });
        _service = new ReportService(new NativeReportsAdapter(_api), snapshotDirectory: _snapshots);
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private bool Upload() => _service.UploadExtended(new ExtendedReport(new object())
    {
        Severity = BugseeSeverityLevel.Medium,
        Attachments = new List<IBugseeAttachment> { new BugseeAttachment { Name = "log", DataPath = _source } },
    });

    [Fact]
    public void AFileCrossesAsASnapshotTheSdkTakesOver()
    {
        Assert.True(Upload());
        var crossed = Assert.Single(_api.Written.Attachments);
        Assert.NotEqual(_source, crossed.Path);
        Assert.Equal(_snapshots, Path.GetDirectoryName(crossed.Path));
        Assert.True(crossed.Move);
        Assert.Equal(new byte[] { 4, 5, 6 }, crossed.Content);
        Assert.True(File.Exists(crossed.Path)); // accepted: the SDK owns it now, the wrapper leaves it alone
        Assert.True(File.Exists(_source));
    }

    [Fact]
    public void ASnapshotTheSdkRefusedIsDeleted()
    {
        _api.Written.AttachmentAnswer = false;
        Upload();
        Assert.Single(_api.Written.Attachments);
        Assert.Empty(Directory.GetFiles(_snapshots));
        Assert.True(File.Exists(_source));
    }

    [Fact]
    public void ASnapshotWhoseAddThrewIsDeleted()
    {
        _api.Written.Failing.Add("attach:");
        Upload();
        Assert.Single(_api.Written.Attachments);
        Assert.Empty(Directory.GetFiles(_snapshots));
    }

    [Fact]
    public void SnapshotsOfAnAbandonedUploadAreDeleted()
    {
        _api.Throw = true; // the writer cannot be obtained: no attachment ever reaches the SDK
        Assert.False(Upload());
        Assert.Empty(_api.Written.Attachments);
        Assert.Empty(Directory.GetFiles(_snapshots));
        Assert.True(File.Exists(_source));
    }
}
