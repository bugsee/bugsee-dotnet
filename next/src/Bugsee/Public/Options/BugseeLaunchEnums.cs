namespace BugseePlugin
{
    /// <summary>Video frame rate. Values are the native SDK values.</summary>
    public enum BugseeFrameRate
    {
        /// <summary>Low frame rate.</summary>
        Low = 1,

        /// <summary>Medium frame rate.</summary>
        Medium = 2,

        /// <summary>High frame rate.</summary>
        High = 3,
    }

    /// <summary>Visual style of the Bugsee UI on iOS (kept for source compatibility, no longer sent).</summary>
    public enum BugseeIosVisualStyle
    {
        /// <summary>Default style.</summary>
        Default = 1,

        /// <summary>Dark style.</summary>
        Dark = 2,

        /// <summary>Style follows the status bar.</summary>
        BasedOnStatusBar = 3,
    }

    /// <summary>Android video capture mode (kept for source compatibility, no longer sent).</summary>
    public enum BugseeAndroidVideoMode
    {
        /// <summary>No video.</summary>
        None = 0,

        /// <summary>Mode 1.</summary>
        V1 = 1,

        /// <summary>Mode 2.</summary>
        V2 = 2,

        /// <summary>Mode 3.</summary>
        V3 = 3,
    }

    /// <summary>Quality of the encoded video on Android. Values are the native SDK values.</summary>
    public enum BugseeAndroidVideoQuality
    {
        /// <summary>SDK default.</summary>
        Default = 0,

        /// <summary>Medium quality.</summary>
        Medium = 1,

        /// <summary>High quality.</summary>
        High = 2,
    }
}
