using System.Collections.Generic;

namespace BugseePlugin
{
    /// <summary>
    /// A breadcrumb: one step of the trail that leads to a report. Create it, then pass it to
    /// <see cref="Bugsee.AddBreadcrumb"/>, which reads the properties once and copies <see cref="Data"/>; later changes
    /// to this object do not affect what was sent.
    /// </summary>
    public sealed class BugseeBreadcrumb
    {
        /// <summary>Creates an empty breadcrumb at <see cref="BreadcrumbLevel.Info"/>. <see cref="Text"/> is required before it is added.</summary>
        public BugseeBreadcrumb()
        {
        }

        /// <summary>Creates a breadcrumb.</summary>
        /// <param name="message">What happened.</param>
        /// <param name="category">A grouping such as "navigation" or "ui"; empty when <c>null</c>.</param>
        /// <param name="level">The level.</param>
        /// <param name="data">Optional structured data (see <see cref="Bugsee.Event"/> for the accepted value kinds).</param>
        public BugseeBreadcrumb(string message, string? category = null, BreadcrumbLevel level = BreadcrumbLevel.Info, IDictionary<string, object?>? data = null)
        {
            Text = message;
            Category = category;
            Level = level;
            Data = data;
        }

        /// <summary>A grouping such as "navigation" or "ui"; empty when <c>null</c>.</summary>
        public string? Category { get; set; }

        /// <summary>What happened. Required. (Named <c>Text</c>, not <c>Message</c>, so no code path can mistake it for an exception message.)</summary>
        public string? Text { get; set; }

        /// <summary>The level; the default is <see cref="BreadcrumbLevel.Info"/>.</summary>
        public BreadcrumbLevel Level { get; set; } = BreadcrumbLevel.Info;

        /// <summary>Optional structured data; copied and validated when the breadcrumb is added.</summary>
        public IDictionary<string, object?>? Data { get; set; }
    }
}
