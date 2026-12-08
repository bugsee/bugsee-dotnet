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

    public static bool IsInside(string? root, string? path)
    {
        if (root == null || path == null)
        {
            return false; // an unresolvable path is never inside anything
        }
        var r = Canonical(root);
        var p = Canonical(path);
        if (p.Equals(r, StringComparison.Ordinal))
        {
            return true;
        }
        return p.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    /// <summary>
    /// realpath: resolves EVERY link in the path (file links and directory links, at any component, chained), so a
    /// candidate that reaches outside its root through a directory link is seen for what it is. An unresolvable link
    /// (loop, depth limit, IO error) yields null, which <see cref="IsInside"/> treats as outside every root.
    /// </summary>
    public static string? ResolveReal(string path)
    {
        var budget = 40;
        return ResolveReal(Canonical(path), ref budget);
    }

    private static string? ResolveReal(string full, ref int budget)
    {
        var rootPath = Path.GetPathRoot(full) ?? string.Empty;
        var current = rootPath;
        var rest = full.Substring(rootPath.Length).Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in rest)
        {
            current = Path.Combine(current, part);
            try
            {
                FileSystemInfo info = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
                if (info.LinkTarget == null)
                {
                    continue;
                }
                if (--budget < 0)
                {
                    return null;
                }
                var target = info.LinkTarget;
                var abs = Path.IsPathRooted(target) ? target : Path.Combine(Path.GetDirectoryName(current) ?? rootPath, target);
                var resolved = ResolveReal(Canonical(abs), ref budget);
                if (resolved == null)
                {
                    return null;
                }
                current = resolved;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }
        return Canonical(current);
    }

    /// <summary>Length of the file the path really is (the link target's, not the link's own).</summary>
    public static long RealLength(string path)
    {
        try
        {
            var real = ResolveReal(path);
            return real == null ? long.MaxValue : new FileInfo(real).Length;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            return long.MaxValue;
        }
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
