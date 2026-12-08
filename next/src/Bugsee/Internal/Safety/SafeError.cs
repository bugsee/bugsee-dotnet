using System;

namespace BugseePlugin.Internal.Safety;

/// <summary>
/// THE single audited way to turn an exception into text that may reach a log, a reject or an exception message
/// (workbook 1.6.1-1.6.3). It names the operation and the exception CLASS and nothing else: never the message, never
/// the stack, never a value, because a native or managed error message routinely carries the value that failed
/// (an attribute value, a path, a URL, a token fragment) and the SDK captures the app's own log output into
/// the report. The <c>operation</c> argument must be a literal chosen by the developer of this library.
/// The source scanner test (RawMessageScannerTests) keeps every other call site honest. Not public API; the facade
/// will hide it.
/// </summary>
internal static class SafeError
{
    /// <summary>"operation failed."</summary>
    public static string Describe(string operation) => operation + " failed.";

    /// <summary>"operation failed (Namespace.ExceptionClass)."; never includes the exception message.</summary>
    public static string Describe(string operation, Exception? error)
    {
        if (error == null)
        {
            return Describe(operation);
        }
        return operation + " failed (" + ClassName(error) + ").";
    }

    /// <summary>The exception class name only.</summary>
    public static string ClassName(Exception error)
    {
        if (error == null) throw new ArgumentNullException(nameof(error));
        var type = error.GetType();
        return type.FullName ?? type.Name;
    }
}
