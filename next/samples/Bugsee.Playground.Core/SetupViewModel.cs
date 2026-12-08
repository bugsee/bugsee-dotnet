namespace Bugsee.Playground.Core;

public enum TokenState
{
    Empty,
    Invalid,
    Valid,
}

/// <summary>One row of the advanced custom-option editor. Both fields blank means "ignore this row".</summary>
public sealed class AdvancedEntry
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;

    /// <summary>Set by <see cref="SetupViewModel"/> on every read of its validity.</summary>
    public string? Error { get; internal set; }

    public bool IsBlank => string.IsNullOrWhiteSpace(Key) && string.IsNullOrWhiteSpace(Value);
}

/// <summary>The state of the Setup form for one platform: validation, scan handling and the conversion back to a <see cref="SavedConfig"/>. No UI types.</summary>
public sealed class SetupViewModel
{
    private readonly PlaygroundPlatform _platform;
    private readonly BuildTimeConfig _build;
    private readonly List<AdvancedEntry> _advanced = new();

    public SetupViewModel(PlaygroundPlatform platform, SavedConfig saved, BuildTimeConfig? build = null)
    {
        _platform = platform;
        _build = build ?? BuildTimeConfig.Empty;
        var token = saved.TokenFor(platform);
        Token = token.Length > 0 ? token : _build.TokenFor(platform);
        Endpoint = !string.IsNullOrEmpty(saved.Endpoint) ? saved.Endpoint : _build.Endpoint;
        Common = Clone(saved.Common);
        foreach (var kv in saved.Advanced)
        {
            _advanced.Add(new AdvancedEntry { Key = kv.Key, Value = kv.Value });
        }
    }

    public string Token { get; set; }
    public string Endpoint { get; set; }
    public CommonOptions Common { get; }
    public IReadOnlyList<AdvancedEntry> Advanced => _advanced;

    /// <summary>The fixed message of the last rejected scan; null after an accepted scan or before any.</summary>
    public string? ScanMessage { get; private set; }

    public TokenState TokenState => string.IsNullOrWhiteSpace(Token) ? TokenState.Empty : AppToken.IsValid(Token) ? TokenState.Valid : TokenState.Invalid;

    public string? TokenMessage => TokenState switch
    {
        TokenState.Empty => "Enter the app token of this platform's Bugsee app.",
        TokenState.Invalid => "An app token is a UUID such as 00000000-0000-4000-8000-000000000001.",
        _ => null,
    };

    public EndpointResult EndpointResult => EndpointValidator.Validate(Endpoint);

    public string? EndpointMessage => EndpointResult.Ok ? null : EndpointResult.Message;

    public string? MismatchWarning => TokenState == TokenState.Valid ? TokenMismatch.Warning(_build.TokenFor(_platform), Token) : null;

    public bool CanLaunch => TokenState == TokenState.Valid && EndpointResult.Ok && AdvancedValid();

    /// <summary>Takes the token out of a scanned payload. A foreign payload keeps the old token and sets <see cref="ScanMessage"/>.</summary>
    public bool ApplyScan(string? payload)
    {
        var r = QrPayload.Parse(payload);
        if (r.Ok)
        {
            Token = r.Token!;
            ScanMessage = null;
            return true;
        }
        ScanMessage = r.Message;
        return false;
    }

    public AdvancedEntry AddAdvanced()
    {
        var e = new AdvancedEntry();
        _advanced.Add(e);
        return e;
    }

    public void RemoveAdvanced(AdvancedEntry entry) => _advanced.Remove(entry);

    /// <summary>The form as a config: this platform's token (normalised), the normalised endpoint, options and advanced rows; everything else is copied from <paramref name="basis"/>.</summary>
    public SavedConfig ToConfig(SavedConfig basis)
    {
        if (!CanLaunch)
        {
            throw new InvalidOperationException("The form is not valid.");
        }
        var c = new SavedConfig
        {
            Version = basis.Version,
            IosToken = basis.IosToken,
            AndroidToken = basis.AndroidToken,
            Endpoint = EndpointResult.Endpoint ?? string.Empty,
            Common = Clone(Common),
            AutoLaunchNextStart = basis.AutoLaunchNextStart,
            EverLaunched = basis.EverLaunched,
        };
        var token = AppToken.Normalize(Token);
        if (_platform == PlaygroundPlatform.Ios)
        {
            c.IosToken = token;
        }
        else
        {
            c.AndroidToken = token;
        }
        foreach (var e in _advanced.Where(e => !e.IsBlank))
        {
            c.Advanced[e.Key.Trim()] = e.Value;
        }
        return c;
    }

    private bool AdvancedValid()
    {
        var ok = true;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in _advanced)
        {
            e.Error = null;
            if (e.IsBlank)
            {
                continue;
            }
            var key = e.Key.Trim();
            if (key.Length == 0)
            {
                e.Error = "Give the option a key.";
            }
            else if (!seen.Add(key))
            {
                e.Error = $"Duplicate option key '{key}'.";
            }
            ok &= e.Error == null;
        }
        return ok;
    }

    private static CommonOptions Clone(CommonOptions o) => new()
    {
        Video = o.Video,
        Network = o.Network,
        Logs = o.Logs,
        LogLevel = o.LogLevel,
        Breadcrumbs = o.Breadcrumbs,
        Crash = o.Crash,
        Hang = o.Hang,
        DurationSeconds = o.DurationSeconds,
        MaxDataSizeMb = o.MaxDataSizeMb,
        WifiOnly = o.WifiOnly,
    };
}
