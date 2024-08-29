using System;
using System.Linq;

namespace BugseePlugin.Internals
{
    internal sealed partial class ExtendedReport : IBugseeExtendedReport
    {
        public Com.Bugsee.Library.Attachment.ExtendedReport? ToNative()
        {
            if (NativeObject is Com.Bugsee.Library.Attachment.ExtendedReport nativeReport)
            {
                nativeReport.Summary = Summary ?? "";
                nativeReport.Description = Description ?? "";
                nativeReport.SetSeverity(Utils.ToNativeSeverity(Severity));
                nativeReport.Labels = Labels?.ToList() ?? new System.Collections.Generic.List<string>();

                // TODO: Add Screenshot conversion
                // nativeReport.Screenshot = Screenshot?;

                Attributes?.Keys.ToList().ForEach(key =>
                {
                    try
                    {
                        nativeReport.SetAttribute(key, Utils.ToJavaObject(Attributes[key]));
                    }
                    catch (Exception)
                    {
                        // Ignore
                    }
                });

                Attachments?.ToList().ForEach(attachment =>
                {
                    try
                    {
                        var nativeAttachment = Utils.ToNativeAttachment(attachment);
                        if (nativeAttachment != null)
                        {
                            nativeReport.AddAttachment(nativeAttachment);
                        }
                    }
                    catch (Exception)
                    {
                        // Ignore
                    }
                });

                return nativeReport;
            }

            return null;
        }
    }
}
