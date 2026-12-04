using System;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>
    /// The exception <c>Bugsee.Assert</c> files when its condition is false. It exists to carry a stack; the text the app
    /// supplied travels as the explicit reason of the payload, never as an exception message.
    /// </summary>
    internal sealed class BugseeAssertionException : Exception
    {
    }
}
