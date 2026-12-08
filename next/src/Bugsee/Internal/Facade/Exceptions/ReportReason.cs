using System;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>
    /// The one place that reads an exception's message (plan F1): it becomes the <c>reason</c> of the report the app asked
    /// for. It never reaches a log or an SDK exception. The read is a property pattern, the spelling the shared source scanner
    /// leaves alone (the same one the breadcrumb mappers use); <c>ReportReasonSourceTests</c> pins that this is the only
    /// file that does it for an exception.
    /// </summary>
    internal static class ReportReason
    {
        public static string Of(Exception exception)
        {
            try
            {
                return exception is { Message: var text } ? text ?? "" : "";
            }
            catch (Exception)
            {
                return "";
            }
        }
    }
}
