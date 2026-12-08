using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Bugsee.Build.Safety;

namespace Bugsee.Build.Upload;

internal enum UploadStatus
{
    Uploaded,
    AuthRejected,
    TooLarge,
    RejectedPermanent,
    TransientExhausted,
    TimedOut,
    FileError,
    ContractOpen,
}

internal sealed record UploadOutcome(UploadItem Item, UploadStatus Status, int Attempts, int? HttpStatus, string Summary);

/// <summary>Runs one item through a transport with the retry and timeout policy.</summary>
internal sealed class UploadRunner
{
    private readonly IUploadTransport _transport;
    private readonly RetryPolicy _retry;
    private readonly TimeSpan _attemptTimeout;
    private readonly IDelayer _delayer;
    private readonly Func<double> _random;

    public UploadRunner(IUploadTransport transport, RetryPolicy retry, TimeSpan attemptTimeout, IDelayer delayer, Func<double>? random = null)
    {
        _transport = transport;
        _retry = retry;
        _attemptTimeout = attemptTimeout;
        _delayer = delayer;
        _random = random ?? Random.Shared.NextDouble;
    }

    /// <param name="overall">Cancelled when the whole-run budget is spent.</param>
    public async Task<UploadOutcome> RunAsync(UploadItem item, CancellationToken overall)
    {
        var attempts = 0;
        AttemptResult? last = null;
        while (attempts < Math.Max(1, _retry.MaxAttempts))
        {
            if (overall.IsCancellationRequested)
            {
                return Timed(item, attempts);
            }
            attempts++;
            using var perAttempt = CancellationTokenSource.CreateLinkedTokenSource(overall);
            perAttempt.CancelAfter(_attemptTimeout);
            try
            {
                last = await _transport.AttemptAsync(item, perAttempt.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                if (overall.IsCancellationRequested)
                {
                    return Timed(item, attempts);
                }
                last = new AttemptResult(AttemptKind.Transient, null, null, "the attempt timed out");
            }

            switch (last.Kind)
            {
                case AttemptKind.Success:
                    return new UploadOutcome(item, UploadStatus.Uploaded, attempts, last.HttpStatus, last.Summary);
                case AttemptKind.Auth:
                    return new UploadOutcome(item, UploadStatus.AuthRejected, attempts, last.HttpStatus, last.Summary);
                case AttemptKind.TooLarge:
                    return new UploadOutcome(item, UploadStatus.TooLarge, attempts, last.HttpStatus, last.Summary);
                case AttemptKind.FileError:
                    return new UploadOutcome(item, UploadStatus.FileError, attempts, last.HttpStatus, last.Summary);
                case AttemptKind.ContractOpen:
                    return new UploadOutcome(item, UploadStatus.ContractOpen, attempts, last.HttpStatus, last.Summary);
                case AttemptKind.Permanent:
                    return new UploadOutcome(item, UploadStatus.RejectedPermanent, attempts, last.HttpStatus, last.Summary);
            }

            if (attempts >= _retry.MaxAttempts)
            {
                break;
            }
            try
            {
                await _delayer.DelayAsync(_retry.DelayBefore(attempts + 1, last.RetryAfter, _random), overall).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return Timed(item, attempts);
            }
        }

        return new UploadOutcome(item, UploadStatus.TransientExhausted, attempts, last?.HttpStatus,
            "gave up after " + attempts.ToString(CultureInfo.InvariantCulture) + " attempts (" + (last?.Summary ?? "no answer") + ")");
    }

    private static UploadOutcome Timed(UploadItem item, int attempts) =>
        new(item, UploadStatus.TimedOut, attempts, null, "the overall time budget ran out");
}
