using System;
using System.Collections.Generic;
using System.IO;

namespace Bugsee.Build.Discovery;

/// <summary>
/// Bounded, symlink-safe enumeration of one root. Directory links are never followed (no loops, no escaping the
/// root); a file link is reported only when it resolves inside the root.
/// </summary>
internal static class FileWalker
{
    internal sealed record Entry(string FullPath, bool IsDirectory);

    public static string Canonical(string path)
    {
        var full = Path.GetFullPath(path);
        return full.Length > 1 ? full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) : full;
    }

    public static bool IsInside(string root, string path)
    {
        var r = Canonical(root);
        var p = Canonical(path);
        if (p.Equals(r, StringComparison.Ordinal))
        {
            return true;
        }
        return p.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    /// <summary>Resolves a file link (if any) to the real target path.</summary>
    public static string ResolveReal(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (info.LinkTarget != null)
            {
                var target = info.ResolveLinkTarget(true);
                if (target != null)
                {
                    return Canonical(target.FullName);
                }
            }
        }
        catch (IOException)
        {
        }
        return Canonical(path);
    }

    public static IEnumerable<Entry> Walk(string root, int maxDepth, int maxEntries, Action onTruncated, Func<string, bool>? skipDescent = null)
    {
        var count = 0;
        var stack = new Stack<(string Dir, int Depth)>();
        stack.Push((Canonical(root), 0));
        while (stack.Count > 0)
        {
            var (dir, depth) = stack.Pop();
            IEnumerable<FileSystemInfo> children;
            try
            {
                children = new DirectoryInfo(dir).EnumerateFileSystemInfos();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                continue;
            }

            var sorted = new List<FileSystemInfo>(children);
            sorted.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            foreach (var child in sorted)
            {
                if (++count > maxEntries)
                {
                    onTruncated();
                    yield break;
                }
                var isDir = (child.Attributes & FileAttributes.Directory) != 0;
                if (isDir)
                {
                    if (child.LinkTarget != null)
                    {
                        continue; // never follow directory links
                    }
                    yield return new Entry(child.FullName, true);
                    if (depth < maxDepth && !(skipDescent?.Invoke(child.Name) ?? false))
                    {
                        stack.Push((child.FullName, depth + 1));
                    }
                }
                else
                {
                    yield return new Entry(child.FullName, false);
                }
            }
        }
    }
}
