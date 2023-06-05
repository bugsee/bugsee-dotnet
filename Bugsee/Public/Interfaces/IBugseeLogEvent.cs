using System;
using System.Collections.Generic;


namespace BugseePlugin
{
    /// <summary>
    /// Bugsee log event.
    /// </summary>
    public interface IBugseeLogEvent
    {
        /// <summary>
        /// Gets or sets the text.
        /// </summary>
        /// <value>The text.</value>
        string Message { get; set; }

        /// <summary>
        /// Gets or sets the level.
        /// </summary>
        /// <value>The level.</value>
        BugseeLogLevel Level { get; set; }
    }
}
