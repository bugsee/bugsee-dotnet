using System;
namespace BugseePlugin.Internals.Net
{
    internal delegate void BugseeNetworkEventRegistrationHandler(IBugseeNetworkEvent netEvent, bool isOverride);
}
