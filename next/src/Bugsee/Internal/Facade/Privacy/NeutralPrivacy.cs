using System;
using BugseePlugin.Internal.Privacy;

namespace BugseePlugin.Internal.Facade.Privacy
{
    /// <summary>
    /// Plain net8.0: no native SDK. STUB (red commit).
    /// </summary>
    internal sealed class NeutralPrivacy : INativePrivacy
    {
        public SecureRegionRegistry Registry => throw new NotImplementedException();

        public void PublishSecureRectangles()
        {
        }

        public void StartBlackout()
        {
        }

        public void EndBlackout()
        {
        }

        public bool IsBlackout => false;

        public bool AddSecureView(object view) => false;

        public bool RemoveSecureView(object view) => false;

        public bool AddSecureWebView(object webView) => false;

        public bool AddSecureActivity(Type activityType) => false;
    }
}
