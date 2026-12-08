using System.Threading;
using System;
using BugseePlugin.Internal.Facade.Privacy;

namespace BugseePlugin.Internal.Facade.Core
{
    // P3 privacy area (blackout, manual secure rectangles, native secure views).
    // Android and iOS implement CreatePrivacyNative in Platforms/<P>/Facade/Privacy/FacadeRuntime.Privacy.<P>.cs (phase (b)); every other
    // build (plain net8.0, tests) has no factory and runs on NeutralPrivacy. The seam is built exactly once, under a gate.
    internal sealed partial class FacadeRuntime
    {
        private INativePrivacy? _privacy;
        private int _privacyFactoryCalls;

        /// <summary>How many times the native seam factory ran (test hook: must never exceed 1).</summary>
        internal int PrivacyFactoryCalls => Volatile.Read(ref _privacyFactoryCalls);
        private ManualSecureRegions? _manualRegions;
        private readonly object _privacyGate = new object();

        public INativePrivacy Privacy
        {
            get
            {
                var seam = Volatile.Read(ref _privacy);
                if (seam != null) return seam;
                // Built exactly once: the native seam constructors subscribe to lifecycle, so a discarded racing instance would leak.
                lock (_privacyGate)
                {
                    return _privacy ??= CreateOrNeutralPrivacy();
                }
            }
        }

        /// <summary>The manual rectangles of this runtime (one "manual" owner in the seam's registry).</summary>
        public ManualSecureRegions ManualRegions
        {
            get
            {
                lock (_privacyGate)
                {
                    return _manualRegions ??= new ManualSecureRegions(Privacy);
                }
            }
        }

        private INativePrivacy CreateOrNeutralPrivacy()
        {
            Interlocked.Increment(ref _privacyFactoryCalls);
            INativePrivacy? native = null;
            CreatePrivacyNative(ref native);
            return native ?? new NeutralPrivacy();
        }

        partial void CreatePrivacyNative(ref INativePrivacy? native);

        internal FacadeRuntime UsePrivacy(INativePrivacy fake)
        {
            _privacy = fake;
            return this;
        }
    }
}
