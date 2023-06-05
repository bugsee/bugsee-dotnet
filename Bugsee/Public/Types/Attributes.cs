using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;


namespace BugseePlugin
{
    /// <summary>
    /// Allows to set Bugsee application token for assembly. This is required
    /// to enalbe automatic symbol uploading during project/solution build.
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly)]
    public sealed class BugseeAppTokenAttribute : Attribute
    {
        /// <summary>
        /// Application token.
        /// </summary>
        /// <value>Application token.</value>
        public string AppToken { get; private set; }

        /// <summary>
        /// Initializes a new instance of the <see cref="T:BugseePlugin.BugseeAppTokenAttribute"/> class.
        /// </summary>
        public BugseeAppTokenAttribute() : this("") { }

        /// <summary>
        /// Initializes a new instance of the <see cref="T:BugseePlugin.BugseeAppTokenAttribute"/> class.
        /// </summary>
        /// <param name="appToken">Application token</param>
        public BugseeAppTokenAttribute(string appToken) => AppToken = appToken;
    }

    /// <summary>
    /// Bugsee symbols handling options.
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly)]
    public sealed class BugseeSymbolsHandlingOptions : Attribute
    {
        /// <summary>
        /// Gets the options.
        /// </summary>
        /// <value>The options.</value>
        public string[] Options { get; private set; }

        /// <summary>
        /// Initializes a new instance of the <see cref="T:BugseePlugin.BugseeSymbolsHandlingOptions"/> class.
        /// </summary>
        public BugseeSymbolsHandlingOptions() : this("") { }

        /// <summary>
        /// Initializes a new instance of the <see cref="T:BugseePlugin.BugseeSymbolsHandlingOptions"/> class.
        /// </summary>
        /// <param name="options">Options strings</param>
        public BugseeSymbolsHandlingOptions(params string[] options) => Options = options;
    }
}
