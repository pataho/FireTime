using System.Text.Json;

namespace FireTime.Core;

/// <summary>Local durable live results; never stores simulation or incomplete attempts.</summary>
public sealed class AttemptHistoryStore
{
    private const int Schema = 1;
    private sealed record Archive(int SchemaVersion, CompletedAttempt[] Attempts);
    private readonly string path;
    private bool writeBlocked;

    public AttemptHistoryStore(string? filePath = null) =>
        path = filePath ?? Path.Combine(Path.GetDirectoryName(new AppPreferenceStore().FilePath)!, "results.json");

    public IReadOnlyList<CompletedAttempt> Load(out string? error)
    {
        error = null;
        try
        {
            if (!File.Exists(path)) return [];
            using var stream = File.OpenRead(path);
            var archive = JsonSerializer.Deserialize<Archive>(stream);
            if (archive is null || archive.SchemaVersion != Schema || archive.Attempts is null ||
                !Valid(archive.Attempts))
                throw new JsonException("Invalid or unsupported results archive.");
            return archive.Attempts;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            writeBlocked = true;
            error = ex.Message;
            return [];
        }
    }

    private static bool Valid(IReadOnlyList<CompletedAttempt> attempts)
    {
        int previous = 0;
        foreach (var attempt in attempts)
        {
            if (attempt is null || attempt.Number <= previous || attempt.Lane is not (1 or 2) ||
                attempt.LeftMilliseconds < 0 || attempt.RightMilliseconds < 0) return false;
            previous = attempt.Number;
        }
        return true;
    }

    public bool TrySave(IReadOnlyList<CompletedAttempt> attempts, out string? error)
    {
        error = null;
        if (writeBlocked)
        {
            error = "Existing results could not be loaded and will not be overwritten.";
            return false;
        }
        if (!Valid(attempts))
        {
            error = "Invalid results.";
            return false;
        }
        string? temp = null;
        try
        {
            string full = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            temp = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, new Archive(Schema, attempts.ToArray()));
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, full, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or ArgumentException)
        {
            error = ex.Message;
            return false;
        }
        finally
        {
            if (temp is not null)
                try { File.Delete(temp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
}
