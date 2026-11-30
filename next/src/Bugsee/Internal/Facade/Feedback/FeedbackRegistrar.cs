using System;

namespace BugseePlugin.Internal.Facade.Feedback
{
    /// <summary>
    /// Registers the platform feedback extension with the hub exactly once. Idempotent and never throws: a factory that fails
    /// leaves the registrar unregistered so a later call can retry.
    /// </summary>
    internal sealed class FeedbackRegistrar
    {
        private readonly FeedbackHub _hub;
        private readonly Func<IFeedbackNative?> _create;

        public FeedbackRegistrar(FeedbackHub hub, Func<IFeedbackNative?> create)
        {
            _hub = hub ?? throw new ArgumentNullException(nameof(hub));
            _create = create ?? throw new ArgumentNullException(nameof(create));
        }

        public bool IsRegistered => throw new NotImplementedException();

        public bool Register() => throw new NotImplementedException();
    }
}
