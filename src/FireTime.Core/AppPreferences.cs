// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using System.Text.Json;
using FireTime.Protocol;

namespace FireTime.Core;

/// <summary>Local application preferences, not timing device configuration or official data.</summary>
public sealed record WindowPlacement(int X, int Y, double Width, double Height, bool Maximized = false)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsValid => double.IsFinite(Width) && double.IsFinite(Height) &&
        Width is >= 200 and <= 20000 && Height is >= 150 and <= 20000;
}

public sealed record ScoreboardPreferences(
    bool ShowBrand = true, bool ShowLabels = true, bool ShowPhase = true,
    bool HideFullscreenControls = false, bool SideBySide = false,
    bool FollowTimerLabels = true);

public sealed record AppPreferences
{
    public const int CurrentSchema = 1;
    public const string SupportedTimerVersion = "LV 4.70";
    public int SchemaVersion { get; init; } = CurrentSchema;
    public string TimerVersion { get; init; } = SupportedTimerVersion;
    public string? TimerProfileId { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public TimingDeviceProfile? TimerProfile => TimingDeviceProfiles.Find(TimerProfileId ??
        (TimerVersion == SupportedTimerVersion ? TimingDeviceProfiles.Lv470Id : null));
    public string? PreferredPort { get; init; }
    public bool LightTheme { get; init; }
    public bool DiagnosticsEnabled { get; init; }
    public bool ShowAttemptLabel { get; init; }
    public string Language { get; init; } = UiText.DefaultLanguage;
    public UpdateChannel? PreferredUpdateChannel { get; init; }
    public WindowPlacement? MainWindow { get; init; }
    public Dictionary<string, WindowPlacement> DisplayWindows { get; init; } = new();
    public Dictionary<string, ScoreboardPreferences> DisplayOptions { get; init; } = new();

    public AppPreferences Normalize()
    {
        var displays = new Dictionary<string, WindowPlacement>(StringComparer.Ordinal);
        if (DisplayWindows is not null)
            foreach (var (kind, placement) in DisplayWindows)
                if (kind is "Both" or "Left" or "Right" or "Lane1" or "Lane2" or "Lane3" or "Lane4" && placement is { IsValid: true })
                    displays[kind] = placement;
        var options = new Dictionary<string, ScoreboardPreferences>(StringComparer.Ordinal);
        if (DisplayOptions is not null)
            foreach (var (kind, option) in DisplayOptions)
                if (kind is "Both" or "Left" or "Right" or "AllLanes" or "Lane1" or "Lane2" or "Lane3" or "Lane4" && option is not null)
                    options[kind] = kind == "Both" ? option : option with { SideBySide = false };
        string? port = PreferredPort?.Trim();
        if (string.IsNullOrEmpty(port) || port.Length > 512 || port.Any(char.IsControl)) port = null;
        return this with
        {
            TimerProfileId = TimerProfile?.Id ?? TimerProfileId,
            TimerVersion = TimerProfile?.DisplayName ?? (TimerProfileId is null ? TimerVersion : TimerProfileId),
            PreferredPort = port,
            Language = UiText.NormalizeLanguage(Language),
            PreferredUpdateChannel = PreferredUpdateChannel is UpdateChannel.Release or UpdateChannel.PreRelease
                ? PreferredUpdateChannel : null,
            MainWindow = MainWindow is { IsValid: true } ? MainWindow : null,
            DisplayWindows = displays,
            DisplayOptions = options
        };
    }
}

/// <summary>Versioned, atomic local settings. Unreadable/unsupported files are not silently overwritten.</summary>
public sealed class AppPreferenceStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string path;
    private bool writeBlocked;

    public AppPreferenceStore(string? filePath = null) =>
        path = filePath ?? DefaultPath();

    public string FilePath => path;

    private static string DefaultPath()
    {
        string basePath = Environment.GetFolderPath(OperatingSystem.IsWindows()
            ? Environment.SpecialFolder.LocalApplicationData : Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(basePath))
            basePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
        return Path.Combine(basePath, "FireTime", "settings.json");
    }

    public AppPreferences Load(out string? error)
    {
        error = null;
        try
        {
            using var stream = File.OpenRead(path);
            var prefs = JsonSerializer.Deserialize<AppPreferences>(stream, JsonOptions);
            if (prefs is null || prefs.SchemaVersion != AppPreferences.CurrentSchema)
                throw new JsonException("Unsupported settings schema.");
            return prefs.Normalize();
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            // Only a genuinely absent path starts a new profile. File.Exists
            // also returns false for access errors and is not a safe load guard.
            return new();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            writeBlocked = true;
            error = ex.Message;
            return new();
        }
    }

    /// <summary>Remove only application-owned preferences and orphaned atomic-write files.</summary>
    public bool TryDelete(out string? error)
    {
        error = null;
        try
        {
            string full = Path.GetFullPath(path);
            string directory = Path.GetDirectoryName(full)!;
            if (!Directory.Exists(directory)) return true;
            if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Refusing to clean a linked settings directory.");
            File.Delete(full);
            string prefix = Path.GetFileName(full) + ".";
            foreach (string file in Directory.EnumerateFiles(directory, prefix + "*.tmp"))
            {
                string name = Path.GetFileName(file);
                if (name.StartsWith(prefix, StringComparison.Ordinal) &&
                    name.EndsWith(".tmp", StringComparison.Ordinal) &&
                    Guid.TryParseExact(name[prefix.Length..^4], "N", out _))
                    File.Delete(file);
            }
            if (!Directory.EnumerateFileSystemEntries(directory).Any())
                Directory.Delete(directory);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            error = ex.Message;
            return false;
        }
    }

    public bool TrySave(AppPreferences preferences, out string? error)
    {
        error = null;
        if (writeBlocked)
        {
            error = "Existing settings could not be loaded and will not be overwritten.";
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
                JsonSerializer.Serialize(stream, preferences.Normalize(), JsonOptions);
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


