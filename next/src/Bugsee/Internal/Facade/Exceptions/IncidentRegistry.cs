using System;
using System.Runtime.CompilerServices;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>What an exception was reported as.</summary>
    internal enum IncidentKind
    {
        Handled = 1,
        Unhandled = 2,
    }

    /// <summary>
    /// One incident, one report (plan F4): remembers, by object identity and weakly, which exceptions were reported as
    /// which kind. The Android runtime raises both <c>AppDomain.UnhandledException</c> and its own raiser for one throw;
    /// the app may also report an exception itself before a hook sees it.
    /// </summary>
    internal sealed class IncidentRegistry
    {
        private sealed class Marks
        {
            public int Bits;
        }

        private readonly ConditionalWeakTable<Exception, Marks> _marks = new ConditionalWeakTable<Exception, Marks>();

        /// <summary>True for the first caller per (exception object, kind); every later one gets false.</summary>
        public bool TryMark(Exception exception, IncidentKind kind)
        {
            var marks = _marks.GetOrCreateValue(exception);
            var bit = 1 << (int)kind;
            lock (marks)
            {
                if ((marks.Bits & bit) != 0)
                {
                    return false;
                }
                marks.Bits |= bit;
                return true;
            }
        }
    }
}
