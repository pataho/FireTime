// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using System.Text.Json;
using System.Globalization;

namespace FireTime.Core;

public enum ResultSessionKind { General, Competition, Training }

public sealed record ResultSession(Guid Id, string Name, ResultSessionKind Kind,
    DateTimeOffset StartedAt, DateTimeOffset? EndedAt, CompletedAttempt[] Attempts, int LastDeletedAttemptNumber = 0);

public sealed record HistoryArchive(int SchemaVersion, ResultSession Active, ResultSession[] Archived)
{
    internal static HistoryArchive Empty(CompletedAttempt[]? attempts = null)
    {
        attempts ??= [];
        return new(4, new(Guid.NewGuid(), "Výchozí historie", ResultSessionKind.General,
            attempts.Length > 0 ? attempts[0].FinishedAt : DateTimeOffset.UtcNow, null, attempts), []);
    }

    public static bool ValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 100 && !name.Any(char.IsControl);

    public HistoryArchive WithAttempts(IReadOnlyList<CompletedAttempt> attempts) =>
        this with { Active = Active with { Attempts = attempts.ToArray() } };

    public HistoryArchive WithDeletedAttempt(IReadOnlyList<CompletedAttempt> attempts, int number) =>
        this with { Active = Active with { Attempts = attempts.ToArray(),
            LastDeletedAttemptNumber = Math.Max(Active.LastDeletedAttemptNumber, number) } };

    public HistoryArchive ClearActiveAttempts() =>
        this with { Active = Active with { Attempts = [], LastDeletedAttemptNumber = 0 } };

    public bool TryDeleteArchivedAttempt(Guid id, CompletedAttempt expected, out HistoryArchive updated)
    {
        updated = this;
        int index = Array.FindIndex(Archived, entry => entry.Id == id);
        if (index < 0 || !Archived[index].Attempts.Any(attempt => ReferenceEquals(attempt, expected))) return false;
        var sessions = Archived.ToArray();
        sessions[index] = sessions[index] with { Attempts = sessions[index].Attempts
            .Where(attempt => !ReferenceEquals(attempt, expected)).ToArray() };
        updated = this with { Archived = sessions };
        return true;
    }

    /// <summary>Remove only a historical session by its unique ID; never the active session.</summary>
    public bool TryRemoveArchived(Guid id, out HistoryArchive updated)
    {
        updated = this;
        if (id == Active.Id || !Archived.Any(entry => entry.Id == id)) return false;
        updated = this with { Archived = Archived.Where(entry => entry.Id != id).ToArray() };
        return true;
    }

    /// <summary>Relabel a completed attempt in a specific archived session, without mutating either array.</summary>
    public bool TryChangeArchivedAttemptLabel(Guid id, CompletedAttempt expected, string? value, out HistoryArchive updated)
    {
        updated = this;
        if (id == Active.Id || !TimingSession.TryNormalizeAttemptLabel(value, out var label)) return false;
        int sessionIndex = Array.FindIndex(Archived, entry => entry.Id == id);
        if (sessionIndex < 0) return false;
        var entry = Archived[sessionIndex];
        int attemptIndex = Array.FindIndex(entry.Attempts, attempt => ReferenceEquals(attempt, expected));
        if (attemptIndex < 0) return false;
        if (expected.Label == label) return true;
        var attempts = entry.Attempts.ToArray();
        attempts[attemptIndex] = expected with { Label = label };
        var sessions = Archived.ToArray();
        sessions[sessionIndex] = entry with { Attempts = attempts };
        updated = this with { Archived = sessions };
        return true;
    }

    public HistoryArchive StartNew(string name, ResultSessionKind kind, DateTimeOffset now,
        IReadOnlyList<CompletedAttempt> currentAttempts)
    {
        if (!ValidName(name) || kind is not (ResultSessionKind.Competition or ResultSessionKind.Training))
            throw new ArgumentException("Invalid session name or kind.");
        var previous = Active with { EndedAt = now, Attempts = currentAttempts.ToArray() };
        return this with
        {
            Active = new(Guid.NewGuid(), name.Trim(), kind, now, null, []),
            Archived = previous.Attempts.Length == 0 ? Archived : [.. Archived, previous]
        };
    }
}

