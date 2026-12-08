using System;
using System.Collections.Generic;
using System.Linq;

namespace BugseePlugin.Internal.Privacy;

/// <summary>
/// One registry, keyed by owner id AND surface AND display (workbook 6.5.1, 6.8.1), that serves the per-display union
/// of every owner's rectangles (6.5.2). It lives outside the wrapper object (6.4.2): the wrapper is replaced when
/// identity is refined, the registry (and its lanes, versions and published state) is not.
///
/// Behaviour, by rule:
/// 6.2   a per-display version moves whenever the served rectangles change and does not move on a no-op write
///       (the version is derived by comparing the freshly computed served set with the previous one, so a density,
///       display-size or origin change moves it too, not only a rectangle write). Versions start at 1 and skip 0,
///       which the SDK reserves as "unknown" (iOS BGSSecureRectanglesVersionUnknown).
/// 6.4.1 a snapshot is immutable once published.
/// 6.5.2 <see cref="TryPublish"/> crosses the bridge for the first call for a display (even when the set is empty)
///       and afterwards only when the version moved since the last crossing that succeeded. The union is the set union across owners: exact
///       duplicates collapse and the order is canonical, so reordering writes is not a change.
/// 6.5.3 <see cref="RemoveOwner"/> removes only that owner's entries.
/// 6.8.4 a lane that holds rectangles but whose origin is unknown is served as ONE display-bounds rectangle until the
///       origin is set (fail closed); <see cref="ForgetOrigin"/> makes it unknown again. A lane with no rectangles
///       serves nothing: there is nothing to misplace.
/// 6.8.5 <see cref="ClaimLane"/> supersedes any earlier claim on the surface (dropping its rectangles and origin);
///       writes with a released or superseded <see cref="LaneToken"/>, or one issued by another registry, are ignored.
/// 6.8.8 every served rectangle is clamped to the display, right/bottom included.
/// If the display metrics cannot be read, ONE rectangle covering everything is served (fail closed, 6.6.3). The previous
/// snapshot is never reused: no registry write does not mean the display did not rotate, resize or change density.
/// IDisplayMetrics is called OUTSIDE the registry lock, so it may block or hop threads; a sample during which the
/// registry was written is retaken, then failed closed. Nothing is ever logged here.
///
/// Not public API; the facade will hide it.
/// </summary>
internal sealed class SecureRegionRegistry
{
    private readonly object _gate = new();
    private readonly object _publishGate = new(); // serialises crossings; never taken while holding _gate
    private readonly NativeUnit _unit;
    private readonly IDisplayMetrics _metrics;
    private readonly Dictionary<string, Lane> _lanes = new(StringComparer.Ordinal);
    private readonly Dictionary<int, DisplayState> _displays = new();
    private long _generation;
    private long _changes; // bumped by every state-changing call; a geometry sample is valid only if it did not move
    private const int MaxSampleAttempts = 3;

    public SecureRegionRegistry(NativeUnit unit, IDisplayMetrics metrics)
    {
        _unit = unit;
        _metrics = metrics ?? throw new ArgumentNullException(nameof(metrics));
    }

    public NativeUnit Unit => _unit;

    /// <summary>Claims a surface (a root, a modal, a dialog, a second window). Supersedes an earlier claim.</summary>
    public LaneToken ClaimLane(string surface)
    {
        if (string.IsNullOrEmpty(surface)) throw new ArgumentException("Surface id must not be empty.", nameof(surface));
        lock (_gate)
        {
            _changes++;
            var token = new LaneToken(surface, ++_generation);
            _lanes[surface] = new Lane(token);
            return token;
        }
    }

    /// <summary>Releases a claim and drops its rectangles. False (and a no-op) when the token is stale.</summary>
    public bool ReleaseLane(LaneToken token)
    {
        lock (_gate)
        {
            if (!IsCurrentLocked(token))
            {
                return false;
            }
            _changes++;
            _lanes.Remove(token.Surface);
            return true;
        }
    }

    public bool IsCurrent(LaneToken token)
    {
        lock (_gate)
        {
            return IsCurrentLocked(token);
        }
    }

