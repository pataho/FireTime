// Copyright © 2026 Patrik Horák. Original project: https://github.com/pataho/FireTime
// SPDX-License-Identifier: GPL-3.0-only
// Additional terms under GPLv3 section 7: see ADDITIONAL_TERMS.md.

using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Automation;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.Threading;
using FireTime.Core;
using FireTime.Devices;
using FireTime.Protocol;
using static FireTime.Desktop.Presentation;

namespace FireTime.Desktop;

internal sealed partial class MainWindow : Window
{
    private readonly TimingSession liveSession;
    private readonly DemoSession demoSession;
    private TimingSession session;
    private readonly AppPreferenceStore preferenceStore;
    private AppPreferences preferences;
    private string? preferenceError;
    private readonly WindowPlacementTracker mainPlacement;
    private string[] ports = [];
    private string? selectedPort, portListError;
    private bool listingPorts, stopping, closing, slowSerialStop;
    internal TimeSpan SerialStopWarningDelay { get; set; } = TimeSpan.FromSeconds(3);
    private CancellationTokenSource? listenerCancellation;
    private Task? listenerTask;
    private int listenerGeneration;
    private SerialCallbackQueue? listenerCallbacks;
    private bool closeAfterListener;
    private bool ListenerActive => listenerCallbacks is not null || stopping;
    private readonly DispatcherTimer ticker = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly List<ScoreboardWindow> displays = [];
    private Palette palette = new(false);
    private ScrollViewer body = new();
    private string page = "Dashboard";
    private bool light, debug, compact;
    private PixelRect? displayMonitorBounds;
    private string editedDisplayKey = "Both";
    private TextBlock? phaseLabel, preparationLabel, leftNumber, rightNumber, leftSource, rightSource, leftTitle, rightTitle;
    private TextBlock? lastReceivedLabel, copyRefreshNotice, headerStatus, stateSummaryLabel;
    private Border? historyWarning, historySaving, stateCard;
    private bool copyRefreshPending, diagnosticCopyHeld;
    private Panel? resultRefreshActions;
    private SelectableTextBlock? diagnosticLog;
    private object? renderedSessionState;
    private Border? leftCard, rightCard;
    private TextBox? attemptLabelInput;
    private readonly List<(int Lane, AttackSide Side, Border Card, TextBlock Number, TextBlock Source, TextBlock Heading)> multiAttackCards = [];
    private readonly List<(int Lane, Border Card, TextBlock Number, TextBlock Source, TextBlock Heading)> relayCards = [];
    private readonly Dictionary<string, ToggleSwitch> preferenceToggles = new();
    private Button? selectedDisplayKindButton;

    public MainWindow() : this(new AppPreferenceStore(), new AttemptHistoryStore(), new DemoSession(), true) { }

    // The headless desktop checks use isolated stores and a controlled simulation clock.
    internal MainWindow(AppPreferenceStore preferenceStore, AttemptHistoryStore historyStore,
        DemoSession demoSession, bool startBackgroundServices)
    {
        this.preferenceStore = preferenceStore;
        this.historyStore = historyStore;
        this.demoSession = demoSession;
        preferences = preferenceStore.Load(out preferenceError);
        L.Initialize(preferences.Language);
        light = preferences.LightTheme;
        debug = preferences.DiagnosticsEnabled;
        palette = new Palette(light);
        if (Application.Current is { } app)
            app.RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark;
        archive = historyStore.Load(out historyError);
        var restoredHistory = archive.Active.Attempts;
        liveSession = new TimingSession(false, restoredHistory: restoredHistory, restoredSequence: archive.Active.LastDeletedAttemptNumber);
        savedCount = restoredHistory.Length;
        liveSession.Changed += PersistHistory;
        session = liveSession;
        Title = "FireTime";
        Icon = Branding.CreateWindowIcon();
        Width = 1280; Height = 820; MinWidth = 720; MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        mainPlacement = new WindowPlacementTracker(this, preferences.MainWindow);
        Closing += (_, e) =>
        {
            // Stop the worker and deliver accepted serial events before the final save.
            // Re-enter Closing only after the drain; the ordinary unsaved-data guard still applies.
            if (ListenerActive)
            {
                e.Cancel = true;
                closeAfterListener = true;
                if (!stopping) _ = StopListeningAsync();
                return;
            }
            FlushHistory();
            if (UnsavedResults && !allowUnsavedClose)
            {
                e.Cancel = true;
                _ = ConfirmUnsavedCloseAsync();
                return;
            }
            preferences = preferences with { MainWindow = mainPlacement.Snapshot() ?? preferences.MainWindow };
            SavePreferences();
        };
        ticker.Tick += (_, _) => Tick();
        session.Changed += RefreshOnSessionChanged;
        SizeChanged += (_, _) =>
        {
            bool next = Bounds.Width < 1040;
            if (next != compact) { compact = next; BuildShell(); }
        };
        Closed += (_, _) =>
        {
            closing = true;
            listenerGeneration++;
            listenerCancellation?.Cancel();
            listenerCancellation?.Dispose();
            updateCancellation?.Cancel();
            liveSession.Changed -= PersistHistory;
            ticker.Stop();
            session.Changed -= RefreshOnSessionChanged;
            foreach (var display in displays.ToArray()) display.Close();
        };
        BuildShell();
        if (startBackgroundServices)
        {
            ticker.Start();
            _ = RefreshPortsAsync();
        }
    }

    private static string PageTitle(string id) => id switch
    {
        "Dashboard" => L.T("Přehled"),
        "Results" => L.T("Výsledky"),
        "Displays" => L.T("Displeje"),
        "Settings" => L.T("Nastavení"),
        "Diagnostics" => L.T("Diagnostika"),
        _ => id
    };

    private void BuildShell(string? focusNavigation = null, bool preserveScroll = false)
    {
        double previousOffset = preserveScroll ? body.Offset.Y : 0;
        Background = palette.Background;
        var root = new Grid();
        if (compact)
            root.RowDefinitions = new RowDefinitions("Auto,*");
        else
            root.ColumnDefinitions = new ColumnDefinitions("236,*");
        var navigation = Stack(compact ? 8 : 16);
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        brand.Children.Add(new Image { Source = Branding.Logo, Width = 36, Height = 36 });
        var wordmark = Text("FireTime", palette.Text, 27, true);
        wordmark.VerticalAlignment = VerticalAlignment.Center;
        wordmark.FontStyle = Avalonia.Media.FontStyle.Italic;
        wordmark.FontWeight = Avalonia.Media.FontWeight.Bold;
        brand.Children.Add(wordmark);
        navigation.Children.Add(brand);
        navigation.Children.Add(Text($"{preferences.TimerProfile?.DisplayName ?? L.T("Neznámá časomíra")}  ·  {ApplicationVersion.Display}", palette.Muted, 12));
        if (!compact) navigation.Children.Add(new Border { Height = 1, Background = palette.Border });
        Panel items = compact ? Wrap() : Stack(6);
        Button? focusTarget = null;
        foreach (var (name, icon) in new[]
        {
            ("Dashboard", UiIcon.Dashboard), ("Results", UiIcon.Trophy),
            ("Displays", UiIcon.Monitor), ("Settings", UiIcon.Settings), ("Diagnostics", UiIcon.Terminal)
        })
        {
            if (name == "Diagnostics" && !debug) continue;
            var button = ControlDesign.CreateButton(PageTitle(name), () =>
            {
                if (page == name) return;
                ClearExportSuccessOnNavigation(name);
                page = name;
                if (name == "Results") historyPage = 0;
                BuildShell(name);
            }, page == name ? ActionStyle.SelectedNavigation : ActionStyle.Navigation, icon, light);
            if (name == focusNavigation) focusTarget = button;
            if (compact)
            {
                button.Margin = new Thickness(0, 0, 5, 5);
                items.Children.Add(button);
            }
            else
            {
                button.HorizontalAlignment = HorizontalAlignment.Stretch;
                items.Children.Add(button);
            }
        }
        navigation.Children.Add(items);
        var nav = new Border
        {
            Background = palette.Surface, Padding = new Thickness(compact ? 12 : 18), Child = navigation,
            BorderBrush = palette.Border, BorderThickness = compact ? new Thickness(0, 0, 0, 1) : new Thickness(0, 0, 1, 0)
        };
        root.Children.Add(nav);
        body = new ScrollViewer
        {
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            // A long selectable log is already partially visible. Restoring keyboard focus
            // must not scroll its entire visual into view (e.g. after Alt+Tab).
            BringIntoViewOnFocusChange = page is not ("Diagnostics" or "Settings" or "Displays")
        };
        if (compact) Grid.SetRow(body, 1); else Grid.SetColumn(body, 1);
        root.Children.Add(body);
        Content = root;
        Refresh(previousOffset);
        if (focusTarget is { } target)
            Dispatcher.UIThread.Post(() => { if (Content == root) target.Focus(); }, DispatcherPriority.Loaded);
    }

    // Session events can arrive much faster than the user can drag across text.
    // Avoid rebuilding static pages on irrelevant messages; pause only log/history
    // presentation during selection, never the underlying timing or capture.
    private object? SessionViewState() => page switch
    {
        "Dashboard" => (session.Connection, session.Configuration, session.Targets,
            session.AttemptNumber, session.ActiveLane, demoSession.ReplayActive, historyError, session.DisconnectedResult),
        "Settings" => (session.Connection, session.Configuration, session.SwitchingTargets,
            session.TargetTime, session.TargetTimeAnomaly, session.TargetLedCount, session.FinalTimeFlashes, session.InfoDisplay, session.BottomRowTime,
            session.ConnectionError, ListenerActive, historyError),
        "Displays" => (session.Connection, session.Configuration, historyError),
        "Results" => (session.History.Count, session.Connection, historyError, UnsavedResults, pendingHistorySave is not null, session.CanManageHistory, archive.Active.Id, viewedArchiveId),
        "Diagnostics" => (session.Events.Count, session.Events.LastOrDefault(), session.Connection, historyError),
        _ => null
    };

    private bool SelectingText()
    {
        var focused = FocusManager?.GetFocusedElement();
        return focused is SelectableTextBlock block && TopLevel.GetTopLevel(block) == this &&
            (block.SelectionStart != block.SelectionEnd || block.IsPointerOver);
    }

