using Bugsee.Playground.Core;

namespace BugseePlayground.Session;

/// <summary>MAUI <c>Preferences</c> behind <see cref="IPlainStorage"/>.</summary>
public sealed class PreferencesStorage : IPlainStorage
{
    public string? Get(string key) => Preferences.Default.ContainsKey(key) ? Preferences.Default.Get<string?>(key, null) : null;

    public void Set(string key, string value) => Preferences.Default.Set(key, value);

    public void Remove(string key) => Preferences.Default.Remove(key);
}

/// <summary>MAUI <c>SecureStorage</c> behind <see cref="ISecretStorage"/>. Throws where the keychain or keystore is unavailable; <c>SplitConfigStore</c> handles that.</summary>
public sealed class SecureStorageSecrets : ISecretStorage
{
    public Task<string?> GetAsync(string key) => SecureStorage.Default.GetAsync(key);

    public Task SetAsync(string key, string value) => SecureStorage.Default.SetAsync(key, value);

    public Task RemoveAsync(string key)
    {
        SecureStorage.Default.Remove(key);
        return Task.CompletedTask;
    }
}
