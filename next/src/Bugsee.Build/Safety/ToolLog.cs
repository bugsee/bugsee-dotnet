using System;

namespace Bugsee.Build.Safety;

internal interface IToolLog
{
    void Info(string message);
    /// <summary>Routine detail (an ordinary skip): kept out of the normal build output.</summary>
    void Detail(string message);
    void Warn(string message);
    void Error(string message);
}

/// <summary>Defence in depth: whatever reaches a sink, the credential itself never does.</summary>
internal sealed class RedactingLog : IToolLog
{
    private readonly IToolLog _inner;
    private readonly Secret _secret;

    public RedactingLog(IToolLog inner, Secret secret)
    {
        _inner = inner;
        _secret = secret;
    }

    public void Info(string message) => _inner.Info(Clean(message));
    public void Detail(string message) => _inner.Detail(Clean(message));
    public void Warn(string message) => _inner.Warn(Clean(message));
    public void Error(string message) => _inner.Error(Clean(message));

    private string Clean(string message) =>
        _secret.AppearsIn(message) ? message.Replace(_secret.Reveal(), "[redacted]", StringComparison.Ordinal) : message;
}

internal sealed class TextWriterLog : IToolLog
{
    private readonly System.IO.TextWriter _out;
    private readonly System.IO.TextWriter _err;

    public TextWriterLog(System.IO.TextWriter output, System.IO.TextWriter error)
    {
        _out = output;
        _err = error;
    }

    public void Info(string message) => _out.WriteLine(message);
    public void Detail(string message) => _out.WriteLine(message);
    public void Warn(string message) => _err.WriteLine("warning: " + message);
    public void Error(string message) => _err.WriteLine("error: " + message);
}
