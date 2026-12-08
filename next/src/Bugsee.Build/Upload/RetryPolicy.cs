using System;
using System.Threading;
using System.Threading.Tasks;

namespace Bugsee.Build.Upload;

internal interface IDelayer
{
    Task DelayAsync(TimeSpan delay, CancellationToken ct);
}

internal sealed class RealDelayer : IDelayer
{
    public Task DelayAsync(TimeSpan delay, CancellationToken ct) => Task.Delay(delay, ct);
}

/// <summary>
/// Retries only what can plausibly succeed later: network faults, per-attempt timeouts, 408, 429 and 500/502/503/504.
/// Auth (401/403), 413, other 4xx and redirects are final. Backoff is exponential with jitter, a server Retry-After
/// is honoured but capped, and the whole run stays inside one overall budget.
/// </summary>
internal sealed record RetryPolicy(
    int MaxAttempts = 3,
    TimeSpan BaseDelay = default,
    TimeSpan MaxDelay = default,
    double JitterFraction = 0.2)
{
    public TimeSpan Base => BaseDelay == default ? TimeSpan.FromSeconds(1) : BaseDelay;
    public TimeSpan Max => MaxDelay == default ? TimeSpan.FromSeconds(30) : MaxDelay;

    public TimeSpan DelayBefore(int nextAttempt, TimeSpan? retryAfter, Func<double> random)
    {
        if (retryAfter is { } ra && ra > TimeSpan.Zero)
        {
            return ra > Max ? Max : ra;
        }
        var exp = Base.TotalMilliseconds * Math.Pow(2, Math.Max(0, nextAttempt - 2));
        var capped = Math.Min(exp, Max.TotalMilliseconds);
        var jitter = 1.0 + ((random() * 2.0) - 1.0) * JitterFraction;
        return TimeSpan.FromMilliseconds(Math.Max(0, capped * jitter));
    }

    public static bool IsTransientStatus(int status) =>
        status == 408 || status == 429 || status == 500 || status == 502 || status == 503 || status == 504;
}
