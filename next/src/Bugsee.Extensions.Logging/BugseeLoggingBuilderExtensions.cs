using System;
using System.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace BugseePlugin.Extensions.Logging
{
    /// <summary>Registration of the Bugsee logger provider.</summary>
    public static class BugseeLoggingBuilderExtensions
    {
        /// <summary>Adds the Bugsee logger provider, so everything logged through <c>ILogger</c> is also recorded by Bugsee. Calling it twice adds one provider.</summary>
        /// <param name="builder">The logging builder.</param>
        /// <param name="configure">Optional options callback. If it throws, the default options are used.</param>
        /// <returns>The same builder.</returns>
        public static ILoggingBuilder AddBugsee(this ILoggingBuilder builder, Action<BugseeLoggerOptions>? configure = null)
        {
            try
            {
                if (builder == null || builder.Services.Any(d => d.ServiceType == typeof(BugseeLoggerMarker)))
                {
                    return builder!;
                }

                var options = new BugseeLoggerOptions();
                try
                {
                    configure?.Invoke(options);
                }
                catch (Exception)
                {
                    options = new BugseeLoggerOptions();
                }

                builder.Services.AddSingleton(new BugseeLoggerMarker());
                builder.Services.AddSingleton<ILoggerProvider>(_ => new BugseeLoggerProvider(options));
            }
            catch (Exception)
            {
                // Registration problems are not the app's startup crash.
            }
            return builder!;
        }

        private sealed class BugseeLoggerMarker
        {
        }
    }
}
