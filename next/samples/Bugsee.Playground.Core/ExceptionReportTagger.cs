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
    private const int MaxClaimed = 64;

    private readonly Func<IBugseeReportHandler?> _inner;
    private readonly Action<string> _log;
    private readonly object _gate = new();
    private readonly List<Announcement> _pending = new();
    private readonly Dictionary<string, ExceptionReportTag> _claimed = new();
    private readonly Queue<string> _claimedOrder = new();

    public ExceptionReportTagger(Func<IBugseeReportHandler?>? inner = null, Action<string>? log = null, TimeSpan? lifetime = null, Func<DateTimeOffset>? now = null)
    {
        _inner = inner ?? (() => null);
        _log = log ?? (_ => { });
    }

    /// <summary>Announces a tagged LogException; dispose when the call has completed.</summary>
    public IDisposable Expect(ExceptionReportTag tag)
    {
        var a = new Announcement(tag);
        lock (_gate)
        {
            _pending.Add(a);
        }
        return new Release(this, a);
    }

    /// <summary>Announces, runs <paramref name="log"/> (the LogException call) and ends the announcement.</summary>
    public async Task<bool> LogAsync(ExceptionReportTag tag, Func<Task<bool>> log)
    {
        using (Expect(tag))
        {
            return await log().ConfigureAwait(false);
        }
    }

    public ValueTask OnBeforeReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken)
        => _inner()?.OnBeforeReportCreatedAsync(report, cancellationToken) ?? default;

    public ValueTask OnAfterReportCreatedAsync(IBugseeReportProxy report, CancellationToken cancellationToken)
    {
        if (report.Type == BugseeIssueType.Error)
        {
            var tag = Claim(report.Id);
            if (tag != null)
            {
                report.Labels = report.Labels.Concat(tag.Labels).Distinct(StringComparer.Ordinal).ToArray();
                report.Severity = tag.Severity;
                _log($"tagger: report {report.Id} ({tag.Domain}) labels {string.Join(", ", report.Labels)}, severity {tag.Severity}");
            }
        }
        return _inner()?.OnAfterReportCreatedAsync(report, cancellationToken) ?? default;
    }

    private ExceptionReportTag? Claim(string reportId)
    {
        lock (_gate)
        {
            if (_claimed.TryGetValue(reportId, out var known))
            {
                return known;
            }
            var next = _pending.FirstOrDefault(a => !a.Claimed);
            if (next == null)
            {
                return null;
            }
            next.Claimed = true;
            _claimed[reportId] = next.Tag;
            _claimedOrder.Enqueue(reportId);
            while (_claimedOrder.Count > MaxClaimed)
            {
                _claimed.Remove(_claimedOrder.Dequeue());
            }
            return next.Tag;
        }
    }

    private sealed class Announcement
    {
        public Announcement(ExceptionReportTag tag) => Tag = tag;

        public ExceptionReportTag Tag { get; }

        public bool Claimed { get; set; }
    }

    private sealed class Release : IDisposable
    {
        private readonly ExceptionReportTagger _owner;
        private readonly Announcement _announcement;

        public Release(ExceptionReportTagger owner, Announcement announcement)
        {
            _owner = owner;
            _announcement = announcement;
        }

        public void Dispose()
        {
            lock (_owner._gate)
            {
                _owner._pending.Remove(_announcement);
            }
        }
    }
}
