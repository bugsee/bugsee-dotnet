using System;
using System.Collections.Generic;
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

    public int Publishes { get; private set; }

    public bool Blackout { get; set; }

    public bool Answer { get; set; } = true;

    public List<string> Calls { get; } = new();

    public List<object> Views { get; } = new();

    public SecureRegionRegistry Registry
    {
        get
        {
            Calls.Add("Registry");
            Enter();
            return _registry;
        }
    }

    /// <summary>The rectangles the SDK would currently pull for display 0, in native units.</summary>
    public IReadOnlyList<IntRect> Served => _registry.GetSnapshot(0).Rectangles;

    private void Enter()
    {
        if (Throws)
        {
            throw new InvalidOperationException(Secret);
        }
    }

    public void PublishSecureRectangles()
    {
        Calls.Add(nameof(PublishSecureRectangles));
        Enter();
        Publishes++;
    }

    public void StartBlackout()
    {
        Calls.Add(nameof(StartBlackout));
        Enter();
        Blackout = true;
    }

    public void EndBlackout()
    {
        Calls.Add(nameof(EndBlackout));
        Enter();
        Blackout = false;
    }

    public bool IsBlackout
    {
        get
        {
            Calls.Add(nameof(IsBlackout));
            Enter();
            return Blackout;
        }
    }

    public bool AddSecureView(object view)
    {
        Calls.Add(nameof(AddSecureView));
        Enter();
        Views.Add(view);
        return Answer;
    }

    public bool RemoveSecureView(object view)
    {
        Calls.Add(nameof(RemoveSecureView));
        Enter();
        return Answer && Views.Remove(view);
    }

    public bool AddSecureWebView(object webView)
    {
        Calls.Add(nameof(AddSecureWebView));
        Enter();
        Views.Add(webView);
        return Answer;
    }

    public bool AddSecureActivity(Type activityType)
    {
        Calls.Add(nameof(AddSecureActivity));
        Enter();
        Views.Add(activityType);
        return Answer;
    }
}
