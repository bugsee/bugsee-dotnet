using System;
using Microsoft.Extensions.Logging;

namespace BugseePlugin.Extensions.Logging
{
    /// <summary>Options of the Bugsee logger provider.</summary>
    public sealed class BugseeLoggerOptions
    {
        /// <summary>Creates options with the defaults.</summary>
        public BugseeLoggerOptions()
        {
        }

        /// <summary>Lines below this level are not recorded. Default <see cref="LogLevel.Trace"/> (everything the logging configuration lets through).</summary>
        public LogLevel MinLevel { get; set; } = LogLevel.Trace;

        /// <summary>Whether the logger category becomes the line's tag. Default true. Android keeps the tag, iOS drops it.</summary>
        public bool UseCategoryAsTag { get; set; } = true;

        /// <summary>
        /// Writes an exception into the line. The default appends the exception TYPE only, because an exception message routinely
        /// carries values (a path, a URL, a token); supply a formatter to include more, for example the message, once you have
        /// decided that is safe for your app. If the formatter throws, the type is used.
        /// </summary>
        public Func<Exception, string>? ExceptionFormatter { get; set; }
    }
}
