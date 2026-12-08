using System.Reflection;
using Bugsee.Playground.Core;
using BugseePlugin;

namespace BugseePlayground.Session;

// The app namespace is outside "Bugsee", but Bugsee.Playground.Core puts a namespace called Bugsee in scope; this alias (inside the namespace) wins over it.
using Bugsee = BugseePlugin.Bugsee;

/// <summary>
/// The singleton every page shares: the saved config, the latest Bugsee status, a ring buffer of lifecycle events and the launch flow.
/// Pages read it (or inject it) and listen to <see cref="Changed"/>, which always fires on the UI thread.
/// </summary>
public sealed class SessionService
{
    private readonly IConfigStore _store;
    private readonly LaunchCoordinator _coordinator;
    private readonly IBugseeRuntime _runtime;

    public SessionService(IConfigStore store, IBugseeRuntime runtime)
    {
        _store = store;
        _runtime = runtime;
        Platform = AppPlatform.Current;
        _coordinator = new LaunchCoordinator(runtime, store, Platform);
        BuildConfig = LoadBuildConfig();
        Status = Bugsee.Status;
        Current = this;
        Bugsee.StatusChanged += (_, e) =>
        {
            Status = e.Status;
            Lifecycle.Add($"status {e.PreviousStatus} -> {e.Status}");
            RaiseChanged();
        };
        Bugsee.LifecycleEvent += (_, e) =>
        {
            Lifecycle.Add($"event {e.Type}");
            RaiseChanged();
        };
    }

    /// <summary>The one instance (set by the constructor), for views such as the "not launched" banner that are created in XAML without injection.</summary>
    public static SessionService? Current { get; private set; }

    public PlaygroundPlatform Platform { get; }

    /// <summary>The saved config; replace it through <see cref="SaveAsync"/>.</summary>
    public SavedConfig Config { get; private set; } = new();

    public BuildTimeConfig BuildConfig { get; }

    public BugseeStatus Status { get; private set; }

    public LifecycleLog Lifecycle { get; } = new();

    public bool IsLaunched => _runtime.IsLaunched;

    /// <summary>Non-null when secure storage failed; show it in a banner.</summary>
    public string? StorageWarning => (_store as SplitConfigStore)?.Warning;

    /// <summary>The outcome of the latest Launch (Setup, Home or auto-launch), for display.</summary>
    public LaunchOutcome? LastOutcome { get; private set; }

    public event EventHandler? Changed;

    public async Task LoadAsync()
    {
        Config = await _store.LoadAsync();
        Status = Bugsee.Status;
        RaiseChanged();
    }

    public StartupRoute DecideRoute() => StartupRouteDecider.Decide(Config, Platform);

    public async Task SaveAsync(SavedConfig config)
    {
        Config = config;
        await _store.SaveAsync(config);
        RaiseChanged();
    }

    public async Task<LaunchOutcome> LaunchAsync(SavedConfig config)
    {
        Lifecycle.Add("launch requested");
        var outcome = await _coordinator.LaunchAsync(config);
        Config = config;
        LastOutcome = outcome;
        Lifecycle.Add("launch: " + outcome.Message);
        Status = Bugsee.Status;
        RaiseChanged();
        return outcome;
    }

    public async Task StopAsync()
    {
        Lifecycle.Add("stop requested");
        await _coordinator.StopAsync();
        Status = Bugsee.Status;
        RaiseChanged();
    }

    public async Task SetAutoLaunchAsync(bool on)
    {
        Config.AutoLaunchNextStart = on;
        await _store.SaveAsync(Config);
        RaiseChanged();
    }

    private void RaiseChanged()
    {
        if (MainThread.IsMainThread)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            MainThread.BeginInvokeOnMainThread(() => Changed?.Invoke(this, EventArgs.Empty));
        }
    }

    // bugsee.config.json is embedded as a resource only when the file exists at build time (see the csproj).
    private static BuildTimeConfig LoadBuildConfig()
    {
        try
        {
            var asm = typeof(SessionService).Assembly;
            var name = asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith("bugsee.config.json", StringComparison.Ordinal));
            if (name == null)
            {
                return BuildTimeConfig.Empty;
            }
            using var stream = asm.GetManifestResourceStream(name);
            using var reader = new StreamReader(stream!);
            return BuildTimeConfig.Parse(reader.ReadToEnd());
        }
        catch (Exception)
        {
            return BuildTimeConfig.Empty;
        }
    }
}
