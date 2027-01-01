// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using FireTime.Core;
using FireTime.Protocol;

internal static class BetaRegressionChecks
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    public static void Run()
    {
        string directory = Path.Combine(Path.GetTempPath(), "firetime-beta-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            CheckStorage(directory);
            CheckBackups(directory);
            CheckEndurance(directory);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    private static void CheckStorage(string directory)
    {
        string settings = Path.Combine(directory, "settings.json");
        string results = Path.Combine(directory, "results.json");
        var prefs = new AppPreferenceStore(settings);
        var history = new AttemptHistoryStore(results);
        Check(prefs.Load(out var error).SchemaVersion == AppPreferences.CurrentSchema && error is null,
            "Missing settings start normally");
        var empty = history.Load(out error);
        Check(error is null && empty.Active.Attempts.Length == 0, "Missing archive starts normally");
        Check(prefs.TrySave(new(), out _) && history.TrySave(empty, out _), "Seed protected files");
        byte[] settingsBytes = File.ReadAllBytes(settings), resultBytes = File.ReadAllBytes(results);

        string directoryAsFile = Path.Combine(directory, "directory.json");
        Directory.CreateDirectory(directoryAsFile);
        var badPrefs = new AppPreferenceStore(directoryAsFile);
        _ = badPrefs.Load(out error);
        Check(error is not null && !badPrefs.TrySave(new(), out _), "Directory is not a missing settings file");
        var badHistory = new AttemptHistoryStore(directoryAsFile);
        _ = badHistory.Load(out error);
        Check(error is not null && !badHistory.TrySave(empty, out _), "Directory is not a missing archive");
        Check(!ExportDestination.IsAllowed(settings, "csv", settings, results) &&
            !ExportDestination.IsAllowed(results, "txt", settings, results) &&
            !ExportDestination.IsAllowed(null, "csv", settings, results),
            "Reject own files and nonlocal export");
        Check(ExportDestination.IsAllowed(Path.Combine(directory, "export.csv"), "csv", settings, results),
            "Allow a new local CSV export");
        string export = Path.Combine(directory, "export.csv");
        File.WriteAllText(export, "previous export");
        try
        {
            ExportDestination.WriteAtomically(export, "csv", stream =>
            {
                stream.WriteByte(42);
                throw new IOException("Injected write failure");
            }, settings, results);
            throw new InvalidOperationException("Export should fail");
        }
        catch (IOException) { }
        Check(File.ReadAllText(export) == "previous export" &&
            !Directory.EnumerateFiles(directory, ".firetime-export-*.tmp").Any(), "Failed export preserves prior file and cleans temporary data");
        ExportDestination.WriteAtomically(export, "csv", stream => stream.WriteByte(65), settings, results);
        Check(File.ReadAllText(export) == "A", "Successful atomic export replaces full content");
        string reservedCsv = Path.Combine(directory, "protected.csv");
        Check(!ExportDestination.IsAllowed(Path.Combine(directory, ".", "protected.csv"), "csv", reservedCsv, results),
            "Reject equivalent protected path with matching extension");
        if (!OperatingSystem.IsWindows())
        {
            string alias = Path.Combine(directory, "alias.csv");
            File.CreateSymbolicLink(alias, results);
            Check(!ExportDestination.IsAllowed(alias, "csv", settings, results), "Reject symbolic link to results");
            File.Delete(alias);
            string sub = Path.Combine(directory, "real");
            Directory.CreateDirectory(sub);
            string link = Path.Combine(directory, "alias-dir");
            Directory.CreateSymbolicLink(link, sub);
            Check(!ExportDestination.IsAllowed(Path.Combine(link, "protected.csv"), "csv",
                Path.Combine(sub, "protected.csv")), "Reject protected path through directory alias");
            Directory.Delete(link);
        }
        Check(File.ReadAllBytes(settings).SequenceEqual(settingsBytes) &&
            File.ReadAllBytes(results).SequenceEqual(resultBytes), "Destination checks preserve original files");
    }

    private sealed class BackupClock : TimeProvider
    {
        private DateTimeOffset now = new(2027, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => now;
        public void AdvanceDay() => now = now.AddDays(1);
    }

    private static void CheckBackups(string directory)
    {
        string path = Path.Combine(directory, "backup-test.json");
        var clock = new BackupClock();
        var store = new AttemptHistoryStore(path, clock);
        var archive = store.Load(out _);
        var attempt = new CompletedAttempt(1, 1, 4000, 6000, clock.GetUtcNow());
        var first = archive.WithAttempts([attempt]);
        Check(store.TrySave(first, out var error) && error is null, "First save creates recovery copies");
        byte[] firstBytes = File.ReadAllBytes(path);
        string firstDaily = Path.Combine(store.BackupDirectoryPath, "2027-01-01.json");
        Check(File.ReadAllBytes(store.BackupFilePath).SequenceEqual(firstBytes) &&
            File.ReadAllBytes(firstDaily).SequenceEqual(firstBytes), "Initial recovery copies match saved archive");
        var edited = first.WithAttempts([attempt with { Label = "Edited" }]);
        Check(store.TrySave(edited, out _) &&
            new AttemptHistoryStore(store.BackupFilePath).Load(out _).Active.Attempts.Single() == attempt,
            "Previous snapshot survives edit");
        Check(File.ReadAllBytes(firstDaily).SequenceEqual(firstBytes), "Daily recovery point is not overwritten");
        string unrelated = Path.Combine(store.BackupDirectoryPath, "notes.txt");
        File.WriteAllText(unrelated, "keep");
        for (int i = 0; i < 8; i++)
        {
            clock.AdvanceDay();
            Check(store.TrySave(edited, out _), "Save across UTC day boundary");
        }
        Check(Directory.GetFiles(store.BackupDirectoryPath, "*.json").Length == 7 &&
            !File.Exists(firstDaily) && File.Exists(unrelated), "Retain seven daily snapshots without deleting unrelated files");
        byte[] before = File.ReadAllBytes(path);
        byte[] backup = File.ReadAllBytes(store.BackupFilePath);
        File.WriteAllText(path, "{broken");
        Check(!store.TrySave(first, out _) && File.ReadAllText(path) == "{broken" &&
            File.ReadAllBytes(store.BackupFilePath).SequenceEqual(backup), "Corrupt current file cannot poison recovery point");
        File.WriteAllBytes(path, before);
        File.Delete(store.BackupFilePath);
        Directory.CreateDirectory(store.BackupFilePath);
        Check(!store.TrySave(first, out _) && File.ReadAllBytes(path).SequenceEqual(before),
            "Failed backup leaves original primary intact");
        Directory.Delete(store.BackupFilePath);
        Check(store.TrySave(first, out _), "Retry after backup failure succeeds");
        Check(!Directory.EnumerateFiles(directory, "*.tmp", SearchOption.AllDirectories).Any(), "Backup temp files cleaned");
        if (!OperatingSystem.IsWindows())
        {
            string alias = Path.Combine(directory, "backup-alias.csv");
            File.CreateSymbolicLink(alias, store.BackupFilePath);
            Check(!ExportDestination.IsAllowed(alias, "csv", store.BackupFilePath, store.BackupDirectoryPath),
                "Export rejects rolling backup alias");
            File.Delete(alias);
            File.CreateSymbolicLink(alias, Directory.GetFiles(store.BackupDirectoryPath, "*.json").First());
            Check(!ExportDestination.IsAllowed(alias, "csv", store.BackupFilePath, store.BackupDirectoryPath),
                "Export rejects daily backup alias");
            File.Delete(alias);
        }
    }

    private static byte[] Frame(int id, int ms)
    {
        static byte Bcd(int n) => (byte)((n / 10 << 4) | n % 10);
        return [0xBA, (byte)id, Bcd(ms / 10000), Bcd(ms / 100 % 100), Bcd(ms % 100)];
    }

    private static void CheckEndurance(string directory)
    {
        var clock = new ManualClock();
        var live = new TimingSession(false, clock);
        var demo = new DemoSession(clock);
        var random = new Random(470);
        Lv470ProtocolDecoder parser = new();
        string path = Path.Combine(directory, "endurance.json");
        var store = new AttemptHistoryStore(path);
        var archive = store.Load(out var error);
        Check(error is null, "Empty endurance archive");
        var modes = new (LaneMode Mode, byte Wire)[]
        {
            (LaneMode.OneAttack, 0x3A), (LaneMode.TwoAttacks, 0x3C), (LaneMode.OneLane, 0x31),
            (LaneMode.TwoLanes, 0x32), (LaneMode.ThreeLanes, 0x33), (LaneMode.FourLanes, 0x34)
        };

        void Feed(params byte[] bytes)
        {
            for (int offset = 0; offset < bytes.Length;)
            {
                int count = Math.Min(bytes.Length - offset, random.Next(1, 8));
                live.Receive(parser.Feed(bytes.AsSpan(offset, count)));
                offset += count;
            }
        }

        for (int run = 0; run < 360; run++)
        {
            var (mode, wire) = modes[run % modes.Length];
            if (run % 12 == 0)
            {
                live.Disconnect();
                parser = new();
                live.BeginConnection();
                live.PortOpened();
            }
            Feed(0x5A, wire, 0xA1, 0xAE, 0xAD, 0xA3, 0xA6, 0xA9, 0xAA, 0xD0);
            Check(live.Configuration?.Mode == mode, "Endurance mode synchronization");
            if (run % 10 == 0)
            {
                Feed(0xAB, 0xAA);
                Check(live.History.Count == run, "Interrupted start not stored");
            }
            live.SetNextAttemptLabel("Test " + run);
            Feed(0xAB);
            int baseTime = 1000 + run * 13;
            var expected = new List<LaneMeasurement>();
            var resultFrames = new List<byte>();
            if (mode == LaneMode.OneAttack)
            {
                int lane = run / modes.Length % 2 + 1;
                bool firstLeft = run / modes.Length % 4 < 2;
                int first = baseTime, final = first + (run % 12 == 0 ? 0 : 2100);
                resultFrames.AddRange(Frame((lane - 1) * 3 + (firstLeft ? 0 : 1), first));
                resultFrames.AddRange(Frame((lane - 1) * 3 + 2, final));
                expected.Add(new(lane, firstLeft ? first : final, firstLeft ? final : first, null));
            }
            else if (mode == LaneMode.TwoAttacks)
            {
                resultFrames.AddRange(Frame(1, baseTime));
                resultFrames.AddRange(Frame(3, baseTime + 50));
                resultFrames.AddRange(Frame(5, baseTime + 1000));
                resultFrames.AddRange(Frame(2, baseTime + 2000));
                expected.Add(new(1, baseTime + 2000, baseTime, null));
                expected.Add(new(2, baseTime + 50, baseTime + 1000, null));
            }
            else
            {
                int count = TimingModes.RelayLaneCount(mode), finish = 0;
                foreach (int lane in Enumerable.Range(1, count).OrderBy(_ => random.Next()))
                {
                    int time = baseTime + finish++ * 1000;
                    resultFrames.AddRange(Frame(lane + 5, time));
                    expected.Add(new(lane, null, null, time));
                }
            }
            clock.Advance(20000);
            Feed(resultFrames.ToArray());
            Feed(resultFrames.ToArray()); // duplicate capture after completion
            Check(live.Phase == AttemptPhase.Complete && live.History.Count == run + 1, "Exactly one completion per start");
            var attempt = live.History[^1];
            var captured = attempt.LaneResults ?? [new LaneMeasurement(attempt.Lane, attempt.LeftMilliseconds, attempt.RightMilliseconds, null)];
            Check(attempt.Mode == mode && attempt.Label == "Test " + run &&
                captured.OrderBy(l => l.Lane).SequenceEqual(expected.OrderBy(l => l.Lane)),
                "All captured integer values and lane assignments match");
            Feed(0xAA);
            Check(live.Events.Count <= 500, "Diagnostic log stays bounded");

            Check(demo.SelectMode(mode) && demo.StartReplay(), "Start independent simulation");
            clock.Advance(5000);
            demo.AdvanceReplay();
            clock.Advance(20000);
            demo.AdvanceReplay();
            Check(demo.History.Count == run + 1 && live.History.Count == run + 1,
                "Simulation remains separate under repeated mode changes");

            if ((run + 1) % 30 == 0)
            {
                archive = archive.WithAttempts(live.History);
                Check(store.TrySave(archive, out error) && error is null, "Save endurance checkpoint");
                var reload = new AttemptHistoryStore(path).Load(out error);
                Check(error is null && reload.Active.Attempts.Length == run + 1 &&
                    SessionExports.ResultsCsv(reload.Active.Attempts, false) == SessionExports.ResultsCsv(live.History, false),
                    "Reload preserves exact complete CSV and record count");
            }
        }
        Check(live.History.Count == 360 && demo.History.Count == 360 && live.Events.Count == 500,
            "All 360 mixed-mode captures and separate simulations complete");
        byte[] before = File.ReadAllBytes(path);
        var invalid = archive.WithAttempts([archive.Active.Attempts[0], archive.Active.Attempts[0]]);
        Check(!store.TrySave(invalid, out _) && File.ReadAllBytes(path).SequenceEqual(before),
            "Rejected invalid archive preserves last valid checkpoint");
        Console.WriteLine("Beta endurance: 360 live decoder captures, 360 separate simulations, 12 durable reloads.");
    }
}