    /// <summary>
    /// Sets the lane's origin in the NATIVE unit, applied at serve time (6.8.3). False when the token is stale or the
    /// origin is not finite (the origin then becomes UNKNOWN, so the lane is served as display bounds).
    /// </summary>
    public bool SetOrigin(LaneToken token, double x, double y)
    {
        lock (_gate)
        {
            if (!IsCurrentLocked(token))
            {
                return false;
            }
            _changes++;
            var lane = _lanes[token.Surface];
            if (double.IsNaN(x) || double.IsInfinity(x) || double.IsNaN(y) || double.IsInfinity(y))
            {
                // Fail closed: a non-finite origin is no origin; the lane serves display bounds until a finite one arrives.
                lane.OriginKnown = false;
                return false;
            }
            lane.OriginKnown = true;
            lane.OriginX = x;
            lane.OriginY = y;
            return true;
        }
    }

    /// <summary>The surface may have moved: serve it display-bounds until the origin is read again.</summary>
    public bool ForgetOrigin(LaneToken token)
    {
        lock (_gate)
        {
            if (!IsCurrentLocked(token))
            {
                return false;
            }
            _changes++;
            _lanes[token.Surface].OriginKnown = false;
            return true;
        }
    }

    /// <summary>
    /// Replaces this owner's rectangles for one display on one surface. An empty list removes the entry.
    /// False (ignored) when the token is stale.
    /// </summary>
    public bool Update(LaneToken token, string owner, int display, IReadOnlyList<SecureRect> rects)
    {
        if (string.IsNullOrEmpty(owner)) throw new ArgumentException("Owner id must not be empty.", nameof(owner));
        if (rects == null) throw new ArgumentNullException(nameof(rects));
        var copy = rects.ToArray();
        lock (_gate)
        {
            if (!IsCurrentLocked(token))
            {
                return false;
            }
            _changes++;
            var lane = _lanes[token.Surface];
            if (copy.Length == 0)
            {
                lane.Entries.Remove((owner, display));
            }
            else
            {
                lane.Entries[(owner, display)] = copy;
            }
            return true;
        }
    }

    /// <summary>Removes one owner's entry for one display on one surface.</summary>
    public bool Remove(LaneToken token, string owner, int display)
    {
        lock (_gate)
        {
            if (!IsCurrentLocked(token)) return false;
            _changes++;
            return _lanes[token.Surface].Entries.Remove((owner, display));
        }
    }

    /// <summary>An owner disposing (6.5.3): removes every entry of that owner only, on every surface and display.</summary>
    public int RemoveOwner(string owner)
    {
        var removed = 0;
        lock (_gate)
        {
            _changes++;
            foreach (var lane in _lanes.Values)
            {
                foreach (var key in lane.Entries.Keys.Where(k => k.Owner == owner).ToList())
                {
                    lane.Entries.Remove(key);
                    removed++;
                }
            }
        }
        return removed;
    }

    /// <summary>The current served set for a display; moves the version when it differs from the previous one.</summary>
    public SecureSnapshot GetSnapshot(int display) => Sample(display);

    /// <summary>
    /// Crosses the bridge for this display when needed (6.5.2): the first call for the display (even when empty) or a
    /// version change since the last SUCCESSFUL crossing. <paramref name="cross"/> hands the snapshot to the native SDK.
    /// The version is recorded as published only after <paramref name="cross"/> returns; if it throws, nothing is
    /// recorded (an earlier record is cleared too, the native side may hold anything) and the exception propagates, so
    /// the next call crosses again. Crossings are serialised (take, cross, record under one publish lock, which is NOT
    /// the registry lock), so an older set can never land after a newer one. True when <paramref name="cross"/> ran.
    /// </summary>
    public bool TryPublish(int display, Action<SecureSnapshot> cross)
    {
        if (cross == null) throw new ArgumentNullException(nameof(cross));
        lock (_publishGate)
        {
            var snapshot = Sample(display);
            DisplayState state;
            lock (_gate)
            {
                state = _displays[display];
                if (state.Published && state.PublishedVersion == snapshot.Version)
                {
                    return false;
                }
                state.Published = false;
            }

            cross(snapshot);

            lock (_gate)
            {
                state.Published = true;
                state.PublishedVersion = snapshot.Version;
            }
            return true;
        }
    }

    private bool IsCurrentLocked(LaneToken token) =>
        // Identity, not (surface, generation): another registry issues equal-looking tokens.
        token != null && _lanes.TryGetValue(token.Surface, out var lane) && ReferenceEquals(lane.Token, token);

    private DisplayState StateLocked(int display)
    {
        if (!_displays.TryGetValue(display, out var state))
        {
            state = new DisplayState();
            _displays[display] = state;
        }
        return state;
    }

