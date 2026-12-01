using System.Threading;

namespace BugseePlugin.Internal.Facade.ViewHierarchy
{
    /// <summary>Holds the app's provider and wires the managed source into the platform (one hub per facade runtime).</summary>
    internal sealed class ViewHierarchyHub
    {
        private readonly INativeViewHierarchy _native;
        private readonly IWalkClock? _clock;
        private readonly ViewTreeLimits? _limits;
        private IBugseeViewHierarchyProvider? _provider;
        private ManagedTreeSource? _source;

        public ViewHierarchyHub(INativeViewHierarchy native, IWalkClock? clock = null, ViewTreeLimits? limits = null)
        {
            _native = native;
            _clock = clock;
            _limits = limits;
        }

        public IBugseeViewHierarchyProvider? Provider => Volatile.Read(ref _provider);

        /// <summary>Stores the provider and, when <paramref name="wire"/>, registers the managed source with the platform (null removes it).</summary>
        public void SetProvider(IBugseeViewHierarchyProvider? provider, bool wire = true)
        {
            Volatile.Write(ref _provider, provider);
            if (!wire)
            {
                return;
            }
            if (provider == null)
            {
                _native.SetManagedSource(null);
                return;
            }
            // One source for the life of the hub: it reads whichever provider is current, so replacing the provider needs no re-wiring.
            var source = _source ??= new ManagedTreeSource(() => Provider, _native.Host, _native.Probe, _native.SecureRegions, _clock, _limits);
            _native.SetManagedSource(source);
        }

        public bool CaptureNow() => _native.CaptureNow();
    }
}
