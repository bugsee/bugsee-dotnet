using System;
using Microsoft.Extensions.Logging;

namespace BugseePlugin.Extensions.Logging
{
    /// <summary>
    /// An <see cref="ILoggerProvider"/> that records everything logged through <c>ILogger</c> as Bugsee log lines (source "custom"),
    /// stamped when the line is produced and passed through the app's Bugsee log filter.
    /// </summary>
    /// <remarks>
    /// The category becomes the tag, the level maps by name (Trace to verbose, Critical to error), and an exception is appended
    /// as its type. Scopes are not captured. If a console logger is also active and <see cref="Bugsee.CaptureConsole"/> is on, a line
    /// reaches Bugsee once from here and once from the console; use one of the two. Without a native SDK: the lines are dropped.
    /// Never throws.
    /// </remarks>
    public sealed class BugseeLoggerProvider : ILoggerProvider
    {
        /// <summary>Creates a provider with default options.</summary>
        public BugseeLoggerProvider()
            : this(null)
        {
        }

        /// <summary>Creates a provider.</summary>
        /// <param name="options">The options; null uses the defaults.</param>
        public BugseeLoggerProvider(BugseeLoggerOptions? options)
            : this(options, null)
        {
        }

        internal BugseeLoggerProvider(BugseeLoggerOptions? options, IBugsee? target)
        {
        }

        /// <inheritdoc />
        public ILogger CreateLogger(string categoryName) => throw new NotImplementedException();

        /// <inheritdoc />
        public void Dispose()
        {
        }
    }
}
