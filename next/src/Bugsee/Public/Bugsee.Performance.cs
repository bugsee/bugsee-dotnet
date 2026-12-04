using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Core;
using BugseePlugin.Internal.Facade.Performance;

namespace BugseePlugin
{
    public static partial class Bugsee
    {
        /// <summary>
        /// Starts a transaction, the root of a performance trace, and makes it the active span of the current async flow.
        /// Finish it with <see cref="IBugseeSpan.Finish"/> or dispose it.
        /// </summary>
        /// <param name="name">The transaction name; must not be empty.</param>
        /// <param name="operation">The operation, for example "ui.load"; must not be empty.</param>
        /// <param name="attributes">Optional attributes; an invalid entry is dropped.</param>
        /// <returns>The transaction. Never <c>null</c>: invalid arguments give a transaction that records nothing.</returns>
        /// <remarks>Without a native SDK: a transaction that tracks its own state and records nothing.</remarks>
        public static IBugseeTransaction StartTransaction(string name, string operation, IReadOnlyDictionary<string, object>? attributes = null) =>
            Guard.Run(() => SpanOperations.StartTransaction(FacadeRuntime.Current, name, operation, attributes), (IBugseeTransaction)NoopSpan.Instance);

        /// <summary>
        /// Starts a span. When the current async flow has an active unfinished span it becomes the parent; otherwise the SDK decides.
        /// The new span becomes the active span of the current async flow.
        /// </summary>
        /// <param name="operation">The operation, for example "db.query"; must not be empty.</param>
        /// <param name="description">Optional description.</param>
        /// <returns>The span. Never <c>null</c>: invalid arguments give a span that records nothing.</returns>
        /// <remarks>Without a native SDK: a span that tracks its own state and records nothing.</remarks>
        public static IBugseeSpan StartSpan(string operation, string? description = null) =>
            Guard.Run(() => SpanOperations.StartSpan(FacadeRuntime.Current, operation, description), (IBugseeSpan)NoopSpan.Instance);

        /// <summary>
        /// The active span of the current async flow: the span most recently started with <see cref="StartTransaction"/> or
        /// <see cref="StartSpan"/> that is not finished, or else its nearest unfinished ancestor. It survives <c>await</c>
        /// (it does not depend on the thread). <c>null</c> when there is none.
        /// </summary>
        /// <remarks>Without a native SDK: tracked the same way.</remarks>
        public static IBugseeSpan? GetActiveSpan() =>
            Guard.Run(() => SpanOperations.GetActiveSpan(FacadeRuntime.Current), (IBugseeSpan?)null);
    }
}
