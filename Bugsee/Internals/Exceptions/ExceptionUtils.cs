using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

namespace BugseePlugin.Internals.Exceptions
{
	internal sealed class ExceptionUtils
	{
        private static readonly Type iNotifyType = typeof(INotifyCompletion);
        private static readonly Regex internalFrameStrip = new Regex("(.*?)BugseePlugin\\.Bugsee[^\\n]+\\n*", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);
        private static readonly Regex stackTraceHashRgx = new Regex("<0x.+ \\+ 0x(?<NativeOffset>.+)>( (?<MethodIndex>\\d+)|) in", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex stackTraceMvAotStripRgx = new Regex("#[^>]+>:0", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        internal static string CalculateHashForException(BugseeException exception)
        {
            var stringToHash = new StringBuilder();

            stringToHash.Append(exception.name);

            if (exception.frames != null)
            {
                foreach (var frame in exception.frames)
                {
                    if (frame != null)
                    {
                        // Add line to hash (MVID, MethodToken, and actual frame trace)
                        stringToHash.Append($"{frame.mvid}-{frame.method_token}-{GetCleanFrameTraceForHashing(frame.trace)}");
                    }
                }
            }

            return HashString(stringToHash.ToString());
        }

        internal static string GetCleanFrameTraceForHashing(string trace)
        {
            if (!string.IsNullOrEmpty(trace))
            {
                // <0x1016ff5d0 + 0x00140> in 
                trace = stackTraceHashRgx.Replace(trace, "<$2> in");
                trace = stackTraceMvAotStripRgx.Replace(trace, ">:0");
            }

            return trace;
        }

        internal static string MergeHashes(IEnumerable<string> hashes)
        {
            var stringToHash = new StringBuilder();

            foreach (var item in hashes)
            {
                stringToHash.Append(item);
            }

            return HashString(stringToHash.ToString());
        }

        internal static string HashString(string value)
        {
            using (var hasher = System.Security.Cryptography.SHA256.Create())
            {
                hasher.Initialize();

                var bytesToHash = System.Text.Encoding.UTF8.GetBytes(value);
                var hashBytes = hasher.ComputeHash(bytesToHash);

                hasher.Clear();

                var hashString = new StringBuilder();

                foreach (byte hashByte in hashBytes)
                {
                    hashString.Append(hashByte.ToString("x2"));
                }

                return hashString.ToString();
            }
        }

        internal static string GetTargetMvid()
        {
            try
            {
                var asm = System.Reflection.Assembly.GetEntryAssembly();
                if (asm != null)
                {
                    // This is more like a guesswork, but it seems there is no
                    // better thing than this. We need this target MVID to
                    // compare it to each frame MVID and decide whether we actually
                    // have missing frames
                    return asm.ManifestModule.ModuleVersionId.ToString("N");
                }
            }
            catch (Exception)
            {
            }

            return "";
        }

        internal static bool ShouldShowFrame(Type declaringType)
        {
            if (declaringType == null)
            {
                // We don't know anything about speified type (NULL). Allow it then
                return true;
            }

            var isSystem = Utils.IsSystemType(declaringType);

            if (iNotifyType.IsAssignableFrom(declaringType) && isSystem)
            {
                // Remove all async system frames (not user ones)
                return false;
            }

            if (declaringType.IsNotPublic && isSystem)
            {
                // If type is not public and is located in system assembly, hide its frame
                // TODO: check whether this hides important frames
                return false;
            }

            return true;
        }

        internal static string GetCleanStackTrace(Exception ex)
        {
            if (ex != null)
            {
                var st = ex.StackTrace;
                if (!string.IsNullOrEmpty(st))
                {
                    return st;
                }
            }

            try
            {
                var st = Environment.StackTrace;

                if (string.IsNullOrEmpty(st))
                {
                    return "<No Stack>";
                }

                return internalFrameStrip.Replace(st, "");
            }
            catch (Exception)
            {
                return "";
            }
        }
    }
}

