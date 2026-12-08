namespace Bugsee.Playground.Core;

/// <summary>Synchronous key/value storage for the non-secret part of the config (MAUI <c>Preferences</c>).</summary>
public interface IPlainStorage
{
    string? Get(string key);

    void Set(string key, string value);

    void Remove(string key);
}

/// <summary>Storage for secrets (MAUI <c>SecureStorage</c>). May throw where the keychain or keystore is unavailable.</summary>
public interface ISecretStorage
{
    Task<string?> GetAsync(string key);

    Task SetAsync(string key, string value);

    Task RemoveAsync(string key);
}

/// <summary>
/// <see cref="IConfigStore"/> that keeps the tokens in secret storage and the rest of the config as JSON in plain storage. When secret storage throws
/// (iOS simulator without a keychain entitlement, Android after a backup restore) the tokens live in memory for the session and <see cref="Warning"/> says so.
/// </summary>
public sealed class SplitConfigStore : IConfigStore
{
    private const string PlainKey = "playground.config.v1";
    private const string IosKey = "playground.token.ios";
    private const string AndroidKey = "playground.token.android";

    private readonly IPlainStorage _plain;
    private readonly ISecretStorage _secrets;
    private string _memoryIos = string.Empty;
    private string _memoryAndroid = string.Empty;

    public SplitConfigStore(IPlainStorage plain, ISecretStorage secrets)
    {
        _plain = plain;
        _secrets = secrets;
    }

    /// <summary>Non-null once secret storage failed; the text for a banner.</summary>
    public string? Warning { get; private set; }

    public async Task<SavedConfig> LoadAsync()
    {
        SavedConfig config;
        try
        {
            config = SavedConfigJson.Deserialize(_plain.Get(PlainKey));
        }
        catch (Exception)
        {
            config = new SavedConfig();
        }
        config.IosToken = await ReadSecret(IosKey, _memoryIos);
        config.AndroidToken = await ReadSecret(AndroidKey, _memoryAndroid);
        return config;
    }

    public async Task SaveAsync(SavedConfig config)
    {
        _memoryIos = config.IosToken;
        _memoryAndroid = config.AndroidToken;
        var stripped = SavedConfigJson.Deserialize(SavedConfigJson.Serialize(config));
        stripped.IosToken = string.Empty;
        stripped.AndroidToken = string.Empty;
        _plain.Set(PlainKey, SavedConfigJson.Serialize(stripped));
        await WriteSecret(IosKey, config.IosToken);
        await WriteSecret(AndroidKey, config.AndroidToken);
    }

    public async Task ClearAsync()
    {
        _memoryIos = string.Empty;
        _memoryAndroid = string.Empty;
        _plain.Remove(PlainKey);
        await WriteSecret(IosKey, string.Empty);
        await WriteSecret(AndroidKey, string.Empty);
    }

    private async Task<string> ReadSecret(string key, string memory)
    {
        try
        {
            return await _secrets.GetAsync(key) ?? string.Empty;
        }
        catch (Exception e)
        {
            Fail(e);
            return memory;
        }
    }

    private async Task WriteSecret(string key, string value)
    {
        try
        {
            if (value.Length == 0)
            {
                await _secrets.RemoveAsync(key);
            }
            else
            {
                await _secrets.SetAsync(key, value);
            }
        }
        catch (Exception e)
        {
            Fail(e);
        }
    }

    private void Fail(Exception e) =>
        Warning = $"Secure storage is unavailable ({e.GetType().Name}). App tokens are kept in memory for this session only.";
}
