using System;

namespace BugseePlugin.Internal.Facade.Feedback
{
    /// <summary>
    /// Registers the platform feedback extension with the hub exactly once. Idempotent and never throws: a factory that fails, or a native add-on that is not there,
    /// leaves the registrar unregistered so a later call can retry.
    /// </summary>
    internal sealed class FeedbackRegistrar
    {
        private readonly FeedbackHub _hub;
        private readonly Func<IFeedbackNative?> _create;

        public FeedbackRegistrar(FeedbackHub hub, Func<IFeedbackNative?> create, Action<Action>? whenLaunched = null)
        {
            _hub = hub ?? throw new ArgumentNullException(nameof(hub));
            _create = create ?? throw new ArgumentNullException(nameof(create));
        }

        private readonly object _gate = new object();
        private bool _registered;

        public bool IsRegistered
        {
            get
            {
                lock (_gate)
                {
                    return _registered;
                }
            }
        }

        public bool Register()
        {
            lock (_gate)
            {
                if (_registered)
                {
                    return true;
                }
                try
                {
                    var native = _create();
                    if (native == null || !native.IsAvailable())
                    {
                        return false;
                    }
                    _hub.Register(new FeedbackNativeAdapter(native));
                    _registered = true;
                    return true;
                }
                catch (Exception)
                {
                    return false; // nothing of the exception is kept; the next call retries
                }
            }
        }
    }
}
