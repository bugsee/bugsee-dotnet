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
        public AndroidReportHookBridge(INativeReportHookSink sink, Func<object, INativeReportProxy?> proxyFor)
        {
            throw new NotImplementedException();
        }

        public void Handle(ReportHook hook, object report, Action done) => throw new NotImplementedException();
    }

    /// <summary>The wrapper layer's iOS report hook (<see cref="IIosReportHook"/>) over the facade's hook sink.</summary>
    internal sealed class IosReportHookBridge : IIosReportHook
    {
        public IosReportHookBridge(INativeReportHookSink sink, Func<bool> isMainThread)
        {
            throw new NotImplementedException();
        }

        public void OnBefore(IosReportProxy report, Action complete) => throw new NotImplementedException();

        public void OnAfter(IosReportProxy report, Action complete) => throw new NotImplementedException();
    }

    /// <summary>
    /// <see cref="INativeReportProxy"/> over the wrapper layer's <see cref="IosReportProxy"/>. That type does not expose the
    /// label list, the attributes, the attachment count or a clear, so those read as empty/zero and <c>ClearAttachments</c> is refused (see p5-requests).
    /// </summary>
    internal sealed class IosReportProxyAdapter : INativeReportProxy
    {
        public IosReportProxyAdapter(IosReportProxy proxy)
        {
            throw new NotImplementedException();
        }

        public string Id => throw new NotImplementedException();

        public BugseeIssueType Type => throw new NotImplementedException();

        public int NativeSeverity { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public string? Summary { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public string? Description { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public string? UserIdentifier { get => throw new NotImplementedException(); set => throw new NotImplementedException(); }

        public IReadOnlyList<string> Labels => throw new NotImplementedException();

        public IReadOnlyDictionary<string, object> Attributes => throw new NotImplementedException();

        public int AttachmentCount => throw new NotImplementedException();

        public void ReplaceLabels(IReadOnlyList<string> labels) => throw new NotImplementedException();

        public bool AddAttachmentFile(string path, string name, string? mimeType, bool move) => throw new NotImplementedException();

        public bool AddAttachmentBytes(byte[] data, string name, string? mimeType) => throw new NotImplementedException();

        public void ClearAttachments() => throw new NotImplementedException();
    }
}
