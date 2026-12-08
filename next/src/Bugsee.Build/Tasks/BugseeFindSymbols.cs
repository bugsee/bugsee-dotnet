using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Bugsee.Build.Cli;
using Bugsee.Build.Discovery;
using Bugsee.Build.Safety;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace Bugsee.Build.Tasks;

/// <summary>Lists the symbol files under the roots (no network, no upload) as items with Kind, DebugId and Size metadata.</summary>
public sealed class BugseeFindSymbols : Microsoft.Build.Utilities.Task
{
    public ITaskItem[] Roots { get; set; } = Array.Empty<ITaskItem>();
    public string Kinds { get; set; } = "pdb;dsym;mapping";
    public long MaxFileBytes { get; set; } = DiscoveryOptions.DefaultMaxFileBytes;

    [Output]
    public ITaskItem[] Symbols { get; set; } = Array.Empty<ITaskItem>();

    [Output]
    public int SkippedCount { get; set; }

    public override bool Execute()
    {
        var log = new MsBuildLog(Log, warnOnly: true, codePrefix: "BSYM");
        try
        {
            var kinds = new HashSet<SymbolKind>();
            foreach (var k in (Kinds ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!ToolArguments.TryKind(k, out var kind))
                {
                    Log.LogError("Kinds holds an unknown entry; use pdb, dsym, mapping or native.");
                    return false;
                }
                kinds.Add(kind);
            }
            var result = SymbolDiscovery.Run(new DiscoveryOptions(Roots.Select(r => r.ItemSpec).ToList(), Array.Empty<string>(), kinds, MaxFileBytes));
            foreach (var w in result.Warnings) log.Warn(w);
            Symbols = result.Included.Select(c =>
            {
                var item = new TaskItem(c.Path);
                item.SetMetadata("Kind", c.Kind.ToString());
                item.SetMetadata("DebugId", c.DebugId ?? string.Empty);
                item.SetMetadata("Size", c.Size.ToString(CultureInfo.InvariantCulture));
                return (ITaskItem)item;
            }).ToArray();
            SkippedCount = result.Skipped.Count;
            return true;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Log.LogError(SafeText.Describe("Finding symbols", e));
            return false;
        }
    }
}
