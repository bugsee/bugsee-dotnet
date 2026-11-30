namespace BugseePlugin.Internal.Feedback
{
    /// <summary>Keeps the shell assembly non-empty until the owning module adds its code. Delete it with the first real type.</summary>
    internal static class PackageMarker
    {
        public const string Package = "Bugsee.Feedback";
    }
}
