using System;

namespace BugseePlugin.Symbols.Networking
{
    internal sealed class EndpointResult
    {
        public Data result = null;
        public bool ok = false;
        public Error error = null;

        public class Error
        {
            public String message = "";
            public int code = 0;

            public override String ToString()
            {
                return $"Error{{message='{message} + ', code={code}}}";
            }
        }

        public class Data
        {
            public String endpoint = "";
        }
    }
}