    private bool HoldingCopyView()
    {
        if (page == "Diagnostics")
        {
            // A selection belongs to the displayed snapshot, not to the active window.
            // Keep it frozen even if the platform clears focus/selection on deactivation.
            if (diagnosticLog is { } log && log.SelectionStart != log.SelectionEnd)
                diagnosticCopyHeld = true;
            if (diagnosticCopyHeld || !IsActive) return true;
        }
        return SelectingText() || FocusManager?.GetFocusedElement() is Button { IsPressed: true };
    }

    private void TrackDiagnosticSelection(SelectableTextBlock log)
    {
        diagnosticLog = log;
        // A selected log must not reposition the outer scroll viewer when focus returns.
        log.AddHandler(Control.RequestBringIntoViewEvent, (_, e) =>
        {
            if (diagnosticCopyHeld || log.SelectionStart != log.SelectionEnd)
                e.Handled = true;
        });
        log.PropertyChanged += (_, e) =>
        {
            if (e.Property != SelectableTextBlock.SelectionStartProperty &&
                e.Property != SelectableTextBlock.SelectionEndProperty) return;
            // Both bounds can change in one input event; observe the final range.
            Dispatcher.UIThread.Post(() =>
            {
                if (diagnosticLog == log && log.SelectionStart != log.SelectionEnd)
                {
                    diagnosticCopyHeld = true;
                    if (copyRefreshNotice is not null)
                        SetDisplayText(copyRefreshNotice, L.T("Výpis pozastaven – Ctrl+C / Obnovit."));
                }
            }, DispatcherPriority.Input);
        };
    }

    private void RefreshOnSessionChanged()
    {
        var state = SessionViewState();
        UpdateHeader();
        foreach (var display in displays)
            display.ApplyOptions(DisplayOptions(DisplayKey(display.Kind, display.FixedLane)));
        if (state is not null && Equals(state, renderedSessionState))
        {
            if (page == "Dashboard") RefreshTiming(session.GetTimingSnapshot());
            return;
        }
        if (page is "Results" or "Diagnostics" && HoldingCopyView())
        {
            copyRefreshPending = true;
            if (page == "Results" && resultRefreshActions is not null)
                resultRefreshActions.IsVisible = true;
            if (copyRefreshNotice is not null)
                SetDisplayText(copyRefreshNotice, page == "Diagnostics" && diagnosticCopyHeld
                    ? L.T("Výpis pozastaven – Ctrl+C / Obnovit.") : L.T("Nové záznamy čekají na obnovení."));
            return;
        }
        Refresh();
    }

    private void AddDiagnosticCopyHint(StackPanel stack)
    {
        copyRefreshNotice = Text(L.T("Označ text myší a použij Ctrl+C."), palette.Muted);
        // Keep the hint and button on a fixed-height row so a status change
        // during selection cannot move the visible log.
        copyRefreshNotice.TextWrapping = Avalonia.Media.TextWrapping.NoWrap;
        copyRefreshNotice.TextTrimming = Avalonia.Media.TextTrimming.CharacterEllipsis;
        copyRefreshNotice.VerticalAlignment = VerticalAlignment.Center;
        var actions = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
        actions.Children.Add(copyRefreshNotice);
        var refresh = Button(L.T("Obnovit"), Refresh, icon: UiIcon.Refresh, style: ActionStyle.Quiet);
        Grid.SetColumn(refresh, 1);
        actions.Children.Add(refresh);
        stack.Children.Add(actions);
    }

    private void Refresh() => Refresh(null);

    private void Refresh(double? previousOffset)
    {
        bool restoreLabelFocus = attemptLabelInput?.IsFocused == true;
        int labelCaret = attemptLabelInput?.CaretIndex ?? 0;
        attemptLabelInput = null;
        preferenceToggles.Clear();
        selectedDisplayKindButton = null;
        updateCheckButton = null;
        updateChannelPicker = null;
        updateStatusPanel = null;
        copyRefreshPending = false;
        diagnosticCopyHeld = false;
        diagnosticLog = null;
        copyRefreshNotice = null;
        resultRefreshActions = null;
        lastReceivedLabel = null;
        exportStatusLabel = null;
        historyActionLabel = null;
        resultCurrentPageButton = null;
        var stack = Stack(18);
        stack.Margin = new Thickness(compact ? 20 : 32);
        var header = Stack(5);
        header.Children.Add(Text(PageTitle(page), palette.Text, 30, true));
        headerStatus = Text("", palette.Warning, 13, true);
        header.Children.Add(headerStatus);
        stack.Children.Add(header);
        historyWarning = Card(palette, Text(L.T("Výsledky nelze načíst nebo uložit. Nové výsledky exportuj do CSV; existující soubor nebude přepsán, pokud se jej nepodařilo načíst."), palette.Warning));
        stack.Children.Add(historyWarning);
        historySaving = Card(palette, Text(L.T("Ukládám výsledky…"), palette.Muted));
        stack.Children.Add(historySaving);
        if (slowSerialStop)
            stack.Children.Add(Card(palette, Text(L.T("Časomíra se stále odpojuje. Počkej na uvolnění portu; pokud ovladač nereaguje, odpoj USB adaptér."), palette.Warning)));
        UpdateHeader();
        switch (page)
        {
            case "Results": Results(stack); break;
            case "Displays": Displays(stack); break;
            case "Settings": Settings(stack); break;
            case "Diagnostics": Diagnostics(stack); break;
            default: Dashboard(stack); break;
        }
        double offset = previousOffset ?? body.Offset.Y;
        body.Content = stack;
        body.Offset = new Vector(0, offset);
        if (restoreLabelFocus && attemptLabelInput is { IsReadOnly: false } input)
            Dispatcher.UIThread.Post(() =>
            {
                if (!closing && attemptLabelInput == input && !input.IsReadOnly)
                {
                    input.Focus();
                    input.CaretIndex = Math.Min(labelCaret, input.Text?.Length ?? 0);
                }
            }, DispatcherPriority.Loaded);
        if (page is ("Diagnostics" or "Settings" or "Displays" or "Results") && offset > 0)
        {
            // On a content replacement the old offset can be coerced against a
            // transient extent. Reapply it once the replacement has been laid out.
            var viewer = body;
            Dispatcher.UIThread.Post(() =>
            {
                if (!closing && body == viewer && viewer.Content == stack)
                    viewer.Offset = new Vector(0, Math.Min(offset, Math.Max(0, viewer.Extent.Height - viewer.Viewport.Height)));
            }, DispatcherPriority.Loaded);
        }
        renderedSessionState = SessionViewState();
    }

    private void UpdateHeader()
    {
        if (headerStatus is not null)
        {
            if (!session.IsSimulation && session.UnknownCommunicationHex is string hex &&
                session.Connection is DeviceConnection.Connected or DeviceConnection.WaitingForConfiguration)
            {
                string preview = hex.Length > 32 ? hex[..32] + "…" : hex;
                SetDisplayText(headerStatus, L.F($"{preferences.TimerProfile?.DisplayName ?? L.T("Neznámá časomíra")}  •  Neznámá komunikace (0x{preview})"));
                headerStatus.Foreground = palette.Error;
            }
            else
            {
                SetDisplayText(headerStatus, session.IsSimulation ? L.T("SIMULACE  •  Neoficiální výsledky") :
                    (preferences.TimerProfile?.DisplayName ?? L.T("Neznámá časomíra")) + "  •  " + ConnectionLabel(session));
                headerStatus.Foreground = !session.IsSimulation && session.Connection == DeviceConnection.Connected
                    ? palette.Good : palette.Warning;
            }
        }
        if (historyWarning is not null) historyWarning.IsVisible = historyError is not null;
        if (historySaving is not null) historySaving.IsVisible = pendingHistorySave is not null;
    }

