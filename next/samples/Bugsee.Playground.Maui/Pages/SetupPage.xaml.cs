using System.Globalization;
using Bugsee.Playground.Core;
using BugseePlayground.Scanning;
using BugseePlayground.Session;
using BugseePlugin;
using BugseePlayground.Ui;

namespace BugseePlayground;

/// <summary>
/// Token (typed, pasted or scanned), optional endpoint, launch options and the Launch button. All validation lives in <see cref="SetupViewModel"/>;
/// this page only moves text between the controls and the view model.
/// </summary>
public partial class SetupPage : ContentPage
{
    private readonly SessionService _session;
    private readonly IQrScanner _scanner;
    private SetupViewModel _vm;
    private bool _loading;
    private bool _numbersValid = true;

    public SetupPage(SessionService session, IQrScanner scanner)
    {
        InitializeComponent();
        _session = session;
        _scanner = scanner;
        _vm = new SetupViewModel(session.Platform, session.Config, session.BuildConfig);
        LogLevelPicker.ItemsSource = Enum.GetValues<BugseeLogLevel>().Where(l => l != BugseeLogLevel.Invalid).Select(l => l.ToString()).ToList();
        LogLevelPanel.IsVisible = session.Platform == PlaygroundPlatform.Android;
        ScanButton.IsVisible = scanner.IsAvailable;
        Intro.Text = $"This is the {AppPlatform.Name} app. iOS and Android are separate Bugsee apps, so paste or scan the token of the {AppPlatform.Name} one.";
        Load();
    }

    /// <summary>Called after a successful launch (shows the tabs, or closes the modal).</summary>
    public Func<Task>? Launched { get; set; }

