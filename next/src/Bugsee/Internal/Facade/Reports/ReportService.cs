using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Reports;
using BugseePlugin.Internal.Safety;

namespace BugseePlugin.Internal.Facade.Reports
{
    /// <summary>
    /// The managed logic of the reports area over its seam: request building has already happened in
    /// <see cref="ReportsFacade"/>; this class sends, settles creation exactly once (<see cref="CompletionGate"/>, with a
    /// deadline) and applies the limits and validation to an extended report before it crosses. The native call is always
    /// made inline; nothing is posted.
    /// </summary>
    internal sealed class ReportService
    {
        public static readonly TimeSpan DefaultCreateDeadline = TimeSpan.FromSeconds(10);

        private readonly INativeReports _native;
        private readonly IDeadlineScheduler? _scheduler;
        private readonly TimeSpan _createDeadline;

        private readonly string _snapshotDirectory;

        public ReportService(INativeReports native, IDeadlineScheduler? scheduler = null, TimeSpan? createDeadline = null, Func<NativePlatform?>? platform = null, string? snapshotDirectory = null)
        {
            _snapshotDirectory = snapshotDirectory ?? System.IO.Path.GetTempPath();
            _native = native;
            Runner = new ReportHookRunner(platform ?? (() => null), scheduler);
            _scheduler = scheduler;
            _createDeadline = createDeadline ?? DefaultCreateDeadline;
        }

        /// <summary>Runs the app's report handler for the native hooks.</summary>
        public ReportHookRunner Runner { get; }

        /// <summary>Stores the app's handler and (de)registers the sink with the seam; the last handler wins.</summary>
        public void SetHandler(IBugseeReportHandler? handler)
        {
            Runner.Handler = handler;
            _native.SetHookSink(handler == null ? null : Runner);
        }

        public bool Show(ReportRequest request) => _native.ShowReportDialog(request);

        public bool Upload(ReportRequest request) => _native.Upload(request);

        /// <summary>Creates a report; <paramref name="callback"/> runs exactly once, with null on failure, native silence (deadline) or a native error.</summary>
        public void Create(Action<IBugseeExtendedReport?> callback, TimeSpan? deadline = null)
        {
            NativeExtendedReport? answer = null;
            var gate = new CompletionGate(() => callback(Wrap(Volatile.Read(ref answer))), _scheduler, deadline ?? _createDeadline);
            try
            {
                _native.CreateReport(created =>
                {
                    Volatile.Write(ref answer, created);
                    gate.Complete();
                });
            }
            catch (Exception error)
            {
                FacadeDiagnostics.Warn(SafeError.Describe("CreateReport", error));
                gate.Fault();
            }
        }

        public async Task<IBugseeExtendedReport?> CreateAsync(TimeSpan? timeout, CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return null;
            }
            var source = new TaskCompletionSource<IBugseeExtendedReport?>(TaskCreationOptions.RunContinuationsAsynchronously);
            Create(report => source.TrySetResult(report), timeout);
            using (cancellationToken.Register(() => source.TrySetResult(null)))
            {
                return await source.Task.ConfigureAwait(false);
            }
        }

        /// <summary>Uploads <paramref name="report"/> with its edits applied: limits and validation first, then one native call.</summary>
        public bool UploadExtended(ExtendedReport report)
        {
            var data = new ExtendedReportData
            {
                Summary = report.Summary,
                Description = report.Description,
                ScreenshotData = report.ScreenshotData,
            };

            if ((int)report.Severity >= SeverityRules.Min && (int)report.Severity <= SeverityRules.Max)
            {
                data.Severity = (int)report.Severity;
            }
            else
            {
                FacadeDiagnostics.Warn("Upload: the report's severity is outside the enum and was ignored.");
            }

            var dropped = 0;
            data.Labels = ValidLabels(report.Labels, ref dropped);
            if (dropped > 0)
            {
                FacadeDiagnostics.Warn("Upload: " + dropped + " label(s) of the report were blank and were dropped.");
            }

            var attributes = new Dictionary<string, object>();
            dropped = 0;
            if (report.Attributes != null)
            {
                foreach (var pair in report.Attributes)
                {
                    if (AttributeValidator.Validate(pair.Key, pair.Value).IsValid)
                    {
                        attributes[pair.Key] = pair.Value;
                    }
                    else
                    {
                        dropped++;
                    }
                }
            }
            data.Attributes = attributes;
            if (dropped > 0)
            {
                FacadeDiagnostics.Warn("Upload: " + dropped + " attribute(s) of the report were invalid and were dropped.");
            }

            data.Attachments = LimitedAttachments(report.Attachments, _snapshotDirectory);
            try
            {
                return _native.UploadReport(report.Handle, data);
            }
            finally
            {
                // A snapshot the SDK accepted was committed by the applier; every other one (refused, threw, never
                // reached the SDK) is deleted here.
                foreach (var attachment in data.Attachments)
                {
                    attachment.Reservation?.Dispose();
                }
            }
        }

