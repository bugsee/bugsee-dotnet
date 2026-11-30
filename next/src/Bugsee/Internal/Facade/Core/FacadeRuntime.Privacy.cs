using System.Threading;
using System;
using BugseePlugin.Internal.Facade.Privacy;

namespace BugseePlugin.Internal.Facade.Core
{
    // P3 privacy area (blackout, manual secure rectangles, native secure views).
    // PHASE (b): Platforms/<P>/Facade/Privacy/FacadeRuntime.Privacy.<P>.cs will implement CreatePrivacyNative once the
    // bindings land; until then every build, including Android and iOS, runs on NeutralPrivacy.
    internal sealed partial class FacadeRuntime
    {
        private INativePrivacy? _privacy;
        private int _privacyFactoryCalls;

        /// <summary>How many times the native seam factory ran (test hook: must never exceed 1).</summary>
        internal int PrivacyFactoryCalls => Volatile.Read(ref _privacyFactoryCalls);
        private ManualSecureRegions? _manualRegions;
        private readonly object _privacyGate = new object();

        public INativePrivacy Privacy => LazyInitializer.EnsureInitialized(ref _privacy, CreateOrNeutralPrivacy)!;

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