/// <summary>Local durable live results; never stores simulation or unfinished lane times.</summary>
public sealed class AttemptHistoryStore
{
    private sealed record LegacyArchive(int SchemaVersion, CompletedAttempt[] Attempts);
    private readonly string path;
    private readonly TimeProvider clock;
    private bool writeBlocked;
    private const int DailyBackupCount = 7;

    public AttemptHistoryStore(string? filePath = null, TimeProvider? clock = null)
    {
        path = filePath ?? Path.Combine(Path.GetDirectoryName(new AppPreferenceStore().FilePath)!, "results.json");
        this.clock = clock ?? TimeProvider.System;
    }

    public string FilePath => path;
    public string BackupFilePath => path + ".bak";
    public string BackupDirectoryPath => path + ".backups";

    public HistoryArchive Load(out string? error)
    {
        error = null;
        try
        {
            using var stream = File.OpenRead(path);
            return ReadArchive(stream);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            // Only a genuinely absent path starts a new profile. File.Exists
            // also returns false for access errors and is not a safe load guard.
            return HistoryArchive.Empty();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            writeBlocked = true;
            error = ex.Message;
            return HistoryArchive.Empty();
        }
    }

    private static HistoryArchive ReadArchive(Stream stream)
    {
        using var document = JsonDocument.Parse(stream);
        if (document.RootElement.ValueKind != JsonValueKind.Object ||
            !document.RootElement.TryGetProperty("SchemaVersion", out var version) ||
            version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out int schema))
            throw new JsonException("Invalid or unsupported results archive.");
        if (schema == 1)
        {
            var old = document.RootElement.Deserialize<LegacyArchive>();
            if (old?.Attempts is null || !Valid(old.Attempts))
                throw new JsonException("Invalid legacy results archive.");
            return HistoryArchive.Empty(old.Attempts);
        }
        var archive = document.RootElement.Deserialize<HistoryArchive>();
        if (archive is null || schema is not (2 or 3 or 4) || !ValidArchive(archive with { SchemaVersion = 4 }))
            throw new JsonException("Invalid or unsupported results archive.");
        return archive with { SchemaVersion = 4 };
    }

    private static bool Valid(IReadOnlyList<CompletedAttempt> attempts)
    {
        int previous = 0;
        foreach (var attempt in attempts)
        {
            if (attempt is null || attempt.Number <= previous || !Enum.IsDefined(attempt.Mode)) return false;
            if (attempt.Label is { } label && (label.Length > TimingSession.MaxAttemptLabelLength || label.Any(char.IsControl))) return false;
            // Earlier schemas and early schema-3 results had no model metadata. Never infer it.
            if ((attempt.DeviceProfileId is null) != (attempt.DeviceModel is null) ||
                (attempt.DeviceProfileId is { } id && (string.IsNullOrWhiteSpace(id) || id.Length > 128 || id.Any(char.IsControl))) ||
                (attempt.DeviceModel is { } model && (string.IsNullOrWhiteSpace(model) || model.Length > 128 || model.Any(char.IsControl)))) return false;
            static bool ValidTime(int? time) => time is >= 0 and <= FireTime.Protocol.TimingModes.MaximumSupportedMilliseconds;
            if (attempt.Mode == FireTime.Protocol.LaneMode.OneAttack)
            {
                if (attempt.IsPartial || attempt.Lane is not (1 or 2) || !ValidTime(attempt.LeftMilliseconds) ||
                    !ValidTime(attempt.RightMilliseconds) || attempt.LaneResults is not null) return false;
            }
            else
            {
                int relayCount = FireTime.Protocol.TimingModes.RelayLaneCount(attempt.Mode);
                int count = FireTime.Protocol.TimingModes.Find(attempt.Mode)!.RequiredResults;
                if (attempt.Lane != 0 || attempt.LeftMilliseconds.HasValue || attempt.RightMilliseconds.HasValue ||
                    attempt.LaneResults is not { } lanes ||
                    (attempt.IsPartial ? lanes.Length < 1 || lanes.Length >= count : lanes.Length != count) ||
                    lanes.Any(lane => lane is null || lane.Lane < 1 || lane.Lane > count ||
                        (relayCount > 0
                            ? !ValidTime(lane.RelayMilliseconds) || lane.LeftMilliseconds.HasValue || lane.RightMilliseconds.HasValue
                            : lane.RelayMilliseconds.HasValue || !ValidTime(lane.LeftMilliseconds) || !ValidTime(lane.RightMilliseconds))) ||
                    lanes.Select(lane => lane.Lane).Distinct().Count() != lanes.Length) return false;
            }
            previous = attempt.Number;
        }
        return true;
    }

    private static bool ValidArchive(HistoryArchive archive)
    {
        static bool ValidSession(ResultSession? session) =>
            session is not null && session.Id != Guid.Empty && HistoryArchive.ValidName(session.Name) &&
            Enum.IsDefined(session.Kind) && session.LastDeletedAttemptNumber >= 0 && session.Attempts is not null && Valid(session.Attempts);
        if (archive.SchemaVersion != 4 || !ValidSession(archive.Active) ||
            archive.Active.EndedAt is not null || archive.Archived is null) return false;
        var ids = new HashSet<Guid> { archive.Active.Id };
        return archive.Archived.All(session => ValidSession(session) &&
            session.EndedAt is not null && ids.Add(session.Id));
    }

    public bool TrySave(HistoryArchive archive, out string? error)
    {
        error = null;
        if (writeBlocked)
        {
            error = "Existing results could not be loaded and will not be overwritten.";
            return false;
        }
        if (!ValidArchive(archive))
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
                JsonSerializer.Serialize(stream, archive);
                stream.Flush(flushToDisk: true);
            }
            // Preserve a validated recovery point before replacing current results.
            // If backup or primary write fails, do not report the new snapshot as durable.
            SaveBackups(full, temp);
            File.Move(temp, full, overwrite: true);
            PruneDailyBackups();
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

    private void SaveBackups(string full, string candidate)
    {
        FileStream source;
        bool previousExists = true;
        try { source = File.OpenRead(full); }
        catch (FileNotFoundException)
        {
            previousExists = false;
            source = File.OpenRead(candidate);
        }
        using (source)
        {
            // Never replace a good recovery point from invalid on-disk data.
            _ = ReadArchive(source);
            Directory.CreateDirectory(BackupDirectoryPath);
            string daily = Path.Combine(BackupDirectoryPath,
                clock.GetUtcNow().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".json");
            if (!File.Exists(daily)) CopyBackup(source, daily, overwrite: false);
            if (previousExists || !File.Exists(BackupFilePath))
                CopyBackup(source, BackupFilePath, overwrite: previousExists);
        }
    }

    private static void CopyBackup(Stream source, string destination, bool overwrite)
    {
        string temporary = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        bool created = false;
        try
        {
            source.Position = 0;
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                source.CopyTo(output);
                output.Flush(flushToDisk: true);
            }
            File.Move(temporary, destination, overwrite);
            created = false;
        }
        finally
        {
            if (created)
                try { File.Delete(temporary); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private void PruneDailyBackups()
    {
        // Retention cleanup is best effort after primary commit; never misreport a
        // successful save or delete unrelated files placed in the directory.
        try
        {
            foreach (string older in Directory.EnumerateFiles(BackupDirectoryPath, "*.json")
                .Where(file => DateOnly.TryParseExact(Path.GetFileNameWithoutExtension(file),
                    "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                .OrderByDescending(file => Path.GetFileName(file), StringComparer.Ordinal)
                .Skip(DailyBackupCount))
                File.Delete(older);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

}

