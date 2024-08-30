using System;
using System.Linq;
using Foundation;
using UIKit;
using NativeBindings = BugseePlugin.iOS.Bindings;

namespace BugseePlugin.Internals
{
    internal sealed partial class ExtendedReport : IBugseeExtendedReport
    {
        internal NativeBindings.BugseeExtendedReport ToNative()
        {
            if (NativeObject is NativeBindings.BugseeExtendedReport nativeReport)
            {
                nativeReport.Labels = NSArray.FromStrings(Labels?.ToArray() ?? new string[0]);

                nativeReport.SetSummary(Summary ?? "");
                nativeReport.SetDescription(Description ?? "");
                nativeReport.SetSeverity((NativeBindings.BugseeSeverityLevel)Severity);

                if (ScreenshotData != null) {
                    try {
                        UIImage? screenshot = UIImage.LoadFromData(NSData.FromArray(ScreenshotData));
                        nativeReport.SetScreenshot(screenshot);
                    } catch (Exception) {
                        // Ignore
                    }
                }

                Attributes?.Keys.ToList().ForEach(key =>
                {
                    try
                    {
                        if (Attributes[key] is string strKey)
                        {
                            var value = Utils.ToNativeObject(key);
                            if (value != null)
                            {
                                nativeReport.SetAttribute(strKey, value);
                            }
                        }
                    }
                    catch (Exception)
                    {
                        // Ignore
                    }
                });

                return nativeReport;
            }

            return null;
        }
    }
}
