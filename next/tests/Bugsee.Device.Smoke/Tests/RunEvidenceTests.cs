using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using BugseePlugin.Device.Smoke.Evidence;
using Xunit;

namespace BugseePlugin.Device.Smoke.Tests;

public class RunEvidenceTests
{
    private static byte[] Zip(params (string, string)[] files)
    {
        using var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            foreach (var (n, c) in files)
            {
                using var w = z.CreateEntry(n).Open();
                w.Write(Encoding.UTF8.GetBytes(c));
            }
        }
        return ms.ToArray();
    }

    private static string MakeRun(bool alive)
    {
        var dir = Path.Combine(Path.GetTempPath(), "runev-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, "mock", "bodies"));
        File.WriteAllText(Path.Combine(dir, "events.json"), "[{\"step\":\"launched\",\"value\":true,\"nonce\":\"abc\"},{\"step\":\"done\"}]");
        File.WriteAllText(Path.Combine(dir, "meta.json"), "{\"pid\":\"" + (alive ? "123" : "") + "\"}");
        var zip = Zip(("request.json", "{\"type\":\"bug\"}"), ("a.log.json", "{}"));
        File.WriteAllBytes(Path.Combine(dir, "mock", "bodies", "0002.bin"), zip);
        File.WriteAllBytes(Path.Combine(dir, "mock", "bodies", "0003.bin"), zip); // the SDK re-sends a refused upload
        File.WriteAllText(Path.Combine(dir, "mock", "bodies", "0001.bin"), "{\"type\":\"crash\"}");
        File.WriteAllBytes(Path.Combine(dir, "mock", "bodies", "0004.bin"), new byte[] { 1, 2, 3 }); // not a zip
        File.WriteAllText(Path.Combine(dir, "requests.json"), @"[
 {""seq"":1,""method"":""POST"",""path"":""/v2/issues"",""headers"":{""Host"":""127.0.0.1:8196""},""body_size"":16,""body_file"":""bodies/0001.bin""},
 {""seq"":2,""method"":""PUT"",""path"":""/upload/1"",""headers"":{},""body_size"":10,""body_file"":""bodies/0002.bin""},
 {""seq"":3,""method"":""PUT"",""path"":""/upload/1"",""headers"":{},""body_size"":10,""body_file"":""bodies/0003.bin""},
 {""seq"":4,""method"":""PUT"",""path"":""/upload/2"",""headers"":{},""body_size"":3,""body_file"":""bodies/0004.bin""}]");
        return dir;
    }

    [Fact]
    public void Loads_events_requests_issue_posts_and_dedupes_resent_bundles()
    {
        var dir = MakeRun(alive: true);
        try
        {
            var r = RunEvidence.Load(dir);
            Assert.Equal(new[] { "launched", "done" }, r.Events.Select(e => e.Step));
            Assert.True(r.StepIsTrue("launched"));
            Assert.Equal("abc", r.Nonce);
            Assert.Equal(4, r.Requests.Count);
            Assert.Equal("127.0.0.1:8196", r.Requests[0].Host);
            Assert.Single(r.IssuePosts);
            Assert.Single(r.Bundles);
            Assert.Equal("bug", r.Bundles[0].RequestType);
            Assert.True(r.ProcessAliveAtEnd);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Empty_pid_means_the_process_is_gone()
    {
        var dir = MakeRun(alive: false);
        try { Assert.False(RunEvidence.Load(dir).ProcessAliveAtEnd); }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void A_directory_with_nothing_loads_as_empty()
    {
        var dir = Path.Combine(Path.GetTempPath(), "runev-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try { Assert.Empty(RunEvidence.Load(dir).Events); }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Bundles_exported_from_an_ios_app_container_are_loaded()
    {
        var dir = Path.Combine(Path.GetTempPath(), "runev-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, "container-bundles"));
        File.WriteAllBytes(Path.Combine(dir, "container-bundles", "A.bundle.zip"), Zip(("request.json", "{\"type\":\"bug\"}"), ("x.viewtree.json", "{}")));
        File.WriteAllBytes(Path.Combine(dir, "container-bundles", "B.bundle.zip"), new byte[] { 1, 2 }); // unreadable: skipped
        try
        {
            var r = RunEvidence.Load(dir);
            Assert.Single(r.Bundles);
            Assert.Equal("A.bundle.zip", r.Bundles[0].File);
            Assert.Equal("bug", r.Bundles[0].RequestType);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Secure_video_analysis_is_loaded_when_present()
    {
        var dir = Path.Combine(Path.GetTempPath(), "runev-" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "secure-video.json"), "{\"truth_rect_pixels\":160144,\"frames\":5,\"leaking_frames\":0,\"masked_frames\":4,\"content_frames\":5,\"max_rect_magenta_pixels\":2,\"last_masked\":true,\"per_frame\":[]}");
        try
        {
            var v = RunEvidence.Load(dir).SecureVideo;
            Assert.NotNull(v);
            Assert.Equal(new SecureVideo(160144, 5, 0, 4, 5, 2, true), v);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void No_secure_video_file_means_no_analysis() => Assert.Null(Synth.Run().SecureVideo);
}
