using System;
using Microsoft.Extensions.Logging;

namespace BugseePlugin.Extensions.Logging
{
    /// <summary>One category's logger. Never throws into the app: whatever the formatter, the exception formatter or Bugsee does is contained.</summary>
    internal sealed class BugseeLogger : ILogger
    {
        private readonly BugseeLoggerProvider _owner;
        private readonly string? _category;
        private readonly BugseeLoggerOptions _options;
        private readonly IBugsee _target;

        public BugseeLogger(BugseeLoggerProvider owner, string? category, BugseeLoggerOptions options, IBugsee target)
        {
            _owner = owner;
            _category = category;
            _options = options;
            _target = target;
        }

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => NullScope.Instance;

        public bool IsEnabled(LogLevel logLevel)
            => !_owner.IsDisposed && logLevel != LogLevel.None && logLevel >= _options.MinLevel;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            try
            {
                if (!IsEnabled(logLevel) || formatter == null)
                {
                    return;
                }

                var text = formatter(state, exception);
                if (exception != null)
                {
                    text = (string.IsNullOrEmpty(text) ? string.Empty : text + Environment.NewLine) + Describe(exception);
                }
                if (string.IsNullOrEmpty(text))
                {
                    return;
                }

                _target.AddLogEntry(_options.UseCategoryAsTag ? _category : null, text, Map(logLevel));
            }
            catch (Exception)
            {
                // Logging must never become the app's problem; nothing about the failure is kept (it could carry a value).
            }
        }

        internal static BugseeLogLevel Map(LogLevel level)
        {
            switch (level)
            {
                case LogLevel.Trace: return BugseeLogLevel.Verbose;
                case LogLevel.Debug: return BugseeLogLevel.Debug;
                case LogLevel.Information: return BugseeLogLevel.Info;
                case LogLevel.Warning: return BugseeLogLevel.Warning;
                default: return BugseeLogLevel.Error;
            }
        }

        private string Describe(Exception exception)
        {
            var formatter = _options.ExceptionFormatter;
            if (formatter != null)
            {
                try
                {
                    var custom = formatter(exception);
                    if (!string.IsNullOrEmpty(custom))
                    {
                        return custom;
                    }
                }
                catch (Exception)
                {
                    // Fall back to the type: the formatter is the app's, its failure is not worth a line.
                }
            }
            return exception.GetType().FullName ?? exception.GetType().Name;
        }

        private sealed class NullScope : IDisposable
        {
            public static NullScope Instance { get; } = new NullScope();

            public void Dispose()
            {
            }
        }
    }
}
