using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Privacy;

namespace BugseePlugin.Internal.Facade.Privacy
{
    /// <summary>
    /// The manual secure rectangles (plan K2, open question 4). They are one owner ("manual") on one lane ("manual") of the
    /// seam's <see cref="SecureRegionRegistry"/>, which the SDK pulls from through the wrapper; the public native
    /// <c>addSecureRectangle</c> is never used. The unit is the managed density-independent unit (dp on Android, points on
    /// iOS) relative to the window origin on display 0; <see cref="SecureRectConverter"/> converts per platform, so a
    /// density change needs no re-adding. The set has set semantics (an equal rectangle is kept once) and keeps insertion
    /// order. If another party supersedes the "manual" lane the whole set is written again on the next change.
    /// No lock is held across the native publish call (workbook 5.4.1).
    /// </summary>
    internal sealed class ManualSecureRegions
    {
        private const string Owner = "manual";
        private const string Surface = "manual";
        private const int Display = 0;

        private readonly INativePrivacy _native;
        private readonly SecureRegionRegistry _registry;
        private readonly object _gate = new object();
        private readonly List<Rect> _rects = new List<Rect>();
        private LaneToken? _token;

        public ManualSecureRegions(INativePrivacy native)
        {
            _native = native;
            _registry = native.Registry;
        }

        public bool Add(IBugseeSecureRect? rect)
        {
            if (!TryRead(rect, "AddSecureRect", out var value))
            {
                return false;
            }
            if (value.Width <= 0 || value.Height <= 0)
            {
                return Guard.InvalidArgument("rect", "AddSecureRect");
            }

            lock (_gate)
            {
                if (_rects.Contains(value))
                {
                    return false;
                }
                _rects.Add(value);
                WriteLocked();
            }
            _native.PublishSecureRectangles();
            return true;
        }

        public bool Remove(IBugseeSecureRect? rect)
        {
            if (!TryRead(rect, "RemoveSecureRect", out var value))
            {
                return false;
            }

            lock (_gate)
            {
                if (!_rects.Remove(value))
                {
                    return false;
                }
                WriteLocked();
            }
            _native.PublishSecureRectangles();
            return true;
        }

        public IBugseeSecureRect[] GetAll()
        {
            lock (_gate)
            {
                var all = new IBugseeSecureRect[_rects.Count];
                for (var i = 0; i < all.Length; i++)
                {
                    all[i] = new BugseeSecureRect(_rects[i].X, _rects[i].Y, _rects[i].Width, _rects[i].Height);
                }
                return all;
            }
        }

        public bool RemoveAll()
        {
            lock (_gate)
            {
                if (_rects.Count == 0)
                {
                    return false;
                }
                _rects.Clear();
                WriteLocked();
            }
            _native.PublishSecureRectangles();
            return true;
        }

        private static bool TryRead(IBugseeSecureRect? rect, string member, out Rect value)
        {
            value = default;
            if (rect == null)
            {
                return Guard.InvalidArgument("rect", member);
            }

            // the rectangle is app code (it may be any implementation of the interface): read it fail-closed
            var read = Guard.Callback(() => (Ok: true, Value: new Rect(rect.X, rect.Y, rect.Width, rect.Height)), (Ok: false, Value: default(Rect)), member);
            value = read.Value;
            return read.Ok;
        }

        /// <summary>Writes the whole set to the registry; claims (or re-claims) the lane when the token is missing or stale.</summary>
        private void WriteLocked()
        {
            var list = new List<SecureRect>(_rects.Count);
            foreach (var r in _rects)
            {
                list.Add(new SecureRect(r.X, r.Y, (double)r.X + r.Width, (double)r.Y + r.Height));
            }

            if (_token != null && _registry.Update(_token, Owner, Display, list))
            {
                return;
            }
            _token = _registry.ClaimLane(Surface);
            _registry.SetOrigin(_token, 0, 0);
            _registry.Update(_token, Owner, Display, list);
        }

        private readonly record struct Rect(int X, int Y, int Width, int Height);
    }
}
