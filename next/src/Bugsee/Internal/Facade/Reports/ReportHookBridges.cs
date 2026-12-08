using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Adapters.Droid;
using BugseePlugin.Internal.Adapters.Ios;
using BugseePlugin.Internal.Reports;

namespace BugseePlugin.Internal.Facade.Reports
{
    /// <summary>The wrapper layer's Android report handler (<see cref="IManagedReportHandler"/>) over the facade's hook sink.</summary>
    internal sealed class AndroidReportHookBridge : IManagedReportHandler
    {
        // The wrapper layer hands only live and recovered reports to a handler, never a dying process (ReportHandlerPolicy).
        private static readonly ReportHookContext Context = new ReportHookContext(false, ReportPath.Live);

        private readonly INativeReportHookSink _sink;
        private readonly Func<object, INativeReportProxy?> _proxyFor;

        public AndroidReportHookBridge(INativeReportHookSink sink, Func<object, INativeReportProxy?> proxyFor)
        {
            _sink = sink;
            _proxyFor = proxyFor;
        }

        public void Handle(ReportHook hook, object report, Action done)
        {
            INativeReportProxy? proxy;
            try
            {
                proxy = _proxyFor(report);
            }
            catch (Exception)
            {
                proxy = null;
            }
            if (proxy == null)
            {
                done();
                return;
            }
            if (hook == ReportHook.Before)
            {
                _sink.OnBefore(proxy, Context, done);
            }
            else
            {
                _sink.OnAfter(proxy, Context, done);
            }
        }
    }

    /// <summary>The wrapper layer's iOS report hook (<see cref="IIosReportHook"/>) over the facade's hook sink.</summary>
    internal sealed class IosReportHookBridge : IIosReportHook
    {
        private readonly INativeReportHookSink _sink;

        public IosReportHookBridge(INativeReportHookSink sink)
        {
            _sink = sink;
        }

        public void OnBefore(IosReportProxy report, Action complete)
        {
            if (TryContext(report, out var context))
            {
                _sink.OnBefore(new IosReportProxyAdapter(report), context, complete);
            }
            else
            {
                complete();
            }
        }

        public void OnAfter(IosReportProxy report, Action complete)
        {
            if (TryContext(report, out var context))
            {
                _sink.OnAfter(new IosReportProxyAdapter(report), context, complete);
            }
            else
            {
                complete();
            }
        }

        // iOS 7.2.0 runs NO handler on the main thread: the SDK says per call whether it waits for the completion (live) or not
        // (recovered). A dying process never arrives (ReportHandlerPolicy).
        private static bool TryContext(IosReportProxy report, out ReportHookContext context)
        {
            try
            {
                context = new ReportHookContext(false, report.CompletionAwaited ? ReportPath.Live : ReportPath.Recovered);
                return true;
            }
            catch (Exception)
            {
                context = null!;
                return false;
            }
        }
    }

    /// <summary>
    /// <see cref="INativeReportProxy"/> over the wrapper layer's <see cref="IosReportProxy"/>. That type does not expose the
    /// label list, the attributes, the attachment count or a clear, so those read as empty/zero and <c>ClearAttachments</c> is refused (see p5-requests).
    /// </summary>
    internal sealed class IosReportProxyAdapter : INativeReportProxy
    {
        private readonly IosReportProxy _proxy;

        public IosReportProxyAdapter(IosReportProxy proxy)
        {
            _proxy = proxy;
        }

        public string Id => _proxy.ReportId;

        public BugseeIssueType Type => _proxy.ReportType switch
        {
            "crash" => BugseeIssueType.Crash,
            "error" => BugseeIssueType.Error,
            _ => BugseeIssueType.Bug,
        };

        public int NativeSeverity
        {
            get => _proxy.Severity ?? 0;
            set => _proxy.Severity = value;
        }

        public string? Summary { get => _proxy.Summary; set => _proxy.Summary = value; }

        public string? Description { get => _proxy.Description; set => _proxy.Description = value; }

        public string? UserIdentifier { get => _proxy.Email; set => _proxy.Email = value; }

        public IReadOnlyList<string> Labels => Array.Empty<string>();

        public IReadOnlyDictionary<string, object> Attributes { get; } = new Dictionary<string, object>();

        public int AttachmentCount => 0;

        public void ReplaceLabels(IReadOnlyList<string> labels) => _proxy.SetLabels(labels);

        public bool AddAttachmentFile(string path, string name, string? mimeType, bool move) => _proxy.AddAttachmentFile(path, name, mimeType, move);

        public bool AddAttachmentBytes(byte[] data, string name, string? mimeType) => _proxy.AddAttachmentBytes(data, name, mimeType);

        public void ClearAttachments() => throw new NotSupportedException("The wrapper report proxy cannot clear attachments.");
    }
}
