using System;
using System.Threading;

namespace BugseePlugin.Internal.Identity
{
    /// <summary>
    /// Holds the current identity. <see cref="Replace"/> swaps it atomically; the platform adapter
    /// then registers a NEW wrapper object with the SDK (reference identity decides, 5.1.3) from one
    /// thread (5.1.2). Reads are lock-free because the native getters are called from SDK threads.
    /// </summary>
    internal sealed class IdentityHolder
    {
        private WrapperIdentity _current;

        public IdentityHolder(WrapperIdentity initial)
        {
            _current = initial ?? throw new ArgumentNullException(nameof(initial));
        }

        public WrapperIdentity Current => Volatile.Read(ref _current);

        /// <summary>Replaces the identity; returns the one that was replaced.</summary>
        public WrapperIdentity Replace(WrapperIdentity next)
        {
            if (next == null) throw new ArgumentNullException(nameof(next));
            return Interlocked.Exchange(ref _current, next);
        }
    }
}
