using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Reports;

namespace BugseePlugin.Internal.Facade.Reports
{
    /// <summary>
    /// <see cref="IBugseeReportProxy"/> over the platform's native proxy: severity by value (1..5, 0 is unset), labels by one
    /// atomic replace, attachments within 5 x 3 MiB (<see cref="AttachmentLimiter"/>, slots returned when the SDK refuses; a
    /// file crosses as a wrapper-owned snapshot in the snapshot directory, default the temp directory, with move = true),
    /// no member throws, and after <see cref="Seal"/> (the SDK moved on) every edit is ignored.
    /// </summary>
    internal sealed class ReportProxy : IBugseeReportProxy
    {
        private readonly INativeReportProxy _native;
        private AttachmentLimiter _limiter;
        private int _sealed;
        private int _warnedSealed;

        private readonly string _snapshotDirectory;

        public ReportProxy(INativeReportProxy native, string? snapshotDirectory = null)
        {
            _snapshotDirectory = snapshotDirectory ?? System.IO.Path.GetTempPath();
            _native = native;
            var existing = 0;
            try
            {
                existing = Math.Max(0, native.AttachmentCount);
            }
            catch (Exception)
            {
                // Unknown count: start from zero rather than refuse every attachment.
            }
            _limiter = new AttachmentLimiter(existing);
        }

        public string Id => Guard.Run(() => _native.Id, "");

        public BugseeIssueType Type => Guard.Run(() => _native.Type, default(BugseeIssueType));

        public BugseeSeverityLevel? Severity
        {
            get => Guard.Run(() =>
            {
                var value = SeverityRules.FromNative(Platform, _native.NativeSeverity);
                return value.HasValue ? (BugseeSeverityLevel?)value.Value : null;
            }, null);
            set => Guard.Run(() =>
            {
                if (IsSealed() || !value.HasValue)
                {
                    return;
                }
                var level = (int)value.Value;
                if (level < SeverityRules.Min || level > SeverityRules.Max)
                {
                    Guard.InvalidArgument("value", "Severity");
                    return;
                }
                _native.NativeSeverity = level;
            }, "Severity");
        }

        public string? Summary
        {
            get => Guard.Run(() => _native.Summary, null);
            set => Guard.Run(() => { if (!IsSealed()) _native.Summary = value; }, "Summary");
        }

        public string? Description
        {
            get => Guard.Run(() => _native.Description, null);
            set => Guard.Run(() => { if (!IsSealed()) _native.Description = value; }, "Description");
        }

        public string? UserIdentifier
        {
            get => Guard.Run(() => _native.UserIdentifier, null);
            set => Guard.Run(() => { if (!IsSealed()) _native.UserIdentifier = value; }, "UserIdentifier");
        }

        public IReadOnlyList<string> Labels
        {
            get => Guard.Run(() => _native.Labels, (IReadOnlyList<string>)Array.Empty<string>());
            set => Guard.Run(() =>
            {
                if (IsSealed())
                {
                    return;
                }
                var dropped = 0;
                var valid = ReportService.ValidLabels(value, ref dropped);
                if (value == null || dropped > 0)
                {
                    Guard.InvalidArgument("value", "Labels");
                    return;
                }
                ReportCollections.SetLabels(_native, valid);
            }, "Labels");
        }

        public IReadOnlyDictionary<string, object> Attributes =>
            Guard.Run(() => _native.Attributes, (IReadOnlyDictionary<string, object>)new Dictionary<string, object>());

        public bool AddAttachment(string path, string name, string? mimeType = null, bool move = false) =>
            Guard.Run(() =>
            {
                if (IsSealed())
                {
                    return false;
                }
                if (string.IsNullOrEmpty(path))
                {
                    return Guard.InvalidArgument("path", "AddAttachment");
                }
                if (string.IsNullOrEmpty(name))
                {
                    return Guard.InvalidArgument("name", "AddAttachment");
                }
                // The limiter copies the file (at most 3 MB + 1 byte) into a snapshot this wrapper owns; the SDK takes the
                // snapshot over (move: true). A refused or throwing add disposes the reservation, which deletes the snapshot.
                // The app's own file is removed only when it asked for a move, and only after the SDK accepted.
                using var reservation = Volatile.Read(ref _limiter).TryReserveFile(path, _snapshotDirectory, out _);
                if (reservation?.Path == null || !_native.AddAttachmentFile(reservation.Path, name, mimeType, move: true))
                {
                    return false;
                }
                reservation.Commit();
                if (move)
                {
                    AttachmentLimiter.DeleteQuietly(path);
                }
                return true;
            }, false, "AddAttachment");

        public bool AddAttachment(byte[] data, string name) => AddAttachment(data, name, null);

        public bool AddAttachment(byte[] data, string name, string? mimeType) =>
            Guard.Run(() =>
            {
                if (IsSealed())
                {
                    return false;
                }
                if (data == null)
                {
                    return Guard.InvalidArgument("data", "AddAttachment");
                }
                if (string.IsNullOrEmpty(name))
                {
                    return Guard.InvalidArgument("name", "AddAttachment");
                }
                using var reservation = Volatile.Read(ref _limiter).TryReserve(data.LongLength, out _);
                if (reservation == null || !_native.AddAttachmentBytes(data, name, mimeType))
                {
                    return false;
                }
                reservation.Commit();
                return true;
            }, false, "AddAttachment");

        public void ClearAttachments() =>
            Guard.Run(() =>
            {
                if (IsSealed())
                {
                    return;
                }
                _native.ClearAttachments();
                Volatile.Write(ref _limiter, new AttachmentLimiter());
            }, "ClearAttachments");

        /// <summary>The SDK moved on (completion ran or the deadline passed): later edits are ignored.</summary>
        public void Seal() => Volatile.Write(ref _sealed, 1);

        private Internal.Safety.NativePlatform Platform => Internal.Safety.NativePlatform.Android;

        private bool IsSealed()
        {
            if (Volatile.Read(ref _sealed) == 0)
            {
                return false;
            }
            if (Interlocked.Exchange(ref _warnedSealed, 1) == 0)
            {
                FacadeDiagnostics.Warn("Report: the report was used after its handler completed or timed out; the edit was ignored.");
            }
            return true;
        }
    }
}
