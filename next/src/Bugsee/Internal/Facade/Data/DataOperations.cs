using System.Collections.Generic;
using BugseePlugin.Internal.Facade.Core;

namespace BugseePlugin.Internal.Facade.Data
{
    /// <summary>The managed core of the data area. STUB (red commit): returns defaults.</summary>
    internal static class DataOperations
    {
        public static void SetUserIdentifier(FacadeRuntime rt, string? id) { }

        public static string? GetUserIdentifier(FacadeRuntime rt) => null;

        public static void ClearUserIdentifier(FacadeRuntime rt) { }

        public static bool SetAttribute(FacadeRuntime rt, string? name, object? value) => false;

        public static object? GetAttribute(FacadeRuntime rt, string? name) => null;

        public static bool TryGetAttribute<T>(FacadeRuntime rt, string? name, out T? result)
        {
            result = default;
            return false;
        }

        public static IReadOnlyDictionary<string, object> GetAllAttributes(FacadeRuntime rt) => new Dictionary<string, object>();

        public static bool ClearAttribute(FacadeRuntime rt, string? name) => false;

        public static bool ClearAllAttributes(FacadeRuntime rt) => false;
    }
}
