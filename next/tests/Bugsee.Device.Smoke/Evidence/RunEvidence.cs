using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;

namespace BugseePlugin.Device.Smoke.Evidence;

/// <summary>One thing the sample app reported through POST /__event.</summary>
public sealed record AppEvent(string Step, JsonElement Value);

/// <summary>One request the mock ingest recorded.</summary>
public sealed record RecordedRequest(int Seq, string Method, string Path, string? Host, long BodySize, string? BodyFile);

/// <summary>One upload bundle (zip) the SDK PUT to the mock.</summary>
public sealed class Bundle
{
    public Bundle(string file, IReadOnlyDictionary<string, byte[]> files) { File = file; Files = files; }
    public string File { get; }
    public IReadOnlyDictionary<string, byte[]> Files { get; }

    public JsonElement? Json(string name)
    {
        return Files.TryGetValue(name, out var b) ? JsonDocument.Parse(b).RootElement.Clone() : null;
    }

    public JsonElement? Request => Json("request.json");
    public JsonElement? Manifest => Json("manifest.json");
    public JsonElement? Crash => Json("crash.json");

    /// <summary>The JSON entry whose name ends with the suffix (for example ".events.user.json"), or null.</summary>
    public JsonElement? JsonBySuffix(string suffix)
    {
        var name = Files.Keys.FirstOrDefault(n => n.EndsWith(suffix, StringComparison.Ordinal));
        return name == null ? null : Json(name);
    }

    public string RequestType => Request is { } r && r.TryGetProperty("type", out var t) ? t.GetString() ?? "" : "";
}

/// <summary>Pixels of the secure view's colour in the device screenshot (ground truth) and in the screenshot inside the uploaded report.</summary>
public sealed record SecurePixels(int GroundTruth, int Report);

/// <summary>Frames of the recorded video: pixels of the secure colour on the device screen (truth), sampled frames, frames leaking the colour, frames whose secure rect is black, frames that show the app, the most secret-coloured pixels in any frame, whether the last frame has the rect black.</summary>
public sealed record SecureVideo(int TruthPixels, int Frames, int LeakingFrames, int MaskedFrames, int ContentFrames, int MaxRectMagentaPixels, bool LastMasked);

public sealed class RunEvidence
{
    public SecureVideo? SecureVideo { get; private set; }

    public RunEvidence WithSecureVideo(SecureVideo? v) { SecureVideo = v; return this; }

    public SecurePixels? SecurePixels { get; private set; }

    public RunEvidence WithSecurePixels(SecurePixels? p) { SecurePixels = p; return this; }

    public RunEvidence(IReadOnlyList<AppEvent> events, IReadOnlyList<RecordedRequest> requests, IReadOnlyList<Bundle> bundles, IReadOnlyList<JsonElement> issuePosts, bool processAliveAtEnd)
    {
        Events = events; Requests = requests; Bundles = bundles; IssuePosts = issuePosts; ProcessAliveAtEnd = processAliveAtEnd;
    }

    public IReadOnlyList<AppEvent> Events { get; }
    public IReadOnlyList<RecordedRequest> Requests { get; }
    /// <summary>Distinct upload bundles (the SDK re-sends a refused upload, so one bundle can arrive several times).</summary>
    public IReadOnlyList<Bundle> Bundles { get; }
    /// <summary>Parsed JSON bodies of POST /v2/issues.</summary>
    public IReadOnlyList<JsonElement> IssuePosts { get; }
    public bool ProcessAliveAtEnd { get; }

    public AppEvent? Step(string name) => Events.FirstOrDefault(e => e.Step == name);
    public bool StepIsTrue(string name) => Step(name) is { } e && e.Value.ValueKind == JsonValueKind.True;
    public string? Nonce { get; init; }

