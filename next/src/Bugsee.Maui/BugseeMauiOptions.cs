using System.Collections.Generic;
using Microsoft.Maui.Controls;

namespace BugseePlugin.Maui
{
    /// <summary>
    /// What the Bugsee MAUI integration does besides launching the SDK: the managed view tree of the MAUI element tree that
    /// accompanies the native one in a report. 
    /// </summary>
    public sealed class BugseeMauiOptions
    {
        /// <summary>Creates the options with their defaults (everything on).</summary>
        public BugseeMauiOptions()
        {
        }

        /// <summary>Whether a report carries the MAUI element tree next to the native view hierarchy. Default true.</summary>
        public bool CaptureManagedViewTree { get; set; } = true;

        /// <summary>Whether the tree carries developer-assigned <c>AutomationId</c>s (never any text). Default true.</summary>
        public bool IncludeAutomationIds { get; set; } = true;

        /// <summary>Extra top-level elements to report after the application's windows (for example a page shown outside any window). Null entries are ignored.</summary>
        public IList<Element> ExtraRoots { get; } = new List<Element>();
    }
}
