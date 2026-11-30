using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Privacy;

namespace BugseePlugin.Internal.Facade.ViewHierarchy
{
    /// <summary>
    /// The <see cref="ISecureRegions"/> seam over the secure-region registry snapshots of every display. The registry and the probe
    /// use the same unit (pixels on Android, points on iOS), so rectangles are copied as they are. A display whose snapshot cannot be
    /// read makes the whole call throw: the walk then fails closed (it never serves a tree without the rectangles it could not read).
    /// </summary>
    internal sealed class RegistrySecureRegions : ISecureRegions
    {
        private readonly Func<IReadOnlyList<int>> _displays;
        private readonly Func<int, SecureSnapshot> _snapshot;

        public RegistrySecureRegions(Func<IReadOnlyList<int>> displays, Func<int, SecureSnapshot> snapshot)
        {
            _displays = displays ?? throw new ArgumentNullException(nameof(displays));
            _snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
        }

        public IReadOnlyList<ScreenRect> Snapshot()
        {
            var result = new List<ScreenRect>();
            foreach (var display in _displays())
            {
                foreach (var r in _snapshot(display).Rectangles)
                {
                    result.Add(new ScreenRect(r.Left, r.Top, r.Right, r.Bottom));
                }
            }
            return result;
        }
    }
}