    private void Dashboard(StackPanel stack)
    {
        multiAttackCards.Clear();
        relayCards.Clear();
        leftCard = rightCard = null;
        var state = Stack(5);
        phaseLabel = CopyText("", palette.Accent, 24, true);
        state.Children.Add(phaseLabel);
        preparationLabel = CopyText("", palette.Warning, 32, true);
        state.Children.Add(preparationLabel);
        string activeLane = session.MeasurementMode?.SelectLaneOnFirstResult == true ? L.F($"  ·  Dráha {session.ActiveLane?.ToString() ?? "—"}") : "";
        stateSummaryLabel = CopyText(session.Configuration is null
            ? L.T("Režim měření se zobrazí po načtení konfigurace časomíry.")
            : L.F($"Pokus {session.AttemptNumber}  ·  {Mode(session.Configuration?.Mode)}{activeLane}{(session.Capabilities.Preparation ? L.F($"  ·  Příprava {Preparation(session.Configuration)}") : "")}"), palette.Muted);
        state.Children.Add(stateSummaryLabel);
        if (!session.IsSimulation)
        {
            if (session.Connection != DeviceConnection.Connected)
            {
                state.Children.Add(Text(ConnectionHint(session), palette.Muted));
                var connectionActions = Wrap();
                if (preferences.TimerProfile is not null && preferences.PreferredPort is { } preferred && !ListenerActive &&
                    session.Connection is DeviceConnection.Disconnected or DeviceConnection.Faulted)
                {
                    var quickConnect = Button(L.F($"Začít poslouchat ({preferences.TimerVersion} · {preferred})"), () => _ = StartPreferredPortAsync(), true, UiIcon.Plug);
                    quickConnect.IsEnabled = !listingPorts;
                    AddWrapped(connectionActions, quickConnect);
                }
                AddWrapped(connectionActions, Button(L.T("Nastavení připojení"), () => { page = "Settings"; BuildShell(); }, icon: UiIcon.Settings));
                state.Children.Add(connectionActions);
                if (portListError is not null) state.Children.Add(CopyText(portListError, palette.Error));
                if (session.ConnectionError is not null) state.Children.Add(CopyText(session.ConnectionError, palette.Error));
                if (session.ConnectionError is not null && OperatingSystem.IsLinux()) AddLinuxSerialHelp(state);
            }
            lastReceivedLabel = CopyText("", palette.Muted);
            state.Children.Add(lastReceivedLabel);
        }
        stateCard = Card(palette, state);
        stack.Children.Add(stateCard);
        // Do not assume a measurement mode before receiving a valid configuration.
        if (session.Configuration is null)
        {
            if (session.DisconnectedResult is { } result)
            {
                var retained = Stack(8);
                retained.Children.Add(Text(L.T("Poslední dokončený výsledek – časomíra odpojena"), palette.Warning, 18, true));
                retained.Children.Add(CopyText(L.F($"Pokus {result.Number} · {result.FinishedAt:HH:mm:ss} · {result.FinishedAt:dd.MM.yyyy}") +
                    "  ·  " + Mode(result.Mode), palette.Muted));
                if (!string.IsNullOrWhiteSpace(result.Label))
                    retained.Children.Add(CopyText(result.Label, palette.Text));
                foreach (var lane in CapturedLanes(result))
                {
                    var values = Stack(5);
                    values.Children.Add(Text(L.F($"Dráha {lane.Lane}"), palette.Muted, 16, true));
                    if (!lane.RelayMilliseconds.HasValue)
                        values.Children.Add(CopyText($"LP  {Time(lane.LeftMilliseconds)} s     PP  {Time(lane.RightMilliseconds)} s", palette.Text, 20, true));
                    values.Children.Add(CopyText(L.F($"Výsledný čas: {Time(lane.ResultMilliseconds)} s"), palette.Good, 30, true));
                    retained.Children.Add(Card(palette, values));
                }
                var retainedCard = Card(palette, retained);
                retainedCard.BorderBrush = palette.WarningBorder;
                stack.Children.Add(retainedCard);
            }
            RefreshTiming(session.GetTimingSnapshot());
            return;
        }
        if (preferences.ShowAttemptLabel)
        {
            var owner = session;
            bool running = owner.Phase == AttemptPhase.Running;
            var group = Stack(6);
            group.Children.Add(Text(L.T("Označení týmu / pokusu"), palette.Text, 14, true));
            var input = new TextBox
            {
                Text = running ? owner.CurrentAttemptLabel ?? "" : owner.NextAttemptLabel,
                PlaceholderText = L.T("Např. SDH Měrotín"),
                MaxLength = TimingSession.MaxAttemptLabelLength,
                IsReadOnly = running
            };
            AutomationProperties.SetName(input, L.T("Označení týmu nebo pokusu"));
            input.TextChanged += (_, _) =>
            {
                if (session == owner && !input.IsReadOnly && preferences.ShowAttemptLabel)
                    owner.SetNextAttemptLabel(input.Text);
            };
            attemptLabelInput = input;
            group.Children.Add(input);
            stack.Children.Add(Card(palette, group, 14));
        }
        if (session.IsSimulation)
        {
            var actions = Stack(10);
            actions.Children.Add(Text(L.T("Ukázkový pokus"), palette.Text, 19, true));
            var modes = TimingModes.All.Where(m => demoSession.Capabilities.Supports(m.Mode)).Select(m => m.Mode).ToArray();
            var modePicker = ControlDesign.StyleComboBox(new ComboBox
            {
                ItemsSource = modes.Select(mode => Mode(mode)).ToArray(),
                SelectedIndex = Array.FindIndex(modes, mode => mode == demoSession.Configuration?.Mode),
                IsEnabled = !demoSession.ReplayActive
            }, palette);
            AutomationProperties.SetName(modePicker, L.T("Režim simulace"));
            actions.Children.Add(Text(L.T("Režim simulace"), palette.Text, 14, true));
            actions.Children.Add(modePicker);
            modePicker.SelectionChanged += (_, _) =>
            {
                int index = modePicker.SelectedIndex;
                if (session == demoSession && !demoSession.ReplayActive && index >= 0 && index < modes.Length &&
                    demoSession.Configuration?.Mode != modes[index])
                    demoSession.SelectMode(modes[index]);
            };
            actions.Children.Add(Text(L.T("Simulovaný start po 5 s přípravy. Časy terčů a drah se zobrazují postupně."), palette.Muted));
            var buttons = Wrap();
            var play = Button(L.T("Spustit simulaci"), StartDemo, true, UiIcon.Play);
            play.IsEnabled = !demoSession.ReplayActive;
            AddWrapped(buttons, play);
            AddWrapped(buttons, Button(L.T("Reset simulace"), ResetDemo, icon: UiIcon.Refresh));
            actions.Children.Add(buttons);
            stack.Children.Add(Card(palette, actions));
        }
        int relayCount = session.MeasurementMode?.RelayLaneCount ?? 0;
        if (relayCount > 0)
        {
            // Each lane shows the shared elapsed time until its own result arrives.
            var results = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions(relayCount == 1 ? "*" : relayCount == 3 && !compact ? "*,*,*" : "*,*"),
                ColumnSpacing = 14,
                RowSpacing = 14
            };
            int columns = results.ColumnDefinitions.Count;
            for (int i = 0; i < relayCount; i++)
            {
                int row = i / columns;
                if (row >= results.RowDefinitions.Count)
                    results.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                var card = TimeCard(L.F($"DRÁHA {i + 1}"), out var number, out var source, out var heading);
                relayCards.Add((i + 1, card, number, source, heading));
                Grid.SetRow(card, row);
                Grid.SetColumn(card, i % columns);
                results.Children.Add(card);
            }
            stack.Children.Add(results);
        }
        else if (session.MeasurementMode is { Kind: MeasurementKind.Attack, SelectLaneOnFirstResult: false })
        {
            var pair = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 12 };
            for (int lane = 1; lane <= session.MeasurementMode!.LaneCount; lane++)
            {
                var column = Stack(10);
                column.Children.Add(Text(L.F($"Dráha {lane}"), palette.Text, 20, true));
                foreach (var side in new[] { AttackSide.Left, AttackSide.Right })
                {
                    var card = TimeCard(side == AttackSide.Left ? L.T("LEVÝ PROUD") : L.T("PRAVÝ PROUD"),
                        out var number, out var source, out var heading);
                    multiAttackCards.Add((lane, side, card, number, source, heading));
                    column.Children.Add(card);
                }
                Grid.SetColumn(column, lane - 1);
                pair.Children.Add(column);
            }
            stack.Children.Add(pair);
        }
        else
        {
            var pair = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
            var left = TimeCard(L.T("LEVÝ PROUD"), out leftNumber, out leftSource, out leftTitle);
            leftCard = left;
            left.Margin = new Thickness(0, 0, 7, 0);
            var right = TimeCard(L.T("PRAVÝ PROUD"), out rightNumber, out rightSource, out rightTitle);
            rightCard = right;
            right.Margin = new Thickness(7, 0, 0, 0);
            Grid.SetColumn(right, 1);
            pair.Children.Add(left); pair.Children.Add(right);
            stack.Children.Add(pair);
        }


        if (!session.Capabilities.TargetStatus)
        {
            RefreshTiming(session.GetTimingSnapshot());
            return;
        }
        var targets = Stack(10);
        targets.Children.Add(Text(L.T("Stav terčů"), palette.Text, 19, true));
        var targetGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*") };
        var lane1 = TargetLane(1, session.Targets?.L1Error, session.Targets?.P1Error);
        var lane2 = TargetLane(2, session.Targets?.L2Error, session.Targets?.P2Error);
        Grid.SetColumn(lane2, 1);
        if (relayCount == 0)
        {
            targetGrid.Children.Add(lane1);
            targetGrid.Children.Add(lane2);
            targets.Children.Add(targetGrid);
        }
        else
        {
            bool?[] errors = [session.Targets?.L1Error, session.Targets?.P1Error, session.Targets?.L2Error, session.Targets?.P2Error];
            var relayTargets = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions(relayCount > 2 ? "*,*" : "*"),
                ColumnSpacing = 14,
                RowSpacing = 8
            };
            int columns = relayTargets.ColumnDefinitions.Count;
            for (int i = 0; i < relayCount; i++)
            {
                int row = i / columns;
                if (row >= relayTargets.RowDefinitions.Count)
                    relayTargets.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
                var status = CopyText(L.F($"Dráha {i + 1} — {Target(errors[i])}"),
                    errors[i] == true ? palette.Error : errors[i] == false ? palette.Good : palette.Muted, 16, true);
                Grid.SetRow(status, row);
                Grid.SetColumn(status, i % columns);
                relayTargets.Children.Add(status);
            }
            targets.Children.Add(relayTargets);
        }
        if (session.IsSimulation)
        {
            var tests = Wrap();
            AddWrapped(tests, Button(L.T("Ukázat chybu terčů"), () => demoSession.Emit(new(TimingMessageKind.Targets, [], Targets: new(true, true, true, true))), icon: UiIcon.Warning));
            AddWrapped(tests, Button(L.T("Obnovit stav terčů"), () => demoSession.Emit(new(TimingMessageKind.Targets, [], Targets: new(false, false, false, false))), icon: UiIcon.Check));
            targets.Children.Add(tests);
        }
        stack.Children.Add(Card(palette, targets));
        RefreshTiming(session.GetTimingSnapshot());
    }

    private StackPanel TargetLane(int lane, bool? left, bool? right)
    {
        var group = Stack(6);
        group.Children.Add(Text(L.F($"Dráha {lane}"), palette.Muted, 14, true));
        group.Children.Add(CopyText($"L{lane} — {Target(left)}", left == true ? palette.Error : left == false ? palette.Good : palette.Muted, 16, true));
        group.Children.Add(CopyText($"P{lane} — {Target(right)}", right == true ? palette.Error : right == false ? palette.Good : palette.Muted, 16, true));
        return group;
    }

    private Border TimeCard(string title, out TextBlock number, out TextBlock source, out TextBlock heading)
    {
        var content = Stack(10);
        heading = Text(title, palette.Muted, 13, true);
        content.Children.Add(heading);
        number = CopyText("—", palette.Text, 64, true);
        number.TextWrapping = Avalonia.Media.TextWrapping.NoWrap;
        var view = new Viewbox { Stretch = Avalonia.Media.Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left, Child = number, MaxHeight = 92 };
        content.Children.Add(view);
        source = Text(L.T("sekundy"), palette.Muted);
        content.Children.Add(source);
        return Card(palette, content, 18);
    }

    private void RefreshTiming(TimingSnapshot timing)
    {
        if (page != "Dashboard" || phaseLabel is null || preparationLabel is null) return;
        if (attemptLabelInput is { } labelInput)
        {
            bool running = session.Phase == AttemptPhase.Running;
            if (labelInput.IsReadOnly != running)
            {
                labelInput.IsReadOnly = running;
                labelInput.Text = running ? session.CurrentAttemptLabel ?? "" : session.NextAttemptLabel;
            }
        }
        SetDisplayText(phaseLabel, session.IsSimulation || session.Connection == DeviceConnection.Connected
            ? LivePhase(session.Phase, timing) : ConnectionLabel(session));
        if (lastReceivedLabel is not null)
        {
            lastReceivedLabel.IsVisible = session.LastReceivedAt.HasValue;
            SetDisplayText(lastReceivedLabel, session.LastReceivedAt is { } received ? L.F($"Poslední data: {received:HH:mm:ss}") : "");
        }
        bool preparationWarning = session.Phase == AttemptPhase.Preparation && timing.PreparationEndingSoon;
        if (stateCard is not null)
        {
            stateCard.Background = preparationWarning ? palette.WarningBackground : palette.Surface;
            stateCard.BorderBrush = preparationWarning ? palette.WarningBorder : palette.Border;
        }
        phaseLabel.Foreground = preparationWarning ? palette.WarningText : timing.StartHighlight ? palette.Warning
            : session.Phase == AttemptPhase.Complete ? palette.Good : session.Phase == AttemptPhase.DataError ? palette.Error : palette.Accent;
        preparationLabel.Foreground = preparationWarning ? palette.WarningText : palette.Warning;
        if (stateSummaryLabel is not null)
            stateSummaryLabel.Foreground = preparationWarning ? palette.WarningText : palette.Muted;
        if (lastReceivedLabel is not null)
            lastReceivedLabel.Foreground = preparationWarning ? palette.WarningText : palette.Muted;
        preparationLabel.IsVisible = session.Phase == AttemptPhase.Preparation;
        SetDisplayText(preparationLabel, timing.PreparationRemainingSeconds is int seconds
            ? Countdown(seconds) : L.T("Čas přípravy neznámý"));
        foreach (var item in relayCards)
        {
            int? captured = session.GetLaneMeasurement(item.Lane).RelayMilliseconds;
            bool finished = session.IsRelayResult(item.Lane);
            UpdateTime(item.Card, item.Heading, item.Number, item.Source, captured, timing, finished);
        }
        foreach (var item in multiAttackCards)
        {
            var lane = session.GetLaneMeasurement(item.Lane);
            int? captured = item.Side == AttackSide.Left ? lane.LeftMilliseconds : lane.RightMilliseconds;
            UpdateTime(item.Card, item.Heading, item.Number, item.Source, captured, timing,
                session.IsMultiAttackResultSide(item.Lane, item.Side));
        }
        UpdateTime(leftCard, leftTitle, leftNumber, leftSource, session.LeftMilliseconds, timing, session.IsResultSide(AttackSide.Left));
        UpdateTime(rightCard, rightTitle, rightNumber, rightSource, session.RightMilliseconds, timing, session.IsResultSide(AttackSide.Right));
    }

    private void UpdateTime(Border? card, TextBlock? heading, TextBlock? number, TextBlock? source,
        int? captured, TimingSnapshot timing, bool isResult)
    {
        if (card is null || heading is null || number is null || source is null) return;
        card.Background = isResult ? palette.ResultBackground : palette.Surface;
        card.BorderBrush = isResult ? palette.ResultBorder : palette.Border;
        heading.Foreground = isResult ? palette.ResultText : palette.Muted;
        SetDisplayText(number, DisplayTime(captured, timing));
        number.Foreground = isResult ? palette.ResultText : captured.HasValue ? palette.Good
            : timing.ElapsedMilliseconds.HasValue ? palette.Accent : palette.Text;
        source.Foreground = isResult ? palette.ResultText : palette.Muted;
        source.Text = session.Phase == AttemptPhase.Recall
            ? (captured.HasValue ? L.T("Paměť") : L.T("Paměť – časy nejsou dostupné"))
            : isResult ? L.T("Výsledný čas") : TimeSource(captured, timing, session.IsSimulation);
    }

    internal void Tick()
    {
        if (copyRefreshPending && !HoldingCopyView()) Refresh();
        if (session.IsSimulation) demoSession.AdvanceReplay();
        var timing = session.GetTimingSnapshot();
        RefreshTiming(timing);
        foreach (var display in displays) display.RefreshTiming(timing);
    }

    private void StartDemo()
    {
        if (session.IsSimulation) demoSession.StartReplay();
    }

    private void ResetDemo()
    {
        if (session.IsSimulation) demoSession.ResetReplay();
    }

    private void ChangeHistoryPage(int next)
    {
        if (next < 0 || next == historyPage) return;
        historyPage = next;
        Refresh(0);
        // Keep keyboard focus on the newly selected page after replacing controls.
        if (resultCurrentPageButton is { } current)
            Dispatcher.UIThread.Post(() =>
            {
                if (!closing && resultCurrentPageButton == current) current.Focus();
            }, DispatcherPriority.Loaded);
    }

    private Control HistoryPager(int total, int pageCount, int first, int last, bool isTop)
    {
        var row = Wrap();

        Button CompactButton(string label, Action click, bool selected = false)
        {
            var button = Button(label, click, style: ActionStyle.Quiet);
            button.MinWidth = 30;
            button.Margin = new Thickness(0, 0, 3, 4);
            button.MinHeight = button.Height = 30;
            button.Padding = new Thickness(7, 0);
            button.CornerRadius = new CornerRadius(6);
            button.VerticalContentAlignment = VerticalAlignment.Center;
            if (selected)
            {
                // A quiet raised state, not the primary action's solid blue.
                button.Background = palette.Raised;
                button.BorderBrush = palette.Border;
                button.Foreground = palette.Accent;
                button.FontWeight = Avalonia.Media.FontWeight.SemiBold;
                button.Resources["ButtonBackgroundPointerOver"] = palette.Raised;
                button.Resources["ButtonForegroundPointerOver"] = palette.Accent;
                button.Resources["ButtonBorderBrushPointerOver"] = palette.Border;
                button.Resources["ButtonBackgroundPressed"] = palette.Raised;
                button.Resources["ButtonForegroundPressed"] = palette.Accent;
                button.Resources["ButtonBorderBrushPressed"] = palette.Border;
            }
            // Disabled arrows stay transparent on the unframed toolbar.
            button.Resources["ButtonBackgroundDisabled"] = Avalonia.Media.Brushes.Transparent;
            button.Resources["ButtonForegroundDisabled"] = palette.Muted;
            button.Resources["ButtonBorderBrushDisabled"] = Avalonia.Media.Brushes.Transparent;
            return button;
        }

        Button Arrow(string label, int target, UiIcon icon, bool enabled)
        {
            var button = CompactButton(label, () => ChangeHistoryPage(target));
            var glyph = ControlDesign.Icon(icon);
            glyph.Width = glyph.Height = 15;
            button.Content = glyph;
            button.IsEnabled = enabled;
            ToolTip.SetTip(button, label);
            return button;
        }

        row.Children.Add(Arrow(L.T("Předchozí stránka"), historyPage - 1, UiIcon.ChevronLeft, historyPage > 0));
        foreach (int? pageNumber in HistoryPageItems(pageCount, historyPage))
        {
            if (pageNumber is not int index)
            {
                var ellipsis = Text("…", palette.Muted);
                ellipsis.MinWidth = 14;
                ellipsis.Margin = new Thickness(0, 0, 3, 4);
                ellipsis.TextAlignment = Avalonia.Media.TextAlignment.Center;
                ellipsis.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(ellipsis);
                continue;
            }

            bool selected = index == historyPage;
            string label = L.F($"Stránka {index + 1} z {pageCount}");
            var button = CompactButton((index + 1).ToString(L.Current.Culture), () => ChangeHistoryPage(index), selected);
            AutomationProperties.SetName(button, label);
            ToolTip.SetTip(button, label);
            if (selected)
            {
                AutomationProperties.SetHelpText(button, L.T("Aktuální stránka"));
                if (isTop) resultCurrentPageButton = button;
            }
            row.Children.Add(button);
        }
        row.Children.Add(Arrow(L.T("Další stránka"), historyPage + 1, UiIcon.ChevronRight, historyPage + 1 < pageCount));

        // A numbered window stays compact even with hundreds of pages. Offer
        // a direct jump on both toolbars only when some pages are hidden.
        if (pageCount > 7)
        {
            var picker = ControlDesign.StyleComboBox(new ComboBox
            {
                ItemsSource = Enumerable.Range(1, pageCount).Select(n => n.ToString(L.Current.Culture)).ToArray(),
                SelectedIndex = historyPage, MinHeight = 30, Height = 30,
                Width = Math.Max(76, 56 + pageCount.ToString(L.Current.Culture).Length * 8),
                MaxDropDownHeight = 200,
                Padding = new Thickness(6, 2),
                CornerRadius = new CornerRadius(6), FontSize = 13,
                Background = palette.Background, BorderBrush = palette.Border,
                Foreground = palette.Text, BorderThickness = new Thickness(1),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 4), VerticalAlignment = VerticalAlignment.Center
            }, palette, compact: true);
            AutomationProperties.SetName(picker, L.T("Stránka výsledků"));
            AutomationProperties.SetHelpText(picker, L.F($"Stránka {historyPage + 1} z {pageCount}"));
            ToolTip.SetTip(picker, L.T("Stránka výsledků"));
            picker.SelectionChanged += (_, _) =>
            {
                if (picker.SelectedIndex >= 0 && picker.SelectedIndex < pageCount)
                    ChangeHistoryPage(picker.SelectedIndex);
            };
            row.Children.Add(picker);
        }

        var range = Text(L.F($"Zobrazeno {first}–{last} z {total}"), palette.Muted, 13);
        range.VerticalAlignment = VerticalAlignment.Center;
        range.TextWrapping = Avalonia.Media.TextWrapping.Wrap;
        range.Margin = new Thickness(0, 0, 8, 4);
        row.Children.Add(range);
        return row;
    }

    private void Results(StackPanel stack)
    {
        stack.Children.Add(Text(session.IsSimulation ? L.T("Historie simulovaných pokusů v této relaci. Po zavření aplikace se neukládá.") : L.T("Dokončené pokusy z časomíry se automaticky ukládají do historie."), palette.Muted));
        if (!session.IsSimulation && UnsavedResults && pendingHistorySave is null)
            stack.Children.Add(Button(L.T("Zkusit znovu uložit výsledky"), () => { PersistHistory(); Refresh(); }, true, UiIcon.Refresh));
        ResultSession? viewingArchive = null;
        if (!session.IsSimulation)
        {
            var previous = archive.Archived.Reverse().ToArray();
            int selected = Array.FindIndex(previous, entry => entry.Id == viewedArchiveId) + 1;
            if (selected > 0) viewingArchive = previous[selected - 1];
            stack.Children.Add(Text(L.T("Soutěž / trénink"), palette.Text, 14, true));
            var picker = ControlDesign.StyleComboBox(new ComboBox
            {
                ItemsSource = new[] { L.F($"Aktuální: {SessionLabel(archive.Active)}") }
                    .Concat(previous.Select(entry => L.F($"Archiv: {SessionLabel(entry)} ({entry.Attempts.Length})"))).ToArray(),
                SelectedIndex = selected
            }, palette, stableWidth: 480);
            ToolTip.SetTip(picker, picker.SelectedItem);
            picker.SelectionChanged += (_, _) =>
            {
                int index = picker.SelectedIndex;
                if (index < 0 || index > previous.Length) return;
                Guid? next = index == 0 ? null : previous[index - 1].Id;
                if (viewedArchiveId == next) return;
                viewedArchiveId = next;
                historyPage = 0;
                historyActionMessage = null;
                Refresh(0);
            };
            stack.Children.Add(picker);
            if (viewingArchive is not null)
                stack.Children.Add(Text(L.T("Archivované výsledky lze exportovat, upravit jejich označení, smazat jednotlivé pokusy nebo celý archiv."), palette.Muted));
        }
        IReadOnlyList<CompletedAttempt> shownAttempts = viewingArchive is { } past ? past.Attempts : session.History;
        var export = Button(L.T("Exportovat CSV"), () => _ = SaveExportAsync(
            SessionExports.ResultsCsv(shownAttempts, session.IsSimulation), "csv",
            $"FireTime-vysledky-{(session.IsSimulation ? "simulace-" : "")}{DateTime.Now:yyyyMMdd-HHmmss}",
            L.T("Výsledky CSV"), "Results"), icon: UiIcon.Download);
        export.IsEnabled = shownAttempts.Count > 0 && !exporting;
        var actions = Wrap();
        AddWrapped(actions, export);
        if (viewingArchive is { } archived)
        {
            var delete = Button(L.T("Smazat archivovanou soutěž / trénink"), () => _ = DeleteArchivedSessionAsync(archived.Id), icon: UiIcon.Trash, style: ActionStyle.Danger);
            delete.IsEnabled = session.CanManageHistory;
            AddWrapped(actions, delete);
        }
        else
        {
            var clear = Button(L.T("Vymazat aktuální historii"), () => _ = ClearHistoryAsync(), icon: UiIcon.Trash, style: ActionStyle.Danger);
            clear.IsEnabled = session.History.Count > 0 && session.CanManageHistory;
            AddWrapped(actions, clear);
        }
        if (!session.IsSimulation)
        {
            var start = Button(L.T("Nová soutěž / trénink"), () => _ = NewSessionAsync(), true, UiIcon.Plus);
            start.IsEnabled = session.CanManageHistory;
            AddWrapped(actions, start);
        }
        stack.Children.Add(actions);
        if (!session.CanManageHistory)
            stack.Children.Add(Text(L.T("Historii lze měnit až po skončení pokusu nebo resetu časomíry."), palette.Muted));
        HistoryActionStatus(stack);
        ExportStatus(stack, "Results");
        if (shownAttempts.Count == 0)
            stack.Children.Add(Card(palette, Text(L.T("Zatím žádný dokončený pokus."), palette.Muted, 16)));
        // Only construct the visible page of cards, newest first. Keep the
        // full collection for CSV and history management; never truncate storage.
        int total = shownAttempts.Count;
        int pageCount = total == 0 ? 1 : (total - 1) / HistoryPageSize + 1;
        historyPage = Math.Clamp(historyPage, 0, pageCount - 1);
        int pageStart = historyPage * HistoryPageSize;
        int count = Math.Min(HistoryPageSize, total - pageStart);
        if (pageCount > 1)
            stack.Children.Add(HistoryPager(total, pageCount, pageStart + 1, pageStart + count, true));
        for (int index = 0; index < count; index++)
        {
            var attempt = shownAttempts[total - 1 - pageStart - index];
            // One text selection per attempt, including the green final result.
            // Use one font size so Avalonia's selection foreground does not alter layout.
            var result = CopyText("", palette.Text, 18, true);
            result.LineSpacing = 6;
            string attemptLabel = string.IsNullOrWhiteSpace(attempt.Label) ? "" : $"  ·  {attempt.Label}";
            string deviceLabel = attempt.DeviceModel ?? L.T("Model neznámý");
            Guid? editArchiveId = viewingArchive?.Id;
            var edit = Button(L.T("Upravit označení"), () => _ = EditAttemptLabelAsync(attempt, editArchiveId), style: ActionStyle.Quiet);
            edit.Content = ControlDesign.Icon(UiIcon.Edit);
            edit.IsEnabled = session.CanManageHistory;
            edit.Padding = new Thickness(3);
            edit.MinHeight = edit.Height = 28;
            edit.MinWidth = edit.Width = 28;
            edit.VerticalAlignment = VerticalAlignment.Top;
            ToolTip.SetTip(edit, L.T("Upravit označení"));
            AutomationProperties.SetName(edit, L.F($"Upravit označení pokusu {attempt.Number}"));
            // Keep the entire result selectable and the edit action beside it,
            // not in a separate row that increases every card's height.
            var resultContent = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 8 };
            resultContent.Children.Add(result);
            var cardActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Top };
            cardActions.Children.Add(edit);
            var remove = Button(L.T("Smazat výsledek"), () => _ = DeleteAttemptAsync(attempt, editArchiveId), style: ActionStyle.Quiet);
            remove.Content = ControlDesign.Icon(UiIcon.Trash);
            remove.IsEnabled = session.CanManageHistory;
            remove.Padding = new Thickness(3);
            remove.MinHeight = remove.Height = 28;
            remove.MinWidth = remove.Width = 28;
            ToolTip.SetTip(remove, L.T("Smazat výsledek"));
            AutomationProperties.SetName(remove, L.F($"Smazat pokus {attempt.Number}"));
            cardActions.Children.Add(remove);
            Grid.SetColumn(cardActions, 1);
            resultContent.Children.Add(cardActions);
            if (attempt.LaneResults is { } lanes)
            {
                var lines = new InlineCollection
                {
                    new Run { Text = L.F($"Pokus {attempt.Number}{attemptLabel}  ·  {Mode(attempt.Mode)}  ·  {deviceLabel}  ·  {attempt.FinishedAt:HH:mm:ss}  ·  {attempt.FinishedAt:dd.MM.yyyy}\n").TrimEnd('\n') }
                };
                foreach (var lane in lanes.OrderBy(lane => lane.ResultMilliseconds).ThenBy(lane => lane.Lane))
                {
                    lines.Add(new LineBreak());
                    if (lane.RelayMilliseconds.HasValue)
                        lines.Add(new Run { Text = L.F($"Dráha {lane.Lane}  ·  {Time(lane.RelayMilliseconds)} s") });
                    else
                    {
                        lines.Add(new Run { Text = L.F($"Dráha {lane.Lane}  ·  LP {Time(lane.LeftMilliseconds)} s  ·  PP {Time(lane.RightMilliseconds)} s  ·  ") });
                        lines.Add(new Run { Text = L.F($"C {Time(lane.ResultMilliseconds)} s"), Foreground = palette.Good });
                    }
                }
                if (attempt.IsPartial)
                    foreach (int missing in Enumerable.Range(1, TimingModes.Find(attempt.Mode)!.RequiredResults)
                        .Where(number => lanes.All(lane => lane.Lane != number)))
                    {
                        lines.Add(new LineBreak());
                        lines.Add(new Run { Text = L.F($"Dráha {missing}  ·  Nedokončeno"), Foreground = palette.Muted });
                    }
                result.Inlines = lines;
                stack.Children.Add(Card(palette, resultContent));
                continue;
            }
            result.Inlines = new InlineCollection
            {
                new Run { Text = L.F($"Pokus {attempt.Number}{attemptLabel}  ·  Dráha {attempt.Lane}  ·  {deviceLabel}  ·  {attempt.FinishedAt:HH:mm:ss}  ·  {attempt.FinishedAt:dd.MM.yyyy}") },
                new LineBreak(),
                new Run { Text = L.F($"LP  {Time(attempt.LeftMilliseconds)} s     PP  {Time(attempt.RightMilliseconds)} s") },
                new LineBreak(),
                new Run { Text = L.F($"Výsledný čas: {Time(attempt.ResultMilliseconds)} s"), Foreground = palette.Good }
            };
            stack.Children.Add(Card(palette, resultContent));
        }

        if (pageCount > 1)
            stack.Children.Add(HistoryPager(total, pageCount, pageStart + 1, pageStart + count, false));

        // Do not insert controls above selected results. Only expose manual
        // refresh after a queued update, below the unchanged result cards.
        var refreshActions = Wrap();
        refreshActions.IsVisible = false;
        var pending = Text(L.T("Výpis čeká na obnovení."), palette.Muted);
        pending.VerticalAlignment = VerticalAlignment.Center;
        AddWrapped(refreshActions, pending);
        AddWrapped(refreshActions, Button(L.T("Obnovit"), Refresh, icon: UiIcon.Refresh, style: ActionStyle.Quiet));
        resultRefreshActions = refreshActions;
        stack.Children.Add(refreshActions);
    }

    private void Displays(StackPanel stack)
    {
        stack.Children.Add(Text(L.T("Vyber monitor pro nové okno nebo použij poslední umístění. F11 přepíná celou obrazovku."), palette.Muted));
        var options = Stack(10);
        options.Children.Add(Text(L.T("Nový virtuální displej"), palette.Text, 19, true));
        var screens = Screens.All.ToArray();
        var monitorNames = new[] { L.T("Poslední umístění / výchozí monitor") }.Concat(
            screens.Select((screen, index) => $"Monitor {index + 1} — {screen.Bounds.Width} × {screen.Bounds.Height} px ({screen.Scaling:P0})")).ToArray();
        int selectedMonitor = Array.FindIndex(screens, screen => displayMonitorBounds is { } bounds && screen.Bounds.Equals(bounds)) + 1;
        var monitor = ControlDesign.StyleComboBox(new ComboBox { ItemsSource = monitorNames, SelectedIndex = selectedMonitor }, palette);
        monitor.SelectionChanged += (_, _) => displayMonitorBounds = monitor.SelectedIndex > 0
            && monitor.SelectedIndex <= screens.Length ? screens[monitor.SelectedIndex - 1].Bounds : null;
        options.Children.Add(Text("Monitor", palette.Muted, 14, true));
        options.Children.Add(monitor);
        var buttons = Wrap();
        int relayCount = DisplayMeasurementMode?.RelayLaneCount ?? 0;
        if (relayCount > 0 || DisplayMeasurementMode is { Kind: MeasurementKind.Attack, SelectLaneOnFirstResult: false })
        {
            if (DisplayMeasurementMode!.LaneCount > 1)
                AddWrapped(buttons, Button(L.T("Všechny dráhy"), () => OpenDisplay(DisplayKind.Both), true, UiIcon.Monitor));
            for (int lane = 1; lane <= DisplayMeasurementMode!.LaneCount; lane++)
            {
                int selected = lane;
                AddWrapped(buttons, Button(L.F($"Dráha {lane}"), () => OpenDisplay(DisplayKind.Both, selected), icon: UiIcon.Monitor));
            }
        }
        else
        {
            AddWrapped(buttons, Button(L.T("Oba proudy"), () => OpenDisplay(DisplayKind.Both), true, UiIcon.Monitor));
            AddWrapped(buttons, Button(L.T("Levý proud"), () => OpenDisplay(DisplayKind.Left), icon: UiIcon.Monitor));
            AddWrapped(buttons, Button(L.T("Pravý proud"), () => OpenDisplay(DisplayKind.Right), icon: UiIcon.Monitor));
        }
        options.Children.Add(buttons);
        stack.Children.Add(Card(palette, options));
        DisplayConfiguration(stack);
        foreach (var display in displays.ToArray())
        {
            var open = Wrap();
            AddWrapped(open, Text(display.Title ?? L.T("Displej"), palette.Text, 16, true));
            AddWrapped(open, Button(L.T("Zobrazit"), () => display.Activate(), icon: UiIcon.Monitor));
            AddWrapped(open, Button(L.T("Zavřít"), () => display.Close(), icon: UiIcon.Close));
            stack.Children.Add(Card(palette, open));
        }
    }

    private TimingModeDefinition? DisplayMeasurementMode => session.MeasurementMode ??
        TimingModes.Find(session.DisconnectedResult?.Mode);

    private string DisplayKey(DisplayKind kind, int? lane = null) =>
        lane is int selected ? $"Lane{selected}" :
        kind == DisplayKind.Both && DisplayMeasurementMode is { SelectLaneOnFirstResult: false } ? "AllLanes" : kind.ToString();

    private ScoreboardPreferences DisplayOptions(string key) =>
        preferences.DisplayOptions.TryGetValue(key, out var option) ? option :
        (key == "AllLanes" || key.StartsWith("Lane", StringComparison.Ordinal)) &&
        preferences.DisplayOptions.TryGetValue("Both", out var previous) ? previous with { SideBySide = false } : new();

    private void DisplayConfiguration(StackPanel stack)
    {
        var config = Stack(10);
        config.Children.Add(Text(L.T("Nastavení virtuálních displejů"), palette.Text, 19, true));
        var kinds = new List<(string Key, string Label)>();
        if (DisplayMeasurementMode is { SelectLaneOnFirstResult: false } mode)
        {
            if (mode.LaneCount > 1) kinds.Add(("AllLanes", L.T("Všechny dráhy")));
            for (int lane = 1; lane <= mode.LaneCount; lane++)
                kinds.Add(($"Lane{lane}", L.F($"Dráha {lane}")));
        }
        else kinds.AddRange([("Both", L.T("Oba proudy")), ("Left", L.T("Levý proud")), ("Right", L.T("Pravý proud"))]);
        if (!kinds.Any(entry => entry.Key == editedDisplayKey)) editedDisplayKey = kinds[0].Key;

        // A full-width segmented header, not another form field.
        var segments = new Grid { ColumnDefinitions = new ColumnDefinitions(string.Join(",", Enumerable.Repeat("*", kinds.Count))), ColumnSpacing = 4 };
        void SelectKind(int index)
        {
            if (kinds[index].Key == editedDisplayKey) return;
            editedDisplayKey = kinds[index].Key;
            Refresh();
            Dispatcher.UIThread.Post(() =>
            {
                if (!closing && page == "Displays") selectedDisplayKindButton?.Focus();
            }, DispatcherPriority.Loaded);
        }

        for (int i = 0; i < kinds.Count; i++)
        {
            int index = i;
            var entry = kinds[index];
            bool selected = entry.Key == editedDisplayKey;
            var segment = ControlDesign.CreateButton(entry.Label, () => SelectKind(index),
                selected ? ActionStyle.SelectedSegment : ActionStyle.Segment, lightTheme: light);
            segment.HorizontalAlignment = HorizontalAlignment.Stretch;
            segment.KeyDown += (_, e) =>
            {
                int next = e.Key switch
                {
                    Avalonia.Input.Key.Left => (index + kinds.Count - 1) % kinds.Count,
                    Avalonia.Input.Key.Right => (index + 1) % kinds.Count,
                    Avalonia.Input.Key.Home => 0,
                    Avalonia.Input.Key.End => kinds.Count - 1,
                    _ => -1
                };
                if (next < 0) return;
                e.Handled = true;
                SelectKind(next);
            };
            if (selected) selectedDisplayKindButton = segment;
            Grid.SetColumn(segment, index);
            segments.Children.Add(segment);
        }
        var header = new Border
        {
            Child = segments, Padding = new Thickness(4), CornerRadius = new CornerRadius(10),
            Background = palette.Background, BorderBrush = palette.Border, BorderThickness = new Thickness(1)
        };
        AutomationProperties.SetName(header, L.T("Typ displeje pro nastavení"));
        config.Children.Add(header);
        config.Children.Add(DisplaySettings(editedDisplayKey));
        stack.Children.Add(Card(palette, config));
    }

    private Control DisplaySettings(string key)
    {
        var config = Stack(10);
        config.Margin = new Thickness(0, 10, 0, 0);
        var current = DisplayOptions(key);
        void Change(ScoreboardPreferences next)
        {
            editedDisplayKey = key;
            preferences.DisplayOptions[key] = next;
            SavePreferences();
            foreach (var display in displays.Where(d => DisplayKey(d.Kind, d.FixedLane) == key)) display.ApplyOptions(next);
            Refresh();
        }
        config.Children.Add(PreferenceToggle($"display-brand-{key}", L.T("Zobrazovat značku FireTime"), current.ShowBrand,
            value => Change(current with { ShowBrand = value })));
        if (key != "AllLanes")
            config.Children.Add(PreferenceToggle($"display-labels-{key}", L.T(key == "AllLanes" || key.StartsWith("Lane", StringComparison.Ordinal) ? "Zobrazovat názvy drah" : "Zobrazovat názvy proudů"), current.ShowLabels,
            value => Change(current with { ShowLabels = value })));
        if (key is "Both" or "Left" or "Right")
        {
        config.Children.Add(Text(L.T("Styl označení proudů"), palette.Text));
        var labelStyle = ControlDesign.StyleComboBox(new ComboBox { ItemsSource = new[] { L.T("Podle nastavení časomíry (L, P, C)"), L.T("Klasické označení FireTime") }, SelectedIndex = current.FollowTimerLabels ? 0 : 1, IsEnabled = current.ShowLabels }, palette);
        labelStyle.SelectionChanged += (_, _) =>
        {
            if (labelStyle.SelectedIndex >= 0 && (labelStyle.SelectedIndex == 0) != current.FollowTimerLabels)
                Change(current with { FollowTimerLabels = labelStyle.SelectedIndex == 0 });
        };
        config.Children.Add(labelStyle);
        }
        config.Children.Add(PreferenceToggle($"display-phase-{key}", L.T("Zobrazovat běžný stav pokusu"), current.ShowPhase,
            value => Change(current with { ShowPhase = value })));
        config.Children.Add(PreferenceToggle($"display-fullscreen-{key}", L.T("Skrýt ovládání na celé obrazovce"), current.HideFullscreenControls,
            value => Change(current with { HideFullscreenControls = value })));
        if (key == "Both")
            config.Children.Add(PreferenceToggle($"display-horizontal-{key}", L.T("Proudy vedle sebe"), current.SideBySide,
                value => Change(current with { SideBySide = value })));
        config.Children.Add(Button(L.T("Obnovit výchozí nastavení"), () => Change(new()), icon: UiIcon.Refresh, style: ActionStyle.Quiet));
        config.Children.Add(Text(L.T("Simulace, START, chyby a nesynchronizovaná časomíra zůstávají vždy označené. F11 nebo Esc ukončí celou obrazovku."), palette.Muted));
        if (preferenceError is not null) config.Children.Add(Text(L.T("Nastavení se nepodařilo uložit."), palette.Warning));
        return config;
    }

    private void OpenDisplay(DisplayKind kind, int? lane = null)
    {
        var display = new ScoreboardWindow(session, kind, DisplayOptions(DisplayKey(kind, lane)), lane);
        string placementKey = lane is int selectedLane ? $"Lane{selectedLane}" : kind.ToString();
        preferences.DisplayWindows.TryGetValue(placementKey, out var saved);
        if (Screens.All.FirstOrDefault(screen => displayMonitorBounds is { } bounds && screen.Bounds.Equals(bounds)) is { } screen)
        {
            var area = screen.WorkingArea;
            double scale = screen.Scaling > 0 ? screen.Scaling : 1;
            double width = Math.Clamp(saved?.Width ?? display.Width, display.MinWidth, Math.Max(display.MinWidth, area.Width / scale));
            double height = Math.Clamp(saved?.Height ?? display.Height, display.MinHeight, Math.Max(display.MinHeight, area.Height / scale));
            int x = area.X + Math.Max(0, (area.Width - (int)Math.Ceiling(width * scale)) / 2);
            int y = area.Y + Math.Max(0, (area.Height - (int)Math.Ceiling(height * scale)) / 2);
            saved = new WindowPlacement(x, y, width, height);
        }
        var placement = new WindowPlacementTracker(display, saved);
        display.Closing += (_, _) =>
        {
            if (placement.Snapshot() is { } snapshot)
            {
                preferences.DisplayWindows[placementKey] = snapshot;
                SavePreferences();
            }
        };
        displays.Add(display);
        display.Closed += (_, _) => { displays.Remove(display); if (page == "Displays") Refresh(); };
        display.Show();
        Refresh();
    }

    private Control PreferenceToggle(string key, string label, bool current, Action<bool> change)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
        var caption = Text(label, palette.Text);
        caption.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(caption);
        var toggle = new ToggleSwitch
        {
            IsChecked = current, OnContent = L.T("Ano"), OffContent = L.T("Ne"),
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(toggle, label);
        preferenceToggles[key] = toggle;
        toggle.IsCheckedChanged += (_, _) =>
        {
            if (toggle.IsChecked is not bool value || value == current) return;
            // A preference update rebuilds the settings controls. Restore keyboard
            // focus to the replacement switch, not the scroll container.
            bool restoreFocus = toggle.IsFocused;
            change(value);
            if (restoreFocus)
                Dispatcher.UIThread.Post(() =>
                {
                    if (!closing && preferenceToggles.TryGetValue(key, out var next))
                        next.Focus();
                }, DispatcherPriority.Loaded);
        };
        Grid.SetColumn(toggle, 1);
        row.Children.Add(toggle);
        return row;
    }

    private void Settings(StackPanel stack)
    {
        var connection = Stack(12);
        connection.Children.Add(Text(L.T("Připojení časomíry"), palette.Text, 19, true));
        var modeButtons = Wrap();
        var liveMode = Button(L.T("Skutečná časomíra"), () => SwitchSession(liveSession), !session.IsSimulation);
        liveMode.IsEnabled = session.IsSimulation;
        var simulationMode = Button(L.T("Simulace"), () => SwitchSession(demoSession), session.IsSimulation);
        simulationMode.IsEnabled = !session.IsSimulation && !ListenerActive;
        AddWrapped(modeButtons, liveMode);
        AddWrapped(modeButtons, simulationMode);
        connection.Children.Add(modeButtons);
        if (!session.IsSimulation)
        {
            connection.Children.Add(Text(ConnectionHint(session), palette.Muted));
            var version = ControlDesign.StyleComboBox(new ComboBox { ItemsSource = TimingDeviceProfiles.All.Select(p => p.DisplayName).ToArray(),
                SelectedItem = preferences.TimerProfile?.DisplayName, PlaceholderText = L.T("Vyber verzi časomíry"), IsEnabled = !ListenerActive }, palette);
            connection.Children.Add(Text(L.T("Verze časomíry"), palette.Text, 14, true));
            connection.Children.Add(version);
            var portChoice = ControlDesign.StyleComboBox(new ComboBox { ItemsSource = ports, SelectedItem = selectedPort, PlaceholderText = L.T("Vyber sériový port"), MinWidth = 200, IsEnabled = !ListenerActive && !listingPorts }, palette);
            connection.Children.Add(Text(L.T("Sériový port"), palette.Text, 14, true));
            connection.Children.Add(portChoice);
            var buttons = Wrap();
            var connect = Button(L.T("Začít poslouchat"), StartListening, true, UiIcon.Plug);
            connect.IsEnabled = !ListenerActive && !listingPorts && selectedPort is not null && preferences.TimerProfile is not null;
            version.SelectionChanged += (_, _) =>
            {
                if (ListenerActive || version.SelectedItem is not string name) return;
                var profile = TimingDeviceProfiles.All.FirstOrDefault(p => p.DisplayName == name);
                if (profile is null) return;
                preferences = preferences with { TimerProfileId = profile.Id, TimerVersion = profile.DisplayName };
                SavePreferences();
                liveSession.Disconnect();
                connect.IsEnabled = !ListenerActive && !listingPorts && selectedPort is not null;
            };
            if (preferences.TimerProfile is null)
                connection.Children.Add(Text(L.T("Uložená verze časomíry není podporována. Vyber dostupnou verzi."), palette.Warning));
            portChoice.SelectionChanged += (_, _) =>
            {
                selectedPort = portChoice.SelectedItem as string;
                if (selectedPort is not null)
                {
                    preferences = preferences with { PreferredPort = selectedPort };
                    SavePreferences();
                }
                connect.IsEnabled = !ListenerActive && !listingPorts && selectedPort is not null && preferences.TimerProfile is not null;
            };
            var scan = Button(listingPorts ? L.T("Načítám porty…") : L.T("Obnovit porty"), () => _ = RefreshPortsAsync(), icon: UiIcon.Refresh);
            scan.IsEnabled = !ListenerActive && !listingPorts;
            var stop = Button(stopping ? L.T("Odpojuji…") : L.T("Odpojit"), () => _ = StopListeningAsync(), icon: UiIcon.Stop);
            stop.IsEnabled = ListenerActive && !stopping;
            AddWrapped(buttons, scan);
            AddWrapped(buttons, connect);
            AddWrapped(buttons, stop);
            connection.Children.Add(buttons);
            if (ports.Length == 0 && !listingPorts) connection.Children.Add(Text(L.T("Nebyl nalezen žádný sériový port."), palette.Warning));
            if (!listingPorts && selectedPort is null && preferences.PreferredPort is { } preferred)
                connection.Children.Add(CopyText(L.F($"Uložený port {preferred} není dostupný."), palette.Warning));
            if (portListError is not null) connection.Children.Add(CopyText(portListError, palette.Error));
            if (session.ConnectionError is not null)
            {
                connection.Children.Add(CopyText(session.ConnectionError, palette.Error));
                if (OperatingSystem.IsLinux()) AddLinuxSerialHelp(connection);
                connection.Children.Add(Text(L.T("Po připojení kabelu obnov seznam portů a začni znovu poslouchat. Časomíra musí odeslat konfiguraci."), palette.Muted));
            }
        }
        stack.Children.Add(Card(palette, connection));
        var device = Stack(12);
        device.Children.Add(Text(L.F($"Časomíra {preferences.TimerProfile?.DisplayName ?? "—"}"), palette.Text, 19, true));
        device.Children.Add(Text(session.IsSimulation ? L.T("Pouze čtení – hodnoty ze simulované konfigurace.") :
            session.Connection == DeviceConnection.Connected ? L.T("Nastavení přijaté z časomíry (pouze čtení).") : L.T("Čeká na konfiguraci z časomíry."), palette.Muted));
        var capabilities = session.IsSimulation ? session.Capabilities : preferences.TimerProfile?.Capabilities;
        if (capabilities?.Preparation == true)
            device.Children.Add(CopyText(L.F($"Čas přípravy: {Preparation(session.Configuration)}"), palette.Text));
        device.Children.Add(CopyText(L.F($"Dráhy: {Mode(session.Configuration?.Mode)}"), palette.Text));
        if (capabilities?.HasSetting(DeviceSetting.SwitchingTargets) == true)
            device.Children.Add(CopyText(L.F($"Spínací terče: {YesNo(session.SwitchingTargets)}"), palette.Text));
        if (capabilities?.HasSetting(DeviceSetting.TargetTime) == true)
        {
            if (session.TargetTimeAnomaly is byte unexpectedTargetTime)
                device.Children.Add(CopyText(L.F($"Čas na terči: Neznámé (0x{unexpectedTargetTime:X2})"), palette.Warning));
            else
                device.Children.Add(CopyText(L.F($"Čas na terči: {YesNo(session.TargetTime)}"), palette.Text));
        }
        if (capabilities?.HasSetting(DeviceSetting.TargetLedCount) == true)
            device.Children.Add(CopyText(L.F($"Počet LED terče: {session.TargetLedCount?.ToString() ?? L.T("Neznámé")}"), palette.Text));
        if (capabilities?.HasSetting(DeviceSetting.FinalTimeFlashes) == true)
            device.Children.Add(CopyText(L.F($"Čas konec bliká: {YesNo(session.FinalTimeFlashes)}"), palette.Text));
        if (capabilities?.HasSetting(DeviceSetting.InfoDisplay) == true)
            device.Children.Add(CopyText(L.F($"Info displej: {session.InfoDisplay switch { InfoDisplayMode.SideAndOverall => capabilities.DisplayLabels is { } displayLabels ? L.F($"Označení {displayLabels.Left}/{displayLabels.Right}, {displayLabels.Overall}") : L.T("Označení včetně výsledku"), InfoDisplayMode.SidesOnly => capabilities.DisplayLabels is { } sideLabels ? L.F($"Označení {sideLabels.Left}, {sideLabels.Right}") : L.T("Označení stran"), _ => L.T("Neznámé") }}"), palette.Text));
        if (capabilities?.HasSetting(DeviceSetting.BottomRowTime) == true)
            device.Children.Add(CopyText(L.F($"Čas spodní řádek: {YesNo(session.BottomRowTime)}"), palette.Text));
        stack.Children.Add(Card(palette, device));

        var appearance = Stack(12);
        appearance.Children.Add(Text(L.T("Aplikace"), palette.Text, 19, true));
        appearance.Children.Add(Text(L.T("Jazyk aplikace"), palette.Text, 14, true));
        var languagePicker = ControlDesign.StyleComboBox(new ComboBox
        {
            ItemsSource = new[] { "Čeština", "English" },
            SelectedIndex = preferences.Language == UiText.EnglishLanguage ? 1 : 0
        }, palette);
        AutomationProperties.SetName(languagePicker, L.T("Jazyk aplikace"));
        appearance.Children.Add(languagePicker);
        var languageMessage = Text("", palette.Warning);
        appearance.Children.Add(languageMessage);
        void UpdateLanguageMessage()
        {
            languageMessage.Text = preferences.Language != L.Current.Language
                ? L.T("Změna jazyka se projeví po restartu aplikace. Probíhající měření nebude přerušeno.")
                : "";
            languageMessage.IsVisible = !string.IsNullOrEmpty(languageMessage.Text);
        }
        UpdateLanguageMessage();
        bool restoringLanguage = false;
        languagePicker.SelectionChanged += (_, _) =>
        {
            if (closing || restoringLanguage || languagePicker.SelectedIndex < 0) return;
            string language = languagePicker.SelectedIndex == 1 ? UiText.EnglishLanguage : UiText.DefaultLanguage;
            if (preferences.Language == language) return;
            var next = preferences with { Language = language };
            if (!preferenceStore.TrySave(next, out var error))
            {
                preferenceError = error;
                restoringLanguage = true;
                languagePicker.SelectedIndex = preferences.Language == UiText.EnglishLanguage ? 1 : 0;
                restoringLanguage = false;
                languageMessage.Text = L.T("Jazyk se nepodařilo uložit.");
                languageMessage.IsVisible = true;
                return;
            }
            preferences = next;
            preferenceError = null;
            UpdateLanguageMessage();
        };

        appearance.Children.Add(PreferenceToggle("app-light", L.T("Světlý režim"), light, value =>
        {
            light = value;
            preferences = preferences with { LightTheme = light };
            SavePreferences();
            palette = new Palette(light);
            if (Application.Current is { } app)
                app.RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark;
            BuildShell(preserveScroll: true);
        }));
        appearance.Children.Add(PreferenceToggle("app-diagnostics", L.T("Diagnostika"), debug, value =>
        {
            debug = value;
            preferences = preferences with { DiagnosticsEnabled = debug };
            SavePreferences();
            BuildShell(preserveScroll: true);
        }));
        appearance.Children.Add(PreferenceToggle("app-attempt-label", L.T("Označení týmu / pokusu v přehledu"), preferences.ShowAttemptLabel, value =>
        {
            preferences = preferences with { ShowAttemptLabel = value };
            if (!value)
            {
                liveSession.SetNextAttemptLabel(null);
                demoSession.SetNextAttemptLabel(null);
            }
            SavePreferences();
            Refresh();
        }));
        if (preferenceError is not null)
            appearance.Children.Add(CopyText(L.T("Nastavení aplikace nelze načíst nebo uložit: ") + preferenceError, palette.Warning));
        stack.Children.Add(Card(palette, appearance));
        var about = Stack(8);
        about.Children.Add(Text(L.T("O aplikaci"), palette.Text, 19, true));
        string informationalVersion = ApplicationVersion.Informational;
        string[] versionParts = informationalVersion.Split('+', 2);
        about.Children.Add(CopyText($"FireTime  {ApplicationVersion.Display}", palette.Text, 21, true));
        if (versionParts.Length > 1)
            about.Children.Add(CopyText(L.T("Sestavení: ") + versionParts[1], palette.Muted, 12));
        about.Children.Add(Text(L.T("Aplikace pro hasičský sport"), palette.Text));
        about.Children.Add(CopyText(L.F($"Platforma: {RuntimeInformation.OSDescription} ({RuntimeInformation.ProcessArchitecture})"), palette.Muted));
        about.Children.Add(CopyText($"Runtime: {RuntimeInformation.FrameworkDescription}", palette.Muted));
        about.Children.Add(CopyText("Copyright © 2026 Patrik Horák", palette.Muted));
        about.Children.Add(CopyText(L.T("Licence: GPL-3.0-only"), palette.Muted));
        about.Children.Add(new HyperlinkButton
        {
            Content = "https://github.com/pataho/FireTime",
            NavigateUri = new Uri("https://github.com/pataho/FireTime"),
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Left
        });
        AddUpdateControls(about, informationalVersion);
        stack.Children.Add(Card(palette, about));
    }

    private void SwitchSession(TimingSession next)
    {
        if (session == next || ListenerActive) return;
        if (session.IsSimulation) ResetDemo();
        session.Changed -= RefreshOnSessionChanged;
        session = next;
        if (!exportFailed) ExpireExportStatus(exportRevision);
        viewedArchiveId = null;
        historyPage = 0;
        historyActionMessage = null;
        session.Changed += RefreshOnSessionChanged;
        foreach (var display in displays)
        {
            display.SetSession(next);
            display.ApplyOptions(DisplayOptions(DisplayKey(display.Kind, display.FixedLane)));
        }
        BuildShell();
    }

    private async Task RefreshPortsAsync()
    {
        if (listingPorts || ListenerActive || closing) return;
        listingPorts = true;
        if (page is "Settings" or "Dashboard") Refresh();
        try
        {
            ports = await Task.Run(SerialTimingListener.ListPorts);
            var portComparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            selectedPort = ports.FirstOrDefault(port => string.Equals(port, preferences.PreferredPort, portComparison));
            portListError = null;
        }
        catch (Exception ex) { portListError = L.T("Nelze načíst porty: ") + ex.Message; }
        finally
        {
            listingPorts = false;
            if (!closing && (page is "Settings" or "Dashboard")) Refresh();
        }
    }

    private async Task StartPreferredPortAsync()
    {
        if (session.IsSimulation || ListenerActive || listingPorts || closing ||
            preferences.PreferredPort is not string preferred) return;
        await RefreshPortsAsync();
        if (closing || session.IsSimulation || ListenerActive) return;
        if (portListError is not null || selectedPort is null)
        {
            portListError ??= L.F($"Uložený port {preferred} není dostupný.");
            Refresh();
            return;
        }
        StartListening();
    }

    private void SavePreferences()
    {
        preferenceError = preferenceStore.TrySave(preferences, out var error) ? null : error;
    }

    private void StartListening()
    {
        if (selectedPort is not string port || listingPorts ||
            preferences.TimerProfile is not { } profile) return;
        StartListening(profile, port, SerialTimingListener.ListenAsync);
    }

    // The delegate makes the actual lifecycle testable without opening a physical port.
    internal delegate Task SerialListen(TimingDeviceProfile profile, string port, Action opened,
        Action<IReadOnlyList<TimingMessage>> received, Action<Exception> failed, CancellationToken token);

    internal void StartListening(TimingDeviceProfile profile, string port, SerialListen listen)
    {
        if (session.IsSimulation || ListenerActive || closing || closeAfterListener) return;
        var cancellation = new CancellationTokenSource();
        listenerCancellation = cancellation;
        int generation = ++listenerGeneration;
        var callbacks = new SerialCallbackQueue(drain => Dispatcher.UIThread.Post(drain, DispatcherPriority.Input));
        listenerCallbacks = callbacks;
        liveSession.BeginConnection(profile);
        void Post(Action action) => callbacks.Enqueue(() =>
        {
            if (!closing && generation == listenerGeneration) action();
        });
        listenerTask = listen(profile, port,
            () => Post(liveSession.PortOpened),
            frames => Post(() => liveSession.Receive(frames)),
            error => Post(() => liveSession.Disconnect(L.T("Připojení selhalo. Zkontroluj port, kabel a oprávnění. ") + error.Message +
                (OperatingSystem.IsLinux() && error is UnauthorizedAccessException
                    ? "\n\n" + L.T("Linux: Ověř oprávnění k portu nebo zda není obsazený.") : string.Empty))),
            cancellation.Token);
        _ = ObserveListenerAsync(listenerTask, generation, callbacks);
        Refresh();
    }

    private void AddLinuxSerialHelp(StackPanel panel)
    {
        const string url = "https://github.com/pataho/FireTime/blob/main/docs/installation.md#serial-port-permissions-on-linux";
        panel.Children.Add(Button(L.T("Návod pro sériové porty na Linuxu"), async () =>
        {
            bool opened;
            try { opened = await Launcher.LaunchUriAsync(new Uri(url)); }
            catch (Exception) { opened = false; }
            if (!opened && !closing) panel.Children.Add(CopyText(url, palette.Muted));
        }));
    }

    private async Task ObserveListenerAsync(Task worker, int generation, SerialCallbackQueue callbacks)
    {
        try { await worker; }
        catch (Exception) { /* Unexpected worker failure is handled below, after the accepted callbacks. */ }
        if (closing || generation != listenerGeneration || stopping) return;
        callbacks.Drain();
        if (liveSession.Connection is DeviceConnection.Opening or DeviceConnection.WaitingForConfiguration or DeviceConnection.Connected)
            liveSession.Disconnect(L.T("Poslech časomíry byl neočekávaně ukončen."));
        FinishListener();
        Refresh();
    }

    private void FinishListener()
    {
        listenerGeneration++;
        listenerTask = null;
        listenerCallbacks = null;
        listenerCancellation?.Dispose();
        listenerCancellation = null;
    }

    internal async Task StopListeningAsync()
    {
        if (stopping || listenerCallbacks is not { } callbacks) return;
        stopping = true;
        listenerCancellation?.Cancel();
        Refresh();
        if (listenerTask is { } worker)
        {
            if (!worker.IsCompleted && await Task.WhenAny(worker, Task.Delay(SerialStopWarningDelay)) != worker && !worker.IsCompleted)
            {
                slowSerialStop = true;
                Refresh();
            }
            try { await worker; } catch (Exception) { /* Teardown must finish. */ }
        }
        // All callbacks accepted by the worker are now enqueued. Apply them
        // before invalidating the generation or clearing incomplete live state.
        callbacks.Drain();
        FlushHistory();
        liveSession.Disconnect();
        FinishListener();
        stopping = false;
        slowSerialStop = false;
        if (!closing) Refresh();
        if (closeAfterListener)
        {
            closeAfterListener = false;
            if (!closing) Dispatcher.UIThread.Post(Close);
        }
    }

    private void Diagnostics(StackPanel stack)
    {
        stack.Children.Add(Text(session.IsSimulation ? L.T("Technický protokol simulace (nejvýše 500).") : L.T("Technický protokol přijatých zpráv (nejvýše 500). Pouze příjem."), palette.Muted));
        var export = Button(L.T("Exportovat diagnostiku"), () => _ = SaveExportAsync(
            SessionExports.DiagnosticsText(session.Events, session.IsSimulation, L.Current), "txt",
            $"FireTime-diagnostika-{(session.IsSimulation ? "simulace-" : "")}{DateTime.Now:yyyyMMdd-HHmmss}",
            L.T("Diagnostika TXT"), "Diagnostics"), icon: UiIcon.Download);
        export.IsEnabled = session.Events.Count > 0 && !exporting;
        stack.Children.Add(export);
        stack.Children.Add(Text(L.T("Soubor obsahuje přijatá HEX data. Před sdílením jej zkontroluj."), palette.Muted));
        ExportStatus(stack, "Diagnostics");
        if (session.TargetTimeAnomaly is byte unexpectedTargetTime)
            stack.Children.Add(CopyText(L.F($"Nestandardní hodnota nastavení času na terči (0x{unexpectedTargetTime:X2}). Ostatní nastavení a měření zůstávají dostupné."), palette.Warning));
        AddDiagnosticCopyHint(stack);
        // A single read-only text surface allows selecting even several messages.
        string log = string.Join("\n\n", session.Events.Reverse()
            .Select(entry => $"{entry.Timestamp:HH:mm:ss.fff}   {entry.LocalizedDescription(L.Current)}\n{entry.Hex}"));
        if (log.Length == 0)
            stack.Children.Add(Card(palette, Text(L.T("Zatím žádné přijaté zprávy."), palette.Muted)));
        else
        {
            var logText = CopyText(log, palette.Text, 14);
            logText.FontFamily = new Avalonia.Media.FontFamily("monospace");
            TrackDiagnosticSelection(logText);
            stack.Children.Add(Card(palette, logText, 12));
        }
    }
}


