// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

namespace FireTime.Core;

/// <summary>Protect application-owned data from accidental export overwrite.
/// This is a desktop path check, not protection against external edits or hardlinks.</summary>
public static class ExportDestination
{
    public static bool IsAllowed(string? destination, string extension, params string[] protectedPaths)
    {
        if (string.IsNullOrWhiteSpace(destination)) return false;
        try
        {
            var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
            string full = Path.GetFullPath(destination);
            // Do not accept native picker overrides to JSON or other extensions.
            if (!string.Equals(Path.GetExtension(full), "." + extension, StringComparison.OrdinalIgnoreCase)) return false;
            string resolved = ResolvePath(full);
            return protectedPaths.All(path =>
            {
                string protectedFull = Path.GetFullPath(path);
                string protectedResolved = ResolvePath(protectedFull);
                if (comparer.Equals(full, protectedFull) || comparer.Equals(resolved, protectedResolved)) return false;
                if (!Directory.Exists(protectedFull)) return true;
                var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
                string prefix = Path.TrimEndingDirectorySeparator(protectedResolved) + Path.DirectorySeparatorChar;
                return !resolved.StartsWith(prefix, comparison);
            });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    public static void WriteAtomically(string destination, string extension, Action<Stream> write, params string[] protectedPaths)
    {
        if (!IsAllowed(destination, extension, protectedPaths)) throw new IOException("Invalid export destination.");
        string full = ResolvePath(destination);
        string temporary = Path.Combine(Path.GetDirectoryName(full)!, ".firetime-export-" + Guid.NewGuid().ToString("N") + ".tmp");
        bool created = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                write(stream);
                stream.Flush(flushToDisk: true);
            }
            if (!IsAllowed(destination, extension, protectedPaths) ||
                !string.Equals(full, ResolvePath(destination), OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                throw new IOException("Export destination changed.");
            File.Move(temporary, full, overwrite: true);
        }
        finally
        {
            if (created)
                try { File.Delete(temporary); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private static string ResolvePath(string path)
    {
        string full = Path.GetFullPath(path);
        string current = Path.GetPathRoot(full)!;
        string[] components = full[current.Length..]
            .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < components.Length; i++)
        {
            current = Path.Combine(current, components[i]);
            FileSystemInfo entry = i == components.Length - 1 ? new FileInfo(current) : new DirectoryInfo(current);
            string? link;
            try { link = entry.LinkTarget; }
            catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { link = null; }
            if (link is not null)
                current = entry.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? throw new IOException("Unresolvable export path.");
        }
        return Path.GetFullPath(current);
    }
}
