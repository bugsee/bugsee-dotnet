using System;

namespace Bugsee.Build.Safety;

/// <summary>
/// THE audited way to turn an exception into text for a log or a message (workbook 1.6, applied to the build tool):
/// operation plus exception CLASS, never the message, stack, URL, path or any value. The <c>operation</c> argument
/// must be a literal. The source scanner in the tests keeps every other call site honest.
/// </summary>
internal static class SafeText
{
    public static string Describe(string operation, Exception? error)
    {
        if (error == null)
        {
            return operation + " failed.";
        }
        var type = error.GetType();
        return operation + " failed (" + (type.FullName ?? type.Name) + ").";
    }
}
