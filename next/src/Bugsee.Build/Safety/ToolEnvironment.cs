using System;
using System.Collections.Generic;

namespace Bugsee.Build.Safety;

/// <summary>Environment access behind an interface so tests never read the real one.</summary>
internal interface IToolEnvironment
{
    /// <summary>The value, or null when the variable is unset OR empty (workbook 16.11: an empty variable stays unset).</summary>
    string? Get(string name);
}

internal sealed class ProcessEnvironment : IToolEnvironment
{
    public string? Get(string name)
    {
        var v = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(v) ? null : v;
    }
}

internal sealed class DictionaryEnvironment : IToolEnvironment
{
    // Names compare ordinal-ignore-case: locale-insensitive (workbook 17.9; tr_TR turns I into a dotless i).
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

    public DictionaryEnvironment Set(string name, string value)
    {
        _values[name] = value;
        return this;
    }

    public string? Get(string name) =>
        _values.TryGetValue(name, out var v) && !string.IsNullOrWhiteSpace(v) ? v : null;
}