    /// <summary>
    /// Reads the geometry OUTSIDE the gate (the platform callback may block or hop threads) and refreshes under it. The
    /// served set must come from one geometry sample and one registry state: a write during the read (an origin the
    /// platform measured after a density or layout change, a rectangle, a lane) may belong to a newer geometry than the
    /// sample, so the sample is retaken; if writes keep racing the read, the display is served fail closed.
    /// </summary>
    private SecureSnapshot Sample(int display)
    {
        for (var attempt = 1; ; attempt++)
        {
            var (seq, changes) = BeginRead(display);
            var geometry = ReadGeometry(display);
            lock (_gate)
            {
                if (changes == _changes)
                {
                    return RefreshLocked(display, seq, geometry);
                }
                if (attempt >= MaxSampleAttempts)
                {
                    return RefreshLocked(display, seq, null);
                }
            }
        }
    }

    /// <summary>Stamps a geometry read, taken BEFORE the (unlocked) read so a slow read is recognisably older.</summary>
    private (long Seq, long Changes) BeginRead(int display)
    {
        lock (_gate)
        {
            return (++StateLocked(display).ReadSeq, _changes);
        }
    }

    private SecureSnapshot RefreshLocked(int display, long seq, DisplayGeometry? geometry)
    {
        var state = StateLocked(display);
        if (seq < state.AppliedSeq)
        {
            // A newer read was already applied (rotation race): this result is stale, reuse what the newer one saw.
            geometry = state.LastGeometry;
        }
        else
        {
            state.AppliedSeq = seq;
            state.LastGeometry = geometry;
        }

        var served = ComputeLocked(display, geometry);
        if (state.Snapshot != null && state.Snapshot.RawRects.AsSpan().SequenceEqual(served))
        {
            return state.Snapshot;
        }

        state.Version = state.Snapshot == null ? 1 : NextVersion(state.Version);
        state.Snapshot = new SecureSnapshot(display, state.Version, served);
        return state.Snapshot;
    }

    private DisplayGeometry? ReadGeometry(int display)
    {
        try
        {
            var geometry = _metrics.GetGeometry(display);
            return IsUsable(geometry) ? geometry : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private IntRect[] ComputeLocked(int display, DisplayGeometry? measured)
    {
        if (measured is not { } geometry)
        {
            // Fail closed (6.6.3): the geometry the last set was computed for may no longer hold.
            return new[] { new IntRect(0, 0, int.MaxValue, int.MaxValue) };
        }

        var all = new List<IntRect>();
        foreach (var lane in _lanes.Values)
        {
            var any = false;
            foreach (var entry in lane.Entries)
            {
                if (entry.Key.Display != display)
                {
                    continue;
                }
                any = true;
                if (!lane.OriginKnown)
                {
                    continue;
                }
                foreach (var rect in entry.Value)
                {
                    if (SecureRectConverter.TryConvert(rect, _unit, geometry, lane.OriginX, lane.OriginY, out var converted))
                    {
                        all.Add(converted);
                    }
                }
            }

            if (any && !lane.OriginKnown)
            {
                var w = (int)Math.Ceiling(geometry.Width);
                var h = (int)Math.Ceiling(geometry.Height);
                all.Add(new IntRect(0, 0, w, h));
            }
        }

        var distinct = all.Distinct().ToList();
        distinct.Sort();
        return distinct.ToArray();
    }

    private static bool IsUsable(DisplayGeometry g) =>
        IsPositiveFinite(g.Width) && IsPositiveFinite(g.Height) && IsPositiveFinite(g.Density)
        && g.Width < int.MaxValue && g.Height < int.MaxValue;

    private static bool IsPositiveFinite(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && v > 0;

    private static int NextVersion(int current) => current == int.MaxValue ? 1 : current + 1;

    private sealed class Lane
    {
        public Lane(LaneToken token) => Token = token;
        public LaneToken Token { get; }
        public bool OriginKnown;
        public double OriginX;
        public double OriginY;
        public Dictionary<(string Owner, int Display), SecureRect[]> Entries { get; } = new();
    }

    private sealed class DisplayState
    {
        public int Version;
        public long ReadSeq;
        public long AppliedSeq;
        public DisplayGeometry? LastGeometry;
        public SecureSnapshot? Snapshot;
        public bool Published;
        public int PublishedVersion;
    }
}
