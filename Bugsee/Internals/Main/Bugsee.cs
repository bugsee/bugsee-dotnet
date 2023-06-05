using System;
using System.Collections.Generic;

namespace BugseePlugin.Internals
{
    internal partial class Bugsee : IBugsee
    {
        private static IBugsee? instance = null;
        private IBugseeLaunchOptions? lastLaunchOptions = null;
        private IDictionary<string, object>? lastSerializedOptions = null;


        private readonly IBugseeAppearance appearance;

        internal Bugsee()
        {
            this.appearance = new BugseeAppearance(AppearancePropertiesManager.GetOrSetProperty);

            this.InitPlatform();
        }

        public IBugseeAppearance Appearance => appearance;

        internal static IBugsee GetInstance()
        {
            if (instance == null)
            {
                instance = new Bugsee();
            }

            return instance;
        }

        private IDictionary<string, object> InitAndTransformOptionsInternal(IBugseeLaunchOptions? options, IBugseeLaunchOptions defaultOptions)
        {
            lastLaunchOptions = options ?? defaultOptions;
            lastSerializedOptions = lastLaunchOptions.SerializeOptions();

            BugseeGlobalOptions.MaxNetworkBodySize = lastLaunchOptions.MaxNetworkBodySize;
            BugseeGlobalOptions.IsNetworkEnabled = lastLaunchOptions.MonitorNetwork;
            if (BugseeGlobalOptions.IsNetworkEnabled)
            {
                // Register BugseeHttpWebRequest as a handler for HTTP schemas
                Net.BugseeHttpWebRequestCreator.RegisterBugseeWebRequest();
            }

            var wrapperInfo = new Dictionary<string, object>
            {
                { "type", "XAMARIN" },
                { "version", BugseeVersions.BugseePluginVersion },
                { "build", BugseeVersions.BugseePluginBuild }
            };
            lastSerializedOptions.Add("wrapper_info", wrapperInfo);
            lastSerializedOptions.Add("CustomBuildUuid", Utils.GetBuildUuid());

            return lastSerializedOptions;
        }

        private string SerializeException(Exception e)
        {
            return Exceptions.ExceptionSerializer.SerializeException(e);
        }
    }
}
