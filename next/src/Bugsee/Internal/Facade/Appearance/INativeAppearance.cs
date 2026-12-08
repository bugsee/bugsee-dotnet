namespace BugseePlugin.Internal.Facade.Appearance
{
    /// <summary>
    /// The seam of the appearance area (docs/facade/design-rules.md, "Seams"): the native SDK's keyed appearance store.
    /// Keys are the platform's own (Android "Report::TextColor", iOS property name "reportTextColor"), chosen by
    /// <see cref="AppearanceTable"/> from the pinned SDKs. Android calls <c>getAppearance().setColor/getColor/setString/getString</c>;
    /// iOS sets the <c>BugseeTheme</c> property. The iOS implementation must run on the main thread: inline when already on it,
    /// a SYNCHRONOUS hop otherwise (workbook 2.5.1, 5.6.2a), never a post. Phase (b) of the module implements it.
    /// </summary>
    internal interface INativeAppearance
    {
        /// <summary>Sets (null clears) a color given as packed ARGB. False when the platform refused.</summary>
        bool SetColor(string key, int? argb);

        /// <summary>The color last set for the key as packed ARGB, or null when none.</summary>
        int? GetColor(string key);

        /// <summary>Sets (null clears) a text. False when the platform refused.</summary>
        bool SetString(string key, string? value);

        /// <summary>The text last set for the key, or null when none.</summary>
        string? GetString(string key);
    }
}
