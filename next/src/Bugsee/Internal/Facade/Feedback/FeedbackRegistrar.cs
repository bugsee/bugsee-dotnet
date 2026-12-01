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
            _whenLaunched = whenLaunched;
        }

        private readonly Action<Action>? _whenLaunched;
        private bool _retryArmed;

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
                        ArmRetry();
                        return false;
                    }
                    _hub.Register(new FeedbackNativeAdapter(native));
                    _registered = true;
                    _hub.SetRetryRegistration(null);
                    return true;
                }
                catch (Exception)
                {
                    return false; // nothing of the exception is kept; the next call retries
                }
            }
        }

        /// <summary>
        /// The add-on is not reachable yet (Android creates the extension when the SDK launches). Until it registers, the hub retries when the
        /// app uses feedback, and once more when the SDK reports Launched.
        /// </summary>
        private void ArmRetry()
        {
            _hub.SetRetryRegistration(Register);
            if (_retryArmed || _whenLaunched == null)
            {
                return;
            }
            _retryArmed = true;
            try
            {
                _whenLaunched(() => Register());
            }
            catch (Exception)
            {
                _retryArmed = false;
            }
        }
    }
}
