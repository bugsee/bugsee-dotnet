using System;
using Bugsee.Build.Edit;
using Bugsee.Build.Safety;
using Microsoft.Build.Framework;

namespace Bugsee.Build.Tasks;

/// <summary>
/// Adds or removes the marked Bugsee symbols block in a project file. It is only ever reached through the explicit
/// BugseeSymbols_AddBlock / BugseeSymbols_RemoveBlock targets: a normal build never edits a customer's file. A refusal is a
/// build error with a message that names the file and what to do by hand, never a thrown exception (workbook 17.7).
/// </summary>
public sealed class BugseeEditProjectFile : Microsoft.Build.Utilities.Task
{
    [Required]
    public string File { get; set; } = string.Empty;
    public bool Remove { get; set; }
    public string Kinds { get; set; } = string.Empty;
    public bool DryRun { get; set; }

    public override bool Execute()
    {
        try
        {
            var options = new SymbolsOptions(!Remove, string.IsNullOrWhiteSpace(Kinds) ? null : Kinds.Trim());
            var outcome = ProjectFileEditor.Run(File, Remove ? EditAction.Remove : EditAction.Apply, options, DryRun, new Secret(Environment.GetEnvironmentVariable(Cli.ToolDefaults.TokenEnvironmentVariable)));
            if (outcome.Status == EditStatus.Refused)
            {
                Log.LogError(null, "BSYM300", null, null, 0, 0, 0, 0, "{0}", outcome.Note);
                return false;
            }
            Log.LogMessage(MessageImportance.High, outcome.Note);
            foreach (var l in outcome.RemovedLines) Log.LogMessage(MessageImportance.High, "- " + l);
            foreach (var l in outcome.AddedLines) Log.LogMessage(MessageImportance.High, "+ " + l);
            return true;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Log.LogError(SafeText.Describe("Editing the project file", e));
            return false;
        }
    }
}
