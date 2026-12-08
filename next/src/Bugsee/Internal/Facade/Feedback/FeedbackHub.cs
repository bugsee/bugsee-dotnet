using System;
using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Core;

namespace BugseePlugin.Internal.Facade.Feedback
{
    /// <summary>
    /// Keeps what the app set (greeting, handler) and the registered feedback extension, and joins them in any order: a value set
    /// before the package registers is applied when it does. One hub per facade runtime. It is the ONLY listener the native
    /// extension ever gets (the native slot is single), so the app's handler and the package's sent-message event share it.
    /// No lock is held while the extension or an app callback runs.
    /// </summary>
    internal sealed class FeedbackHub : IFeedbackListener
    {
        private readonly object _gate = new object();
        private IFeedbackExtension? _extension;
        private string? _greeting;
        private bool _greetingSet;
        private Action<string[]>? _handler;
        private Func<bool>? _retryRegistration;

        /// <summary>
        /// Set by the registrar when the native extension was not there yet (Android: the SDK creates it at launch). The hub calls it when the
        /// app uses feedback while no extension is registered, so a Register before launch is not lost. Never throws.
        /// </summary>
        internal void SetRetryRegistration(Func<bool>? retry)
        {
            lock (_gate)
            {
                _retryRegistration = retry;
            }
        }

        private void RetryRegistrationIfMissing()
        {
            Func<bool>? retry;
            lock (_gate)
            {
                retry = _extension == null ? _retryRegistration : null;
            }
            if (retry != null)
            {
                Guard.Run(() => retry(), false, "Feedback registration");
            }
        }

        public IFeedbackExtension? Extension
        {
            get
            {
                lock (_gate)
                {
                    return _extension;
                }
            }
        }

        /// <summary>Raised for every message the user sent; subscribers are contained.</summary>
        public event Action<string>? MessageSent;

        /// <summary>The package calls this when it can reach the native extension. Null unregisters. Never throws.</summary>
        public void Register(IFeedbackExtension? extension)
        {
            IFeedbackExtension? previous;
            string? greeting;
            bool greetingSet;
            lock (_gate)
            {
                previous = _extension;
                _extension = extension;
                greeting = _greeting;
                greetingSet = _greetingSet;
            }

            if (previous != null && !ReferenceEquals(previous, extension))
            {
                Guard.Run(() => previous.SetListener(null), "Feedback extension");
            }
            if (extension != null)
            {
                if (greetingSet)
                {
                    Guard.Run(() => extension.SetGreeting(greeting), "Feedback extension");
                }
                Guard.Run(() => extension.SetListener(this), "Feedback extension");
            }
        }

        /// <summary>Presents the chat. False when no extension is registered.</summary>
        public bool Show()
        {
            RetryRegistrationIfMissing();
            var extension = Extension;
            if (extension == null)
            {
                return false;
            }
            Guard.Run(() => extension.Show(), "Feedback extension");
            return true;
        }

        public void SetGreeting(string? greeting)
        {
            IFeedbackExtension? extension;
            lock (_gate)
            {
                _greeting = greeting;
                _greetingSet = true;
                extension = _extension;
            }
            if (extension != null)
            {
                Guard.Run(() => extension.SetGreeting(greeting), "Feedback extension");
            }
            else
            {
                RetryRegistrationIfMissing(); // applies the greeting just stored, when the extension has appeared since
            }
        }

        public void SetHandler(Action<string[]>? handler)
        {
            lock (_gate)
            {
                _handler = handler;
            }
            RetryRegistrationIfMissing();
        }

        public void OnMessagesReceived(IReadOnlyList<string?>? messages)
        {
            if (messages == null)
            {
                return;
            }
            Action<string[]>? handler;
            lock (_gate)
            {
                handler = _handler;
            }
            if (handler == null)
            {
                return;
            }

            var copy = new List<string>(messages.Count);
            foreach (var m in messages)
            {
                if (m != null)
                {
                    copy.Add(m);
                }
            }
            if (copy.Count == 0)
            {
                return;
            }
            var array = copy.ToArray();
            Guard.Callback(() =>
            {
                handler(array);
                return true;
            }, false, "SetNewFeedbackMessagesHandler");
        }

        public void OnMessageSent(string? message)
        {
            if (message == null)
            {
                return;
            }
            var subscribers = MessageSent;
            if (subscribers == null)
            {
                return;
            }
            foreach (var subscriber in subscribers.GetInvocationList())
            {
                var one = (Action<string>)subscriber;
                Guard.Callback(() =>
                {
                    one(message);
                    return true;
                }, false, "feedback message sent");
            }
        }
    }
}
