using System;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>
    /// The one place that reads <c>Exception.Message</c> (plan F1): it becomes the <c>reason</c> of the report the app asked
    /// for. It never reaches a log or an SDK exception; the source scanner (RawMessageScanner.ScanTree) exempts this exact path from rule R1 only.
    /// </summary>
    internal static class ReportReason
    {
        public static string Of(Exception exception)
        {
            try
            {
                return exception.Message ?? "";
            }
            catch (Exception)
            {
                return "";
            }
        }
    }
}
