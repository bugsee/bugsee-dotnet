using System;

namespace BugseePlugin
{
    /// <summary>
    /// A unit of work in a performance trace. Spans form a tree under a transaction. None of the members throws: a span that
    /// is finished, or that was released because its parent finished or the SDK session ended, silently ignores further
    /// changes. A span is also <see cref="IDisposable"/>: disposing it finishes it, so <c>using var span = Bugsee.StartSpan("db");</c> works.
    /// </summary>
    public interface IBugseeSpan : IDisposable
    {
        /// <summary>The operation name the span was started with, for example "db.query".</summary>
        string Operation { get; }

        /// <summary>The human-readable description, or <c>null</c>.</summary>
        string? Description { get; }

        /// <summary>The name set with <see cref="SetName"/> (or the transaction name), or <c>null</c>.</summary>
        string? Name { get; }

        /// <summary>
        /// <c>true</c> once <see cref="Finish"/> or <see cref="IDisposable.Dispose"/> ran, when the parent finished first (which
        /// releases its unfinished children), or when the SDK session that started the span ended. A span started on a build
        /// without a native SDK behaves the same way but records nothing.
        /// </summary>
        bool IsFinished { get; }

        /// <summary>Sets the name.</summary>
        /// <param name="name">The name; an empty one is ignored.</param>
        /// <returns>This span, for chaining.</returns>
        IBugseeSpan SetName(string name);

        /// <summary>Sets the description.</summary>
        /// <param name="description">The description, or <c>null</c> to clear it.</param>
        /// <returns>This span, for chaining.</returns>
        IBugseeSpan SetDescription(string? description);

        /// <summary>Sets an attribute: a string (up to 1024 UTF-16 units), a boolean or a finite number below 2^63 in magnitude.</summary>
        /// <param name="key">The attribute name; must not be empty.</param>
        /// <param name="value">The value.</param>
        /// <returns>This span, for chaining. An invalid key or value is ignored.</returns>
        IBugseeSpan SetAttribute(string key, object value);

        /// <summary>Sets the status the span will finish with unless <see cref="Finish"/> is given another.</summary>
        /// <param name="status">The status.</param>
        /// <returns>This span, for chaining.</returns>
        IBugseeSpan SetStatus(BugseeSpanStatus status);

        /// <summary>
        /// Starts a child span. The parent is explicit: the child does not become the active span (see <see cref="Bugsee.GetActiveSpan"/>).
        /// </summary>
        /// <param name="operation">The operation name; must not be empty.</param>
        /// <param name="description">Optional description.</param>
        /// <returns>The child, or a span that records nothing when this span is finished or the arguments are invalid. Never <c>null</c>.</returns>
        IBugseeSpan StartChild(string operation, string? description = null);

        /// <summary>
        /// Finishes the span; the first call wins, later calls do nothing. Unfinished children are released with it (the SDK drops them).
        /// </summary>
        /// <param name="status">The terminal status; <c>null</c> keeps the status set with <see cref="SetStatus"/>.</param>
        void Finish(BugseeSpanStatus? status = null);
    }
}
