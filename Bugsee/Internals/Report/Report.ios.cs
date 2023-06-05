using System;
using Foundation;
using Bindings = BugseePlugin.iOS.Bindings;

namespace BugseePlugin.Internals
{
    internal sealed partial class Report : IBugseeReport
    {
        public static IBugseeReport FromNative(Bindings.BugseeReport nativeReport)
        {
            var type = Utils.ParseIssueType(nativeReport.Type);
            var severity = (BugseeSeverityLevel)nativeReport.Severity;

            return new Report(type, severity);
        }

        public static IBugseeReport FromNative(IntPtr reportPtr)
        {
            var nsObjReport = ObjCRuntime.Runtime.GetNSObject(reportPtr);

            var nsSeverity = nsObjReport?.ValueForKey(new NSString("severity"));
            var nsType = nsObjReport?.ValueForKey(new NSString("type"));

            var type = nsType != null
                ? Utils.ParseIssueType(nsType.ToString())
                : BugseeIssueType.Bug; // Just a fallback to 'Bug'
            var severity = nsSeverity != null
                ? (BugseeSeverityLevel)nsSeverity.ToObject<int>()
                : BugseeSeverityLevel.Low;

            return new Report(type, severity);
        }
    }
}
