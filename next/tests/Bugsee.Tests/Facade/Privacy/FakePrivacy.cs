using System;
using System.Collections.Generic;
using System.Threading;
using BugseePlugin.Internal.Facade.Privacy;
using BugseePlugin.Internal.Privacy;
using BugseePlugin.Tests.Privacy;

namespace BugseePlugin.Tests.Facade.Privacy;

/// <summary>
/// Recording fake of the privacy seam with a REAL secure-region registry (so a test sees the converted native rectangles
/// the SDK would pull), a blackout flag and recorded native-view calls. It can throw.
/// </summary>
internal sealed class FakePrivacy : INativePrivacy
{
    public const string Secret = "NATIVE-SECRET-VALUE-123";

    private readonly SecureRegionRegistry _registry;

    public FakePrivacy(NativeUnit unit = NativeUnit.Points, double density = 1.0, double width = 10000, double height = 10000)
    {
        Metrics = new FakeDisplayMetrics(width, height, density);
        _registry = new SecureRegionRegistry(unit, Metrics);
    }

    public FakeDisplayMetrics Metrics { get; }

    public bool Throws { get; set; }

    private int _publishes;
    private readonly object _callsGate = new();

    /// <summary>Thread-safe: concurrency tests call the seam from many threads.</summary>
    public int Publishes => Volatile.Read(ref _publishes);

    public bool Blackout { get; set; }

    public bool Answer { get; set; } = true;

    public List<string> Calls { get; } = new();

    public List<object> Views { get; } = new();

    public SecureRegionRegistry Registry
    {
        get
        {
            Record("Registry");
            Enter();
            return _registry;
        }
    }

    /// <summary>The rectangles the SDK would currently pull for display 0, in native units.</summary>
    public IReadOnlyList<IntRect> Served => _registry.GetSnapshot(0).Rectangles;

    private void Record(string call)
    {
        lock (_callsGate)
        {
            Calls.Add(call);
        }
    }

    private void Enter()
    {
        if (Throws)
        {
            throw new InvalidOperationException(Secret);
        }
    }

    public void PublishSecureRectangles()
    {
        Record(nameof(PublishSecureRectangles));
        Enter();
        Interlocked.Increment(ref _publishes);
    }

    public void StartBlackout()
    {
        Record(nameof(StartBlackout));
        Enter();
        Blackout = true;
    }

    public void EndBlackout()
    {
        Record(nameof(EndBlackout));
        Enter();
        Blackout = false;
    }

    public bool IsBlackout
    {
        get
        {
            Record(nameof(IsBlackout));
            Enter();
            return Blackout;
        }
    }

    public bool AddSecureView(object view)
    {
        Record(nameof(AddSecureView));
        Enter();
        Views.Add(view);
        return Answer;
    }

    public bool RemoveSecureView(object view)
    {
        Record(nameof(RemoveSecureView));
        Enter();
        return Answer && Views.Remove(view);
    }

    public bool AddSecureWebView(object webView)
    {
        Record(nameof(AddSecureWebView));
        Enter();
        Views.Add(webView);
        return Answer;
    }

    public bool AddSecureActivity(Type activityType)
    {
        Record(nameof(AddSecureActivity));
        Enter();
        Views.Add(activityType);
        return Answer;
    }
}
