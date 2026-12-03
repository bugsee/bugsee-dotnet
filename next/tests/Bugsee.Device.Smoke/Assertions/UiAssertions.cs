using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json;
using BugseePlugin.Device.Smoke.Evidence;
using static BugseePlugin.Device.Smoke.Assertions.SmokeAssertions;

namespace BugseePlugin.Device.Smoke.Assertions;

public static class UiAssertions
{
    private static bool Contains(Bundle b, string text) => b.Files.Values.Any(f => IndexOf(f, Encoding.UTF8.GetBytes(text)) >= 0);

    private static int IndexOf(byte[] hay, byte[] needle)
    {
        for (var i = 0; i + needle.Length <= hay.Length; i++)
        {
            var j = 0;
            while (j < needle.Length && hay[i + j] == needle[j]) { j++; }
            if (j == needle.Length) { return i; }
        }
        return -1;
    }

    /// <summary>Pixel privacy: the secure view's colour is on the device screen (experiment) and in none of the report's screenshot.</summary>
    public static IReadOnlyList<Check> SecurePixelsHidden(RunEvidence run)
    {
        var p = run.SecurePixels;
        var onScreen = p != null && p.GroundTruth > 1000;
        var hidden = p != null && p.Report < 20;
        return new[]
        {
            Check.Of("secure.pixels-experiment", onScreen, "ground truth pixels=" + p?.GroundTruth),
            Check.Of("secure.pixels-hidden", hidden, "report screenshot pixels of the secure colour=" + p?.Report),
        };
    }

    /// <summary>Pixel privacy in the recorded video: the secure view's colour is on the device screen (experiment), in no sampled frame, and its rectangle is black once the mask is active (last frame).</summary>
    public static IReadOnlyList<Check> SecureVideoHidden(RunEvidence run)
    {
        var v = run.SecureVideo;
        var experiment = v != null && v.TruthPixels > 1000 && v.Frames >= 3 && v.ContentFrames >= 1;
        return new[]
        {
            Check.Of("secure.video-experiment", experiment, v == null ? "no video analysis" : "device pixels=" + v.TruthPixels + " frames=" + v.Frames + " frames showing the app=" + v.ContentFrames),
            Check.Of("secure.video-hidden", v != null && v.LeakingFrames == 0 && v.MaxRectMagentaPixels < 20, "leaking frames=" + v?.LeakingFrames + " max secret-colour pixels in the rect=" + v?.MaxRectMagentaPixels),
            Check.Of("secure.video-masked", v != null && v.MaskedFrames >= 1 && v.LastMasked, "frames with the rect black=" + v?.MaskedFrames + "/" + v?.Frames + " last frame masked=" + v?.LastMasked),
        };
    }

    private static Bundle? WithViewTree(RunEvidence run) => run.Bundles.FirstOrDefault(b => b.Files.Keys.Any(k => k.EndsWith(".viewtree.json", StringComparison.Ordinal)));

    /// <summary>The report of a view with a BugseeSecure entry: no secret text in any file of the bundle, no developer identifier of the secure view in the tree.</summary>
    public static IReadOnlyList<Check> SecureView(RunEvidence run, IReadOnlyList<string> secretTexts, string secureAutomationId, DevicePlatform platform = DevicePlatform.Android)
    {
        var b = WithViewTree(run);
        var checks = new List<Check> { Check.Of("secure.bundle-present", b != null, b != null ? b.File : "no bundle with a view tree among " + run.Bundles.Count) };
        if (b == null) { return checks; }
        var leaked = secretTexts.Where(t => Contains(b, t)).ToList();
        checks.Add(Check.Of("secure.no-secret-text", leaked.Count == 0, leaked.Count == 0 ? "none of " + secretTexts.Count + " secret strings in " + b.Files.Count + " files" : "found: " + string.Join(",", leaked)));
        var tree = b.JsonBySuffix(".viewtree.json");
        var treeText = tree?.GetRawText() ?? "";
        // iOS keeps the native node (accessibility id) but flags it bugsee_protected_view; Android drops the identifier from the tree.
        var present = treeText.Contains(secureAutomationId);
        var protectedNode = Regex.IsMatch(treeText, Regex.Escape(secureAutomationId) + "\\\\*\",\\\\*\"options\\\\*\":\\{[^{}]*bugsee_protected_view\\\\*\":true");
        var ok = !present || (platform == DevicePlatform.Ios && protectedNode);
        checks.Add(Check.Of("secure.no-identifier", ok, secureAutomationId + (!present ? " is not in the tree" : protectedNode ? " is in the tree as a protected node" : " is in the tree")));
        return checks;
    }

    /// <summary>The view hierarchy request: the native tree plus the managed (MAUI) tree, without text content.</summary>
    public static IReadOnlyList<Check> ViewHierarchy(RunEvidence run, IReadOnlyList<string> forbiddenTexts)
    {
        var b = WithViewTree(run);
        var managedOk = false;
        var detail = "no bundle with a view tree";
        if (b != null)
        {
            var events = Events(b, ".viewtree.json").ToList();
            foreach (var e in events)
            {
                var managed = Str(e, "managed");
                if (managed == null) { continue; }
                try
                {
                    var m = JsonDocument.Parse(managed).RootElement;
                    var fw = Str(Path(m, "options"), "framework");
                    var hasChildren = m.TryGetProperty("subitems", out var s) && s.ValueKind == JsonValueKind.Array && s.GetArrayLength() > 0;
                    if (fw == "maui" && hasChildren) { managedOk = true; }
                    detail = "framework=" + fw + " children=" + hasChildren;
                }
                catch (JsonException) { }
            }
            if (!managedOk && detail == "no bundle with a view tree") { detail = events.Count + " tree events, none with a managed maui tree"; }
        }
        var leaked = b == null ? new List<string>() : forbiddenTexts.Where(t => Contains(b, t)).ToList();
        return new[]
        {
            Check.Of("vh.managed-tree", managedOk, detail),
            Check.Of("vh.no-text-content", b != null && leaked.Count == 0, b == null ? "no bundle" : leaked.Count == 0 ? "no forbidden text in the bundle" : "found: " + string.Join(",", leaked)),
        };
    }
}
