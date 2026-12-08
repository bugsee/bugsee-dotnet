using BugseePlugin;

namespace Bugsee.Playground.Core;

/// <summary>Labels and severity to put on the report that the next <c>LogException</c> of a demo creates.</summary>
public sealed record ExceptionReportTag(string Domain, IReadOnlyList<string> Labels, BugseeSeverityLevel Severity);

/// <summary>
/// <c>Bugsee.LogException(error, domain)</c> has no labels or severity parameters; the report handler is where a report can be edited. The facade's
/// <see cref="IBugseeReportProxy"/> carries no domain and no exception, so the handler cannot tell reports apart by content. Instead the demo announces
/// the call (<see cref="Expect"/>) just before it and the handler gives the first unclaimed announcement to the first report of type Error it sees
/// (After is at least once: the same report id gets the same tag again). An error report that arrives in the same window from elsewhere could take
/// the tag, which is why the window is only the duration of the call. Optionally forwards to another handler (the Reports tab presets) after tagging.
/// </summary>
public sealed class ExceptionReportTagger : IBugseeReportHandler
{
    public ExceptionReportTagger(Func<IBugseeReportHandler?>? inner = null, Action<string>? log = null)
    {
    }

    /// <summary>Announces a tagged LogException; dispose when the call has completed.</summary>
    public IDisposable Expect(ExceptionReportTag tag) => throw new NotImplementedException();

    /// <summary>Announces, runs <paramref name="log"/> (the LogException call) and ends the announcement.</summary>
    public Task<bool> LogAsync(ExceptionReportTag tag, Func<Task<bool>> log) => throw new NotImplementedException();

    public ValueTask OnBeforeReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken) => throw new NotImplementedException();

    public ValueTask OnAfterReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken) => throw new NotImplementedException();
}
