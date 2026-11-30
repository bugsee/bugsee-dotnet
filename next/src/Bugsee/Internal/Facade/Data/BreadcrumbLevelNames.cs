namespace BugseePlugin.Internal.Facade.Data
{
    /// <summary>
    /// The wire names of <see cref="BreadcrumbLevel"/> (design rule 7: the two SDKs number their levels in opposite
    /// directions, so a level crosses by NAME). The names are the shared lowercase ones the wrapper channel already uses;
    /// a test pins the two lists together.
    /// </summary>
    internal static class BreadcrumbLevelNames
    {
        public static string? ToName(BreadcrumbLevel level) => level switch
        {
            BreadcrumbLevel.Debug => "debug",
            BreadcrumbLevel.Info => "info",
            BreadcrumbLevel.Warning => "warning",
            BreadcrumbLevel.Error => "error",
            BreadcrumbLevel.Fatal => "fatal",
            _ => null,
        };
    }
}