        /// <summary>Non-blank labels, duplicates collapsed, order kept; <paramref name="dropped"/> counts the blank ones.</summary>
        internal static List<string> ValidLabels(IEnumerable<string?>? labels, ref int dropped)
        {
            var result = new List<string>();
            if (labels == null)
            {
                return result;
            }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var label in labels)
            {
                if (string.IsNullOrEmpty(label))
                {
                    dropped++;
                }
                else if (seen.Add(label!))
                {
                    result.Add(label!);
                }
            }
            return result;
        }

        private static List<ReportAttachment> LimitedAttachments(IList<IBugseeAttachment>? attachments, string snapshotDirectory)
        {
            var kept = new List<ReportAttachment>();
            if (attachments == null)
            {
                return kept;
            }
            var limiter = new AttachmentLimiter();
            var refused = 0;
            foreach (var attachment in attachments)
            {
                if (attachment == null)
                {
                    refused++;
                    continue;
                }
                var name = !string.IsNullOrEmpty(attachment.Name) ? attachment.Name : attachment.FileName ?? "attachment";
                AttachmentReservation? reservation;
                ReportAttachment? entry;
                if (!string.IsNullOrEmpty(attachment.DataPath))
                {
                    // A bounded copy the wrapper owns: the app's file may still grow, the snapshot cannot.
                    reservation = limiter.TryReserveFile(attachment.DataPath!, snapshotDirectory, out _);
                    entry = reservation?.Path == null ? null
                        : new ReportAttachment(name, attachment.FileName, reservation.Path, null, Move: true) { Reservation = reservation };
                }
                else if (attachment.DataBytes != null)
                {
                    reservation = limiter.TryReserve(attachment.DataBytes.LongLength, out _);
                    entry = new ReportAttachment(name, attachment.FileName, null, attachment.DataBytes);
                }
                else if (attachment.DataString != null)
                {
                    var bytes = Encoding.UTF8.GetBytes(attachment.DataString);
                    reservation = limiter.TryReserve(bytes.LongLength, out _);
                    entry = new ReportAttachment(name, attachment.FileName, null, bytes);
                }
                else
                {
                    reservation = null;
                    entry = null;
                }

                if (reservation == null || entry == null)
                {
                    reservation?.Dispose();
                    refused++;
                    continue;
                }
                if (entry.Reservation == null)
                {
                    reservation.Commit(); // bytes: nothing to clean up, the slot is simply taken
                }
                kept.Add(entry);
            }
            if (refused > 0)
            {
                FacadeDiagnostics.Warn("Upload: " + refused + " attachment(s) were not added (at most " + AttachmentLimiter.MaxAttachments
                    + " per report, " + AttachmentLimiter.MaxBytes + " bytes each, and each needs a file or data).");
            }
            return kept;
        }

        private static IBugseeExtendedReport? Wrap(NativeExtendedReport? created)
        {
            if (created == null)
            {
                return null;
            }
            var data = created.Data;
            return new ExtendedReport(created.Handle)
            {
                Summary = data.Summary,
                Description = data.Description,
                ScreenshotData = data.ScreenshotData,
                Attributes = new Dictionary<string, object>(data.Attributes),
                Labels = new List<string>(data.Labels),
                Severity = data.Severity.HasValue ? (BugseeSeverityLevel)data.Severity.Value : BugseeSeverityLevel.Medium,
                Attachments = new List<IBugseeAttachment>(),
            };
        }
    }
}
