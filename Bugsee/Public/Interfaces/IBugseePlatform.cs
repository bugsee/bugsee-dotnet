using System;
using System.Net.Http;


namespace BugseePlugin
{
    internal interface IBugseePlatform
    {
        bool HandleTaskExceptions { get; set; }
        IBugsee Bugsee { get; }

        HttpMessageHandler GetHttpMessageHandler();
        HttpMessageHandler GetHttpMessageHandler(HttpMessageHandler handlerToWrap);
    }
}
