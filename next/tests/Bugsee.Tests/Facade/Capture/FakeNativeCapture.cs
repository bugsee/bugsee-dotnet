using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Channel;
using BugseePlugin.Internal.Facade.Capture;
using BugseePlugin.Internal.Lifecycle;
using BugseePlugin.Tests.Channel;

namespace BugseePlugin.Tests.Facade.Capture;

/// <summary>
/// The fake of the capture seam: records the filters the facade installs, owns a real <see cref="ChannelHolder"/> over a
/// <see cref="FakeChannel"/> (the wrapper layer is the code under test, not a mock), and can throw.
/// </summary>
internal sealed class FakeNativeCapture : INativeCapture
{
    public FakeNativeCapture(bool launched = true, ChannelPlatformFacts? platform = null)
    {
        Holder = new ChannelHolder(scheduler: new InlineScheduler());
        Channel_ = new FakeChannel(platform);
        Holder.OnChannelAvailable(Channel_);
        if (launched) Holder.SetStatus(SdkStatus.Launched);
    }

    public ChannelHolder Holder { get; }

    public FakeChannel Channel_ { get; }

    public bool ThrowOnRead { get; set; }

    public bool ThrowOnSet { get; set; }

    /// <summary>Whether the SDK also records, natively, what an HttpClient call sends (Android: AndroidMessageHandler goes through URLConnection, measured).</summary>
    public bool NativeCapturesHttpClientTraffic { get; set; }

    /// <summary>Whether the SDK runs its log filter on a line the app wrote with Bugsee.Log (true: iOS unverified; false: Android, measured).</summary>
    public bool NativeFiltersExplicitLog { get; set; } = true;

    /// <summary>Whether the platform's own trace listener copies a Trace line to the process log, which the SDK captures as a second line (Android: true, measured; elsewhere false).</summary>
    public bool NativeEchoesTraceToProcessLog { get; set; }

    public int MaxBytes { get; set; } = 64;

    public NativeLogFilter? LogFilter { get; private set; }

    public ManagedFilter<NetworkEventRecord>? NetworkFilter { get; private set; }

    public ManagedFilter<BreadcrumbRecord>? BreadcrumbFilter { get; private set; }

    /// <summary>"log:set", "log:clear", "net:set", ... in call order.</summary>
    public List<string> Calls { get; } = new();

    public ChannelHolder? Channel
    {
        get
        {
            if (ThrowOnRead) throw new InvalidOperationException("native says SECRET-VALUE-123");
            return Holder;
        }
    }

    public int MaxNetworkBodyBytes => MaxBytes;

    /// <summary>Runs once, the first time a log filter is installed (a test's window between two steps of a caller).</summary>
    public Action? OnFirstSetLogFilter { get => _onFirstSetLogFilter; set => _onFirstSetLogFilter = value; }
    private Action? _onFirstSetLogFilter;

    public void SetLogFilter(NativeLogFilter? filter)
    {
        System.Threading.Interlocked.Exchange(ref _onFirstSetLogFilter, null)?.Invoke();
        if (ThrowOnSet) throw new InvalidOperationException("native says SECRET-VALUE-123");
        LogFilter = filter;
        Calls.Add(filter == null ? "log:clear" : "log:set");
    }

    public void SetNetworkEventFilter(ManagedFilter<NetworkEventRecord>? filter)
    {
        if (ThrowOnSet) throw new InvalidOperationException("native says SECRET-VALUE-123");
        NetworkFilter = filter;
        Calls.Add(filter == null ? "net:clear" : "net:set");
    }

    public void SetBreadcrumbFilter(ManagedFilter<BreadcrumbRecord>? filter)
    {
        if (ThrowOnSet) throw new InvalidOperationException("native says SECRET-VALUE-123");
        BreadcrumbFilter = filter;
        Calls.Add(filter == null ? "crumb:clear" : "crumb:set");
    }

    /// <summary>What the SDK does for one native log line: runs the installed filter and reports each decision.</summary>
    public List<LogEvent?> RunNativeLog(LogEvent line, bool isProtected = false, bool fromWrapper = false)
    {
        var decisions = new List<LogEvent?>();
        var filter = LogFilter ?? throw new InvalidOperationException("no log filter installed");
        filter(line, isProtected, fromWrapper, d => decisions.Add(d));
        return decisions;
    }
}
