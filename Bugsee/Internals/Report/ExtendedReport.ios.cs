using System;
using System.Linq;
using Foundation;

namespace BugseePlugin.Internals
{
    internal sealed partial class ExtendedReport : IBugseeExtendedReport
    {
        internal BugseePlugin.iOS.Bindings.BugseeExtendedReport ToNative()
        {
            if (NativeObject is BugseePlugin.iOS.Bindings.BugseeExtendedReport nativeReport)
            {
                nativeReport.Summary = Summary ?? "";
                nativeReport.Description = Description ?? "";
                nativeReport.Labels = NSArray.FromStrings(Labels?.ToArray() ?? new string[0]);

                // TODO: Add Screenshot conversion
                // nativeReport.Screenshot = Screenshot?.ToNative();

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
