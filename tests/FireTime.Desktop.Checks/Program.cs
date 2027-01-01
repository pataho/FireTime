// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using FireTime.Core;
using FireTime.Desktop;
using FireTime.Protocol;

internal static class Program
{
    public static void Main(string[] args)
    {
        Console.WriteLine("Starting Avalonia headless session.");
        using var session = HeadlessUnitTestSession.StartNew(typeof(FireTimeApp));
        bool performance = args.Contains("--performance", StringComparer.Ordinal);
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(performance ? 8 : 3));
        Console.WriteLine("Headless session started; dispatching checks.");
        session.Dispatch(() =>
        {
            if (performance)
            {
                RunPerformance();
                return;
            }
            RunComboBoxStyle(false);
            RunComboBoxStyle(true);
            RunSerialQueue();
            RunSerialShutdown();
            RunDisconnectedResults();
            RunRelayDataError();
            RunSlowSerialStop();
            RunHistoryPaging(false);
            RunHistoryPaging(true);
            foreach (bool english in new[] { false, true })
            foreach (bool light in new[] { false, true })
                RunDesktop(english, light);
        }, timeout.Token).GetAwaiter().GetResult();
        Console.WriteLine(performance ? "All FireTime headless performance scenarios passed." : "All FireTime desktop control-tree checks passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            Console.Error.WriteLine(message);
            throw new InvalidOperationException(message);
        }
    }

    // Drain layout/input work without continuously draining background render jobs.
    private static void Pump() => Dispatcher.UIThread.RunJobs(DispatcherPriority.Loaded);

    private static bool Visible(Visual item) => item.IsVisible &&
        item.GetVisualAncestors().All(parent => parent.IsVisible);

    private static string[] Texts(Window root) => root.GetVisualDescendants().OfType<TextBlock>()
        .Where(Visible).Select(t => !string.IsNullOrEmpty(t.Text) ? t.Text : string.Concat(t.Inlines?.OfType<Run>().Select(run => run.Text) ?? []))
        .Where(t => !string.IsNullOrEmpty(t)).ToArray();

    private static void Has(Window root, string value, string context) =>
        Check(Texts(root).Any(t => t.Contains(value, StringComparison.Ordinal)), $"{context}: missing '{value}'");

    private static void Count(Window root, string value, int expected, string context) =>
        Check(Texts(root).Count(t => t == value) == expected, $"{context}: expected {expected} instances of '{value}'");

    private static T ControlNamed<T>(Window root, string label) where T : Control =>
        root.GetVisualDescendants().OfType<T>().FirstOrDefault(c =>
            Visible(c) && AutomationProperties.GetName(c) == label) ??
        throw new InvalidOperationException($"Missing {typeof(T).Name}: {label}");

    private static void CheckAdjacentRows(Window root, string firstAction, string nextText, string context)
    {
        var action = ControlNamed<Button>(root, firstAction);
        var text = root.GetVisualDescendants().OfType<TextBlock>()
            .First(t => Visible(t) && t.Text == nextText);
        var stack = action.GetVisualAncestors().OfType<StackPanel>()
            .First(p => text.GetVisualAncestors().Contains(p));
        var first = action.GetVisualAncestors().OfType<Control>()
            .Prepend(action).First(c => stack.Children.Contains(c));
        var next = text.GetVisualAncestors().OfType<Control>()
            .Prepend(text).First(c => stack.Children.Contains(c));
        int start = stack.Children.IndexOf(first);
        int end = stack.Children.IndexOf(next);
        Check(end > start && !stack.Children.Skip(start + 1).Take(end - start - 1).Any(c => c.IsVisible),
            context + ": no visible blank status rows");
    }

    private static void Click(Window root, string label)
    {
        var button = ControlNamed<Button>(root, label);
        Check(button.IsEnabled, $"Disabled button: {label}");
        Console.WriteLine($"Click: {label}");
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Console.WriteLine($"Click handler returned: {label}");
        Pump();
        Console.WriteLine($"Click layout completed: {label}");
        foreach (var picker in root.GetVisualDescendants().OfType<ComboBox>().Where(Visible))
            Check(picker.Resources.ContainsKey("ComboBoxDropDownBackground"), $"Unstyled dropdown after {label}");
    }

    private static string Local(bool english, string cs, string en) => english ? en : cs;
    private static string Time(bool english, string value) => english ? value : value.Replace('.', ',');

    private static void RunComboBoxStyle(bool light)
    {
        var palette = new Palette(light);
        var picker = ControlDesign.StyleComboBox(new ComboBox
        {
            ItemsSource = Enumerable.Range(1, 30).Select(i => $"Session {i}").ToArray(),
            SelectedIndex = 0
        }, palette);
        Check(picker.MaxDropDownHeight == 280 && picker.CornerRadius.Equals(new CornerRadius(8)), "Dropdown layout");
        Check(Equals(picker.Resources["ComboBoxDropDownBackground"], palette.Surface), "Dropdown palette");
        Check(Equals(picker.Resources["ComboBoxItemForegroundSelected"], palette.Accent), "Selected item palette");
        Check(picker.ItemTemplate is not null, "Long names wrap");
        Check(picker.HorizontalAlignment == HorizontalAlignment.Left &&
            picker.HorizontalContentAlignment == HorizontalAlignment.Left, "Dropdown sizes to content and aligns left");
        picker.SelectedIndex = 29;
        Check(Equals(picker.SelectedItem, "Session 30"), "Dropdown selection");
        var compact = ControlDesign.StyleComboBox(new ComboBox { MaxDropDownHeight = 200, Width = 76 }, palette, compact: true);
        Check(compact.MaxDropDownHeight == 200 && compact.Width == 76, "Compact pagination preserved");
    }

    private static void RunDesktop(bool english, bool light)
    {
        string path = Path.Combine(Path.GetTempPath(), "firetime-ui-" + Guid.NewGuid().ToString("N"));
        var store = new AppPreferenceStore(Path.Combine(path, "settings.json"));
        var historyStore = new AttemptHistoryStore(Path.Combine(path, "results.json"));
        var language = english ? UiText.EnglishLanguage : UiText.DefaultLanguage;
        Check(store.TrySave(new AppPreferences { Language = language, LightTheme = light,
            DiagnosticsEnabled = true, ShowAttemptLabel = true }, out _), "Seed isolated settings");
        var clock = new TestClock();
        var demo = new DemoSession(clock);
        var window = new MainWindow(store, historyStore, demo, false);
        string T(string cs, string en) => Local(english, cs, en);
        string F(string value) => Time(english, value);
        string context = $"{language}/{(light ? "light" : "dark")}";
        Console.WriteLine($"Starting {context}.");
        try
        {
            Console.WriteLine("Showing main window.");
            window.Show();
            Console.WriteLine("Main window shown; pumping dispatcher.");
            Pump();
            Console.WriteLine("Initial dispatcher pump completed.");
            Has(window, T("Režim měření se zobrazí po načtení konfigurace časomíry.",
                "The timing mode will appear after the timer configuration is received."), context);
            Has(window, "  ·  " + ApplicationVersion.Display, context + "/navigation version");
            Check(!Texts(window).Any(t => t.Contains("0.2 alpha", StringComparison.Ordinal)), context + "/no stale alpha label");
            Check(ApplicationVersion.Display == ApplicationVersion.Informational.Split('+', 2)[0], context + "/version excludes build metadata");
            Count(window, "—", 0, context + "/unsynchronized");
            Check(Presentation.Estimate(999999) == F("999.99") &&
                Presentation.Estimate(999995) == F("999.99") &&
                Presentation.Time(999999) == F("999.999"), context + "/estimate ceiling preserves exact captured value");
            Click(window, T("Výsledky", "Results"));
            string emptyResult = T("Zatím žádný dokončený pokus.", "No completed attempts yet.");
            string csvExport = L.T("Exportovat CSV");
            CheckAdjacentRows(window, csvExport, emptyResult, context + "/compact results");
            long oldExport = window.SetExportStatus("Results", T("Export uložen.", "Export saved."));
            Has(window, T("Export uložen.", "Export saved."), context);
            long newExport = window.SetExportStatus("Results", T("Export uložen.", "Export saved."));
            window.ExpireExportStatus(oldExport);
            Has(window, T("Export uložen.", "Export saved."), context + "/newer export retained");
            window.ExpireExportStatus(newExport);
            Count(window, T("Export uložen.", "Export saved."), 0, context + "/export expired");
            CheckAdjacentRows(window, csvExport, emptyResult, context + "/results after expiry");
            window.SetExportStatus("Results", T("Export uložen.", "Export saved."));
            Click(window, T("Přehled", "Dashboard"));
            Click(window, T("Výsledky", "Results"));
            Count(window, T("Export uložen.", "Export saved."), 0, context + "/navigation clears success");
            long failedExport = window.SetExportStatus("Results", "test export error", true);
            window.ExpireExportStatus(failedExport);
            Has(window, "test export error", context + "/error retained");
            window.SetExportStatus("Results", null);
            CheckAdjacentRows(window, csvExport, emptyResult, context + "/results after error cleared");
            Click(window, T("Diagnostika", "Diagnostics"));
            string copyHint = L.T("Označ text myší a použij Ctrl+C.");
            // The diagnostic privacy hint is intentional; the gap after it is not.
            var privacyHint = window.GetVisualDescendants().OfType<TextBlock>()
                .First(t => Visible(t) && t.Text == L.T("Soubor obsahuje přijatá HEX data. Před sdílením jej zkontroluj."));
            var diagnosticPage = privacyHint.GetVisualAncestors().OfType<StackPanel>()
                .First(p => p.Children.Contains(privacyHint));
            int privacyIndex = diagnosticPage.Children.IndexOf(privacyHint);
            Check(diagnosticPage.Children.Skip(privacyIndex + 1).First(c => c.IsVisible) is Grid,
                context + "/compact diagnostics");
            long diagnosticStatus = window.SetExportStatus("Diagnostics", L.T("Export uložen."));
            Has(window, L.T("Export uložen."), context + "/diagnostics export");
            window.ExpireExportStatus(diagnosticStatus);
            Check(diagnosticPage.Children.Skip(privacyIndex + 1).First(c => c.IsVisible) is Grid,
                context + "/diagnostics after expiry");
            Has(window, copyHint, context + "/copy hint retained");
            Click(window, T("Nastavení", "Settings"));
            Has(window, T("Jazyk aplikace", "Application language"), context);
            Click(window, T("Simulace", "Simulation"));
            Click(window, T("Přehled", "Dashboard"));

            var modes = new (LaneMode Mode, string Name, int Cards, string[] Partial, string[] Final)[]
            {
                (LaneMode.OneLane, T("Jedna dráha", "One lane"), 1, ["6.000"], ["6.000"]),
                (LaneMode.TwoLanes, T("Dvě dráhy", "Two lanes"), 2, ["6.000"], ["6.000", "8.000"]),
                (LaneMode.ThreeLanes, T("Tři dráhy", "Three lanes"), 3, ["6.000"], ["6.000", "8.000", "10.000"]),
                (LaneMode.FourLanes, T("Čtyři dráhy", "Four lanes"), 4, ["6.000"], ["6.000", "8.000", "10.000", "12.000"]),
                (LaneMode.OneAttack, T("Jeden útok", "One attack"), 2, ["6.808"], ["6.808", "12.814"]),
                (LaneMode.TwoAttacks, T("Dva útoky", "Two attacks"), 4, ["5.200", "6.500"], ["5.200", "6.500", "10.400", "12.814"])
            };
            foreach (var mode in modes)
            {
                string scenario = context + "/" + mode.Mode;
                Console.WriteLine($"Starting {scenario}.");
                // Exercise both the normal and compact layout with real control trees.
                window.Width = mode.Cards > 2 ? 800 : 1280;
                window.Height = mode.Cards > 2 ? 600 : 820;
                Console.WriteLine($"{scenario}: applying layout.");
                Pump();
                Console.WriteLine($"{scenario}: layout ready.");
                var picker = ControlNamed<ComboBox>(window, T("Režim simulace", "Simulation mode"));
                var entries = picker.ItemsSource!.Cast<string>().ToArray();
                Check(entries.Length == 6, scenario + ": all modes available");
                int index = Array.IndexOf(entries, mode.Name);
                Check(index >= 0, scenario + ": mode localized");
                Console.WriteLine($"{scenario}: selecting mode.");
                picker.SelectedIndex = index;
                Pump();
                Console.WriteLine($"{scenario}: mode selected.");
                Check(demo.Configuration?.Mode == mode.Mode, scenario + ": picker changes simulated mode");
                Count(window, "—", mode.Cards, scenario + "/ready");
                Has(window, T("Stav terčů", "Target status"), scenario);
                Click(window, T("Ukázat chybu terčů", "Show target error"));
                Has(window, T("Chyba", "Error"), scenario + "/target fault");
                Click(window, T("Obnovit stav terčů", "Restore target status"));

                bool relay = mode.Mode is LaneMode.OneLane or LaneMode.TwoLanes or LaneMode.ThreeLanes or LaneMode.FourLanes;
                var display = new ScoreboardWindow(demo, DisplayKind.Both, new(FollowTimerLabels: false));
                var fixedDisplay = new ScoreboardWindow(demo, DisplayKind.Both, new(FollowTimerLabels: false),
                    mode.Mode == LaneMode.OneAttack ? null : 1);
                int historyBefore = demo.History.Count;
                try
                {
                    Console.WriteLine($"{scenario}: showing scoreboards.");
                    display.Show();
                    fixedDisplay.Show();
                    Pump();
                    Console.WriteLine($"{scenario}: scoreboards ready.");
                    if (mode.Mode != LaneMode.OneAttack)
                    {
                        Check(display.Title == T("FireTime — Všechny dráhy", "FireTime — All lanes"),
                            scenario + ": combined display title matches mode");
                        Check(fixedDisplay.Title == T("FireTime — Dráha 1", "FireTime — Lane 1"),
                            scenario + ": lane display title matches mode");
                    }
                    Click(window, T("Spustit simulaci", "Start simulation"));
                    Has(window, T("Příprava probíhá", "Preparation in progress"), scenario);
                    Has(display, "2:59", scenario + "/display preparation");
                    clock.Advance(5000);
                    window.Tick();
                    clock.Advance(2500);
                    window.Tick();
                    display.RefreshTiming(demo.GetTimingSnapshot());
                    fixedDisplay.RefreshTiming(demo.GetTimingSnapshot());
                    Pump();
                    Count(window, F("2.50"), mode.Cards, scenario + "/running");
                    Count(display, F("2.50"), relay ? 1 : mode.Cards, scenario + "/display running");
                    Count(fixedDisplay, F("2.50"), relay ? 1 : 2, scenario + "/lane display running");
                    // At seven seconds the first capture(s) have arrived; unfinished fields keep running.
                    clock.Advance(4500);
                    window.Tick();
                    display.RefreshTiming(demo.GetTimingSnapshot());
                    fixedDisplay.RefreshTiming(demo.GetTimingSnapshot());
                    Pump();
                    foreach (string value in mode.Partial)
                    {
                        Count(window, F(value), 1, scenario + "/partial");
                        Count(display, F(value), 1, scenario + "/display partial");
                    }
                    Count(window, F("7.00"), mode.Cards - mode.Partial.Length, scenario + "/remaining running");
                    Check(demo.History.Count == historyBefore + (mode.Mode == LaneMode.OneLane ? 1 : 0),
                        scenario + ": only a completed attempt enters history");

                    clock.Advance(6000);
                    window.Tick();
                    display.RefreshTiming(demo.GetTimingSnapshot());
                    fixedDisplay.RefreshTiming(demo.GetTimingSnapshot());
                    Pump();
                    Has(window, T("Pokus dokončen", "Attempt completed"), scenario);
                    Has(display, T("Pokus dokončen", "Attempt completed"), scenario + "/display phase");
                    foreach (string value in mode.Final)
                    {
                        Count(window, F(value), 1, scenario + "/finished");
                        Count(display, F(value), 1, scenario + "/display finished");
                    }
                    Check(demo.History.Count == historyBefore + 1, scenario + ": one history record");
                    Count(window, T("Výsledný čas", "Final time"), relay ? mode.Cards : mode.Cards / 2,
                        scenario + "/decisive results");
                    Click(window, T("Výsledky", "Results"));
                    Has(window, T("Pokus", "Attempt"), scenario + "/results header");
                    foreach (string value in mode.Final)
                        Has(window, F(value), scenario + "/history value");
                    Click(window, T("Displeje", "Displays"));
                    Has(window, T("Nový virtuální displej", "New virtual display"), scenario);
                    Click(window, T("Diagnostika", "Diagnostics"));
                    Has(window, T("Start měření", "Measurement start"), scenario + "/diagnostics");
                    Click(window, T("Přehled", "Dashboard"));
                    Click(window, T("Reset simulace", "Reset simulation"));
                    Count(window, "—", mode.Cards, scenario + "/reset");
                    Check(demo.History.Count == historyBefore + 1, scenario + ": reset retains result");
                }
                finally
                {
                    fixedDisplay.Close();
                    display.Close();
                    Pump();
                }
            }

            // Changing the preference updates storage, not the existing active UI or session.
            Click(window, T("Spustit simulaci", "Start simulation"));
            clock.Advance(5000);
            window.Tick();
            Check(demo.Phase == AttemptPhase.Running, context + ": active simulation before changing language");
            Click(window, T("Nastavení", "Settings"));
            var languagePicker = ControlNamed<ComboBox>(window, T("Jazyk aplikace", "Application language"));
            languagePicker.SelectedIndex = english ? 0 : 1;
            Pump();
            var saved = store.Load(out var error);
            Check(error is null && saved.Language == (english ? UiText.DefaultLanguage : UiText.EnglishLanguage),
                context + ": language persisted");
            Check(L.Current.Language == language && demo.History.Count == 6 && demo.Phase == AttemptPhase.Running && demo.ReplayActive, context + ": no live language/session reset");
            Has(window, T("Změna jazyka se projeví po restartu aplikace.",
                "The language change takes effect after restarting the application."), context);
            clock.Advance(13000);
            window.Tick();
            Check(demo.Phase == AttemptPhase.Complete && demo.History.Count == 7, context + ": measurement completes after saving language");
            Check(!File.Exists(Path.Combine(path, "results.json")), context + ": simulated results never persisted");
            Console.WriteLine($"Passed {context}: six modes, displays, pages and preference selection.");
        }
        finally
        {
            window.Close();
            Pump();
            Directory.Delete(path, true);
        }
    }

    private static void RunSerialQueue()
    {
        var scheduled = new Queue<Action>();
        var callbacks = new SerialCallbackQueue(scheduled.Enqueue);
        var delivered = new List<int>();
        for (int i = 0; i < 100; i++)
        {
            int value = i;
            callbacks.Enqueue(() => delivered.Add(value));
        }
        Check(scheduled.Count == 1, "One dispatcher callback scheduled for a burst");
        scheduled.Dequeue()();
        Check(delivered.Count == 32 && scheduled.Count == 1, "Serial drain yields after a bounded slice");
        callbacks.Drain();
        Check(delivered.SequenceEqual(Enumerable.Range(0, 100)), "Final drain preserves FIFO order");
        scheduled.Dequeue()();
        Check(delivered.Count == 100, "Previously scheduled drain cannot redeliver events");
    }

    private static void RunSerialShutdown()
    {
        string path = Path.Combine(Path.GetTempPath(), "firetime-shutdown-" + Guid.NewGuid().ToString("N"));
        var preferences = new AppPreferenceStore(Path.Combine(path, "settings.json"));
        var archive = new AttemptHistoryStore(Path.Combine(path, "results.json"));
        var window = new MainWindow(preferences, archive, new DemoSession(), false);
        try
        {
            window.Show();
            Pump();

            // The producer has decoded every event, but dispatcher work has not run.
            // Cancellation completes the fake worker synchronously; stop/close must
            // drain before disconnect and persistence, not discard queued events.
            Task Begin(bool complete, bool fault = false)
            {
                var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                window.StartListening(TimingDeviceProfiles.Lv470, "TEST", (_, _, opened, receive, failed, token) =>
                {
                    token.Register(() => done.TrySetResult());
                    opened();
                    var decoder = new Lv470ProtocolDecoder();
                    receive(decoder.Feed([0x5A, 0x3A, 0xA1, 0xAE, 0xAD, 0xA3, 0xA6, 0xA9, 0xAA, 0xAB]));
                    receive(decoder.Feed([0xBA, 0x01, 0x00, 0x68, 0x08]));
                    if (complete)
                    {
                        receive(decoder.Feed([0xBA, 0x02, 0x01, 0x28, 0x14]));
                        receive(decoder.Feed([0xAA]));
                    }
                    if (fault) failed(new IOException("test serial failure"));
                    return done.Task;
                });
                return done.Task;
            }

            var worker = Begin(true);
            Check(!worker.IsCompleted && !File.Exists(Path.Combine(path, "results.json")), "Queued result has not yet been delivered");
            window.StopListeningAsync().GetAwaiter().GetResult();
            var stored = new AttemptHistoryStore(Path.Combine(path, "results.json")).Load(out var error);
            Check(error is null && stored.Active.Attempts.Length == 1 &&
                stored.Active.Attempts[0].ResultMilliseconds == 12814,
                "Stop drains completed serial capture before disconnect");
            Pump(); // the previously posted drain must be harmless
            Has(window, L.T("Poslední dokončený výsledek – časomíra odpojena"), "dashboard retains capture");
            Has(window, Presentation.Time(12814), "dashboard shows exact capture");
            Begin(false);
            window.StopListeningAsync().GetAwaiter().GetResult();
            Check(new AttemptHistoryStore(Path.Combine(path, "results.json")).Load(out _).Active.Attempts.Length == 1,
                "Stop does not persist a partial capture");
            Pump();
            Count(window, L.T("Poslední dokončený výsledek – časomíra odpojena"), 0, "incomplete disconnect is not a completed result");
            Begin(true, fault: true);
            window.Close();
            Pump();
            stored = new AttemptHistoryStore(Path.Combine(path, "results.json")).Load(out error);
            Check(error is null && stored.Active.Attempts.Length == 2 &&
                stored.Active.Attempts[1].ResultMilliseconds == 12814 &&
                stored.Active.Attempts[1].Number == 3,
                "Close drains completed capture before fault and shutdown without duplicate records");
        }
        finally
        {
            if (window.IsVisible) window.Close();
            Pump();
            if (Directory.Exists(path)) Directory.Delete(path, true);
        }
    }

    private static void RunRelayDataError()
    {
        var live = new TimingSession(false);
        live.BeginConnection(TimingDeviceProfiles.Lv470);
        live.PortOpened();
        var decoder = new Lv470ProtocolDecoder();
        void Feed(params byte[] bytes) => live.Receive(decoder.Feed(bytes));
        Feed(0x5A, 0x32, 0xA1, 0xAE, 0xAD, 0xA3, 0xA6, 0xA9, 0xAA, 0xAB);
        var all = new ScoreboardWindow(live, DisplayKind.Both, new());
        var fixedLane = new ScoreboardWindow(live, DisplayKind.Both, new(), 1);
        bool Highlight(Window window) => window.GetVisualDescendants().OfType<Border>().Any(b =>
            Visible(b) && b.Background is Avalonia.Media.ISolidColorBrush brush &&
            brush.Color == Avalonia.Media.Color.Parse("#12663D"));
        try
        {
            all.Show(); fixedLane.Show(); Pump();
            Feed(0xBA, 0x06, 0x00, 0x60, 0x00);
            Pump();
            Check(live.IsRelayResult(1) && Highlight(all) && Highlight(fixedLane), "Running relay capture highlighted in both views");
            Feed(0xBA, 0x06, 0x00, 0x60, 0x01);
            Pump();
            Check(live.Phase == AttemptPhase.DataError && !live.IsRelayResult(1) &&
                !Highlight(all) && !Highlight(fixedLane) && live.History.Count == 0,
                "Conflicting lane capture clears result highlight without recording invalid result");
            Feed(0xAA, 0xAB, 0xBA, 0x06, 0x00, 0x60, 0x00, 0xBA, 0x07, 0x00, 0x70, 0x00);
            Pump();
            Check(live.Phase == AttemptPhase.Complete && Highlight(all) && Highlight(fixedLane), "Valid completion restores highlight");
            Feed(0xA5); Pump();
            Check(Highlight(all) && Highlight(fixedLane), "Recall retains valid highlight");
        }
        finally { all.Close(); fixedLane.Close(); Pump(); }
    }

    private static void RunSlowSerialStop()
    {
        string path = Path.Combine(Path.GetTempPath(), "firetime-slow-stop-" + Guid.NewGuid().ToString("N"));
        var store = new AttemptHistoryStore(Path.Combine(path, "results.json"));
        var window = new MainWindow(new AppPreferenceStore(Path.Combine(path, "settings.json")), store, new DemoSession(), false)
        { SerialStopWarningDelay = TimeSpan.Zero };
        var worker = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            window.Show(); Pump();
            int starts = 0;
            MainWindow.SerialListen listen = (_, _, opened, receive, _, _) =>
            {
                starts++;
                opened();
                var decoder = new Lv470ProtocolDecoder();
                receive(decoder.Feed([0x5A, 0x3A, 0xA1, 0xAE, 0xAD, 0xA3, 0xA6, 0xA9, 0xAA, 0xAB,
                    0xBA, 0x01, 0x00, 0x68, 0x08, 0xBA, 0x02, 0x01, 0x28, 0x14]));
                receive(decoder.Feed([0xAA, 0xAB, 0xBA, 0x01, 0x00, 0x68, 0x08, 0xBA, 0x02, 0x01, 0x28, 0x14]));
                return worker.Task;
            };
            window.StartListening(TimingDeviceProfiles.Lv470, "TEST", listen);
            var stopping = window.StopListeningAsync();
            Pump();
            Check(!stopping.IsCompleted, "Slow stop waits for actual worker release");
            Has(window, L.T("Časomíra se stále odpojuje. Počkej na uvolnění portu; pokud ovladač nereaguje, odpoj USB adaptér."), "slow stop warning");
            window.StartListening(TimingDeviceProfiles.Lv470, "TEST", listen);
            Check(starts == 1, "Cannot reopen while worker still owns port");
            worker.TrySetResult();
            var timer = Stopwatch.StartNew();
            while (!stopping.IsCompleted && timer.Elapsed < TimeSpan.FromSeconds(5))
            {
                Dispatcher.UIThread.RunJobs(DispatcherPriority.Input);
                Thread.Sleep(1);
            }
            Check(stopping.IsCompletedSuccessfully, "Slow stop completes after driver releases");
            Check(store.Load(out _).Active.Attempts.Select(a => a.ResultMilliseconds).SequenceEqual(new[] { 12814, 12814 }),
                "Slow stop persists all accepted captures before disconnect");
        }
        finally
        {
            worker.TrySetResult();
            window.Close(); Pump();
            if (Directory.Exists(path)) Directory.Delete(path, true);
        }
    }

    private static void RunDisconnectedResults()
    {
        // Use the receive path, not restored history or simulated elapsed values.
        foreach (byte modeByte in new byte[] { 0x3A, 0x3C, 0x31, 0x32, 0x33, 0x34 })
        {
            var live = new TimingSession(false);
            live.BeginConnection(TimingDeviceProfiles.Lv470);
            live.PortOpened();
            var decoder = new Lv470ProtocolDecoder();
            void Feed(params byte[] bytes) => live.Receive(decoder.Feed(bytes));
            Feed(0x5A, modeByte, 0xA1, 0xAE, 0xAD, 0xA3, 0xA6, 0xA9, 0xAA, 0xAB);
            if (modeByte is 0x3A or 0x3C)
            {
                Feed(0xBA, 0x01, 0x00, 0x68, 0x08);
                Feed(0xBA, 0x02, 0x01, 0x28, 0x14);
                if (modeByte == 0x3C)
                {
                    Feed(0xBA, 0x04, 0x00, 0x70, 0x00);
                    Feed(0xBA, 0x05, 0x01, 0x30, 0x00);
                }
            }
            else
                for (int lane = 1; lane <= (modeByte & 0x0F); lane++)
                    Feed(0xBA, (byte)(0x05 + lane), 0x00, 0x60, (byte)lane);
            Check(live.Phase == AttemptPhase.Complete, $"Mode {modeByte:X2}: completed capture");
            var expected = live.History.Single();
            var display = new ScoreboardWindow(live, DisplayKind.Both, new(FollowTimerLabels: false));
            display.Show();
            Pump();
            try
            {
                live.Disconnect("test fault");
                Pump();
                Check(ReferenceEquals(expected, live.DisconnectedResult) && live.Configuration is null &&
                    live.Phase == AttemptPhase.Unknown && live.GetTimingSnapshot().ElapsedMilliseconds is null &&
                    live.History.Count == 1, $"Mode {modeByte:X2}: stale display only");
                Has(display, L.T("Poslední dokončený výsledek – časomíra odpojena"), "scoreboard disconnect marker");
                foreach (var lane in Presentation.CapturedLanes(expected))
                {
                    if (lane.LeftMilliseconds is int left) Has(display, Presentation.Time(left), "retained left");
                    if (lane.RightMilliseconds is int right) Has(display, Presentation.Time(right), "retained right");
                    if (lane.RelayMilliseconds is int relay) Has(display, Presentation.Time(relay), "retained relay");
                }
                live.BeginConnection(TimingDeviceProfiles.Lv470);
                Check(live.DisconnectedResult is null && live.History.Count == 1, "New connection clears only stale display");
                Pump();
                Count(display, L.T("Poslední dokončený výsledek – časomíra odpojena"), 0, "scoreboard clears stale marker");
            }
            finally { display.Close(); Pump(); }
        }
    }

    private static void RunHistoryPaging(bool english)
    {
        string path = Path.Combine(Path.GetTempPath(), "firetime-paging-" + Guid.NewGuid().ToString("N"));
        var prefs = new AppPreferenceStore(Path.Combine(path, "settings.json"));
        var store = new AttemptHistoryStore(Path.Combine(path, "results.json"));
        var now = DateTimeOffset.UtcNow;
        CompletedAttempt[] Seed(int count, string label) => Enumerable.Range(1, count)
            .Select(i => new CompletedAttempt(i, 1, 12814, 6808, now, Label: $"{label}-{i:D3}")).ToArray();
        int pageSize = MainWindow.HistoryPageSize;
        var active = Seed(2 * pageSize + 1, "Paging-active");
        var archived = Seed(40 * pageSize - 3, "Paging-archived");
        Check(MainWindow.HistoryPageItems(2, 1).SequenceEqual(new int?[] { 0, 1 }), "Short pager");
        Check(MainWindow.HistoryPageItems(40, 0).SequenceEqual(new int?[] { 0, 1, 2, 3, 4, null, 39 }), "Start pager");
        Check(MainWindow.HistoryPageItems(40, 19).SequenceEqual(new int?[] { 0, null, 18, 19, 20, null, 39 }), "Middle pager");
        Check(MainWindow.HistoryPageItems(40, 39).SequenceEqual(new int?[] { 0, null, 35, 36, 37, 38, 39 }), "End pager");
        var seed = new HistoryArchive(4,
            new(Guid.NewGuid(), "Paging active", ResultSessionKind.Competition, now, null, active),
            [new(Guid.NewGuid(), "Paging archive — " + new string('W', 48), ResultSessionKind.Training, now, now, archived)]);
        Check(prefs.TrySave(new AppPreferences { Language = english ? UiText.EnglishLanguage : UiText.DefaultLanguage }, out _), "Paging preferences");
        Check(store.TrySave(seed, out _), "Paging seed");
        var window = new MainWindow(prefs, store, new DemoSession(), false);
        try
        {
            window.Show();
            Pump();
            Click(window, L.T("Výsledky"));

            void CheckPage(int total, int pageIndex, string label)
            {
                int start = total - pageIndex * pageSize;
                int count = Math.Min(pageSize, start);
                var actual = window.GetVisualDescendants().OfType<Button>().Where(Visible)
                    .Select(AutomationProperties.GetName).ToArray();
                var allEditNames = Enumerable.Range(1, total).Select(i => L.F($"Upravit označení pokusu {i}")).ToHashSet();
                var allDeleteNames = Enumerable.Range(1, total).Select(i => L.F($"Smazat pokus {i}")).ToHashSet();
                var visibleEdit = actual.Where(n => n is not null && allEditNames.Contains(n)).ToArray();
                var visibleDelete = actual.Where(n => n is not null && allDeleteNames.Contains(n)).ToArray();
                var expected = Enumerable.Range(start - count + 1, count).Reverse().ToArray();
                Check(visibleEdit.SequenceEqual(expected.Select(i => L.F($"Upravit označení pokusu {i}"))) &&
                    visibleDelete.SequenceEqual(expected.Select(i => L.F($"Smazat pokus {i}"))),
                    $"Paging {label}: exact bounded newest-first edit/delete controls");
                foreach (int i in expected)
                    Has(window, $"{label}-{i:D3}", "Paging visible attempt");
                Has(window, L.F($"Zobrazeno {pageIndex * pageSize + 1}–{pageIndex * pageSize + count} z {total}"), "Paging range");
                Check(ControlNamed<Button>(window, L.T("Předchozí stránka")).IsEnabled == (pageIndex > 0), "Previous page boundary");
                Check(ControlNamed<Button>(window, L.T("Další stránka")).IsEnabled == (start > pageSize), "Next page boundary");
                int pageCount = (total - 1) / pageSize + 1;
                var allPageNames = Enumerable.Range(1, pageCount).Select(n => L.F($"Stránka {n} z {pageCount}")).ToHashSet();
                var expectedPageNames = MainWindow.HistoryPageItems(pageCount, pageIndex).OfType<int>()
                    .Select(n => L.F($"Stránka {n + 1} z {pageCount}")).ToArray();
                var visiblePageNames = actual.Where(n => n is not null && allPageNames.Contains(n)).ToArray();
                Check(visiblePageNames.Length == expectedPageNames.Length * 2 &&
                    expectedPageNames.All(n => visiblePageNames.Count(name => name == n) == 2),
                    "Both toolbars show the same bounded numbered window");
                string currentName = L.F($"Stránka {pageIndex + 1} z {pageCount}");
                Check(window.GetVisualDescendants().OfType<Button>().Where(Visible)
                    .Count(b => AutomationProperties.GetName(b) == currentName &&
                        AutomationProperties.GetHelpText(b) == L.T("Aktuální stránka")) == 2, "Current page is identified in both toolbars");
                var jumpPickers = window.GetVisualDescendants().OfType<ComboBox>().Where(Visible)
                    .Where(c => AutomationProperties.GetName(c) == L.T("Stránka výsledků")).ToArray();
                Check(jumpPickers.Length == (pageCount > 7 ? 2 : 0),
                    "Direct jump is available on both toolbars only for long histories");
                Check(jumpPickers.All(c => c.SelectedIndex == pageIndex && c.ItemsSource is { } entries &&
                    entries.Cast<object>().Select(n => n.ToString()).SequenceEqual(
                        Enumerable.Range(1, pageCount).Select(n => n.ToString(L.Current.Culture)))),
                    "Both compact direct jump selectors contain only page numbers");
            }

            CheckPage(active.Length, 0, "Paging-active");
            Click(window, L.T("Další stránka"));
            CheckPage(active.Length, 1, "Paging-active");
            Click(window, L.F($"Stránka {3} z {3}"));
            CheckPage(active.Length, 2, "Paging-active");
            Click(window, L.T("Předchozí stránka"));
            CheckPage(active.Length, 1, "Paging-active");

            ComboBox SessionPicker() => window.GetVisualDescendants().OfType<ComboBox>()
                .First(c => Visible(c) && c.ItemsSource?.Cast<object>().Any(item => item.ToString()?.Contains("Paging archive", StringComparison.Ordinal) == true) == true);
            var sessionPicker = SessionPicker();
            Check(sessionPicker.HorizontalAlignment == HorizontalAlignment.Left &&
                sessionPicker.HorizontalContentAlignment == HorizontalAlignment.Left,
                "Results session selector remains left-aligned");
            Check(sessionPicker.Width == 480 && sessionPicker.Height == 38 &&
                sessionPicker.SelectionBoxItemTemplate is not null && sessionPicker.ItemTemplate is not null,
                "Results session selector has stable closed dimensions and separate popup template");
            var activePickerSize = sessionPicker.Bounds.Size;
            Check(activePickerSize.Width > 0 && activePickerSize.Height > 0, "Session selector is laid out");
            sessionPicker.SelectedIndex = 1;
            Pump();
            Check(SessionPicker().Bounds.Size == activePickerSize, "Long archive name does not resize session selector");
            Check(Equals(ToolTip.GetTip(SessionPicker()), SessionPicker().SelectedItem), "Full selected session name is available on hover");
            CheckPage(archived.Length, 0, "Paging-archived");
            Click(window, L.F($"Stránka {40} z {40}"));
            CheckPage(archived.Length, 39, "Paging-archived");
            var pager = ControlNamed<ComboBox>(window, L.T("Stránka výsledků"));
            pager.SelectedIndex = 19;
            Pump();
            CheckPage(archived.Length, 19, "Paging-archived");
            Click(window, L.F($"Stránka {21} z {40}"));
            CheckPage(archived.Length, 20, "Paging-archived");
            SessionPicker().SelectedIndex = 0;
            Pump();
            Check(SessionPicker().Bounds.Size == activePickerSize, "Short active name restores without resizing session selector");
            CheckPage(active.Length, 0, "Paging-active");
            Click(window, L.T("Další stránka"));
            Click(window, L.T("Přehled"));
            Click(window, L.T("Výsledky"));
            CheckPage(active.Length, 0, "Paging-active");
            var loaded = store.Load(out var error);
            Check(error is null && loaded.Active.Attempts.SequenceEqual(active) &&
                loaded.Archived.Single().Attempts.SequenceEqual(archived), "Paging never changes durable data");
            Console.WriteLine($"Passed paging: {L.Current.Language}, active and archived page boundaries, exact card order, full archive preserved.");
        }
        finally
        {
            window.Close();
            Pump();
            Directory.Delete(path, true);
        }
    }

    // Observational timings, not machine-independent pass/fail latency budgets.
    // The real live receive + durable history path is exercised with synthetic LV frames.
    private static void RunPerformance()
    {
        using var process = Process.GetCurrentProcess();
        Console.WriteLine($"PERF environment: {Environment.OSVersion}; .NET {Environment.Version}; CPUs={Environment.ProcessorCount}; headless UI");
        static double Measure(Action action)
        {
            long start = Stopwatch.GetTimestamp();
            action();
            return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        static void Report(int size, string name, List<double> samples)
        {
            var sorted = samples.Order().ToArray();
            Console.WriteLine(FormattableString.Invariant(
                $"PERF n={size} {name}: samples={sorted.Length} median_ms={sorted[sorted.Length / 2]:F2} max_ms={sorted[^1]:F2}"));
        }
        void Memory(int size, string stage)
        {
            process.Refresh();
            Console.WriteLine(FormattableString.Invariant(
                $"PERF n={size} {stage}: working_set_mib={process.WorkingSet64 / 1048576d:F2} managed_mib={GC.GetTotalMemory(false) / 1048576d:F2}"));
        }
        static void Collect()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        foreach (int size in new[] { 100, 500, 1000 })
        {
            Console.WriteLine($"PERF n={size}: {size} active + {size} archived records, 2 displays, diagnostics enabled");
            string dir = Path.Combine(Path.GetTempPath(), "firetime-perf-" + Guid.NewGuid().ToString("N"));
            var prefs = new AppPreferenceStore(Path.Combine(dir, "settings.json"));
            var history = new AttemptHistoryStore(Path.Combine(dir, "results.json"));
            var baseline = new AttemptHistoryStore(Path.Combine(dir, "baseline.json"));
            var now = DateTimeOffset.UtcNow;
            CompletedAttempt[] Seed(string label) => Enumerable.Range(1, size)
                .Select(i => new CompletedAttempt(i, 1, 12814, 6808, now.AddSeconds(-size + i), Label: label)).ToArray();
            var active = Seed("Performance active");
            var archived = Seed("Performance archive");
            var seed = new HistoryArchive(4,
                new(Guid.NewGuid(), "Performance active", ResultSessionKind.Competition, now, null, active),
                [new(Guid.NewGuid(), "Performance archive", ResultSessionKind.Training, now.AddDays(-1), now, archived)]);
            MainWindow window = null!;
            try
            {
                Check(prefs.TrySave(new AppPreferences { Language = UiText.EnglishLanguage, DiagnosticsEnabled = true }, out _), "Performance preferences");
                Check(history.TrySave(seed, out _), "Performance seed archive");
                Check(baseline.TrySave(seed, out _), "Performance warmup write");
                var writes = new List<double>();
                for (int i = 0; i < 5; i++)
                    writes.Add(Measure(() => Check(baseline.TrySave(seed, out _), "Performance durable write")));
                Report(size, "archive_write_flush_replace", writes);
                Collect();
                Memory(size, "before_window");
                int[] gcBefore = Enumerable.Range(0, 3).Select(GC.CollectionCount).ToArray();
                long allocatedBefore = GC.GetTotalAllocatedBytes(true);

                window = new MainWindow(prefs, history, new DemoSession(), false);
                window.Show();
                Pump();
                Action<byte[]>? feed = null;
                void Connect()
                {
                    window.StartListening(TimingDeviceProfiles.Lv470, "PERF", (_, _, opened, receive, _, token) =>
                    {
                        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                        token.Register(() => done.TrySetResult());
                        var decoder = new Lv470ProtocolDecoder();
                        feed = bytes => receive(decoder.Feed(bytes));
                        opened();
                        feed!([0x5A, 0x3A, 0xA1, 0xAE, 0xAD, 0xA3, 0xA6, 0xA9, 0xAA]);
                        return done.Task;
                    });
                    // Serial callbacks are posted at Input priority; the general
                    // layout pump only drains Loaded and higher priorities.
                    Dispatcher.UIThread.RunJobs(DispatcherPriority.Input);
                    Pump();
                }
                void Send(params byte[] bytes)
                {
                    feed!(bytes);
                    Dispatcher.UIThread.RunJobs(DispatcherPriority.Input);
                    Pump();
                }
                double Navigate(string label) => Measure(() =>
                {
                    var button = ControlNamed<Button>(window, label);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Pump();
                });
                Connect();
                Send(Enumerable.Repeat((byte)0xD0, 520).ToArray());
                Click(window, L.T("Displeje"));
                Click(window, L.T("Levý proud"));
                Click(window, L.T("Pravý proud"));
                Click(window, L.T("Přehled"));
                var dashboardCapture = new List<double>();
                var resultsCapture = new List<double>();
                var resultOpen = new List<double>();
                var dashboardOpen = new List<double>();
                var settingsOpen = new List<double>();
                var diagnosticsOpen = new List<double>();
                var archiveOpen = new List<double>();
                var scroll = new List<double>();
                int saved = size;
                void VerifyHistory()
                {
                    var loaded = new AttemptHistoryStore(history.FilePath).Load(out var error);
                    Check(error is null && loaded.Active.Attempts.Length == saved &&
                        loaded.Active.Attempts.Take(size).SequenceEqual(active) &&
                        loaded.Archived.Length == 1 && loaded.Archived[0].Attempts.SequenceEqual(archived),
                        $"PERF n={size}: active and archived history preserved (expected={saved}, actual={loaded.Active.Attempts.Length}, archived={loaded.Archived.Length}, error={error ?? "none"})");
                    Check(loaded.Active.Attempts.Skip(size).Select(a => a.Number).SequenceEqual(Enumerable.Range(size + 1, saved - size)) &&
                        loaded.Active.Attempts.Skip(size).All(a => a.LeftMilliseconds == 12814 && a.RightMilliseconds == 6808),
                        $"PERF n={size}: exact captured times and sequence");
                }
                void Capture(List<double> samples)
                {
                    Send(0xAA, 0xAB, 0xBA, 0x01, 0x00, 0x68, 0x08);
                    // Final decoded result -> UI queue, durable save barrier and headless layout pump.
                    samples.Add(Measure(() => { Send(0xBA, 0x02, 0x01, 0x28, 0x14); window.FlushHistory(); Pump(); }));
                    saved++;
                    VerifyHistory(); // disk reload/validation is outside the timing
                }
                for (int i = 0; i < 5; i++) Capture(dashboardCapture);
                for (int i = 0; i < 5; i++)
                {
                    resultOpen.Add(Navigate(L.T("Výsledky")));
                    Has(window, "Performance active", "Performance active list");
                    var expectedCards = Enumerable.Range(saved - MainWindow.HistoryPageSize + 1, MainWindow.HistoryPageSize)
                        .Select(i => L.F($"Upravit označení pokusu {i}")).ToHashSet();
                    Check(window.GetVisualDescendants().OfType<Button>().Count(b => Visible(b) &&
                        AutomationProperties.GetName(b) is string name && expectedCards.Contains(name)) == MainWindow.HistoryPageSize,
                        "Performance history renders all expected page cards");
                    var picker = window.GetVisualDescendants().OfType<ComboBox>()
                        .First(c => Visible(c) && c.ItemsSource?.Cast<object>().Count() == 2);
                    archiveOpen.Add(Measure(() => { picker.SelectedIndex = 1; Pump(); }));
                    Has(window, "Performance archive", "Performance archive list");
                    // Selection rebuilds the page; find the replacement picker.
                    picker = window.GetVisualDescendants().OfType<ComboBox>()
                        .First(c => Visible(c) && c.ItemsSource?.Cast<object>().Count() == 2);
                    picker.SelectedIndex = 0;
                    Pump();
                    var viewer = window.GetVisualDescendants().OfType<ScrollViewer>()
                        .First(c => c.Content is StackPanel);
                    Check(viewer.Extent.Height > viewer.Viewport.Height, "Performance scrollable history");
                    scroll.Add(Measure(() =>
                    {
                        viewer.Offset = new Vector(0, viewer.Extent.Height - viewer.Viewport.Height);
                        Pump();
                        viewer.Offset = default;
                        Pump();
                    }));
                    Capture(resultsCapture);
                    settingsOpen.Add(Navigate(L.T("Nastavení")));
                    diagnosticsOpen.Add(Navigate(L.T("Diagnostika")));
                    dashboardOpen.Add(Navigate(L.T("Přehled")));
                }
                Report(size, "final_frame_to_save_and_ui_dashboard", dashboardCapture);
                Report(size, "final_frame_to_save_and_ui_results", resultsCapture);
                Report(size, "open_results", resultOpen);
                Report(size, "open_archive", archiveOpen);
                Report(size, "scroll_bottom_and_top", scroll);
                Report(size, "open_settings", settingsOpen);
                Report(size, "open_diagnostics", diagnosticsOpen);
                Report(size, "open_dashboard", dashboardOpen);
                Navigate(L.T("Výsledky"));
                Memory(size, "results_open");
                Console.WriteLine(FormattableString.Invariant(
                    $"PERF n={size} workload: allocated_mib={(GC.GetTotalAllocatedBytes(true) - allocatedBefore) / 1048576d:F2} gc0={GC.CollectionCount(0) - gcBefore[0]} gc1={GC.CollectionCount(1) - gcBefore[1]} gc2={GC.CollectionCount(2) - gcBefore[2]}"));

                Navigate(L.T("Přehled"));
                window.StopListeningAsync().GetAwaiter().GetResult();
                Pump();
                VerifyHistory();
                Connect();
                Capture(dashboardCapture);
                window.StopListeningAsync().GetAwaiter().GetResult();
                Pump();
                window.Close();
                Pump();
                window = new MainWindow(prefs, new AttemptHistoryStore(history.FilePath), new DemoSession(), false);
                window.Show();
                Pump();
                Navigate(L.T("Výsledky"));
                Has(window, "Performance active", "Reopened results");
                VerifyHistory();
                Console.WriteLine($"PERF n={size} integrity=PASS (reconnect + reopen, {saved} active, {size} archived)");
            }
            finally
            {
                if (window is { IsVisible: true })
                {
                    window.StopListeningAsync().GetAwaiter().GetResult();
                    window.Close();
                }
                Pump();
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            window = null!;
            Collect();
            Memory(size, "after_close_and_gc");
        }
    }

    private sealed class TestClock : TimeProvider
    {
        private long timestamp;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => timestamp;
        public override DateTimeOffset GetUtcNow() => DateTimeOffset.UnixEpoch.AddMilliseconds(timestamp);
        public void Advance(long milliseconds) => timestamp += milliseconds;
    }
}
