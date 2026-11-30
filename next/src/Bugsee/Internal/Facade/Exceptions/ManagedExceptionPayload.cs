namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>
    /// What crosses to the native SDK for one exception (plan F1): a carrier NAME (kept from the previous SDK so the
    /// backend route does not change) and a JSON document as the reason. The document never holds an exception message
    /// or any user value (privacy rule); see docs/facade/p5-exceptions-reports.md for the schema.
    /// </summary>
    internal sealed class ManagedExceptionPayload
    {
        /// <summary>The carrier class name the previous SDK used; the Java carrier in the bindings and the iOS exception name.</summary>
        public const string CarrierName = "DotnetManagedException";

        public ManagedExceptionPayload(string name, string reasonJson, string signature)
        {
            Name = name;
            ReasonJson = reasonJson;
            Signature = signature;
        }

        /// <summary>The exception name the native SDK shows (the carrier name).</summary>
        public string Name { get; }

        /// <summary>The JSON document (the "reason" of the native exception).</summary>
        public string ReasonJson { get; }

        /// <summary>The grouping signature (also inside the document).</summary>
        public string Signature { get; }
    }
}
