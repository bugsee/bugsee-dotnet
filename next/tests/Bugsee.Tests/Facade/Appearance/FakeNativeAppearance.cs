using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Appearance;

namespace BugseePlugin.Tests.Facade.Appearance;

/// <summary>An in-memory keyed store that records every call and can be told to throw.</summary>
internal sealed class FakeNativeAppearance : INativeAppearance
{
    public Dictionary<string, int> Colors { get; } = new();
    public Dictionary<string, string> Texts { get; } = new();
    public List<string> Calls { get; } = new();
    public bool ThrowOnSet { get; set; }
    public bool ThrowOnGet { get; set; }

    public bool SetColor(string key, int? argb)
    {
        Calls.Add("SetColor " + key + " " + (argb.HasValue ? argb.Value.ToString() : "null"));
        if (ThrowOnSet) throw new InvalidOperationException("SECRET-NATIVE");
        if (argb.HasValue) Colors[key] = argb.Value; else Colors.Remove(key);
        return true;
    }

    public int? GetColor(string key)
    {
        Calls.Add("GetColor " + key);
        if (ThrowOnGet) throw new InvalidOperationException("SECRET-NATIVE");
        return Colors.TryGetValue(key, out var v) ? v : null;
    }

    public bool SetString(string key, string? value)
    {
        Calls.Add("SetString " + key + " " + (value ?? "null"));
        if (ThrowOnSet) throw new InvalidOperationException("SECRET-NATIVE");
        if (value != null) Texts[key] = value; else Texts.Remove(key);
        return true;
    }

    public string? GetString(string key)
    {
        Calls.Add("GetString " + key);
        if (ThrowOnGet) throw new InvalidOperationException("SECRET-NATIVE");
        return Texts.TryGetValue(key, out var v) ? v : null;
    }
}
