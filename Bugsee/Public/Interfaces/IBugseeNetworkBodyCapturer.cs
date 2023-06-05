﻿using System;
using System.Collections.Generic;


namespace BugseePlugin
{
    internal interface IBugseeNetworkBodyCapturer
    {
        event BugseeNetworkEventBodyCapturedHandler BodyCaptured;
    }
}