    /// <summary>Reads a run directory written by run_android.py: events.json, requests.json, meta.json and mock/bodies/*.</summary>
    public static RunEvidence Load(string runDir)
    {
        var events = new List<AppEvent>();
        string? nonce = null;
        foreach (var e in ReadArray(Path.Combine(runDir, "events.json")))
        {
            var value = e.TryGetProperty("value", out var v) ? v.Clone() : default;
            events.Add(new AppEvent(e.GetProperty("step").GetString() ?? "", value));
            if (nonce == null && e.TryGetProperty("nonce", out var n) && n.ValueKind == JsonValueKind.String) { nonce = n.GetString(); }
        }
        var requests = new List<RecordedRequest>();
        var bundles = new List<Bundle>();
        var issues = new List<JsonElement>();
        var seen = new HashSet<string>();
        foreach (var r in ReadArray(Path.Combine(runDir, "requests.json")))
        {
            var headers = r.GetProperty("headers");
            string? host = null;
            foreach (var h in headers.EnumerateObject()) { if (h.Name.Equals("host", StringComparison.OrdinalIgnoreCase)) { host = h.Value.GetString(); } }
            var req = new RecordedRequest(r.GetProperty("seq").GetInt32(), r.GetProperty("method").GetString() ?? "", r.GetProperty("path").GetString() ?? "",
                host, r.GetProperty("body_size").GetInt64(), r.TryGetProperty("body_file", out var bf) ? bf.GetString() : null);
            requests.Add(req);
            if (req.BodyFile == null) { continue; }
            var path = Path.Combine(runDir, "mock", req.BodyFile);
            if (!File.Exists(path)) { continue; }
            if (req.Method == "POST" && req.Path.EndsWith("/v2/issues", StringComparison.Ordinal))
            {
                try { issues.Add(JsonDocument.Parse(File.ReadAllBytes(path)).RootElement.Clone()); } catch (JsonException) { }
            }
            else if ((req.Method == "PUT" || req.Method == "POST") && req.Path.StartsWith("/upload/", StringComparison.Ordinal))
            {
                var b = TryReadBundle(path);
                if (b != null && seen.Add(string.Join("|", b.Files.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => f.Key + ":" + f.Value.Length)))) { bundles.Add(b); }
            }
        }
        var alive = false;
        var meta = Path.Combine(runDir, "meta.json");
        if (File.Exists(meta))
        {
            var m = JsonDocument.Parse(File.ReadAllBytes(meta)).RootElement;
            alive = m.TryGetProperty("pid", out var pid) && !string.IsNullOrWhiteSpace(pid.GetString());
        }
        SecurePixels? pixels = null;
        var pj = Path.Combine(runDir, "secure-pixels.json");
        if (File.Exists(pj))
        {
            var j = JsonDocument.Parse(File.ReadAllBytes(pj)).RootElement;
            pixels = new SecurePixels(j.GetProperty("ground_truth_pixels").GetInt32(), j.GetProperty("report_pixels").GetInt32());
        }
        // iOS: the bundle never reaches the mock (background session); run_ios.py exports the ones kept in the app container
        var containerDir = Path.Combine(runDir, "container-bundles");
        if (Directory.Exists(containerDir))
        {
            foreach (var f in Directory.GetFiles(containerDir, "*.zip").OrderBy(f => f, StringComparer.Ordinal))
            {
                var b = TryReadBundle(f);
                if (b != null) { bundles.Add(b); }
            }
        }
        SecureVideo? video = null;
        var vj = Path.Combine(runDir, "secure-video.json");
        if (File.Exists(vj))
        {
            var j = JsonDocument.Parse(File.ReadAllBytes(vj)).RootElement;
            if (j.TryGetProperty("frames", out var frames))
            {
                int Int(string n) => j.TryGetProperty(n, out var v) ? v.GetInt32() : 0;
                video = new SecureVideo(Int("truth_rect_pixels"), frames.GetInt32(), Int("leaking_frames"), Int("masked_frames"), Int("content_frames"), Int("max_rect_magenta_pixels"),
                    j.TryGetProperty("last_masked", out var lm) && lm.ValueKind == JsonValueKind.True);
            }
        }
        return new RunEvidence(events, requests, bundles, issues, alive) { Nonce = nonce }.WithSecurePixels(pixels).WithSecureVideo(video);
    }

    private static IEnumerable<JsonElement> ReadArray(string path) =>
        File.Exists(path) ? JsonDocument.Parse(File.ReadAllBytes(path)).RootElement.EnumerateArray().Select(e => e.Clone()).ToList() : new List<JsonElement>();

    private static Bundle? TryReadBundle(string path)
    {
        try
        {
            using var z = new ZipArchive(File.OpenRead(path), ZipArchiveMode.Read);
            var files = new Dictionary<string, byte[]>();
            foreach (var entry in z.Entries)
            {
                using var s = entry.Open();
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                files[entry.FullName] = ms.ToArray();
            }
            return new Bundle(Path.GetFileName(path), files);
        }
        catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is NotSupportedException)
        {
            return null;
        }
    }
}
