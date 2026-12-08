using Bugsee.Build.Safety;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace Bugsee.Build.Tasks;

/// <summary>
/// Bridges <see cref="IToolLog"/> to MSBuild. Only text the library composed from fixed vocabulary reaches it; the
/// tasks never call LogErrorFromException (it prints the exception message and stack: workbook 1.6).
/// When <c>warnOnly</c> is set, errors are logged as low-importance messages so a symbol upload never fails a customer's build
/// (workbook 16.18).
/// </summary>
internal sealed class MsBuildLog : IToolLog
{
    private readonly TaskLoggingHelper _log;
    private readonly bool _warnOnly;
    private readonly string _prefix;
    private readonly bool _quietWarnings;

    public MsBuildLog(TaskLoggingHelper log, bool warnOnly, string codePrefix, bool quietWarnings = false)
    {
        _quietWarnings = quietWarnings;
        _log = log;
        _warnOnly = warnOnly;
        _prefix = codePrefix;
    }

    public void Info(string message) => _log.LogMessage(MessageImportance.High, message);

    // Low: the default root is $(OutDir), so every dependency without a symbol file is an ordinary skip; at High each
    // one would print a line into the normal output of every Release build.
    public void Detail(string message) => _log.LogMessage(MessageImportance.Low, message);

    public void Warn(string message)
    {
        if (_quietWarnings)
        {
            // Not a warning: -warnaserror / TreatWarningsAsErrors would turn it into a build error (workbook 16.18).
            _log.LogMessage(MessageImportance.Normal, _prefix + "W: " + message);
        }
        else
        {
            _log.LogWarning(null, _prefix + "W", null, null, 0, 0, 0, 0, "{0}", message);
        }
    }

    public void Error(string message)
    {
        if (_warnOnly)
        {
            // A low-importance message, not a warning: a warning would fail a customer's -warnaserror /
            // TreatWarningsAsErrors build, and this upload must never fail a build unless FailOnError.
            _log.LogMessage(MessageImportance.Low, _prefix + "R: " + message);
        }
        else
        {
            _log.LogError(null, _prefix + "E", null, null, 0, 0, 0, 0, "{0}", message);
        }
    }
}
