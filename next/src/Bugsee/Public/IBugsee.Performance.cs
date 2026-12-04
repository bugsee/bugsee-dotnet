using System.Collections.Generic;

namespace BugseePlugin
{
    public partial interface IBugsee
    {
        /// <summary>See <see cref="Bugsee.StartTransaction"/>.</summary>
        IBugseeTransaction StartTransaction(string name, string operation, IReadOnlyDictionary<string, object>? attributes = null);

        /// <summary>See <see cref="Bugsee.StartSpan"/>.</summary>
        IBugseeSpan StartSpan(string operation, string? description = null);

        /// <summary>See <see cref="Bugsee.GetActiveSpan"/>.</summary>
        IBugseeSpan? GetActiveSpan();
    }
}

namespace BugseePlugin.Internal.Facade.Core
{
    internal sealed partial class BugseeInstance
    {
        public IBugseeTransaction StartTransaction(string name, string operation, IReadOnlyDictionary<string, object>? attributes = null) =>
            Bugsee.StartTransaction(name, operation, attributes);

        public IBugseeSpan StartSpan(string operation, string? description = null) => Bugsee.StartSpan(operation, description);

        public IBugseeSpan? GetActiveSpan() => Bugsee.GetActiveSpan();
    }
}
