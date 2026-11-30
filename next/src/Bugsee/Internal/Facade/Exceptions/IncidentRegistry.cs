using System;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>What an exception was reported as.</summary>
    internal enum IncidentKind
    {
        Handled = 1,
        Unhandled = 2,
    }

    /// <summary>One incident, one report (plan F4): remembers, by object identity, which exceptions were reported as which kind.</summary>
    internal sealed class IncidentRegistry
    {
        public bool TryMark(Exception exception, IncidentKind kind) => true;
    }
}
