using System;
using Android.Runtime;

namespace Com.Bugsee.Library
{
    [Register("DotnetManagedException", "DotnetManagedException", "DotnetManagedException")]
    internal class DotnetManagedException : Java.Lang.Error
    {
        private readonly string overridenMessage = "";
        public readonly new Exception InnerException;

        public DotnetManagedException(Exception innerException, string message) : base(message)
        {
            this.InnerException = new DotnetManagedExceptionInner(innerException);
            this.overridenMessage = message;
        }

        public override string Message
        {
            get
            {
                return overridenMessage;
            }
        }

        public override string ToString()
        {
            return overridenMessage;
        }
    }

    [Register("DotnetManagedExceptionInner", "DotnetManagedExceptionInner", "DotnetManagedExceptionInner")]
    internal class DotnetManagedExceptionInner : Exception
    {
        private readonly string overridenMessage = "";
        private readonly Exception wrappedException;

        public DotnetManagedExceptionInner(Exception wrappedException)
        {
            this.wrappedException = wrappedException;
        }

        public override string? StackTrace
        {
            get
            {
                return wrappedException.StackTrace;
            }
        }

        public override System.Collections.IDictionary Data
        {
            get
            {
                return wrappedException.Data;
            }
        }

        public override Exception GetBaseException()
        {
            return wrappedException.GetBaseException();
        }

        public override string? Source
        {
            get
            {
                return wrappedException.Source;
            }
            set
            {
                wrappedException.Source = value;
            }
        }

        public override string? HelpLink
        {
            get
            {
                return wrappedException.HelpLink;
            }
            set
            {
                wrappedException.HelpLink = value;
            }
        }

        public override void GetObjectData(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context)
        {
            wrappedException.GetObjectData(info, context);
        }

        public override bool Equals(object? obj)
        {
            return wrappedException.Equals(obj);
        }

        public override int GetHashCode()
        {
            return wrappedException.GetHashCode();
        }

        public override string Message
        {
            get
            {
                return overridenMessage;
            }
        }

        public override string ToString()
        {
            return overridenMessage;
        }
    }
}
