using System;

namespace Bugsee.Build.Safety;

/// <summary>
/// A credential. It cannot be logged by accident: ToString never shows the value, and the only way to read it is the
/// deliberately named <see cref="Reveal"/>, called at the single place a request or child process is built.
/// An empty or whitespace value is "missing" (workbook 16.11: an empty token variable stays unset; a present empty
/// string would be treated as a token and build a request with nothing in it).
/// </summary>
internal readonly struct Secret
{
    private readonly string? _value;

    public Secret(string? value)
    {
        _value = value?.Trim();
    }

    public bool IsMissing => string.IsNullOrEmpty(_value);

    public string Reveal() => _value ?? string.Empty;

    public bool AppearsIn(string? text) => !IsMissing && text != null && text.Contains(_value!, StringComparison.Ordinal);

    public override string ToString() => "[secret]";
}