    /// <summary>A message to show on top (for example why auto-launch failed).</summary>
    public string? StartupError { get; set; }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        ErrorBanner.Text = StartupError;
        if (!string.IsNullOrEmpty(StartupError))
        {
            _ = ShowErrorAsync(StartupError);
        }
        StorageBanner.Text = _session.StorageWarning;
        CancelButton.IsVisible = Application.Current?.MainPage is AppShell; // shown as a modal over the tabs: allow closing without launching
        Refresh();
    }

    private void Load()
    {
        _loading = true;
        _vm = new SetupViewModel(_session.Platform, _session.Config, _session.BuildConfig);
        TokenEntry.Text = _vm.Token;
        EndpointEntry.Text = _vm.Endpoint;
        VideoRow.IsToggled = _vm.Common.Video;
        NetworkRow.IsToggled = _vm.Common.Network;
        LogsRow.IsToggled = _vm.Common.Logs;
        BreadcrumbsRow.IsToggled = _vm.Common.Breadcrumbs;
        CrashRow.IsToggled = _vm.Common.Crash;
        HangRow.IsToggled = _vm.Common.Hang;
        WifiRow.IsToggled = _vm.Common.WifiOnly;
        LogLevelPicker.SelectedItem = _vm.Common.LogLevel.ToString();
        DurationEntry.Text = _vm.Common.DurationSeconds?.ToString(CultureInfo.InvariantCulture);
        MaxDataEntry.Text = _vm.Common.MaxDataSizeMb?.ToString(CultureInfo.InvariantCulture);
        RebuildAdvanced();
        _loading = false;
        Refresh();
    }

    private void OnTokenChanged(object? sender, TextChangedEventArgs e)
    {
        if (_loading)
        {
            return;
        }
        _vm.Token = e.NewTextValue ?? string.Empty;
        Refresh();
    }

    private void OnEndpointChanged(object? sender, TextChangedEventArgs e)
    {
        if (_loading)
        {
            return;
        }
        _vm.Endpoint = e.NewTextValue ?? string.Empty;
        Refresh();
    }

    private void OnOptionToggled(object? sender, ToggledEventArgs e)
    {
        if (_loading)
        {
            return;
        }
        _vm.Common.Video = VideoRow.IsToggled;
        _vm.Common.Network = NetworkRow.IsToggled;
        _vm.Common.Logs = LogsRow.IsToggled;
        _vm.Common.Breadcrumbs = BreadcrumbsRow.IsToggled;
        _vm.Common.Crash = CrashRow.IsToggled;
        _vm.Common.Hang = HangRow.IsToggled;
        _vm.Common.WifiOnly = WifiRow.IsToggled;
    }

    private void OnLogLevelChanged(object? sender, EventArgs e)
    {
        if (!_loading && Enum.TryParse<BugseeLogLevel>(LogLevelPicker.SelectedItem as string, out var level))
        {
            _vm.Common.LogLevel = level;
        }
    }

    private void OnNumberChanged(object? sender, TextChangedEventArgs e)
    {
        if (_loading)
        {
            return;
        }
        var duration = ParseNumber(DurationEntry.Text, out var d);
        var maxData = ParseNumber(MaxDataEntry.Text, out var m);
        _numbersValid = duration && maxData;
        if (duration)
        {
            _vm.Common.DurationSeconds = d;
        }
        if (maxData)
        {
            _vm.Common.MaxDataSizeMb = m;
        }
        NumberMessage.Text = _numbersValid ? null : "Enter a whole number greater than zero, or leave the field empty.";
        Refresh();
    }

    private static bool ParseNumber(string? text, out int? value)
    {
        value = null;
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }
        if (int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0)
        {
            value = n;
            return true;
        }
        return false;
    }

    private async void OnScan(object? sender, EventArgs e)
    {
        var result = await _scanner.ScanAsync();
        if (result.Payload != null)
        {
            ApplyPayload(result.Payload);
        }
        else if (result.Reason != null)
        {
            ScanMessage.Text = result.Reason;
        }
    }

    private async void OnPaste(object? sender, EventArgs e)
    {
        string? text = null;
        try
        {
            text = await Clipboard.Default.GetTextAsync();
        }
        catch (Exception)
        {
            // clipboard unavailable: the field can still be typed into
        }
        if (string.IsNullOrWhiteSpace(text))
        {
            ScanMessage.Text = "The clipboard is empty.";
            return;
        }
        // The dashboard shows both the bare token and the BGSAPT: payload; accept either.
        if (text.Trim().StartsWith("BGSAPT:", StringComparison.Ordinal))
        {
            ApplyPayload(text);
        }
        else
        {
            TokenEntry.Text = text.Trim();
            ScanMessage.Text = null;
        }
    }

    private void ApplyPayload(string payload)
    {
        if (_vm.ApplyScan(payload))
        {
            _loading = true;
            TokenEntry.Text = _vm.Token;
            _loading = false;
        }
        ScanMessage.Text = _vm.ScanMessage;
        Refresh();
    }

    private void OnAddAdvanced(object? sender, EventArgs e)
    {
        _vm.AddAdvanced();
        RebuildAdvanced();
        Refresh();
    }

    private void RebuildAdvanced()
    {
        AdvancedRows.Children.Clear();
        foreach (var entry in _vm.Advanced)
        {
            var key = new Entry { Text = entry.Key, Placeholder = "key", IsSpellCheckEnabled = false, IsTextPredictionEnabled = false, Keyboard = Keyboard.Plain };
            var value = new Entry { Text = entry.Value, Placeholder = "value", IsSpellCheckEnabled = false, IsTextPredictionEnabled = false, Keyboard = Keyboard.Plain };
            var remove = new Button { Text = "Remove", FontSize = 12 };
            var error = Theme.Text(size: 12);
            error.SetAppThemeColor(Label.TextColorProperty, Theme.DangerLight, Theme.DangerDark);
            error.AutomationId = "setup.advanced.error";
            key.TextChanged += (_, args) => { entry.Key = args.NewTextValue ?? string.Empty; Refresh(); error.Text = entry.Error; };
            value.TextChanged += (_, args) => { entry.Value = args.NewTextValue ?? string.Empty; Refresh(); error.Text = entry.Error; };
            remove.Clicked += (_, _) => { _vm.RemoveAdvanced(entry); RebuildAdvanced(); Refresh(); };
            AdvancedRows.Children.Add(new VerticalStackLayout { Spacing = 4, Children = { key, value, error, remove } });
        }
    }

    private void Refresh()
    {
        var empty = _vm.TokenState == TokenState.Empty;
        TokenMessage.Text = empty ? null : _vm.TokenMessage;
        EndpointMessage.Text = _vm.EndpointMessage;
        MismatchBanner.Text = _vm.MismatchWarning;
        LaunchButton.IsEnabled = _vm.CanLaunch && _numbersValid;
    }

    private async void OnLaunch(object? sender, EventArgs e)
    {
        if (!_vm.CanLaunch || !_numbersValid)
        {
            return;
        }
        LaunchButton.IsEnabled = false;
        LaunchButton.Text = "Launching...";
        ErrorBanner.Text = null;
        try
        {
            var config = _vm.ToConfig(_session.Config);
            var outcome = await _session.LaunchAsync(config);
            StorageBanner.Text = _session.StorageWarning;
            if (outcome.Success)
            {
                if (Launched != null)
                {
                    await Launched();
                }
            }
            else
            {
                await ShowErrorAsync(outcome.Message);
            }
        }
        catch (Exception ex)
        {
            await ShowErrorAsync($"{ex.GetType().Name}: {ex.Message}");
        }
        finally
        {
            LaunchButton.Text = "Launch Bugsee";
            Refresh();
        }
    }

    private async Task ShowErrorAsync(string message)
    {
        ErrorBanner.Text = message;
        try { await Scroller.ScrollToAsync(ErrorBanner, ScrollToPosition.MakeVisible, true); }
        catch (Exception) { /* the banner is already set; scrolling is a nicety */ }
    }

    private async void OnCancel(object? sender, EventArgs e)
    {
        if (Launched != null)
        {
            await Launched();
        }
    }
}
