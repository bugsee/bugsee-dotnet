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

    /// <summary>The per-root entry cap, shared by the walk and by whatever inspects inside a directory item (a dSYM).</summary>
    internal sealed class EntryBudget
    {
        private int _remaining;

        public EntryBudget(int max) => _remaining = max;

        public bool TryTake()
        {
            if (_remaining <= 0)
            {
                return false;
            }
            _remaining--;
            return true;
        }
    }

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
        // The caller's own path is cleaned lexically (a ".." in a root never widens it: see the README); only what a
        // link points to is walked in filesystem order below.
        var full = Canonical(path);
        var root = Path.GetPathRoot(full) ?? string.Empty;
        var real = Follow(root, Components(full.Substring(root.Length)), ref budget);
        return real == null ? null : Canonical(real);
    }

    private static string[] Components(string relative) =>
        relative.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// Applies <paramref name="parts"/> to <paramref name="current"/> one at a time, the way the filesystem does: a
    /// link is replaced by its target before the next component, so a ".." that follows a directory link climbs out of
    /// the link's TARGET, not out of the directory holding the link. <paramref name="current"/> is always a real path
    /// (no link, no "." or ".."), so its parent is its real parent.
    /// </summary>
    private static string? Follow(string current, string[] parts, ref int budget)
    {
        foreach (var part in parts)
        {
            if (part == ".")
            {
                continue;
            }
            if (part == "..")
            {
                current = Path.GetDirectoryName(current) ?? current;
                continue;
            }
            var next = Path.Combine(current, part);
            try
            {
                FileSystemInfo info = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
                var target = info.LinkTarget;
                if (target == null)
                {
                    current = next;
                    continue;
                }
                if (--budget < 0)
                {
                    return null;
                }
                var start = current; // a relative target is relative to the directory holding the link
                if (Path.IsPathRooted(target))
                {
                    start = Path.GetPathRoot(target) ?? string.Empty;
                    target = target.Substring(start.Length);
                }
                var resolved = Follow(start, Components(target), ref budget);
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
        return current;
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

    public static IEnumerable<Entry> Walk(string root, int maxDepth, EntryBudget budget, Action onTruncated, Func<string, bool>? skipDescent = null)
    {
        var stack = new Stack<(string Dir, int Depth)>();
        stack.Push((Canonical(root), 0));
        while (stack.Count > 0)
        {
            var (dir, depth) = stack.Pop();
            List<FileSystemInfo> sorted;
            try
            {
                // Materialized inside the catch: the listing is lazy, and consuming it can fail too.
                sorted = new List<FileSystemInfo>(new DirectoryInfo(dir).EnumerateFileSystemInfos());
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                continue;
            }
            sorted.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            foreach (var child in sorted)
            {
                if (!budget.TryTake())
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
