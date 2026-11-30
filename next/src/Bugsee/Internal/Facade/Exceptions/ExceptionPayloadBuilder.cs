using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BugseePlugin.Internal.Facade.Exceptions
{
    /// <summary>
    /// Turns a managed exception into the payload the native SDK files (plan F1, open question 1). The document keeps the
    /// field names of the previous SDK (name, reason, signature, frames, inner, inners, mvid) so the backend route does not
    /// change, and adds what symbolication needs for a portable PDB: per frame the module MVID, the portable PDB id, the
    /// method metadata token and the IL offset.
    /// <c>reason</c> is the exception's <c>Message</c> (plan F1, as in the previous SDK) unless the caller passes text on
    /// purpose (<c>Bugsee.Assert</c>: the description the app wrote for that report). <c>Exception.Data</c> is never read.
    /// Nothing here throws: a frame or a symbol id that cannot be read is left out.
    /// </summary>
    internal static class ExceptionPayloadBuilder
    {
        /// <summary>How many exceptions deep an inner chain is followed.</summary>
        public const int MaxDepth = 16;

        /// <summary>How many exceptions one payload describes in total.</summary>
        public const int MaxNodes = 64;

        private const int MaxFrames = 256;

        private static readonly string[] FrameworkPrefixes =
        {
            "System.", "Microsoft.", "mscorlib", "netstandard", "Mono.", "Xamarin.", "Java.Interop",
        };

        /// <summary>True for a type of this library: its frames are hidden so the report starts at the app's code.</summary>
        public static bool IsLibraryType(Type type) => type.Assembly == typeof(ExceptionPayloadBuilder).Assembly;

        public static ManagedExceptionPayload Build(Exception exception, string? explicitReason = null, Func<Module, string?>? pdbIdOf = null)
        {
            var context = new BuildContext(pdbIdOf ?? PortablePdbIdReader.ForModule);
            var signature = "";

            var stream = new MemoryStream();
            using (var json = new Utf8JsonWriter(stream))
            {
                json.WriteStartObject();
                json.WriteNumber("schema", 1);
                signature = Describe(json, exception, explicitReason, 0, context);
                var entryMvid = EntryAssemblyMvid();
                if (entryMvid != null)
                {
                    json.WriteString("mvid", entryMvid);
                }
                json.WriteEndObject();
            }
            return new ManagedExceptionPayload(ManagedExceptionPayload.CarrierName, Encoding.UTF8.GetString(stream.ToArray()), signature);
        }

        // Writes the members of one exception into the open object of the caller and returns its signature.
        private static string Describe(Utf8JsonWriter json, Exception exception, string? reason, int depth, BuildContext context)
        {
            context.Nodes++;
            var name = TypeName(exception.GetType());
            json.WriteString("name", name);
            var reasonText = reason ?? ReportReason.Of(exception);
            json.WriteString("reason", reasonText);

            var frames = FramesOf(exception, context);
            json.WriteStartArray("frames");
            var hashInput = new StringBuilder(name);
            foreach (var frame in frames)
            {
                frame.Emit(json);
                hashInput.Append(frame.Mvid).Append('-').Append(frame.MethodToken.ToString(CultureInfo.InvariantCulture)).Append('-').Append(frame.Trace);
            }
            json.WriteEndArray();

            var canGoDeeper = depth < MaxDepth - 1 && context.Nodes < MaxNodes;

            if (exception is AggregateException aggregate)
            {
                var combined = new StringBuilder();
                json.WriteStartArray("inners");
                foreach (var child in aggregate.InnerExceptions)
                {
                    if (!canGoDeeper || context.Nodes >= MaxNodes)
                    {
                        break;
                    }
                    json.WriteStartObject();
                    combined.Append(Describe(json, child, null, depth + 1, context));
                    json.WriteEndObject();
                }
                json.WriteEndArray();
                var aggregateSignature = Hash(combined.Length == 0 ? hashInput.ToString() : combined.ToString());
                json.WriteString("signature", aggregateSignature);
                return aggregateSignature;
            }

            var own = Hash(hashInput.ToString());
            // The chain is read through a property pattern so that no exception variable is touched beyond the link itself.
            if (canGoDeeper && exception is { InnerException: { } innerLink })
            {
                json.WriteStartObject("inner");
                var innerSignature = Describe(json, innerLink, null, depth + 1, context);
                json.WriteEndObject();
                own = Hash(own + innerSignature);
            }
            json.WriteString("signature", own);
            return own;
        }

        private static List<FrameInfo> FramesOf(Exception exception, BuildContext context)
        {
            var result = new List<FrameInfo>();
            try
            {
                var frames = new StackTrace(exception, true).GetFrames();
                var leading = true;
                foreach (var frame in frames)
                {
                    if (result.Count >= MaxFrames)
                    {
                        break;
                    }
                    var info = FrameInfo.From(frame, context, ref leading);
                    if (info != null)
                    {
                        result.Add(info);
                    }
                }
            }
            catch (Exception)
            {
                // A stack that cannot be read yields fewer frames, never a failure.
            }
            return result;
        }

        private static string? EntryAssemblyMvid()
        {
            try
            {
                return Assembly.GetEntryAssembly()?.ManifestModule.ModuleVersionId.ToString("N");
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

        private static string TypeName(Type? type)
        {
            if (type == null)
            {
                return "";
            }
            try
            {
                var definition = type.IsGenericType && !type.IsGenericTypeDefinition ? type.GetGenericTypeDefinition() : type;
                var name = definition.FullName ?? definition.Name;
                return name.Replace('+', '.').Replace('/', '.');
            }
            catch (Exception)
            {
                return type.Name;
            }
        }

        private static bool IsFramework(Type? type)
        {
            var assemblyName = type?.Assembly.GetName().Name;
            if (assemblyName == null)
            {
                return false;
            }
            if (assemblyName == "System")
            {
                return true;
            }
            foreach (var prefix in FrameworkPrefixes)
            {
                if (assemblyName.StartsWith(prefix, StringComparison.Ordinal))
                {
                    return true;
                }
            }
            return false;
        }

        private sealed class BuildContext
        {
            public BuildContext(Func<Module, string?> pdbIdOf) => PdbIdOf = pdbIdOf;

            public Func<Module, string?> PdbIdOf { get; }

            public int Nodes { get; set; }
        }

        private sealed class FrameInfo
        {
            public string Trace = "";
            public string Mvid = "";
            public int MethodToken;
            public int IlOffset = -1;
            public int NativeOffset = -1;
            public string? ModuleName;
            public string? PdbId;
            public string? Source;
            public int Line;
            public bool User;
            public bool Hidden;

            public static FrameInfo? From(StackFrame? frame, BuildContext context, ref bool leading)
            {
                if (frame == null)
                {
                    return null;
                }
                var info = new FrameInfo { IlOffset = frame.GetILOffset(), NativeOffset = frame.GetNativeOffset() };
                var method = frame.GetMethod();
                if (method == null)
                {
                    // Native AOT: no reflection data; the runtime's own text is all there is.
                    info.Trace = frame.ToString().TrimEnd('\n', '\r', ' ');
                    leading = false;
                    return info;
                }

                var declaring = method.DeclaringType;
                info.Hidden = leading && declaring != null && IsLibraryType(declaring);
                if (!info.Hidden)
                {
                    leading = false;
                }
                info.Trace = Signature(method);
                info.User = !IsFramework(declaring);
                info.MethodToken = method.MetadataToken;
                try
                {
                    var module = method.Module;
                    info.Mvid = module.ModuleVersionId.ToString("N");
                    info.ModuleName = module.Name;
                    info.PdbId = context.PdbIdOf(module);
                }
                catch (Exception)
                {
                    // A module that cannot be read leaves its ids out.
                }

                var file = frame.GetFileName();
                if (!string.IsNullOrEmpty(file))
                {
                    info.Source = file;
                    info.Line = frame.GetFileLineNumber();
                }
                return info;
            }

            public void Emit(Utf8JsonWriter json)
            {
                json.WriteStartObject();
                json.WriteString("trace", Trace);
                json.WriteBoolean("user", User);
                json.WriteBoolean("hidden", Hidden);
                json.WriteString("mvid", Mvid);
                json.WriteNumber("method_token", MethodToken);
                json.WriteNumber("il_offset", IlOffset);
                json.WriteNumber("native_offset", NativeOffset);
                if (ModuleName != null)
                {
                    json.WriteString("module", ModuleName);
                }
                if (!string.IsNullOrEmpty(PdbId))
                {
                    json.WriteString("pdb_id", PdbId);
                }
                if (Source != null)
                {
                    json.WriteStartObject("data");
                    json.WriteString("source", Source);
                    json.WriteNumber("line", Line);
                    json.WriteEndObject();
                }
                json.WriteEndObject();
            }

            // "Namespace.Type.Method[T] (Param.Type name, ...)": the shape the previous SDK's symbolication matched.
            private static string Signature(MethodBase method)
            {
                var text = new StringBuilder();
                try
                {
                    text.Append(TypeName(method.DeclaringType)).Append('.').Append(method.Name);
                    if (method is MethodInfo { IsGenericMethod: true } generic)
                    {
                        text.Append('[');
                        var first = true;
                        foreach (var argument in generic.GetGenericMethodDefinition().GetGenericArguments())
                        {
                            text.Append(first ? "" : ",").Append(argument.Name);
                            first = false;
                        }
                        text.Append(']');
                    }
                    text.Append(" (");
                    var separator = "";
                    foreach (var parameter in method.GetParameters())
                    {
                        text.Append(separator).Append(TypeName(parameter.ParameterType)).Append(' ').Append(parameter.Name);
                        separator = ", ";
                    }
                    text.Append(')');
                }
                catch (Exception)
                {
                    return method.Name;
                }
                return text.ToString();
            }
        }
    }
}
