using System;
using BugseePlugin.Internal.Maui;
using Microsoft.Maui.Controls;
using Microsoft.Maui.Hosting;

namespace BugseePlugin.Maui
{
    /// <summary>Registration of the Bugsee MAUI integration.</summary>
    public static class MauiAppBuilderExtensions
    {
        /// <summary>
        /// Installs the MAUI element-tree reader as the view-hierarchy provider, so a report carries the MAUI tree (flags,
        /// identifiers and bounds, never text) next to the native view hierarchy. Launching the SDK is separate (<c>Bugsee.Launch</c>).
        /// </summary>
        /// <param name="builder">The app builder.</param>
        /// <param name="configure">Optional changes to the defaults. An exception in it is ignored and the defaults stay.</param>
        /// <returns>The same builder.</returns>
        /// <remarks>Never throws.</remarks>
        public static MauiAppBuilder UseBugsee(this MauiAppBuilder builder, Action<BugseeMauiOptions>? configure = null)
        {
            try
            {
                var options = new BugseeMauiOptions();
                try
                {
                    configure?.Invoke(options);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("Bugsee: the UseBugsee configure callback threw " + ex.GetType().Name + "; defaults are used.");
                    options = new BugseeMauiOptions();
                }
                if (options.CaptureManagedViewTree)
                {
                    Bugsee.SetViewHierarchyProvider(new MauiTreeProvider(static () => Application.Current?.Windows, static () => Application.Current, options));
                }
            }
            catch (Exception)
            {
                // the app must start whatever happens here
            }
            return builder;
        }
    }
}
