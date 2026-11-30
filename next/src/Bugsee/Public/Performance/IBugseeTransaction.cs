namespace BugseePlugin
{
    /// <summary>
    /// The root span of a performance trace, started with <see cref="Bugsee.StartTransaction"/>. It has a name; everything else
    /// is the <see cref="IBugseeSpan"/> contract.
    /// </summary>
    public interface IBugseeTransaction : IBugseeSpan
    {
    }
}
