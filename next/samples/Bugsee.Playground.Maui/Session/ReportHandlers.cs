using Bugsee.Playground.Core;
using BugseePlugin;

namespace BugseePlayground.Session;

/// <summary>
/// The one report handler the Playground installs (the SDK keeps a single handler). It tags the reports of the labelled <c>LogException</c> demos
/// (<see cref="ExceptionReportTagger"/>) and then forwards to the Reports tab's preset handler, when one is on.
/// </summary>
public static class ReportHandlers
{
    private static Action<string> _log = _ => { };

    public static ExceptionReportTagger Tagger { get; } = new(() => Inner, s => _log(s));

    /// <summary>The Reports tab preset handler, or null when it is off.</summary>
    public static IBugseeReportHandler? Inner { get; set; }

    public static void UseLog(Action<string> log) => _log = log;

    /// <summary>Installs the tagger as the SDK's report handler; cheap, call it before every tagged call.</summary>
    public static void Install() => BugseePlugin.Bugsee.SetReportHandler(Tagger);
}
